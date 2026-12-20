# 仓库整理与 GitHub 首次独立发布方案

## 目标

- 保留父仓库 `Zhihong0321/longyin_plus` 到 `v0.1.27` 的历史，发布 fork 自己的稳定版本。
- 将当前 `codex/electron-ux-modularization` 的已提交历史和本轮未提交修复整理到 `main`。
- 只保留一条可重复、可校验、可回滚的 OTA 发布路径。
- 首次发布建议使用 `v0.1.50`，GitHub Release 只上传 Electron ZIP 和 `update-manifest.json`。

## 已确认现状

- `origin` 是 `Herbert-Zheng/longyin_plus`；GitHub 显示它是 `Zhihong0321/longyin_plus` 的 fork。
- fork 的 `main`、父仓库 `main` 和父仓库稳定版 `v0.1.27` 都落在 `6f7806d`；当前功能分支从这里线性前进 38 个提交。
- fork 目前没有 GitHub Release；父仓库最新 OTA Release 是 `v0.1.27`。
- 工作区的 Electron 产品版本是 `0.1.50`（`electron-app/package.json:5`），而当前 HEAD 中还是 `0.1.40`。
- 更新器已经读取 fork 的 Release（`electron-app/src/shared/updates.ts:9-10`）。
- 发布脚本已经校验 fork owner/repo（`scripts/git-push-ota.ps1:16-17`），但仍硬编码旧机器目录（`scripts/git-push-ota.ps1:15`），与 `AGENTS.md:23` 的“当前工作树为唯一来源”规则冲突。
- 旧 GitHub Action 在每个 `v*` tag 上构建另一种 install bundle 并创建 Release（`.github/workflows/release.yml:3-34`），会与 OTA 发布脚本争用同一 tag/Release。
- `OTA-WORKFLOW.md:12` 仍指向父仓库，README 的两个脚本链接仍是 `G:\...` 本机绝对路径（`README.md:53-54`）。
- `_codex_temp` 约 140 MB，包含存档备份、截图和临时 DLL，不应进入 Git；`.omx` 计划文件也不属于产品发布物。

## 决策

### 1. Git 历史

采用“保留历史、快速前移 main”，不 squash 已有 38 个提交，也不 force-push：

1. 先创建本地保护分支 `backup/pre-v0.1.50`。
2. 将当前未提交修改按逻辑拆成 2-3 个新提交。
3. `main` 使用 `--ff-only` 快速前移到功能分支。
4. 只推送整理后的 `main` 和正式 tag；旧的本地功能分支不批量推送。

这样既保留父仓库历史，也避免发布前重写已验证代码。

### 2. 版本

- 本次正式版本：`0.1.50`，tag 为不可变的 annotated tag `v0.1.50`。
- `electron-app/package.json` 与 `package-lock.json` 的产品版本必须一致；ZIP 文件名、manifest 和 GitHub tag 都从该版本派生。
- BepInEx 插件版本独立管理，例如 `LongYinProMax` 当前是 `1.43.0`（`mod-src/LongYinProMax/LongYinProMax.cs:17`）。产品 Release notes 记录插件版本映射，但不强制所有 DLL 与 Electron 使用同一版本号。
- 后续 `0.1.x` 用于兼容性修复、小功能和重新打包；破坏配置/安装/存档兼容性的变化升到 `0.2.0`；正式进入稳定 API/配置契约后再考虑 `1.0.0`。
- 正式 tag 发布后不得移动。如果 `v0.1.50` 后还需要改代码，发布 `v0.1.51`；只有同一 commit 上的资产上传失败才允许重跑 `v0.1.50` 发布。
- 当前更新比较器不是完整 SemVer 预发布解析器（`electron-app/src/shared/updates.ts:18-29`），因此现阶段 OTA 稳定版本只使用纯数字版本。RC 仅做本地构建或 GitHub draft，不进入 `releases/latest`。

### 3. Release 资产和发布说明

GitHub Release：

- 名称：`龙胤立志传 Pro Max v0.1.50`
- tag：`v0.1.50`
- 状态：非 draft、非 prerelease
- 资产：
  - `LongYinProMaxApp-0.1.50-win-x64.zip`
  - `update-manifest.json`

不上传 `electron-app/release/win-unpacked`、临时 DLL、存档、截图或旧 install bundle。

Release body 作为唯一更新日志，固定结构：

1. 版本摘要：说明这是 fork 基于父仓库 `v0.1.27` 的首次独立稳定发布，汇总 `0.1.28-0.1.50` 的变化。
2. 游戏功能：武学遗忘、持续合成、批量建筑/道路升级、经济兼容、城市功能等。
3. 启动器：模块化、界面、设置项、安装与 OTA 安全。
4. 兼容性：实测游戏版本、BepInEx/interop 基线、升级与回滚提醒。
5. 验证：自动测试结果、实机结果、ZIP SHA256。

## 执行步骤

### 阶段 A：仓库清理

1. 添加 `upstream=https://github.com/Zhihong0321/longyin_plus.git`，仅用于读取父仓库历史；`origin` 保持 fork。
2. 更新 `.gitignore`：加入 `_codex_temp/` 和 `.omx/`，确保存档、截图、临时 DLL 和计划文件不能误提交。
3. 删除当前已跟踪的 `.omx` 计划文件；保留 Git 历史，但不再把代理计划作为产品源码维护。
4. 不删除父仓库已有的历史 `release-notes-v*.md`；停止新增这类文件，后续以 GitHub Release body 为准。
5. 修正文档：
   - `OTA-WORKFLOW.md` 改为 fork 地址，并去掉“不得修改/完美配置”之类与现实冲突的旧说明。
   - `README.md:53-54` 改成仓库相对链接。
   - README 明确受支持的游戏版本和历史 `1.071F` 文档定位。
6. 修复 `scripts/git-push-ota.ps1:15`：移除固定 `G:\...` 检查，以当前包含 `AGENTS.md` 和 `.git` 的工作树为发布源。
7. 处理 `.github/workflows/release.yml`：推荐删除旧 tag 自动发布 workflow，或改成只做源码/测试验证，绝不创建 Release；正式 Release 只由 `git-push-ota.cmd` 创建。

### 阶段 B：发布门禁整理

1. 将发布脚本中重复的单项检查整理成显式的 `$semanticChecks` 列表和统一循环。
2. 至少把以下本轮关键检查加入正式发布门禁：
   - `check-continuous-book-combine-semantics.ps1`
   - `check-batch-area-upgrade-semantics.ps1`
   - `check-external-trainer-money-compatibility.ps1`
   - `check-mogao-direct-forget-semantics.ps1`
   - `check-lover-achievement-semantics.ps1`
   - 已有的运行时、拍卖、委托、藏宝阁等检查。
3. 保留现有 provenance 校验：源码、staged DLL、dist DLL、interop 和 ZIP 内 DLL 必须同哈希（`scripts/git-push-ota.ps1:660-711`）。
4. 保留工作树干净检查（`scripts/git-push-ota.ps1:546`）和远端 tag 必须指向 HEAD 的检查（`scripts/git-push-ota.ps1:779`）。

### 阶段 C：整理提交

建议拆成以下提交：

1. `chore(repo): align fork release workflow and ignore local artifacts`
   - `.gitignore`、README、OTA 文档、workflow、发布脚本路径规则。
2. `feat(mod): finalize gameplay fixes and regression coverage`
   - MOD 源码、Electron 设置、所有新增语义测试与后端测试。
3. `chore(release): prepare v0.1.50 payload`
   - `package.json`、`package-lock.json`、最终 `dist` DLL/配置和版本相关文件。

每个提交前检查 `git diff --check`，避免把纯换行变化混入功能 diff。

### 阶段 D：发布前验证

1. 构建全部维护 DLL 到 `_codex_staged_updates`，同步 `dist`，确认没有旧 `LongYinStaminaLock.dll`。
2. 运行全部 release semantic checks。
3. Electron：
   - `npm run typecheck`
   - `npm run test:backend`，要求 93/93 或更高且 0 failure
   - `npm run build`
4. 校验：
   - ZIP 和 manifest 均存在。
   - `manifest.version=0.1.50`。
   - `manifest.zipAsset` 为预期文件名。
   - manifest SHA256 等于 ZIP 实际 SHA256。
   - ZIP 内所有维护 DLL 与 staged/dist 哈希一致。
5. 执行 `git-push-ota.cmd -DryRun` 等价预检；预检结束后 `git status --porcelain` 仍必须为空。
6. 从最终 ZIP 解压到独立临时目录做一次启动器 smoke test；不从游戏安装目录打包。

### 阶段 E：合并与正式发布

1. 创建本地保护分支。
2. 将功能分支提交完成并确保工作树干净。
3. `main` 用 `git merge --ff-only codex/electron-ux-modularization` 前移。
4. 在 `main` 再跑一次短门禁：Git 状态、版本、typecheck、后端测试、OTA DryRun。
5. 运行 `git-push-ota.cmd`：
   - push `origin/main`
   - 创建并 push annotated tag `v0.1.50`
   - 创建 GitHub Release
   - 上传 ZIP 和 manifest
6. 发布后只读验证：
   - `origin/main` 等于本地 HEAD。
   - `refs/tags/v0.1.50` 指向同一 commit。
   - `/releases/latest` 返回 `v0.1.50`。
   - Release 页面同时有两个资产。
   - 下载 manifest，校验 ZIP 名称和 SHA256。
   - 用已安装的旧版本启动器检查更新，能够发现 `0.1.50`。

## 风险与回滚

- **Release 竞争**：旧 GitHub Action 与本地 OTA 脚本同时写 Release。发布前必须先删除或停用旧 workflow 的发布 job。
- **误提交存档/临时文件**：先补 `.gitignore`，再用 `git status --ignored` 和大文件扫描确认。
- **版本/tag 不一致**：所有版本从 package.json 派生；tag 一旦公开不移动。
- **构建后 dist 漂移**：先生成并提交最终 dist，再从干净 HEAD 重跑构建；若仍漂移，先修复构建确定性，不发布。
- **发布一半失败**：同 commit 上可重跑上传；若代码必须变化，改为 `0.1.51`，不覆盖 `v0.1.50`。
- **fork 与父仓库混淆**：updater、README、发布脚本和 Release URL 全部统一到 `Herbert-Zheng/longyin_plus`；父仓库只作为 upstream 参考。

## 完成标准

- `main` 包含全部目标修改，工作树干净，无临时文件和存档进入 Git。
- 只有一套正式 Release 创建机制。
- `v0.1.50`、main HEAD、Release target 和构建源码是同一 commit。
- Release 只有预期的 ZIP 与 manifest，二者校验一致。
- 自动测试、实机验证、更新检查均通过。
- fork 的 GitHub `releases/latest` 可直接供 Electron 更新器读取。
