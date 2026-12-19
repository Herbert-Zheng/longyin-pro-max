public sealed partial class LongYinProMaxPlugin
{
    private static void RememberCraftSelection(ItemData? craftResult)
    {
        if (craftResult == null)
        {
            _pendingCraftSelection = null;
            return;
        }

        _pendingCraftSelection = new CraftRewardSelection
        {
            ResultItemId = craftResult.itemID,
            ResultItemLv = craftResult.itemLv,
            ResultRareLv = craftResult.rareLv,
            ResultName = craftResult.name ?? $"id={craftResult.itemID}"
        };

        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo($"Craft result selected: {DescribeItemSummary(craftResult)}.");
        }
    }

    private static void ActivateCraftRewardBonus(string source)
    {
        _activeCraftRewardBonus = null;

        if (!_craftRandomPickUpgradeEnabled.Value)
        {
            return;
        }

        var bonusState = ResolveCraftRewardBonusState();
        if (bonusState == null)
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo($"Craft quantity bonus skipped from {source}: no eligible added crafting material bonus was found.");
            }

            return;
        }

        _activeCraftRewardBonus = bonusState;

        var controller = CraftUIController.Instance;

        LogCraftEvent(
            $"armed from {source}: material={bonusState.MaterialName}, majorTier={bonusState.MaterialMajorTier}, extraItems={bonusState.ExtraItemCount}, primary={DescribeItemSummary(controller?.craftMaterialData)}, secondary={DescribeItemSummary(controller?.craftMaterialDataSub)}");
    }

    private static CraftRewardBonusState? ResolveCraftRewardBonusState()
    {
        return ResolveCraftRewardBonusState(CraftUIController.Instance);
    }

    private static CraftRewardBonusState? ResolveCraftRewardBonusState(CraftUIController? controller)
    {
        var addedMaterial = ResolveCraftAddedMaterial(controller);
        if (addedMaterial == null)
        {
            return null;
        }

        var extraItemCount = GetCraftExtraItemCountFromMaterial(addedMaterial);
        if (extraItemCount <= 0)
        {
            return null;
        }

        return new CraftRewardBonusState
        {
            MaterialName = addedMaterial.name ?? $"id={addedMaterial.itemID}",
            MaterialMajorTier = GetCraftMajorTier(addedMaterial),
            ExtraItemCount = extraItemCount
        };
    }

    private static string DescribeItemSummary(ItemData? item)
    {
        if (item == null)
        {
            return "null";
        }

        return $"{item.name} (id={item.itemID}, itemLv={item.itemLv}, rare={item.rareLv}, value={item.value}, type={SafeFormatValue(TryGetItemTypeName(item))})";
    }

    private static ItemData? ResolveCraftAddedMaterial(CraftUIController? controller)
    {
        if (controller == null)
        {
            return null;
        }

        var primary = controller.craftMaterialData;
        var secondary = controller.craftMaterialDataSub;
        var primaryRate = TryGetCraftMaterialExtraRate(primary);
        var secondaryRate = TryGetCraftMaterialExtraRate(secondary);

        if (secondary != null && secondaryRate > primaryRate)
        {
            return secondary;
        }

        if (primary != null && primaryRate > 0f)
        {
            return primary;
        }

        return secondary ?? primary;
    }

    private static ItemData? ResolveCraftResultByIndex(CraftUIController? controller, int index)
    {
        if (controller == null || index < 0)
        {
            return null;
        }

        var craftResultList = SafeProperty(controller, "craftResultList") ?? SafeField(controller, "craftResultList");
        if (craftResultList == null)
        {
            return null;
        }

        return TryGetIndexedValue(craftResultList, index) as ItemData;
    }

    private static int GetCraftExtraItemCountFromMaterial(ItemData? material)
    {
        return GetCraftConfiguredExtraItems(GetCraftMajorTier(material));
    }

    private static int GetCraftConfiguredExtraItems(int majorTier)
    {
        return majorTier switch
        {
            1 => Math.Max(0, _craftTier1ExtraItems.Value),
            2 => Math.Max(0, _craftTier2ExtraItems.Value),
            3 => Math.Max(0, _craftTier3ExtraItems.Value),
            4 => Math.Max(0, _craftTier4ExtraItems.Value),
            5 => Math.Max(0, _craftTier5ExtraItems.Value),
            _ => 0
        };
    }

    private static float TryGetCraftMaterialExtraRate(ItemData? material)
    {
        if (material == null)
        {
            return 0f;
        }

        try
        {
            return Mathf.Max(0f, material.GetMaterialExtraCraftRate());
        }
        catch
        {
            return 0f;
        }
    }

    private static void TryGrantCraftBonusItems(HeroData? targetHero, ItemData? itemData, int treasureChestClickTime, bool skipManageItemPoison)
    {
        var bonusState = _activeCraftRewardBonus;
        if (bonusState == null || bonusState.ExtraItemCount <= 0)
        {
            return;
        }

        LogCraftEvent(
            $"HeroData.GetItem observed item={DescribeItemSummary(itemData)}, chestClick={treasureChestClickTime}, activeBonus={bonusState.ExtraItemCount}, consumed={bonusState.Consumed}, hero={TryGetHeroName(targetHero)}");

        if (!_craftRandomPickUpgradeEnabled.Value || bonusState.Consumed || itemData == null || _grantingCraftBonusItems)
        {
            return;
        }

        var player = TryGetPlayerHero();
        if (player == null || targetHero == null || !ReferenceEquals(player, targetHero))
        {
            return;
        }

        if (treasureChestClickTime > 0)
        {
            return;
        }

        var grantedCount = 0;
        bonusState.Consumed = true;
        _grantingCraftBonusItems = true;

        try
        {
            for (var i = 0; i < bonusState.ExtraItemCount; i++)
            {
                var bonusItem = TryCreateCraftBonusItem(itemData, targetHero);
                if (bonusItem == null)
                {
                    continue;
                }

                targetHero.GetItem(bonusItem, false, false, 0, skipManageItemPoison);
                grantedCount++;
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to grant crafted bonus items from HeroData.GetItem: {ex.Message}");
        }
        finally
        {
            _grantingCraftBonusItems = false;
            _activeCraftRewardBonus = null;
            _pendingCraftSelection = null;
        }

        if (grantedCount <= 0)
        {
            LogCraftEvent($"HeroData.GetItem bonus grant produced no extra items for {DescribeItemSummary(itemData)}");
            return;
        }

        PushPlayerLog($"【巧手增产】：加入【{bonusState.MaterialName}】后，额外获得 {grantedCount} 个【{itemData.name ?? $"id={itemData.itemID}"}】");
        LogCraftEvent(
            $"HeroData.GetItem granted {grantedCount}x item={DescribeItemSummary(itemData)} using material={bonusState.MaterialName}, majorTier={bonusState.MaterialMajorTier}");
    }

    private static void TryRepeatCraftPlotItemReward(PlotController? plotController, PlotItemGrantState? state)
    {
        if (!_craftRandomPickUpgradeEnabled.Value)
        {
            return;
        }

        var bonusState = _activeCraftRewardBonus;
        var item = state?.ItemBefore;
        LogCraftEvent(
            $"{state?.Source ?? "PlotItem"} postfix itemBefore={DescribeItemSummary(item)}, itemAfter={DescribeItemSummary(plotController?.plotInteractItem)}, activeBonus={(bonusState == null ? "none" : bonusState.ExtraItemCount.ToString())}, consumed={SafeFormatValue(bonusState?.Consumed)}");

        if (bonusState == null || bonusState.ExtraItemCount <= 0 || bonusState.Consumed || item == null || _grantingCraftBonusItems)
        {
            return;
        }

        var player = TryGetPlayerHero();
        if (player == null)
        {
            LogCraftEvent("repeat skipped: player unavailable");
            return;
        }

        var grantedCount = 0;
        bonusState.Consumed = true;
        _grantingCraftBonusItems = true;

        try
        {
            for (var i = 0; i < bonusState.ExtraItemCount; i++)
            {
                var bonusItem = TryCreateCraftBonusItem(item, player);
                if (bonusItem == null)
                {
                    continue;
                }

                player.GetItem(bonusItem, false);
                grantedCount++;
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to repeat crafted plot item reward: {ex.Message}");
        }
        finally
        {
            _grantingCraftBonusItems = false;
            _activeCraftRewardBonus = null;
            _pendingCraftSelection = null;
        }

        if (grantedCount <= 0)
        {
            LogCraftEvent($"repeat finished with no cloned rewards for {DescribeItemSummary(item)}");
            return;
        }

        PushPlayerLog($"【巧手增产】：加入【{bonusState.MaterialName}】后，额外获得 {grantedCount} 个【{item.name ?? $"id={item.itemID}"}】");
        LogCraftEvent(
            $"repeat granted {grantedCount}x item={DescribeItemSummary(item)} using material={bonusState.MaterialName}, majorTier={bonusState.MaterialMajorTier}");
    }

    private static void LogCraftEvent(string message)
    {
        LoggerInstance.LogInfo($"[CraftTrace] {message}");
    }

    private static ItemData? TryCreateCraftBonusItem(ItemData? sourceItem, HeroData? targetHero)
    {
        if (sourceItem == null)
        {
            return null;
        }

        if (IsEquipmentItem(sourceItem))
        {
            var rerolled = TryGenerateDistinctCraftEquipment(sourceItem, targetHero);
            if (rerolled != null)
            {
                return rerolled;
            }
        }

        return TryCloneItem(sourceItem) ?? sourceItem;
    }

    private static ItemData? TryGenerateDistinctCraftEquipment(ItemData sourceItem, HeroData? targetHero)
    {
        var gameController = GameController.Instance;
        if (gameController == null || targetHero == null)
        {
            return null;
        }

        var controller = CraftUIController.Instance;
        var targetItemType = (int)sourceItem.type;
        var targetSubType = sourceItem.subType;
        var targetLittleType = sourceItem.equipmentData?.littleType ?? 0;
        var targetItemLv = sourceItem.itemLv;
        var targetWeaponType = controller?.targetWeaponType ?? 0;
        var bossLv = Mathf.Max(1f, controller?.targetBuilding?.lv ?? Math.Max(1, sourceItem.itemLv + 1));
        var baseValue = Math.Max(1, sourceItem.value);
        var valueMultipliers = new[] { 1f, 1.08f, 1.2f, 1.35f, 1.55f, 1.8f, 2.1f, 2.5f, 3f };
        ItemData? bestFamilyMatch = null;

        foreach (var multiplier in valueMultipliers)
        {
            var targetValue = Mathf.Max(baseValue, Mathf.RoundToInt(baseValue * multiplier));
            ItemData? candidate = null;

            try
            {
                candidate = gameController.GenerateRandomItemValue(
                    targetValue,
                    targetItemType,
                    bossLv,
                    targetSubType,
                    targetLittleType,
                    targetHero,
                    targetWeaponType);
            }
            catch (Exception ex)
            {
                if (_traceMode.Value)
                {
                    LoggerInstance.LogWarning($"Craft bonus reroll failed at value {targetValue}: {ex.Message}");
                }

                continue;
            }

            if (candidate == null)
            {
                continue;
            }

            if (!IsCompatibleCraftBonusCandidate(sourceItem, candidate))
            {
                if (_traceMode.Value)
                {
                    LoggerInstance.LogInfo(
                        $"Craft bonus reroll rejected candidate {DescribeItemSummary(candidate)} for source {DescribeItemSummary(sourceItem)}.");
                }

                continue;
            }

            if (bestFamilyMatch == null)
            {
                bestFamilyMatch = candidate;
            }

            if (IsPreferredCraftBonusCandidate(sourceItem, candidate, bestFamilyMatch))
            {
                bestFamilyMatch = candidate;
            }

            if (IsExactCraftBonusCandidate(sourceItem, candidate))
            {
                if (_traceMode.Value)
                {
                    LoggerInstance.LogInfo(
                        $"Craft bonus reroll exact match: source={DescribeItemSummary(sourceItem)}, generated={DescribeItemSummary(candidate)}.");
                }

                return candidate;
            }
        }

        if (_traceMode.Value && bestFamilyMatch != null)
        {
            LoggerInstance.LogInfo(
                $"Craft bonus reroll family match fallback: source={DescribeItemSummary(sourceItem)}, generated={DescribeItemSummary(bestFamilyMatch)}.");
        }

        return bestFamilyMatch;
    }

    private static bool IsCompatibleCraftBonusCandidate(ItemData sourceItem, ItemData candidate)
    {
        if (sourceItem.type != candidate.type || sourceItem.subType != candidate.subType || sourceItem.itemLv != candidate.itemLv)
        {
            return false;
        }

        return (sourceItem.equipmentData?.littleType ?? 0) == (candidate.equipmentData?.littleType ?? 0);
    }

    private static bool IsExactCraftBonusCandidate(ItemData sourceItem, ItemData candidate)
    {
        if (!IsCompatibleCraftBonusCandidate(sourceItem, candidate))
        {
            return false;
        }

        if (sourceItem.itemID > 0 && candidate.itemID > 0)
        {
            return sourceItem.itemID == candidate.itemID;
        }

        return string.Equals(sourceItem.name, candidate.name, StringComparison.Ordinal);
    }

    private static bool IsPreferredCraftBonusCandidate(ItemData sourceItem, ItemData candidate, ItemData currentBest)
    {
        if (!IsCompatibleCraftBonusCandidate(sourceItem, candidate))
        {
            return false;
        }

        if (IsExactCraftBonusCandidate(sourceItem, candidate))
        {
            return !IsExactCraftBonusCandidate(sourceItem, currentBest) ||
                   candidate.rareLv >= currentBest.rareLv ||
                   candidate.value >= currentBest.value;
        }

        if (IsExactCraftBonusCandidate(sourceItem, currentBest))
        {
            return false;
        }

        if (candidate.rareLv != currentBest.rareLv)
        {
            return candidate.rareLv > currentBest.rareLv;
        }

        return candidate.value > currentBest.value;
    }

    private static ItemData? TryCloneItem(ItemData? item)
    {
        if (item == null)
        {
            return null;
        }

        try
        {
            return item.Clone() as ItemData;
        }
        catch
        {
            return null;
        }
    }

    private static bool IsEquipmentItem(ItemData? item)
    {
        if (item == null)
        {
            return false;
        }

        try
        {
            if (item.type == ItemType.Equip)
            {
                return true;
            }
        }
        catch
        {
        }

        return string.Equals(TryGetItemTypeName(item), nameof(ItemType.Equip), StringComparison.OrdinalIgnoreCase);
    }

    private static void ResetCraftRewardTracking(string source)
    {
        if (_traceMode.Value && (_pendingCraftSelection != null || _activeCraftRewardBonus != null))
        {
            LoggerInstance.LogInfo($"Craft reward tracking reset from {source}.");
        }

        _pendingCraftSelection = null;
        _activeCraftRewardBonus = null;
    }

    private static string DescribeItemSummaries(IEnumerable<ItemData> items)
    {
        if (items == null)
        {
            return "none";
        }

        var parts = new List<string>();
        foreach (var item in items)
        {
            parts.Add(DescribeItemSummary(item));
        }

        return parts.Count > 0 ? string.Join(" || ", parts) : "none";
    }

    private static void CraftUiOpenPostfix(CraftUIController __instance)
    {
        ResetCraftRewardTracking("CraftUI.OpenCraftUI");
        ResetCraftRerollState("CraftUI.OpenCraftUI");
    }

    private static void CraftUiHidePrefix()
    {
        ResetCraftRerollState("CraftUI.HideCraftUI");
    }

    private static void CraftContextChangingPrefix()
    {
        ResetCraftRerollState("CraftUI material, subtype, target, or generation context changed");
    }

    private static void CraftResultChoosenPrefix(CraftUIController __instance, int id)
    {
        ResetCraftRerollState($"CraftUI.CraftResultChoosen({id})");
    }

    private static void HideCraftUiPostfix()
    {
        ResetCraftRewardTracking("CraftUI.HideCraftUI");
    }

    private static void GetCraftMaterialExtraCraftRatePostfix(CraftUIController __instance, ref float __result)
    {
        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo(
                $"Craft material extra rate preserved from controller: material={DescribeItemSummary(ResolveCraftAddedMaterial(__instance))}, vanillaRate={SafeFormatValue(__result)}.");
        }
    }

    private static void GetItemMaterialExtraCraftRatePostfix(ItemData __instance, ref float __result)
    {
        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo(
                $"Craft material extra rate preserved from item: material={DescribeItemSummary(__instance)}, vanillaRate={SafeFormatValue(__result)}.");
        }
    }

    private static void SetPlotItemPostfix(PlotController __instance, ItemData targetItem, bool show)
    {
        if (!_craftRandomPickUpgradeEnabled.Value)
        {
            return;
        }

        LogCraftEvent($"SetPlotItem show={show}, target={DescribeItemSummary(targetItem)}, activePlotItem={DescribeItemSummary(__instance?.plotInteractItem)}");
    }

    private static void PlayerGetPlotItemPrefix(PlotController __instance, out PlotItemGrantState __state)
    {
        __state = new PlotItemGrantState
        {
            ItemBefore = __instance?.plotInteractItem,
            Source = nameof(PlotController.PlayerGetPlotItem)
        };

        if (_craftRandomPickUpgradeEnabled.Value)
        {
            LogCraftEvent($"PlayerGetPlotItem prefix item={DescribeItemSummary(__state.ItemBefore)}");
        }
    }

    private static void PlayerGetPlotItemPostfix(PlotController __instance, PlotItemGrantState __state)
    {
        TryRepeatCraftPlotItemReward(__instance, __state);
    }

    private static void PlayerGetPlotItemSimplePrefix(PlotController __instance, out PlotItemGrantState __state)
    {
        __state = new PlotItemGrantState
        {
            ItemBefore = __instance?.plotInteractItem,
            Source = nameof(PlotController.PlayerGetPlotItemSimple)
        };

        if (_craftRandomPickUpgradeEnabled.Value)
        {
            LogCraftEvent($"PlayerGetPlotItemSimple prefix item={DescribeItemSummary(__state.ItemBefore)}");
        }
    }

    private static void PlayerGetPlotItemSimplePostfix(PlotController __instance, PlotItemGrantState __state)
    {
        TryRepeatCraftPlotItemReward(__instance, __state);
    }

    private static void PlotCraftResultChoosenPrefix(ref ItemData craftResult)
    {
        if (!_craftRandomPickUpgradeEnabled.Value)
        {
            ResetCraftRewardTracking("PlotController.CraftResultChoosen disabled");
            return;
        }

        RememberCraftSelection(craftResult);
    }

    private static void CraftResultChoosenPostfix(PlotController __instance, ItemData craftResult)
    {
        if (!_craftRandomPickUpgradeEnabled.Value || _repeatingCraftChoiceReward)
        {
            return;
        }

        var bonusState = _activeCraftRewardBonus ?? ResolveCraftRewardBonusState();
        LogCraftEvent(
            $"PlotController.CraftResultChoosen observed item={DescribeItemSummary(craftResult)}, activeBonus={(bonusState == null ? "none" : bonusState.ExtraItemCount.ToString())}, consumed={SafeFormatValue(bonusState?.Consumed)}, replayingChoice={SafeFormatValue(_repeatingCraftChoiceReward)}");

        if (bonusState == null || bonusState.ExtraItemCount <= 0 || craftResult == null)
        {
            return;
        }

        var player = TryGetPlayerHero();
        if (player == null)
        {
            LogCraftEvent("PlotController.CraftResultChoosen direct grant skipped: player unavailable");
            return;
        }

        var grantedCount = 0;
        _grantingCraftBonusItems = true;

        try
        {
            for (var i = 0; i < bonusState.ExtraItemCount; i++)
            {
                var bonusItem = TryCreateCraftBonusItem(craftResult, player);
                if (bonusItem == null)
                {
                    continue;
                }

                player.GetItem(bonusItem, false, false, 0, false);
                grantedCount++;
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"PlotController.CraftResultChoosen direct grant failed: {ex.Message}");
        }
        finally
        {
            _grantingCraftBonusItems = false;
            _activeCraftRewardBonus = null;
            _pendingCraftSelection = null;
        }

        if (grantedCount <= 0)
        {
            LogCraftEvent($"PlotController.CraftResultChoosen direct grant produced no extra items for {DescribeItemSummary(craftResult)}");
            return;
        }

        PushPlayerLog($"【巧手增产】：加入【{bonusState.MaterialName}】后，额外获得 {grantedCount} 个【{craftResult.name ?? $"id={craftResult.itemID}"}】");
        LogCraftEvent(
            $"PlotController.CraftResultChoosen directly granted {grantedCount}x item={DescribeItemSummary(craftResult)} using material={bonusState.MaterialName}, majorTier={bonusState.MaterialMajorTier}");
    }

    private static void FinishCraftPrefix()
    {
        ActivateCraftRewardBonus("PlotController.FinishCraft");
    }

    private static void FinishCraftPostfix()
    {
        if (_activeCraftRewardBonus != null)
        {
            LogCraftEvent($"FinishCraft postfix activeBonus={_activeCraftRewardBonus.ExtraItemCount}, plotItem={DescribeItemSummary(PlotController.Instance?.plotInteractItem)}");
        }
    }

    private static void FinishCraftPoisonPrefix()
    {
        ActivateCraftRewardBonus("PlotController.FinishCraftPoison");
    }

    private static void FinishCraftPoisonPostfix()
    {
        FinishCraftPostfix();
    }
}
