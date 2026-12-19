public sealed partial class LongYinProMaxPlugin
{
    private static void CraftResultsShownPostfix(CraftUIController __instance)
    {
        try
        {
            if (!_craftRerollEnabled.Value || !_craftRerollHooksReady || _craftRerollBusy)
            {
                return;
            }

            CaptureCraftRerollSession(__instance);
        }
        catch (Exception ex)
        {
            DisableCraftReroll($"result-ready postfix failed: {ex.Message}");
        }
    }

    private static void SpeEnhanceOpenPostfix(SpeEnhanceEquipController __instance)
    {
        ResetSpeEnhanceRerollState("SpeEnhanceEquipController.ShowSpeEnhanceEquipUI");
        _speEnhanceRerollController = __instance;
    }

    private static void SpeEnhanceHidePrefix()
    {
        ResetSpeEnhanceRerollState("SpeEnhanceEquipController.HideSpeEnhanceEquipUI");
    }

    private static void SpeEnhanceTargetChangingPrefix()
    {
        ResetSpeEnhanceRerollState("SpeEnhanceEquipController target changed");
    }

    private static void SpeEnhanceConfirmPrefix()
    {
        ResetSpeEnhanceRerollState("SpeEnhanceEquipController confirmation");
    }

    private static void SpeEnhanceGenerateChoicePostfix(SpeEnhanceEquipController __instance)
    {
        try
        {
            if (!_craftRerollEnabled.Value || !_speEnhanceRerollHooksReady)
            {
                ResetSpeEnhanceRerollState("special-enhance choices generated while unavailable");
                return;
            }

            if (!IsSpeEnhanceRerollUiVisible(__instance))
            {
                ResetSpeEnhanceRerollState("special-enhance choices generated outside its visible UI");
                return;
            }

            var activeCount = CountSpeEnhanceChoices(__instance, requireActive: true);
            if (activeCount <= 0)
            {
                if (_speEnhanceRerollBusy)
                {
                    DisableSpeEnhanceReroll("GenerateChoice completed without active choices");
                }

                return;
            }

            if (_speEnhanceRerollBusy &&
                _speEnhanceRerollExpectedChoiceCount > 0 &&
                activeCount != _speEnhanceRerollExpectedChoiceCount)
            {
                DisableSpeEnhanceReroll(
                    $"choice count changed during regeneration: expected={_speEnhanceRerollExpectedChoiceCount}, actual={activeCount}");
                return;
            }

            _speEnhanceRerollController = __instance;
            _speEnhanceRerollExpectedChoiceCount = activeCount;
            if (!_speEnhanceRerollBusy)
            {
                _speEnhanceRerollReady = true;
            }

            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo($"[CraftReroll] Special-enhance choices ready: active={activeCount}.");
            }
        }
        catch (Exception ex)
        {
            DisableSpeEnhanceReroll($"choice-ready postfix failed: {ex.Message}");
        }
    }

    private static void UpdateCraftRerollAssist()
    {
        if (!_craftRerollEnabled.Value)
        {
            ResetCraftRerollState("feature disabled by configuration");
            ResetSpeEnhanceRerollState("feature disabled by configuration");
            return;
        }

        CraftUIController? craftController = null;
        var craftVisible = false;
        try
        {
            craftController = CraftUIController.Instance;
            craftVisible = IsCraftRerollUiVisible(craftController);
        }
        catch (Exception ex)
        {
            DisableCraftReroll($"update normal-craft path failed: {ex.Message}");
        }

        SpeEnhanceEquipController? speEnhanceController = null;
        var speEnhanceVisible = false;
        try
        {
            speEnhanceController = SpeEnhanceEquipController.Instance;
            speEnhanceVisible = IsSpeEnhanceRerollUiVisible(speEnhanceController);
        }
        catch (Exception ex)
        {
            DisableSpeEnhanceReroll($"update special-enhance path failed: {ex.Message}");
        }

        if (craftVisible && speEnhanceVisible)
        {
            SetOverlayObjectActive(_craftRerollButtonRoot, false);
            SetOverlayObjectActive(_speEnhanceRerollButtonRoot, false);
            return;
        }

        try
        {
            if (!_craftRerollHooksReady || !craftVisible || craftController == null)
            {
                if (!craftVisible)
                {
                    ResetCraftRerollState("normal crafting UI closed");
                }
                else
                {
                    SetOverlayObjectActive(_craftRerollButtonRoot, false);
                }
            }
            else
            {
                UpdateNormalCraftRerollAssist(craftController);
            }
        }
        catch (Exception ex)
        {
            DisableCraftReroll($"update normal-craft path failed: {ex.Message}");
        }

        try
        {
            if (!_speEnhanceRerollHooksReady || !speEnhanceVisible || speEnhanceController == null)
            {
                if (!speEnhanceVisible)
                {
                    ResetSpeEnhanceRerollState("special-enhance UI closed");
                }
                else
                {
                    SetOverlayObjectActive(_speEnhanceRerollButtonRoot, false);
                }
            }
            else
            {
                UpdateSpeEnhanceRerollAssist(speEnhanceController);
            }
        }
        catch (Exception ex)
        {
            DisableSpeEnhanceReroll($"update special-enhance path failed: {ex.Message}");
        }
    }

    private static void UpdateNormalCraftRerollAssist(CraftUIController controller)
    {
        if (_craftRerollController != controller ||
            _craftRerollInitialSeed == null ||
            _craftRerollInitialSeed.Count == 0)
        {
            SetOverlayObjectActive(_craftRerollButtonRoot, false);
            return;
        }

        var currentFingerprint = BuildCraftRerollFingerprint(controller);
        if (!string.Equals(currentFingerprint, _craftRerollFingerprint, StringComparison.Ordinal))
        {
            ResetCraftRerollState("normal crafting material or target context changed");
            return;
        }

        var resultCount = controller.craftResultList?.Count ?? 0;
        var canShow = _craftRerollReady &&
            !_craftRerollBusy &&
            resultCount == _craftRerollExpectedResultCount &&
            IsOwnedCraftResultPanel(
                controller,
                _craftRerollExpectedResultCount,
                requirePopulated: true,
                out _,
                out _);
        if (!canShow)
        {
            SetOverlayObjectActive(_craftRerollButtonRoot, false);
            return;
        }

        if (!EnsureCraftRerollButton(controller))
        {
            DisableCraftReroll("a safe visual-only normal-craft button could not be created");
            return;
        }

        if (_craftRerollButtonLabel != null)
        {
            _craftRerollButtonLabel.text = $"刷新{GetCraftRerollActionName(controller.craftType)}词条";
        }

        if (_craftRerollButton != null)
        {
            _craftRerollButton.interactable = true;
        }

        SetOverlayObjectActive(_craftRerollButtonRoot, true);
    }

    private static void UpdateSpeEnhanceRerollAssist(SpeEnhanceEquipController controller)
    {
        var activeCount = CountSpeEnhanceChoices(controller, requireActive: true);
        if (!_speEnhanceRerollBusy && activeCount > 0)
        {
            if (_speEnhanceRerollController != controller)
            {
                ResetSpeEnhanceRerollState("special-enhance controller changed");
            }

            _speEnhanceRerollController = controller;
            _speEnhanceRerollExpectedChoiceCount = activeCount;
            _speEnhanceRerollReady = true;
        }

        if (!_speEnhanceRerollReady ||
            _speEnhanceRerollBusy ||
            activeCount <= 0 ||
            activeCount != _speEnhanceRerollExpectedChoiceCount)
        {
            SetOverlayObjectActive(_speEnhanceRerollButtonRoot, false);
            return;
        }

        if (!EnsureSpeEnhanceRerollButton(controller))
        {
            DisableSpeEnhanceReroll("a safe visual-only special-enhance button could not be created");
            return;
        }

        if (_speEnhanceRerollButtonLabel != null)
        {
            _speEnhanceRerollButtonLabel.text = "刷新特殊强化词条";
        }

        if (_speEnhanceRerollButton != null)
        {
            _speEnhanceRerollButton.interactable = true;
        }

        SetOverlayObjectActive(_speEnhanceRerollButtonRoot, true);
    }

    private static bool TryRerollCraftResults()
    {
        try
        {
            var controller = _craftRerollController;
            if (!_craftRerollEnabled.Value ||
                !_craftRerollHooksReady ||
                !_craftRerollReady ||
                _craftRerollBusy ||
                controller == null ||
                controller != CraftUIController.Instance ||
                !IsCraftRerollUiVisible(controller) ||
                !IsOwnedCraftResultPanel(
                    controller,
                    _craftRerollExpectedResultCount,
                    requirePopulated: true,
                    out _,
                    out _) ||
                _craftRerollInitialSeed == null ||
                _craftRerollInitialSeed.Count == 0 ||
                !string.Equals(BuildCraftRerollFingerprint(controller), _craftRerollFingerprint, StringComparison.Ordinal))
            {
                return false;
            }

            if (!TryBuildCraftRerollResults(controller, out var replacement))
            {
                return false;
            }

            var typeAndIndexValidated = ValidateCraftRerollResults(replacement);
            if (!typeAndIndexValidated)
            {
                return false;
            }

            var previousResults = controller.craftResultList;
            _craftRerollBusy = true;
            _craftRerollReady = false;
            if (_craftRerollButton != null)
            {
                _craftRerollButton.interactable = false;
            }

            SetOverlayObjectActive(_craftRerollButtonRoot, false);
            try
            {
                controller.craftResultList = replacement;
                var clearedCount = ClearCraftResultCandidateItemsImmediately(
                    controller,
                    _craftRerollExpectedResultCount,
                    requirePopulated: true);
                if (clearedCount != _craftRerollExpectedResultCount)
                {
                    throw new InvalidOperationException(
                        $"candidate cleanup was incomplete: expected={_craftRerollExpectedResultCount}, cleared={clearedCount}");
                }

                controller.ShowCraftResultChoosePanel();
                if (!ValidateCraftRerollResults(controller.craftResultList) ||
                    !IsOwnedCraftResultPanel(
                        controller,
                        _craftRerollExpectedResultCount,
                        requirePopulated: true,
                        out _,
                        out _))
                {
                    throw new InvalidOperationException(
                        $"rebuilt normal-craft UI was incomplete or no longer owned; expected={_craftRerollExpectedResultCount}; {DescribeCraftResultUiState(controller)}");
                }

                _craftRerollBusy = false;
                _craftRerollReady = true;
                LoggerInstance.LogInfo(
                    $"[CraftReroll] Replaced {_craftRerollExpectedResultCount} normal-craft preview slots without confirmation or resource use.");
                return true;
            }
            catch (Exception ex)
            {
                controller.craftResultList = previousResults;
                try
                {
                    if (IsOwnedCraftResultPanel(
                            controller,
                            _craftRerollExpectedResultCount,
                            requirePopulated: false,
                            out _,
                            out _))
                    {
                        ClearCraftResultCandidateItemsImmediately(
                            controller,
                            _craftRerollExpectedResultCount,
                            requirePopulated: false);
                        controller.ShowCraftResultChoosePanel();
                    }
                    else
                    {
                        LoggerInstance.LogWarning(
                            "[CraftReroll] Previous preview UI restore skipped because the owned CraftResult structure was unavailable.");
                    }
                }
                catch (Exception restoreEx)
                {
                    LoggerInstance.LogWarning($"[CraftReroll] Previous preview UI restore also failed: {restoreEx.Message}");
                }

                DisableCraftReroll($"normal-craft preview transaction failed and was rolled back: {ex.Message}");
                return false;
            }
        }
        catch (Exception ex)
        {
            DisableCraftReroll($"normal-craft action failed: {ex.Message}");
            return false;
        }
    }

    private static bool TryRerollSpeEnhanceChoices()
    {
        try
        {
            var controller = _speEnhanceRerollController;
            if (!_craftRerollEnabled.Value ||
                !_speEnhanceRerollHooksReady ||
                !_speEnhanceRerollReady ||
                _speEnhanceRerollBusy ||
                controller == null ||
                controller != SpeEnhanceEquipController.Instance ||
                !IsSpeEnhanceRerollUiVisible(controller))
            {
                return false;
            }

            var originalChoiceCount = CountSpeEnhanceChoices(controller, requireActive: true);
            if (originalChoiceCount <= 0 || originalChoiceCount != _speEnhanceRerollExpectedChoiceCount)
            {
                return false;
            }

            _speEnhanceRerollBusy = true;
            _speEnhanceRerollReady = false;
            if (_speEnhanceRerollButton != null)
            {
                _speEnhanceRerollButton.interactable = false;
            }

            SetOverlayObjectActive(_speEnhanceRerollButtonRoot, false);
            controller.ClearAllChoice();
            controller.GenerateChoice();
            controller.RefreshEnhanceButtonState();

            var activeCount = controller.enhanceChoiceGrid
                .GetComponentsInChildren<SpeEnhanceEquipChoiceController>(includeInactive: false)
                .Count(choice => choice?.gameObject != null && choice.gameObject.activeInHierarchy);
            if (activeCount != originalChoiceCount)
            {
                DisableSpeEnhanceReroll(
                    $"special-enhance candidate count changed: expected={originalChoiceCount}, active={activeCount}");
                return false;
            }

            _speEnhanceRerollExpectedChoiceCount = activeCount;
            _speEnhanceRerollBusy = false;
            _speEnhanceRerollReady = true;
            LoggerInstance.LogInfo(
                $"[CraftReroll] Rebuilt {activeCount} special-enhance preview choices without confirmation or resource use.");
            return true;
        }
        catch (Exception ex)
        {
            DisableSpeEnhanceReroll($"special-enhance action failed: {ex.Message}");
            return false;
        }
    }

    private static bool CaptureCraftRerollSession(CraftUIController controller)
    {
        if (!_craftRerollEnabled.Value ||
            !_craftRerollHooksReady ||
            controller.targetBuilding == null ||
            controller.craftResultList == null ||
            controller.craftResultList.Count <= 0)
        {
            return false;
        }

        var resultCount = controller.craftResultList.Count;
        if (!IsOwnedCraftResultPanel(
                controller,
                resultCount,
                requirePopulated: true,
                out _,
                out var ownedSlots) ||
            ownedSlots.Count != resultCount)
        {
            LoggerInstance.LogWarning(
                $"[CraftReroll] ShowCraftResultChoosePanel did not expose an owned craft result panel; {DescribeCraftResultUiState(controller)}");
            return false;
        }

        var rowCount = ownedSlots.Count;
        if (rowCount != resultCount)
        {
            LoggerInstance.LogWarning(
                $"[CraftReroll] Candidate data/UI counts differ before capture: results={resultCount}, slots={rowCount}; {DescribeCraftResultUiState(controller)}");
            return false;
        }

        var fingerprint = BuildCraftRerollFingerprint(controller);
        if (_craftRerollController == controller &&
            _craftRerollInitialSeed is not null &&
            _craftRerollInitialSeed.Count == resultCount &&
            string.Equals(_craftRerollFingerprint, fingerprint, StringComparison.Ordinal))
        {
            _craftRerollReady = !_craftRerollBusy;
            return true;
        }

        var targetHero = ResolveCraftRerollTargetHero();
        var snapshots = new List<CraftRerollSeed>(resultCount);
        for (var index = 0; index < resultCount; index++)
        {
            var item = controller.craftResultList[index];
            var equipment = item?.equipmentData;
            snapshots.Add(new CraftRerollSeed
            {
                OriginalItem = item,
                CraftType = (int)controller.craftType,
                TargetSubType = controller.targetSubType,
                TargetFoodSubType = controller.targetFoodSubType,
                TargetWeaponType = controller.targetWeaponType,
                ItemType = item == null ? -1 : (int)item.type,
                ItemLevel = item?.itemLv ?? -1,
                RareLevel = item?.rareLv ?? -1,
                Value = item?.value ?? 0,
                SubType = item?.subType ?? -1,
                LittleType = equipment?.littleType ?? -1,
                AttriType = equipment?.attriType ?? -1,
                BuildingLevel = controller.targetBuilding.lv,
                TargetHero = targetHero,
                RuntimeTypeName = item?.GetType().FullName ?? "null"
            });
        }

        _craftRerollController = controller;
        _craftRerollInitialSeed = snapshots;
        _craftRerollFingerprint = fingerprint;
        _craftRerollExpectedResultCount = resultCount;
        _craftRerollBusy = false;
        _craftRerollReady = true;
        LoggerInstance.LogInfo(
            $"[CraftReroll] Captured immutable normal-craft seed list: count={resultCount}, building.lv={controller.targetBuilding.lv}, hero={TryGetHeroId(targetHero)}.");
        return true;
    }

    private static string BuildCraftRerollFingerprint(CraftUIController controller)
    {
        var material = DescribeCraftRerollMaterial(controller.craftMaterialData);
        var materialSub = DescribeCraftRerollMaterial(controller.craftMaterialDataSub);
        var targetBuilding = controller.targetBuilding;
        var hero = ResolveCraftRerollTargetHero();
        var targetRuntimeTypes = new List<string>();
        var results = controller.craftResultList;
        if (results != null)
        {
            for (var index = 0; index < results.Count; index++)
            {
                var target = results[index];
                targetRuntimeTypes.Add(target?.GetType().FullName ?? "null");
            }
        }

        return string.Join(
            "|",
            $"controller={controller.GetHashCode()}",
            $"craftType={(int)controller.craftType}",
            $"material={material}",
            $"materialSub={materialSub}",
            $"resourceCostID={controller.resourceCostID}",
            $"targetSubType={controller.targetSubType}",
            $"targetFoodSubType={controller.targetFoodSubType}",
            $"targetWeaponType={controller.targetWeaponType}",
            $"targetBuilding={targetBuilding?.areaID ?? -1}:{targetBuilding?.buildingID ?? -1}:lv={targetBuilding?.lv ?? -1}",
            $"targetHero={TryGetHeroId(hero)}",
            $"useMoney={controller.useMoney}",
            $"forceCraft={controller.forceCraft}",
            $"targetRuntimeTypes={string.Join(",", targetRuntimeTypes)}");
    }

    private static string DescribeCraftRerollMaterial(ItemData? material)
    {
        if (material == null)
        {
            return "null";
        }

        return $"{material.GetType().FullName}:{material.itemID}:{material.itemLv}:{material.rareLv}:{material.value}:{material.subType}";
    }

    private static HeroData? ResolveCraftRerollTargetHero()
    {
        var heroDetailController = HeroDetailController.Instance;
        return heroDetailController?.nowShowHero;
    }

    private static bool TryBuildCraftRerollResults(
        CraftUIController controller,
        out Il2CppSystem.Collections.Generic.List<ItemData> replacement)
    {
        replacement = new Il2CppSystem.Collections.Generic.List<ItemData>();
        if (_craftRerollInitialSeed is null ||
            _craftRerollInitialSeed.Count == 0 ||
            controller.targetBuilding == null)
        {
            return false;
        }

        var gameController = GameController.Instance;
        if (gameController == null)
        {
            return false;
        }

        for (var index = 0; index < _craftRerollInitialSeed.Count; index++)
        {
            var original = _craftRerollInitialSeed[index];
            var seed = original;
            if (seed.OriginalItem == null)
            {
                replacement.Add(null);
                continue;
            }

            var subType = ResolveCraftRerollSubType(seed);
            var littleType = ResolveCraftRerollLittleType(seed, subType);
            var weaponType = ResolveCraftRerollWeaponType(seed, subType);
            ItemData? candidate;
            try
            {
                candidate = gameController.GenerateRandomItemValue(
                    seed.Value,
                    seed.ItemType,
                    seed.BuildingLevel,
                    subType,
                    littleType,
                    seed.TargetHero,
                    weaponType);
            }
            catch (Exception ex)
            {
                LoggerInstance.LogWarning(
                    $"[CraftReroll] Slot {replacement.Count} generation failed; original same-index preview retained: {ex.Message}");
                replacement.Add(original.OriginalItem);
                continue;
            }

            if (!IsCraftRerollCandidateCompatible(seed, candidate))
            {
                if (_traceMode.Value)
                {
                    LoggerInstance.LogWarning(
                        $"[CraftReroll] Slot {replacement.Count} generated an incompatible family; original same-index preview retained.");
                }

                candidate = seed.OriginalItem;
            }

            replacement.Add(candidate);
        }

        return replacement.Count == _craftRerollInitialSeed.Count;
    }

    private static bool ValidateCraftRerollResults(Il2CppSystem.Collections.Generic.List<ItemData>? results)
    {
        if (results == null ||
            _craftRerollInitialSeed == null ||
            results.Count != _craftRerollInitialSeed.Count ||
            results.Count != _craftRerollExpectedResultCount)
        {
            return false;
        }

        for (var index = 0; index < _craftRerollInitialSeed.Count; index++)
        {
            if (!IsCraftRerollCandidateCompatible(_craftRerollInitialSeed[index], results[index]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsCraftRerollCandidateCompatible(CraftRerollSeed seed, ItemData? candidate)
    {
        if (seed.OriginalItem == null)
        {
            return candidate == null;
        }

        if (candidate == null ||
            (int)candidate.type != seed.ItemType ||
            !string.Equals(candidate.GetType().FullName, seed.RuntimeTypeName, StringComparison.Ordinal))
        {
            return false;
        }

        var expectedSubType = ResolveCraftRerollSubType(seed);
        if (candidate.subType != expectedSubType)
        {
            return false;
        }

        var sourceEquipment = seed.OriginalItem.equipmentData;
        if (sourceEquipment == null)
        {
            return candidate.equipmentData == null;
        }

        var candidateEquipment = candidate.equipmentData;
        if (candidateEquipment == null)
        {
            return false;
        }

        var expectedLittleType = ResolveCraftRerollLittleType(seed, expectedSubType);
        return expectedLittleType < 0 || candidateEquipment.littleType == expectedLittleType;
    }

    private static int ResolveCraftRerollSubType(CraftRerollSeed seed)
    {
        if (seed.CraftType == (int)CraftType.Equipment && seed.TargetSubType >= 0)
        {
            return seed.TargetSubType;
        }

        return seed.SubType;
    }

    private static int ResolveCraftRerollLittleType(CraftRerollSeed seed, int resolvedSubType)
    {
        if (seed.CraftType == (int)CraftType.Equipment &&
            resolvedSubType == 0 &&
            seed.TargetWeaponType >= 0 &&
            seed.TargetWeaponType <= 5)
        {
            return -1;
        }

        if (seed.CraftType == (int)CraftType.Food && seed.TargetFoodSubType >= 0)
        {
            return seed.TargetFoodSubType;
        }

        return seed.LittleType;
    }

    private static int ResolveCraftRerollWeaponType(CraftRerollSeed seed, int resolvedSubType)
    {
        if (seed.CraftType == (int)CraftType.Equipment &&
            resolvedSubType == 0 &&
            seed.TargetWeaponType >= 0 &&
            seed.TargetWeaponType <= 5)
        {
            return seed.TargetWeaponType;
        }

        return seed.AttriType;
    }

    private static string GetCraftRerollActionName(CraftType craftType)
    {
        return craftType switch
        {
            CraftType.Equipment => "打造",
            CraftType.Food => "烹饪",
            CraftType.Med => "炼药",
            _ => "制造"
        };
    }

    private static bool IsOwnedCraftResultPanel(
        CraftUIController? controller,
        int expectedCount,
        bool requirePopulated,
        out Transform? ownedResultRoot,
        out List<Transform> ownedSlots)
    {
        ownedResultRoot = null;
        ownedSlots = null!;
        if (controller == null ||
            controller != CraftUIController.Instance ||
            controller.creaftUIPanel == null ||
            !controller.creaftUIPanel.activeInHierarchy ||
            expectedCount <= 0 ||
            controller.craftResultList == null ||
            controller.craftResultList.Count != expectedCount)
        {
            return false;
        }

        var panelRoot = controller.creaftUIPanel.transform;
        var resultRoot = panelRoot.Find("CraftResult");
        if (resultRoot == null ||
            resultRoot.parent != panelRoot ||
            resultRoot.gameObject == null ||
            !resultRoot.gameObject.activeInHierarchy)
        {
            return false;
        }

        ownedSlots = new List<Transform>(expectedCount);

        var numericSlotCount = 0;
        for (var childIndex = 0; childIndex < resultRoot.childCount; childIndex++)
        {
            var child = resultRoot.GetChild(childIndex);
            if (child?.gameObject == null ||
                !int.TryParse(child.gameObject.name, out var parsedIndex))
            {
                continue;
            }

            if (parsedIndex < 0 || parsedIndex >= expectedCount)
            {
                return false;
            }

            numericSlotCount++;
        }

        if (numericSlotCount != expectedCount)
        {
            return false;
        }

        for (var index = 0; index < expectedCount; index++)
        {
            var slot = resultRoot.Find(index.ToString());
            var itemContainer = slot?.Find("ItemIcon");
            var confirmButton = slot?.Find("Button");
            if (slot == null ||
                slot.parent != resultRoot ||
                slot.gameObject == null ||
                !slot.gameObject.activeInHierarchy ||
                itemContainer == null ||
                itemContainer.parent != slot ||
                itemContainer.gameObject == null ||
                !itemContainer.gameObject.activeInHierarchy ||
                confirmButton == null ||
                confirmButton.parent != slot ||
                confirmButton.gameObject == null ||
                !confirmButton.gameObject.activeInHierarchy ||
                requirePopulated && itemContainer.childCount != 1)
            {
                return false;
            }

            ownedSlots.Add(slot);
        }

        ownedResultRoot = resultRoot;
        return ownedSlots.Count == expectedCount;
    }

    private static string DescribeCraftResultUiState(CraftUIController controller)
    {
        try
        {
            var panel = controller.creaftUIPanel;
            var resultRoot = panel?.transform.Find("CraftResult");
            var slotStates = new List<string>();
            if (resultRoot != null)
            {
                for (var childIndex = 0; childIndex < resultRoot.childCount; childIndex++)
                {
                    var child = resultRoot.GetChild(childIndex);
                    if (child?.gameObject == null ||
                        !int.TryParse(child.gameObject.name, out _))
                    {
                        continue;
                    }

                    var itemContainer = child.Find("ItemIcon");
                    slotStates.Add(
                        $"{child.gameObject.name}:active={child.gameObject.activeInHierarchy}:items={itemContainer?.childCount ?? -1}:button={child.Find("Button") != null}");
                }
            }

            return $"craftPanelActive={panel?.activeInHierarchy}, " +
                $"resultRootActive={resultRoot?.gameObject?.activeInHierarchy}, " +
                $"resultChildren={resultRoot?.childCount ?? -1}, " +
                $"resultCount={controller.craftResultList?.Count ?? -1}, " +
                $"slots=[{string.Join(";", slotStates)}]";
        }
        catch (Exception ex)
        {
            return $"CraftResult UI probe failed: {ex.Message}";
        }
    }

    private static int ClearCraftResultCandidateItemsImmediately(
        CraftUIController controller,
        int expectedCount,
        bool requirePopulated)
    {
        if (controller == null ||
            controller != _craftRerollController ||
            expectedCount <= 0)
        {
            return 0;
        }

        if (!IsOwnedCraftResultPanel(
                controller,
                expectedCount,
                requirePopulated,
                out _,
                out var ownedSlots))
        {
            return 0;
        }

        var clearedCount = 0;
        foreach (var slot in ownedSlots)
        {
            var itemContainer = slot.Find("ItemIcon");
            if (itemContainer == null || itemContainer.parent != slot)
            {
                return 0;
            }

            for (var childIndex = itemContainer.childCount - 1; childIndex >= 0; childIndex--)
            {
                var candidate = itemContainer.GetChild(childIndex);
                if (candidate?.gameObject == null)
                {
                    continue;
                }

                candidate.gameObject.SetActive(false);
                candidate.SetParent(null, false);
                UnityEngine.Object.Destroy(candidate.gameObject);
                clearedCount++;
            }
        }

        return clearedCount;
    }

    private static int CountSpeEnhanceChoices(SpeEnhanceEquipController? controller, bool requireActive)
    {
        if (controller?.enhanceChoiceGrid == null)
        {
            return 0;
        }

        var choices = controller.enhanceChoiceGrid
            .GetComponentsInChildren<SpeEnhanceEquipChoiceController>(includeInactive: true);
        if (choices == null)
        {
            return 0;
        }

        var count = 0;
        foreach (var choice in choices)
        {
            if (choice?.gameObject == null ||
                requireActive && !choice.gameObject.activeInHierarchy)
            {
                continue;
            }

            count++;
        }

        return count;
    }

    private static bool EnsureCraftRerollButton(CraftUIController controller)
    {
        var buttonHost = ResolveCraftRerollButtonHost(controller);
        if (buttonHost == null)
        {
            return false;
        }

        if (_craftRerollButtonRoot != null &&
            _craftRerollButton != null &&
            _craftRerollButtonLabel != null &&
            _craftRerollButtonRoot.transform.parent == buttonHost)
        {
            return true;
        }

        DestroyCraftRerollButton();
        var buttonTemplate = FindUiButtonTemplate(buttonHost.gameObject);
        var labelTemplate = FindUiTextTemplate(buttonHost.gameObject);
        if (labelTemplate == null)
        {
            return false;
        }

        return TryCreateSafeStyledButton(
            CraftRerollButtonName,
            buttonHost,
            buttonTemplate,
            labelTemplate,
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, -330f),
            new Vector2(240f, 52f),
            $"刷新{GetCraftRerollActionName(controller.craftType)}词条",
            out _craftRerollButtonRoot,
            out _craftRerollButton,
            out _craftRerollButtonLabel);
    }

    private static Transform? ResolveCraftRerollButtonHost(CraftUIController controller)
    {
        var expectedCount = _craftRerollExpectedResultCount > 0
            ? _craftRerollExpectedResultCount
            : controller.craftResultList?.Count ?? 0;
        if (IsOwnedCraftResultPanel(
                controller,
                expectedCount,
                requirePopulated: true,
                out var resultRoot,
                out _) &&
            resultRoot != null)
        {
            return resultRoot;
        }

        return null;
    }

    private static bool EnsureSpeEnhanceRerollButton(SpeEnhanceEquipController controller)
    {
        if (_speEnhanceRerollButtonRoot != null &&
            _speEnhanceRerollButton != null &&
            _speEnhanceRerollButtonLabel != null &&
            _speEnhanceRerollButtonRoot.transform.parent == controller.speEnhanceEquipUI.transform)
        {
            return true;
        }

        DestroySpeEnhanceRerollButton();
        var buttonTemplate = FindUiButtonTemplate(controller.speEnhanceEquipUI);
        var labelTemplate = FindUiTextTemplate(controller.speEnhanceEquipUI);
        if (labelTemplate == null)
        {
            return false;
        }

        return TryCreateSafeStyledButton(
            SpeEnhanceRerollButtonName,
            controller.speEnhanceEquipUI.transform,
            buttonTemplate,
            labelTemplate,
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, -330f),
            new Vector2(260f, 52f),
            "刷新特殊强化词条",
            out _speEnhanceRerollButtonRoot,
            out _speEnhanceRerollButton,
            out _speEnhanceRerollButtonLabel);
    }

    private static bool IsCraftRerollUiVisible(CraftUIController? controller)
    {
        if (controller == null)
        {
            return false;
        }

        var expectedCount = _craftRerollExpectedResultCount > 0
            ? _craftRerollExpectedResultCount
            : controller.craftResultList?.Count ?? 0;
        return IsOwnedCraftResultPanel(
            controller,
            expectedCount,
            requirePopulated: true,
            out _,
            out _);
    }

    private static bool IsSpeEnhanceRerollUiVisible(SpeEnhanceEquipController? controller)
    {
        return controller?.speEnhanceEquipUI != null && controller.speEnhanceEquipUI.activeInHierarchy;
    }

    private static void ResetCraftRerollState(string source)
    {
        var hadState = _craftRerollController != null ||
            _craftRerollInitialSeed != null ||
            _craftRerollReady ||
            _craftRerollBusy ||
            _craftRerollButtonRoot != null;
        _craftRerollController = null;
        _craftRerollInitialSeed = null;
        _craftRerollFingerprint = string.Empty;
        _craftRerollExpectedResultCount = 0;
        _craftRerollReady = false;
        _craftRerollBusy = false;
        DestroyCraftRerollButton();

        if (hadState && _traceMode != null && _traceMode.Value)
        {
            LoggerInstance.LogInfo($"[CraftReroll] Normal-craft session reset from {source}.");
        }
    }

    private static void ResetSpeEnhanceRerollState(string source)
    {
        var hadState = _speEnhanceRerollController != null ||
            _speEnhanceRerollReady ||
            _speEnhanceRerollBusy ||
            _speEnhanceRerollButtonRoot != null;
        _speEnhanceRerollController = null;
        _speEnhanceRerollExpectedChoiceCount = 0;
        _speEnhanceRerollReady = false;
        _speEnhanceRerollBusy = false;
        DestroySpeEnhanceRerollButton();

        if (hadState && _traceMode != null && _traceMode.Value)
        {
            LoggerInstance.LogInfo($"[CraftReroll] Special-enhance session reset from {source}.");
        }
    }

    private static void DestroyCraftRerollButton()
    {
        if (_craftRerollButtonRoot != null)
        {
            _craftRerollButtonRoot.SetActive(false);
            UnityEngine.Object.Destroy(_craftRerollButtonRoot);
        }

        _craftRerollButtonRoot = null;
        _craftRerollButton = null;
        _craftRerollButtonLabel = null;
    }

    private static void DestroySpeEnhanceRerollButton()
    {
        if (_speEnhanceRerollButtonRoot != null)
        {
            _speEnhanceRerollButtonRoot.SetActive(false);
            UnityEngine.Object.Destroy(_speEnhanceRerollButtonRoot);
        }

        _speEnhanceRerollButtonRoot = null;
        _speEnhanceRerollButton = null;
        _speEnhanceRerollButtonLabel = null;
    }

    private static void DisableCraftReroll(string reason)
    {
        _craftRerollHooksReady = false;
        ResetCraftRerollState("safe degraded mode");
        LoggerInstance.LogWarning($"[Compatibility] Normal crafting reroll DISABLED safely: {reason}.");
    }

    private static void DisableSpeEnhanceReroll(string reason)
    {
        _speEnhanceRerollHooksReady = false;
        ResetSpeEnhanceRerollState("safe degraded mode");
        LoggerInstance.LogWarning($"[Compatibility] Special enhancement reroll DISABLED safely: {reason}.");
    }
}
