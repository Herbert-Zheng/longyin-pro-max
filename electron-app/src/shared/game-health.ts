import { constants as fsConstants, promises as fs } from 'node:fs';
import path from 'node:path';
import {
  GameHealth,
  GAME_EXE_NAME,
  HealthCheckResult,
  STEAM_APP_ID
} from './types';
import { getGamePaths } from './game-paths';
import { readBooleanValue, readSectionBooleanValue } from './ini-values';

const REQUIRED_PLUGIN_NAMES = [
  'LongYinBattleTurbo.dll',
  'LongYinHorseStaminaMultiplier.dll',
  'LongYinQuestSnapshot.dll',
  'LongYinSkillTalentGrant.dll',
  'LongYinSkipIntro.dll',
  'LongYinProMax.dll'
];

async function fileExists(filePath: string): Promise<boolean> {
  try {
    return (await fs.stat(filePath)).isFile();
  }
  catch {
    return false;
  }
}

async function directoryExists(directoryPath: string): Promise<boolean> {
  try {
    return (await fs.stat(directoryPath)).isDirectory();
  }
  catch {
    return false;
  }
}

async function readTextIfExists(filePath: string): Promise<string | undefined> {
  try {
    return await fs.readFile(filePath, 'utf8');
  }
  catch {
    return undefined;
  }
}

async function canWriteTarget(filePath: string): Promise<boolean> {
  const writableTarget = (await fileExists(filePath)) ? filePath : path.dirname(filePath);
  try {
    await fs.access(writableTarget, fsConstants.W_OK);
    return true;
  }
  catch {
    return false;
  }
}

async function sha256File(filePath: string): Promise<string | undefined> {
  try {
    const buffer = await fs.readFile(filePath);
    return (await import('node:crypto')).createHash('sha256').update(buffer).digest('hex');
  }
  catch {
    return undefined;
  }
}

function createHealthCheck(
  key: string,
  label: string,
  ok: boolean,
  detail: string,
  blocking = true,
  launchBlocking = false
): HealthCheckResult {
  return { key, label, ok, detail, blocking, launchBlocking };
}

function summarizeHealth(checks: HealthCheckResult[], driftedFiles: string[]): string {
  const failed = checks.filter((check) => !check.ok && check.blocking !== false);
  const warnings = checks.filter((check) => !check.ok && check.blocking === false);
  if (failed.length === 0 && warnings.length === 0 && driftedFiles.length === 0) {
    return `已通过 ${checks.length} 项安装检查。`;
  }
  const parts: string[] = [];
  if (failed.length > 0) {
    parts.push(`${failed.length} 项环境检查失败`);
  }
  if (driftedFiles.length > 0) {
    parts.push(`${driftedFiles.length} 个载荷文件与当前 Electron 包不一致`);
  }
  if (warnings.length > 0) {
    parts.push(`${warnings.length} 项 BepInEx 兼容性警告`);
  }
  return `检测到${parts.join('，')}。`;
}

async function listPayloadPluginDlls(payloadRoot: string): Promise<string[]> {
  const pluginsRoot = path.join(payloadRoot, 'BepInEx', 'plugins');
  if (!(await directoryExists(pluginsRoot))) {
    return [];
  }
  const relativePaths: string[] = [];
  async function visit(directoryPath: string): Promise<void> {
    const entries = await fs.readdir(directoryPath, { withFileTypes: true });
    for (const entry of entries) {
      const entryPath = path.join(directoryPath, entry.name);
      if (entry.isDirectory()) {
        await visit(entryPath);
      }
      else if (entry.isFile() && entry.name.toLowerCase().endsWith('.dll')) {
        relativePaths.push(path.relative(payloadRoot, entryPath));
      }
    }
  }
  await visit(pluginsRoot);
  return relativePaths;
}

function findBepInExRuntimeIssues(text: string | undefined): {
  hardFailures: string[];
  compatibilityWarnings: string[];
} {
  if (!text) {
    return { hardFailures: [], compatibilityWarnings: [] };
  }
  const hardFailures: string[] = [];
  const compatibilityWarnings: string[] = [];
  for (const rawLine of text.split(/\r?\n/)) {
    const line = rawLine.trim();
    if (!line) {
      continue;
    }
    const missingMethod = /\bMissing(?:Method|Field)(?:Exception)?\b/i.test(line);
    const harmonyTargetMissing =
      /(?:undefined|missing|not found|null|no)\s+target\s*method/i.test(line) ||
      /target\s*method.{0,80}(?:undefined|missing|not found|null)/i.test(line) ||
      /harmony(?:lib|x)?\.harmonyexception/i.test(line) ||
      /could not patch/i.test(line) ||
      /\bTypeLoadException\b/i.test(line);
    const compatibilityWarning =
      /\[Compatibility\].*(?::\s*|;\s*| is )(?:SKIPPED|PARTIAL|DEGRADED)\b/i.test(line);
    if ((missingMethod || harmonyTargetMissing) && hardFailures.length < 6) {
      hardFailures.push(line.slice(0, 360));
    }
    else if (compatibilityWarning && compatibilityWarnings.length < 6) {
      compatibilityWarnings.push(line.slice(0, 360));
    }
  }
  return { hardFailures, compatibilityWarnings };
}

async function hasOutdatedInterop(gameRoot: string): Promise<boolean> {
  const interopPath = path.join(gameRoot, 'BepInEx', 'interop', 'Assembly-CSharp.dll');
  const inputPaths = [
    path.join(gameRoot, 'GameAssembly.dll'),
    path.join(gameRoot, 'LongYinLiZhiZhuan_Data', 'il2cpp_data', 'Metadata', 'global-metadata.dat')
  ];
  const [interopStat, ...inputStats] = await Promise.all([
    fs.stat(interopPath).catch(() => undefined),
    ...inputPaths.map((inputPath) => fs.stat(inputPath).catch(() => undefined))
  ]);
  if (!interopStat || inputStats.every((inputStat) => !inputStat)) {
    return false;
  }
  return inputStats.some((inputStat) => Boolean(inputStat && inputStat.mtimeMs > interopStat.mtimeMs + 1_000));
}

export async function inspectGameHealth(gameRoot: string, payloadRoot?: string): Promise<GameHealth> {
  const pluginRoot = path.join(gameRoot, 'BepInEx', 'plugins');
  const paths = getGamePaths(gameRoot);
  const managedConfigPaths = [
    paths.mainConfigPath,
    paths.horseConfigPath,
    paths.questSnapshotConfigPath,
    paths.skillConfigPath,
    paths.battleConfigPath
  ];
  const checks: HealthCheckResult[] = [];
  const [gameExeExists, bepinexExists, winhttpExists, steamAppIdExists] = await Promise.all([
    fileExists(paths.gameExePath),
    directoryExists(path.join(gameRoot, 'BepInEx')),
    fileExists(path.join(gameRoot, 'winhttp.dll')),
    fileExists(paths.steamAppIdPath)
  ]);

  checks.push(createHealthCheck('game-exe', '游戏主程序', gameExeExists, gameExeExists ? GAME_EXE_NAME : `缺少 ${GAME_EXE_NAME}`));
  checks.push(createHealthCheck('bepinex-dir', 'BepInEx 目录', bepinexExists, bepinexExists ? '已检测到 BepInEx。' : '缺少 BepInEx 目录。'));
  checks.push(createHealthCheck('winhttp', 'Doorstop Loader', winhttpExists, winhttpExists ? '已检测到 winhttp.dll。' : '缺少 winhttp.dll。'));
  const steamAppIdText = steamAppIdExists ? await readTextIfExists(paths.steamAppIdPath) : undefined;
  const steamAppIdValid = steamAppIdText?.trim() === STEAM_APP_ID;
  checks.push(createHealthCheck(
    'steam-appid',
    'Steam AppId',
    steamAppIdValid,
    !steamAppIdExists ? '缺少 steam_appid.txt。' : steamAppIdValid
      ? `steam_appid.txt 已设置为 ${STEAM_APP_ID}。`
      : `steam_appid.txt 内容不是 ${STEAM_APP_ID}。`
  ));

  const doorstopText = await readTextIfExists(paths.doorstopConfigPath);
  const doorstopEnabled = readBooleanValue(doorstopText, 'enabled', false);
  const ignoreDisableSwitch = readBooleanValue(doorstopText, 'ignore_disable_switch', false);
  checks.push(createHealthCheck(
    'doorstop-config',
    'Doorstop 配置',
    doorstopEnabled && ignoreDisableSwitch,
    doorstopText === undefined ? '缺少 doorstop_config.ini。' : doorstopEnabled && ignoreDisableSwitch
      ? 'Doorstop 已启用。'
      : 'doorstop_config.ini 存在，但未启用必要开关。'
  ));

  const bepinExConfigText = await readTextIfExists(paths.bepinExConfigPath);
  const interopAutoUpdate = readSectionBooleanValue(bepinExConfigText, 'IL2CPP', 'UpdateInteropAssemblies');
  const outdatedInterop = interopAutoUpdate === false && await hasOutdatedInterop(gameRoot);
  checks.push(createHealthCheck(
    'interop-auto-update',
    'IL2CPP 互操作程序集更新',
    !outdatedInterop,
    outdatedInterop
      ? '游戏 IL2CPP 文件新于当前 Assembly-CSharp.dll，但 BepInEx.cfg 的 [IL2CPP] UpdateInteropAssemblies 被显式设为 false。请改为 true 并重新启动一次，以生成适配当前游戏的互操作程序集。'
      : interopAutoUpdate === false
        ? '互操作程序集自动更新已关闭，当前未发现游戏文件比互操作程序集更新。'
        : '互操作程序集自动更新未被显式禁用。',
    false
  ));

  const runtimeLogText = await readTextIfExists(paths.bepinExLogPath);
  const runtimeFindings = findBepInExRuntimeIssues(runtimeLogText);
  const runtimeLogStat = await fs.stat(paths.bepinExLogPath).catch(() => undefined);
  const livePluginStats = await Promise.all(
    REQUIRED_PLUGIN_NAMES.map((pluginName) => fs.stat(path.join(pluginRoot, pluginName)).catch(() => undefined))
  );
  const newestPluginMtime = livePluginStats.reduce((latest, stat) => Math.max(latest, stat?.mtimeMs ?? 0), 0);
  const runtimeLogCurrent = Boolean(
    runtimeLogStat && (newestPluginMtime === 0 || runtimeLogStat.mtimeMs + 1_000 >= newestPluginMtime)
  );
  const runtimeIssues = [...runtimeFindings.hardFailures, ...runtimeFindings.compatibilityWarnings];
  const hardRuntimeFailure = runtimeFindings.hardFailures.length > 0;
  const stalePrefix = runtimeIssues.length > 0 && !runtimeLogCurrent
    ? '日志早于当前插件部署；允许重新启动生成新日志。旧日志：'
    : '';
  checks.push(createHealthCheck(
    'bepinex-runtime-log',
    'BepInEx 运行日志',
    runtimeIssues.length === 0,
    runtimeIssues.length === 0
      ? runtimeLogText === undefined ? '尚未生成 BepInEx LogOutput.log。' : '未检测到运行时目标缺失或兼容性降级。'
      : `${stalePrefix}${runtimeIssues.join(' | ')}`,
    false,
    hardRuntimeFailure && runtimeLogCurrent
  ));

  const managedConfigExists = await Promise.all(managedConfigPaths.map((configPath) => fileExists(configPath)));
  const missingManagedConfigs = managedConfigPaths
    .filter((_configPath, index) => !managedConfigExists[index])
    .map((configPath) => path.basename(configPath));
  checks.push(createHealthCheck(
    'config-files',
    '模组配置文件',
    missingManagedConfigs.length === 0,
    missingManagedConfigs.length === 0 ? '主要模组配置文件齐全。' : `缺少配置文件：${missingManagedConfigs.join(', ')}`
  ));

  const writableConfigs = await Promise.all([
    ...managedConfigPaths.filter((configPath) => !configPath.endsWith('questsnapshot.cfg')),
    paths.customTalentConfigPath
  ].map((configPath) => canWriteTarget(configPath)));
  checks.push(createHealthCheck(
    'config-writable',
    '配置文件可写',
    writableConfigs.every(Boolean),
    writableConfigs.every(Boolean) ? '主要配置文件路径可写。' : '至少有一个主要配置文件无法写入。'
  ));
  const customTalentConfigExists = await fileExists(paths.customTalentConfigPath);
  const writableCustomTalentConfig = writableConfigs[writableConfigs.length - 1];
  checks.push(createHealthCheck(
    'custom-talent-config',
    '自定义天赋配置',
    customTalentConfigExists,
    customTalentConfigExists ? '已检测到自定义天赋 JSON 配置。' : writableCustomTalentConfig
      ? '缺少自定义天赋 JSON，需安装或修复。'
      : '自定义天赋 JSON 缺失且路径不可写。'
  ));

  const pluginChecks = await Promise.all(REQUIRED_PLUGIN_NAMES.map(async (pluginName) => {
    const exists = await fileExists(path.join(pluginRoot, pluginName));
    return createHealthCheck(
      `plugin:${pluginName}`,
      pluginName,
      exists,
      exists ? '插件文件存在。' : `缺少插件 ${pluginName}。`
    );
  }));
  checks.push(...pluginChecks);

  const driftedFiles: string[] = [];
  if (payloadRoot && await directoryExists(payloadRoot)) {
    const payloadPluginDlls = await listPayloadPluginDlls(payloadRoot);
    const synchronizedPaths = [...new Set([
      'winhttp.dll',
      'doorstop_config.ini',
      ...REQUIRED_PLUGIN_NAMES.map((pluginName) => path.join('BepInEx', 'plugins', pluginName)),
      ...payloadPluginDlls
    ])];
    const payloadChecks = await Promise.all(synchronizedPaths.map(async (relativePath) => {
      const payloadHash = await sha256File(path.join(payloadRoot, relativePath));
      const gameHash = await sha256File(path.join(gameRoot, relativePath));
      const inSync = Boolean(payloadHash) && payloadHash === gameHash;
      if (!inSync) {
        driftedFiles.push(relativePath.replace(/\\/g, '/'));
      }
      return createHealthCheck(
        `payload:${relativePath}`,
        `载荷同步 ${relativePath.replace(/\\/g, '/')}`,
        inSync,
        inSync ? '与当前 Electron 载荷一致。' : '与当前 Electron 载荷不一致，需重新安装/修复。'
      );
    }));
    checks.push(...payloadChecks);
  }
  else if (payloadRoot) {
    checks.push(createHealthCheck('payload-root', 'Electron 载荷目录', false, `未找到载荷目录：${payloadRoot}`));
  }

  return {
    healthy: checks.every((check) => check.ok) && driftedFiles.length === 0,
    needsRepair: checks.some((check) => !check.ok && check.blocking !== false) || driftedFiles.length > 0,
    launchBlocked: checks.some((check) => !check.ok && check.launchBlocking === true),
    summary: summarizeHealth(checks, driftedFiles),
    driftedFiles,
    checks
  };
}
