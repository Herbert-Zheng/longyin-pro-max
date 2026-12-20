# 项目结构与游戏版本验证

## 从功能定位代码

| 要改的内容 | 入口 |
| --- | --- |
| 主插件的配置绑定、共享状态和 Harmony 补丁注册 | [LongYinProMax.cs](../mod-src/LongYinProMax/LongYinProMax.cs) |
| 每帧调度、快捷键和延迟日志 | [UpdateLoop](../mod-src/LongYinProMax/LongYinProMax.UpdateLoop.cs) |
| 编纂、持续合成与功法书提示 | [BookWriting](../mod-src/LongYinProMax/LongYinProMax.BookWriting.cs)、[SkillBookOwnership](../mod-src/LongYinProMax/LongYinProMax.SkillBookOwnership.cs) |
| 交易、筛选、官府仓库 | [TreasureTrade](../mod-src/LongYinProMax/LongYinProMax.TreasureTrade.cs)、[MaterialFilters](../mod-src/LongYinProMax/LongYinProMax.MaterialFilters.cs)、[GovernmentStorage](../mod-src/LongYinProMax/LongYinProMax.GovernmentStorage.cs) |
| 委托、招募、区域升级 | [Bounties](../mod-src/LongYinProMax/LongYinProMax.Bounties.cs)、[Recruitment](../mod-src/LongYinProMax/LongYinProMax.Recruitment.cs)、[AreaUpgrades](../mod-src/LongYinProMax/LongYinProMax.AreaUpgrades.cs) |
| 启动器体检、路径、配置读写 | [game-health.ts](../electron-app/src/shared/game-health.ts)、[game-paths.ts](../electron-app/src/shared/game-paths.ts)、[config.ts](../electron-app/src/shared/config.ts) |
| 载荷安装、卸载与回滚 | [payload.ts](../electron-app/src/shared/payload.ts)、[更新器](../updater-app/LongYinUpdater) |

主插件仍编译为一个 DLL。在 `mod-src/LongYinProMax/` 新增功能文件时使用 `LongYinProMax.<领域>.cs`，类声明保持 `public sealed partial class LongYinProMaxPlugin`。入口集中声明全局引用和共享字段，避免静态初始化依赖文件排序。

[源码集合脚本](../scripts/plugin-source-set.ps1) 先读取入口，再按文件名的 Ordinal 顺序读取同目录下的同名前缀分文件。编译、语义检查和发布验证使用同一份列表。单文件插件沿用文件 SHA-256，多文件插件还记录各文件名和 SHA-256 生成的集合指纹。

## 游戏更新后的验证

构建输入使用仓库的 `dist`。本机游戏只用于验证。使用 PowerShell 7 在仓库根目录运行以下命令。

```powershell
pwsh -File scripts/test-staged-dll-workflow.ps1
pwsh -File scripts/build-and-verify-release.ps1
```

在单独的测试目录安装本次载荷并启动游戏，让 BepInEx 完成程序集生成。将 `$gameRoot` 设为测试目录，关闭测试游戏后执行以下检查。

```powershell
# 将本次构建的插件与新游戏生成的程序集比对
pwsh -File scripts/check-runtime-compatibility.ps1 -SkipRuntimeLog -InteropAssembly (Join-Path $gameRoot 'BepInEx/interop/Assembly-CSharp.dll')

# 检查测试目录实际加载的插件、程序集与本次启动日志
pwsh -File scripts/check-runtime-compatibility.ps1 -RuntimeLog (Join-Path $gameRoot 'BepInEx/LogOutput.log')
```

前一项检查直接引用的方法和字段签名。后一项还会拒绝早于游戏文件、程序集或插件的旧日志。动态调用和具体玩法仍需单独验证。例如 Steam Build 26635983 的门派名称方法增加了可选布尔参数，编纂日志通过运行时探测选择新旧签名。
