import path from 'node:path';
import { GAME_EXE_NAME } from './types';

export const MAIN_CONFIG_NAME = path.join('BepInEx', 'config', 'codex.longyin.staminalock.cfg');
export const HORSE_CONFIG_NAME = path.join('BepInEx', 'config', 'codex.longyin.horsestamina.cfg');
export const QUEST_SNAPSHOT_CONFIG_NAME = path.join('BepInEx', 'config', 'codex.longyin.questsnapshot.cfg');
export const LEGACY_TRACE_CONFIG_NAME = path.join('BepInEx', 'config', 'codex.longyin.tracedata.cfg');
export const LEGACY_SKILL_CONFIG_NAME = path.join('BepInEx', 'config', 'codex.longyin.skilltalenttracer.cfg');
export const SKILL_CONFIG_NAME = path.join('BepInEx', 'config', 'codex.longyin.skilltalentgrant.cfg');
export const BATTLE_CONFIG_NAME = path.join('BepInEx', 'config', 'codex.longyin.battleturbo.cfg');
export const CUSTOM_TALENT_CONFIG_NAME = path.join('BepInEx', 'config', 'codex.longyin.custom-talents.json');
export const BEPINEX_CONFIG_NAME = path.join('BepInEx', 'config', 'BepInEx.cfg');
export const DOORSTOP_NAME = 'doorstop_config.ini';
export const STEAM_APP_ID_NAME = 'steam_appid.txt';

export function getGamePaths(gameRoot: string) {
  return {
    gameExePath: path.join(gameRoot, GAME_EXE_NAME),
    steamAppIdPath: path.join(gameRoot, STEAM_APP_ID_NAME),
    doorstopConfigPath: path.join(gameRoot, DOORSTOP_NAME),
    bepinExConfigPath: path.join(gameRoot, BEPINEX_CONFIG_NAME),
    mainConfigPath: path.join(gameRoot, MAIN_CONFIG_NAME),
    horseConfigPath: path.join(gameRoot, HORSE_CONFIG_NAME),
    questSnapshotConfigPath: path.join(gameRoot, QUEST_SNAPSHOT_CONFIG_NAME),
    skillConfigPath: path.join(gameRoot, SKILL_CONFIG_NAME),
    battleConfigPath: path.join(gameRoot, BATTLE_CONFIG_NAME),
    customTalentConfigPath: path.join(gameRoot, CUSTOM_TALENT_CONFIG_NAME),
    bepinExLogPath: path.join(gameRoot, 'BepInEx', 'LogOutput.log'),
    legacyTraceConfigPath: path.join(gameRoot, LEGACY_TRACE_CONFIG_NAME),
    legacySkillConfigPath: path.join(gameRoot, LEGACY_SKILL_CONFIG_NAME)
  };
}
