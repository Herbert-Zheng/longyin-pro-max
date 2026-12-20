# 持续合成与全部升级道路修复 Todo

## Requirements Summary

- 持续合成必须继续走原版 `BookWriterUIController.SureButtonClicked`，由原版事务扣除金钱和两本秘籍，MOD 不自行调用 `LoseItem` 或直接改金钱。
- 每轮必须选择两个不同的原生 `ItemData`，不能因为 `allItem` / `itemTypeList` 重复包装而把同一本秘籍选两次。
- 没有两本有效秘籍、费用超限、资金/条件不足或原版确认失败时，必须停止本次续作计划并完整清理编纂槽状态。
- “持续合成”配置是功能偏好；本次计划停止时不强制修改持久化开关，但必须给出清晰提示并让界面反映“当前没有运行计划”。
- 全部升级必须分别从 `AreaData.areaTiles` 收集建筑、从 `AreaData.roadTiles` 收集道路，按主楼、特殊建筑、普通建筑、道路的顺序各尝试一次原版升级。
- 道路升级继续调用原版 `AreaBuildController.PlayerUpgradeBuilding(null)`，并只在该调用期间让 `GetAreaRandomRoadTile` 返回当前候选道路。

## Implementation Todo

### A. 持续合成：扣书一致性

- [ ] 在 `AddContinuousBookCombineCandidate` 附近引入稳定的原生对象身份比较；优先使用 IL2CPP `Pointer`，不要只用 `ReferenceEquals`。当前风险点：`mod-src/LongYinProMax/LongYinProMax.cs:11274`。
- [ ] 在选择组合时显式拒绝两个候选指向同一个原生对象；保留 `BookSelectFinished()`、`CanStartWork()` 和 `HaveMoney()` 的原版校验。当前选择点：`mod-src/LongYinProMax/LongYinProMax.cs:11205`。
- [ ] 调用原版 `SureButtonClicked` 前保存两个输入秘籍的原生身份；调用后仅做只读一致性检查，确认 `workStarted == true`，并确认原版事务没有继续把两个输入同时保留为可选库存项。不得在检查失败后补扣秘籍。当前事务入口：`mod-src/LongYinProMax/LongYinProMax.cs:11024`。
- [ ] 一致性检查失败时停止计划、记录明确兼容性警告，避免继续循环造成复制或重复选择。

### B. 持续合成：秘籍不足后的完整重置

- [ ] 将“无有效组合、费用超限、资金/条件不足、原版确认异常、确认后未开始”等终止分支统一收口到一个停止函数，避免各分支清理行为不同。当前分散分支：`mod-src/LongYinProMax/LongYinProMax.cs:10988`。
- [ ] 停止函数必须先清除 `Pending` 并删除对应 `ContinuousBookCombinePlan`，确保后续帧不再重试。
- [ ] 调用原版 `BookWriterData.Reset()` 后，不再重新写回旧弟子和 `BookWriterType.Combine`；让槽位回到原版空闲状态。当前会重新写回的代码：`mod-src/LongYinProMax/LongYinProMax.cs:11290`。
- [ ] 对关键字段做失败兜底：`targetBookData = null`、`combineBookData = null`、`targetSkillData = null`、`workStarted = false`、`workPercent = 0`。`Reset()` 抛异常时不能静默留下半重置状态。
- [ ] 清理后调用对应 `BookWriterUIController.RefreshUI()`；页面关闭时允许跳过 UI 刷新，但数据状态必须完成重置。
- [ ] 没有两本有效秘籍时显示玩家可见提示：“同类秘籍不足，持续合成已停止并重置”。
- [ ] 持久化功能开关保持开启，但按钮文案或辅助状态必须区分“功能已启用”和“当前计划运行中”；下一次仍由玩家手动确认首轮后重新建立计划。

### C. 全部升级：道路候选可达性

- [ ] 建筑候选继续从 `area.areaTiles` 收集；道路候选改为从 `area.roadTiles` 独立收集。当前只读取建筑集合：`mod-src/LongYinProMax/LongYinProMax.cs:5353`。
- [ ] 若某些地图同时在两个列表暴露道路，按原生 `Pointer` 或 `areaID + row + column` 去重，保证每条道路每次点击最多尝试一次。
- [ ] 道路保持 Tier 3，并与建筑一起按 Tier、row、column 排序；资源有限时仍先主楼、特殊建筑、普通建筑，最后道路。
- [ ] 道路预检查只排除明确正在升级的对象；道路最高等级判定应来自原版规则或已证实的常量，避免未经证明的 `roadLv >= 10` 提前拦截。当前硬编码：`mod-src/LongYinProMax/LongYinProMax.cs:5437`。
- [ ] 对每条道路设置 `_batchAreaForcedRoadTile`，调用一次 `PlayerUpgradeBuilding(null)`，并在 `finally` 中立即清空强制对象。当前调用点：`mod-src/LongYinProMax/LongYinProMax.cs:5444`。
- [ ] 每个候选单独捕获兼容性异常，不能因为一条道路失败而终止后续所有候选；总计数只统计 `upgradeTimeLeft` 或 `roadLv` 实际变化的对象。

### D. Regression Tests

- [ ] 扩展 `scripts/check-continuous-book-combine-semantics.ps1`：要求原生身份去重、两个输入不同、统一停止函数、显式字段清理、UI 刷新和秘籍不足提示。
- [ ] 为持续合成增加可执行状态测试：两本同技能秘籍只启动一轮；完成后只剩不足两本时计划删除、槽位空闲、金钱不再继续扣除。
- [ ] 增加重复容器测试：同一原生秘籍同时出现在 `allItem` 与 `itemTypeList` 时只能算一个候选。
- [ ] 扩展 `scripts/check-batch-area-upgrade-semantics.ps1`：必须断言读取 `area.roadTiles`，且不允许仅靠一个不可达的道路分支通过测试。当前盲点：`scripts/check-batch-area-upgrade-semantics.ps1:46`。
- [ ] 增加道路候选测试：`areaTiles` 只有建筑、`roadTiles` 有道路时，道路仍进入 Tier 3 并调用一次原版道路升级入口。
- [ ] 保留并运行现有 MOD 语义检查、Electron `typecheck` 和 93 项后端/界面测试。

### E. Build and Verification

- [ ] 构建 DLL 到 `_codex_staged_updates/BepInEx/plugins` 并生成 `.pending`，只通过 `LongYinModControl.ps1` 提升。
- [ ] 实机验证持续合成：记录首轮两本输入；确认原版正常扣书/扣钱；秘籍不足后不再续作、槽位清空并出现停止提示。
- [ ] 实机验证全部升级：准备至少一条可升级道路和足够资源；确认建筑按优先级各尝试一次后，道路的 `upgradeTimeLeft` 或等级发生变化。
- [ ] 实机验证资源有限场景：低优先级道路不得抢在建筑前升级，每个建筑/道路一次点击最多获得一次升级尝试。
- [ ] 通过后同步发行 DLL，提升 Electron 版本，构建便携 ZIP，并校验 ZIP、清单、发行 DLL、游戏目录 DLL 的 SHA256 一致。

## Acceptance Criteria

- 两个不同的同技能输入秘籍通过原版按钮开始合成，金钱与秘籍消耗均只发生一次；MOD 没有直接扣物品或扣钱。
- 同一原生秘籍被多个库存列表引用时，不可能同时成为 `targetBookData` 和 `combineBookData`。
- 可用同技能秘籍不足两本后，计划数减少、`Pending` 清除、编纂槽无弟子/无选书/无工作进度，后续日期不再自动扣钱。
- 停止计划后功能偏好仍可保持开启，但玩家能明确看到当前计划已停止；下一轮必须由玩家重新手动确认首轮。
- 道路只存在于 `roadTiles` 时也会被收集；足够资源和原版条件满足时，全部升级会对其调用一次原版道路升级。
- 单次全部升级严格保持主楼 → 特殊建筑 → 普通建筑 → 道路，并且每个候选最多尝试一次。

## Risks and Mitigations

- **IL2CPP 包装对象身份不稳定**：用原生 `Pointer` 去重，并对空指针保留坐标/物品字段的安全后备比较。
- **原版事务实现不可见**：只调用原版确认入口；事务后只验证，不做补偿性扣除，避免双扣。
- **重置影响全局功能偏好**：计划状态与持久化开关分离，终止只清理当前计划和编纂槽。
- **道路集合在不同地图重复暴露**：建筑、道路分开收集后统一去重。
- **道路最高等级未知**：优先依赖原版入口判断，避免把未经证明的等级常量当作业务规则。
