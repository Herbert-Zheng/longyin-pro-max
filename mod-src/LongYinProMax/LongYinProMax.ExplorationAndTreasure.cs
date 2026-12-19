public sealed partial class LongYinProMaxPlugin
{
    private static void ChangeMoveStepPrefix(ref int num)
    {
        if (_lockExploreStamina.Value && num < 0)
        {
            num = 0;
        }
    }

    private static void ChangeMoveStepWithBoolPrefix(ref int num, bool showText)
    {
        ChangeMoveStepPrefix(ref num);
    }

    private static void GenerateExploreMapPostfix()
    {
        ResetExploreFullReveal("GenerateExploreMap");
    }

    private static void ResetExploreMapPostfix()
    {
        ResetExploreFullReveal("ResetExploreMap");
    }

    private static void PlayerFinishMovePostfix(ExploreController __instance)
    {
        TryRevealAllExploreFogAfterFirstMove(__instance);
    }

    private static void ManageTileEventPrefix(ExploreTileData targetTileData, out ExploreHealingState __state)
    {
        var player = TryGetPlayerHero();
        __state = new ExploreHealingState
        {
            Player = player,
            ExternalInjuryBefore = player?.externalInjury ?? 0f,
            InternalInjuryBefore = player?.internalInjury ?? 0f,
            PoisonInjuryBefore = player?.poisonInjury ?? 0f,
            IsHealingTile = IsHealingStateTile(targetTileData)
        };
    }

    private static void ManageTileEventPostfix(ExploreController __instance, ExploreTileData targetTileData, ExploreHealingState __state)
    {
        TryHandleHealingStateTile(targetTileData, __state);
    }

    private static bool TreasureChestGetItemPrefix(HeroData __instance, ItemData itemData, bool showPopInfo, bool showSpeGetItem, int treasureChestClickTime, bool skipManageItemPoison)
    {
        TraceTreasureChestEvent(
            "HeroData.GetItem prefix",
            __instance,
            itemData,
            treasureChestClickTime,
            skipManageItemPoison,
            $"showPopInfo={showPopInfo}, showSpeGetItem={showSpeGetItem}");
        return !TryStartTreasureChestChoice(__instance, itemData, treasureChestClickTime, skipManageItemPoison);
    }

    private static void TreasureChestGetItemPostfix(HeroData __instance, ItemData itemData, bool showPopInfo, bool showSpeGetItem, int treasureChestClickTime, bool skipManageItemPoison)
    {
        TraceTreasureChestEvent(
            "HeroData.GetItem postfix",
            __instance,
            itemData,
            treasureChestClickTime,
            skipManageItemPoison,
            $"showPopInfo={showPopInfo}, showSpeGetItem={showSpeGetItem}, choiceEnabled={_treasureChestChoiceEnabled.Value}");
        if (!_treasureChestChoiceEnabled.Value)
        {
            TryGrantTreasureChestBonusItems(__instance, itemData, treasureChestClickTime, skipManageItemPoison);
        }

        TryGrantCraftBonusItems(__instance, itemData, treasureChestClickTime, skipManageItemPoison);
    }

    private static void BasicGetItemPostfix(HeroData __instance, ItemData itemData, bool showPopInfo)
    {
        TryGrantCraftBonusItems(__instance, itemData, 0, false);
    }

    private static void ItemListGetItemPostfix(ItemListData __instance, ItemData targetItem, bool showPopInfo)
    {
        var bonusState = _activeCraftRewardBonus;
        if (!_craftRandomPickUpgradeEnabled.Value || bonusState == null || bonusState.ExtraItemCount <= 0)
        {
            return;
        }

        var playerInventory = TryGetPlayerHero()?.itemListData;
        LogCraftEvent(
            $"ItemListData.GetItem observed item={DescribeItemSummary(targetItem)}, activeBonus={bonusState.ExtraItemCount}, consumed={bonusState.Consumed}, playerInventory={SafeFormatValue(playerInventory != null && ReferenceEquals(playerInventory, __instance))}, replayingChoice={SafeFormatValue(_repeatingCraftChoiceReward)}");
    }

    private static void CraftUiResultChoosenPostfix(CraftUIController __instance, int id)
    {
        if (!_craftRandomPickUpgradeEnabled.Value || _repeatingCraftChoiceReward)
        {
            return;
        }

        var bonusState = ResolveCraftRewardBonusState(__instance);
        _activeCraftRewardBonus = bonusState;
        var craftResult = ResolveCraftResultByIndex(__instance, id);
        LogCraftEvent(
            $"CraftUIController.CraftResultChoosen observed id={id}, item={DescribeItemSummary(craftResult)}, activeBonus={(bonusState == null ? "none" : bonusState.ExtraItemCount.ToString())}, consumed={SafeFormatValue(bonusState?.Consumed)}");
    }

    private static bool TreasureChestChoicePlotCallbackPrefix(object[] __args)
    {
        var param = __args != null && __args.Length > 0 ? __args[0] as string : null;
        return !TryResolveTreasureChestChoiceFromPlot(param);
    }

    private static bool TreasureChestChoiceAdvancePrefix(PlotController? __instance)
    {
        if (_treasureChestChoiceClosingPlot)
        {
            return true;
        }

        var session = _activeTreasureChestChoiceSession;
        if (session != null && !session.Resolved)
        {
            TryResolveTreasureChestChoiceAndClose(__instance);
            return false;
        }

        return true;
    }

    private static void TreasureChestChoiceButtonClickedPostfix()
    {
        var session = _activeTreasureChestChoiceSession;
        if (session != null)
        {
            session.PendingClickConfirm = true;
        }
    }

    private static void TryHandleHealingStateTile(ExploreTileData? targetTileData, ExploreHealingState? healingState)
    {
        if (healingState == null)
        {
            return;
        }

        var player = healingState.Player ?? TryGetPlayerHero();
        if (player == null)
        {
            return;
        }

        var externalAfter = player.externalInjury;
        var internalAfter = player.internalInjury;
        var poisonAfter = player.poisonInjury;
        var anyHealingDetected =
            externalAfter + 0.001f < healingState.ExternalInjuryBefore ||
            internalAfter + 0.001f < healingState.InternalInjuryBefore ||
            poisonAfter + 0.001f < healingState.PoisonInjuryBefore;

        if (!healingState.IsHealingTile && !anyHealingDetected)
        {
            return;
        }

        var curedAnything = false;

        try
        {
            curedAnything |= TryClearHeroInjuryValue(player, player.externalInjury, static (hero, amount) => hero.ChangeExternalInjury(-amount, false, false, false), "externalInjury");
        }
        catch
        {
            curedAnything |= TrySetFloatMembers(player, new[] { "externalInjury", "ExternalInjury" }, 0f);
        }

        try
        {
            curedAnything |= TryClearHeroInjuryValue(player, player.internalInjury, static (hero, amount) => hero.ChangeInternalInjury(-amount, false, false, false), "internalInjury");
        }
        catch
        {
            curedAnything |= TrySetFloatMembers(player, new[] { "internalInjury", "InternalInjury" }, 0f);
        }

        try
        {
            curedAnything |= TryClearHeroInjuryValue(player, player.poisonInjury, static (hero, amount) => hero.ChangePoisonInjury(-amount, false, false, false), "poisonInjury");
        }
        catch
        {
            curedAnything |= TrySetFloatMembers(player, new[] { "poisonInjury", "PoisonInjury" }, 0f);
        }

        if (curedAnything)
        {
            PushPlayerLog("治疗地块额外清除了外伤、内伤、毒伤");
            LoggerInstance.LogInfo(
                $"Healing tile cleared all injury types: hero={TryGetHeroName(player)}, " +
                $"external={SafeFormatValue(player.externalInjury)}, internal={SafeFormatValue(player.internalInjury)}, poison={SafeFormatValue(player.poisonInjury)}.");
        }
    }

    private static bool TryStartTreasureChestChoice(HeroData? targetHero, ItemData? itemData, int treasureChestClickTime, bool skipManageItemPoison)
    {
        if (treasureChestClickTime > 0)
        {
            TraceTreasureChestEvent("TryStartTreasureChestChoice enter", targetHero, itemData, treasureChestClickTime, skipManageItemPoison);
        }

        if (!_treasureChestChoiceEnabled.Value || _grantingTreasureChestChoiceReward || _grantingTreasureChestBonusItems)
        {
            if (treasureChestClickTime > 0)
            {
                TraceTreasureChestEvent(
                    "TryStartTreasureChestChoice skip",
                    targetHero,
                    itemData,
                    treasureChestClickTime,
                    skipManageItemPoison,
                    $"choiceEnabled={_treasureChestChoiceEnabled.Value}, grantingChoiceReward={_grantingTreasureChestChoiceReward}, grantingBonusItems={_grantingTreasureChestBonusItems}");
            }
            return false;
        }

        if (treasureChestClickTime <= 0 || targetHero == null || itemData == null)
        {
            return false;
        }

        if (ShouldSkipTreasureChestChoiceForOriginalReward(itemData))
        {
            TraceTreasureChestEvent(
                "TryStartTreasureChestChoice skip original book/manual reward",
                targetHero,
                itemData,
                treasureChestClickTime,
                skipManageItemPoison,
                $"itemType={SafeFormatValue(TryGetItemTypeName(itemData))}");
            return false;
        }

        var player = TryGetPlayerHero();
        if (player == null || TryGetHeroId(targetHero) != TryGetHeroId(player))
        {
            TraceTreasureChestEvent(
                "TryStartTreasureChestChoice skip non-player",
                targetHero,
                itemData,
                treasureChestClickTime,
                skipManageItemPoison,
                $"player={TryGetHeroName(player)}/{SafeFormatValue(TryGetHeroId(player))}");
            return false;
        }

        if (_activeTreasureChestChoiceSession != null)
        {
            LoggerInstance.LogWarning("Skipped treasure chest choice because another chest choice session is already active.");
            TraceTreasureChestEvent("TryStartTreasureChestChoice skip active session", targetHero, itemData, treasureChestClickTime, skipManageItemPoison);
            return false;
        }

        var options = BuildTreasureChestChoiceOptions(itemData, player);
        if (options.Count <= 1)
        {
            TraceTreasureChestEvent(
                "TryStartTreasureChestChoice skip insufficient options",
                targetHero,
                itemData,
                treasureChestClickTime,
                skipManageItemPoison,
                $"options={DescribeItemSummaries(options)}");
            return false;
        }

        if (!TryShowTreasureChestChoicePlot(player, options, skipManageItemPoison))
        {
            TraceTreasureChestEvent(
                "TryStartTreasureChestChoice failed to show plot",
                targetHero,
                itemData,
                treasureChestClickTime,
                skipManageItemPoison,
                $"options={DescribeItemSummaries(options)}");
            return false;
        }

        TraceTreasureChestEvent(
            "TryStartTreasureChestChoice activated",
            targetHero,
            itemData,
            treasureChestClickTime,
            skipManageItemPoison,
            $"options={DescribeItemSummaries(options)}");
        LoggerInstance.LogInfo(
            $"Treasure chest opened as choose-one reward with {options.Count} options: " +
            $"{string.Join(", ", DescribeItemNames(options))}.");
        return true;
    }

    private static List<ItemData> BuildTreasureChestChoiceOptions(ItemData sourceItem, HeroData player)
    {
        var options = new List<ItemData>();
        var seenKeys = new HashSet<string>(StringComparer.Ordinal);

        AddTreasureChestChoiceOption(options, seenKeys, sourceItem);

        var maxChoiceCount = Math.Max(3, Math.Min(5, _treasureChestChoiceOptions.Value));
        var desiredCount = maxChoiceCount <= 3 ? 3 : Random.Next(3, maxChoiceCount + 1);
        var maxAttempts = Math.Max(desiredCount * 4, 8);
        for (var attempt = 0; attempt < maxAttempts && options.Count < desiredCount; attempt++)
        {
            var generated = TryCreateTreasureChestBonusItem(sourceItem, player);
            AddTreasureChestChoiceOption(options, seenKeys, generated);
        }

        TraceTreasureChestEvent(
            "BuildTreasureChestChoiceOptions result",
            player,
            sourceItem,
            1,
            false,
            $"desiredCount={desiredCount}, maxChoiceCount={maxChoiceCount}, options={DescribeItemSummaries(options)}");
        return options;
    }

    private static void AddTreasureChestChoiceOption(List<ItemData> options, HashSet<string> seenKeys, ItemData? item)
    {
        if (item == null)
        {
            return;
        }

        var key = $"{item.itemID}|{item.itemLv}|{item.rareLv}|{item.value}|{item.name}";
        if (!seenKeys.Add(key))
        {
            return;
        }

        options.Add(item);
    }

    private static bool TryShowTreasureChestChoicePlot(HeroData player, List<ItemData> options, bool skipManageItemPoison)
    {
        var plotController = PlotController.Instance;
        if (plotController == null)
        {
            LoggerInstance.LogWarning("Could not show treasure chest choice plot because PlotController was unavailable.");
            return false;
        }

        var choiceTexts = new Il2CppSystem.Collections.Generic.List<string>();
        foreach (var option in options)
        {
            choiceTexts.Add(option.name ?? $"id={option.itemID}");
        }

        _activeTreasureChestChoiceSession = new TreasureChestChoiceSession
        {
            Player = player,
            Options = options,
            SkipManageItemPoison = skipManageItemPoison,
            OpenedAtRealtime = Time.realtimeSinceStartup,
            PendingAutoPick = _treasureChestAutoPickMostValuable.Value,
            PendingAutoPickFrames = _treasureChestAutoPickMostValuable.Value ? 2 : 0
        };

        try
        {
            var choiceDataList = new Il2CppSystem.Collections.Generic.List<SinglePlotChoiceData>();
            for (var i = 0; i < options.Count; i++)
            {
                var choice = new SinglePlotChoiceData
                {
                    inited = true,
                    choiceText = options[i].name ?? $"id={options[i].itemID}",
                    callFuc = TreasureChestChoicePlotCallbackName,
                    callParam = TreasureChestChoiceParamPrefix + i,
                    describe = DescribeItemSummary(options[i])
                };
                choiceDataList.Add(choice);
            }

            var plot = new SinglePlotData
            {
                plotText = "宝箱里翻出几样东西，选一样带走。",
                noAutoJump = true,
                clickCallFuc = string.Empty,
                choices = choiceDataList
            };

            plotController.ChangePlot(plot);
            PushPlayerLog($"宝箱奖励改为 {options.Count} 选 1");
            TraceTreasureChestEvent(
                "TryShowTreasureChestChoicePlot shown",
                player,
                options.Count > 0 ? options[0] : null,
                1,
                skipManageItemPoison,
                $"options={DescribeItemSummaries(options)}");
            return true;
        }
        catch (Exception ex)
        {
            _activeTreasureChestChoiceSession = null;
            LoggerInstance.LogWarning($"Failed to show treasure chest choice plot: {ex.Message}");
            TraceTreasureChestEvent(
                "TryShowTreasureChestChoicePlot exception",
                player,
                options.Count > 0 ? options[0] : null,
                1,
                skipManageItemPoison,
                $"options={DescribeItemSummaries(options)}, exception={ex.Message}");
            return false;
        }
    }

    private static bool TryResolveTreasureChestChoiceFromPlot(string? param)
    {
        var session = _activeTreasureChestChoiceSession;
        if (session == null || session.Resolved)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(param) || !param.StartsWith(TreasureChestChoiceParamPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        if (!int.TryParse(param.Substring(TreasureChestChoiceParamPrefix.Length), out var index))
        {
            return false;
        }

        if (index < 0 || index >= session.Options.Count)
        {
            LoggerInstance.LogWarning($"Treasure chest choice index out of range: {index}");
            TraceTreasureChestEvent(
                "TryResolveTreasureChestChoiceFromPlot index out of range",
                session.Player,
                null,
                1,
                session.SkipManageItemPoison,
                $"param={SafeFormatValue(param)}, index={index}, options={session.Options.Count}");
            return true;
        }

        TraceTreasureChestEvent(
            "TryResolveTreasureChestChoiceFromPlot resolved",
            session.Player,
            session.Options[index],
            1,
            session.SkipManageItemPoison,
            $"param={SafeFormatValue(param)}, index={index}");
        GrantTreasureChestChoiceReward(session, session.Options[index], $"plot:{index}");
        return true;
    }

    private static bool TryResolveTreasureChestChoiceFromCurrentSelection(PlotController? plotController)
    {
        var session = _activeTreasureChestChoiceSession;
        if (session == null || session.Resolved || plotController == null)
        {
            return false;
        }

        try
        {
            var newChoiceParam = TryGetChoiceParam(plotController.newChoice);
            if (!string.IsNullOrWhiteSpace(newChoiceParam) &&
                TryResolveTreasureChestChoiceFromPlot(newChoiceParam))
            {
                return true;
            }

            var currentChoiceParam = TryGetChoiceParam(plotController.nowChoice);
            if (!string.IsNullOrWhiteSpace(currentChoiceParam) &&
                TryResolveTreasureChestChoiceFromPlot(currentChoiceParam))
            {
                return true;
            }

            return false;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to resolve treasure chest choice from current selection: {ex.Message}");
            return false;
        }
    }

    private static void TryResolveTreasureChestChoiceAndClose(PlotController? plotController)
    {
        if (plotController == null)
        {
            return;
        }

        if (!TryResolveTreasureChestChoiceFromCurrentSelection(plotController))
        {
            return;
        }

        TryCloseTreasureChestChoicePlot(plotController);
    }

    private static void TryCloseTreasureChestChoicePlot(PlotController plotController)
    {
        if (_treasureChestChoiceClosingPlot)
        {
            return;
        }

        _treasureChestChoiceClosingPlot = true;
        try
        {
            plotController.PlotTextShowFinished();
            plotController.PlotChoiceShowFinished();
            plotController.HideInteractUI();
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to close treasure chest choice plot: {ex.Message}");
        }
        finally
        {
            _treasureChestChoiceClosingPlot = false;
        }
    }

    private static void GrantTreasureChestChoiceReward(TreasureChestChoiceSession session, ItemData chosenItem, string source)
    {
        if (session.Resolved)
        {
            return;
        }

        var player = session.Player ?? TryGetPlayerHero();
        if (player == null)
        {
            LoggerInstance.LogWarning($"Could not grant treasure chest choice reward from {source} because the player was unavailable.");
            session.Resolved = true;
            _activeTreasureChestChoiceSession = null;
            return;
        }

        session.Resolved = true;
        _grantingTreasureChestChoiceReward = true;
        TraceTreasureChestEvent(
            "GrantTreasureChestChoiceReward enter",
            player,
            chosenItem,
            1,
            session.SkipManageItemPoison,
            $"source={source}");

        try
        {
            player.GetItem(chosenItem, true, true, 0, session.SkipManageItemPoison);
            PushPlayerLog($"宝箱选择获得：{chosenItem.name}");
            LoggerInstance.LogInfo($"Treasure chest choice granted from {source}: {DescribeItemSummary(chosenItem)}");
            TraceTreasureChestEvent(
                "GrantTreasureChestChoiceReward success",
                player,
                chosenItem,
                0,
                session.SkipManageItemPoison,
                $"source={source}");
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to grant chosen treasure chest item from {source}: {ex.Message}");
            TraceTreasureChestEvent(
                "GrantTreasureChestChoiceReward exception",
                player,
                chosenItem,
                0,
                session.SkipManageItemPoison,
                $"source={source}, exception={ex.Message}");
        }
        finally
        {
            _grantingTreasureChestChoiceReward = false;
            _activeTreasureChestChoiceSession = null;
        }
    }

    private static IEnumerable<string> DescribeItemNames(IEnumerable<ItemData> items)
    {
        foreach (var item in items)
        {
            yield return item?.name ?? "unknown";
        }
    }

    private static string? TryGetTreasureChestCurrentChoiceParam(PlotController? plotController)
    {
        if (plotController == null)
        {
            return null;
        }

        try
        {
            var param = TryGetChoiceParam(plotController.newChoice);
            if (!string.IsNullOrWhiteSpace(param))
            {
                return param;
            }

            return TryGetChoiceParam(plotController.nowChoice);
        }
        catch
        {
            return null;
        }
    }

    private static string? TryGetChoiceParam(SinglePlotChoiceData? choice)
    {
        if (choice == null)
        {
            return null;
        }

        try
        {
            var param = choice.callParam;
            return string.IsNullOrWhiteSpace(param) ? null : param;
        }
        catch
        {
            return null;
        }
    }

    private static void UpdateTreasureChestChoiceSession()
    {
        var session = _activeTreasureChestChoiceSession;
        if (session == null || session.Resolved)
        {
            return;
        }

        var plotController = PlotController.Instance;
        if (plotController == null)
        {
            return;
        }

        if (TryRunPendingTreasureChestAutoPick(session, plotController))
        {
            return;
        }

        var currentParam = TryGetTreasureChestCurrentChoiceParam(plotController);
        if (!string.IsNullOrWhiteSpace(currentParam))
        {
            if (string.IsNullOrWhiteSpace(session.LastObservedChoiceParam))
            {
                session.LastObservedChoiceParam = currentParam;
            }
            else if (!string.Equals(session.LastObservedChoiceParam, currentParam, StringComparison.Ordinal))
            {
                session.LastObservedChoiceParam = currentParam;
                session.PendingClickConfirm = true;
                session.PendingClickConfirmFrames = 2;
            }
        }

        if (Input.GetMouseButtonDown(0) && Time.realtimeSinceStartup - session.OpenedAtRealtime > 0.15f)
        {
            session.PendingClickConfirm = true;
            session.PendingClickConfirmFrames = Math.Max(session.PendingClickConfirmFrames, 2);
        }

        if (!session.PendingClickConfirm)
        {
            return;
        }

        if (session.PendingClickConfirmFrames > 0)
        {
            session.PendingClickConfirmFrames--;
            return;
        }

        session.PendingClickConfirm = false;
        plotController.AutoPlotButtonClicked();
    }

    private static bool TryRunPendingTreasureChestAutoPick(TreasureChestChoiceSession session, PlotController plotController)
    {
        if (!session.PendingAutoPick)
        {
            return false;
        }

        if (session.PendingAutoPickFrames > 0)
        {
            session.PendingAutoPickFrames--;
            return true;
        }

        session.PendingAutoPick = false;
        var bestIndex = FindBestTreasureChestChoiceIndex(session.Options);
        if (bestIndex < 0 || bestIndex >= session.Options.Count)
        {
            return false;
        }

        var chosenItem = session.Options[bestIndex];
        TraceTreasureChestEvent(
            "TryRunPendingTreasureChestAutoPick resolved",
            session.Player,
            chosenItem,
            1,
            session.SkipManageItemPoison,
            $"index={bestIndex}, options={DescribeItemSummaries(session.Options)}");
        GrantTreasureChestChoiceReward(session, chosenItem, $"auto:value:{bestIndex}");
        TryCloseTreasureChestChoicePlot(plotController);
        return true;
    }

    private static int FindBestTreasureChestChoiceIndex(IReadOnlyList<ItemData> options)
    {
        if (options == null || options.Count <= 0)
        {
            return -1;
        }

        var bestIndex = 0;
        for (var i = 1; i < options.Count; i++)
        {
            if (CompareTreasureChestChoicePriority(options[i], options[bestIndex]) > 0)
            {
                bestIndex = i;
            }
        }

        return bestIndex;
    }

    private static int CompareTreasureChestChoicePriority(ItemData? left, ItemData? right)
    {
        if (ReferenceEquals(left, right))
        {
            return 0;
        }

        if (left == null)
        {
            return -1;
        }

        if (right == null)
        {
            return 1;
        }

        var valueComparison = left.value.CompareTo(right.value);
        if (valueComparison != 0)
        {
            return valueComparison;
        }

        var rarityComparison = left.rareLv.CompareTo(right.rareLv);
        if (rarityComparison != 0)
        {
            return rarityComparison;
        }

        return left.itemLv.CompareTo(right.itemLv);
    }

    private static void TryGrantTreasureChestBonusItems(HeroData? targetHero, ItemData? itemData, int treasureChestClickTime, bool skipManageItemPoison)
    {
        if (_grantingTreasureChestBonusItems || treasureChestClickTime <= 0 || targetHero == null || itemData == null)
        {
            return;
        }

        var player = TryGetPlayerHero();
        if (player == null || TryGetHeroId(targetHero) != TryGetHeroId(player))
        {
            return;
        }

        var totalItems = Math.Max(1, _treasureChestTotalItems.Value);
        var extraItemCount = totalItems - 1;
        if (extraItemCount <= 0)
        {
            return;
        }

        var bonusNames = new List<string>();
        _grantingTreasureChestBonusItems = true;

        try
        {
            for (var i = 0; i < extraItemCount; i++)
            {
                var bonusItem = TryCreateTreasureChestBonusItem(itemData, player);
                if (bonusItem == null)
                {
                    continue;
                }

                player.GetItem(bonusItem, false, false, 0, skipManageItemPoison);
                bonusNames.Add(bonusItem.name ?? $"id={bonusItem.itemID}");
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to grant bonus treasure chest items: {ex.Message}");
        }
        finally
        {
            _grantingTreasureChestBonusItems = false;
        }

        if (bonusNames.Count <= 0)
        {
            return;
        }

        PushPlayerLog($"宝箱额外获得：{string.Join("、", bonusNames)}");
        LoggerInstance.LogInfo(
            $"Treasure chest granted {bonusNames.Count} bonus item(s): " +
            $"{string.Join(", ", bonusNames)}.");
    }

    private static bool IsHealingStateTile(ExploreTileData? tile)
    {
        if (tile == null)
        {
            return false;
        }

        try
        {
            return tile.exploreTileEventType == 7;
        }
        catch
        {
            var eventTypeValue = TryConvertToInt(SafeProperty(tile, "exploreTileEventType") ?? SafeField(tile, "exploreTileEventType"));
            return eventTypeValue == 7;
        }
    }

    private static void TryRevealAllExploreFogAfterFirstMove(ExploreController? controller)
    {
        if (!_revealAllOnStepTile.Value || _exploreFullRevealConsumed)
        {
            return;
        }

        if (!TryRevealAllExploreFog(controller))
        {
            return;
        }

        _exploreFullRevealConsumed = true;
        LoggerInstance.LogInfo("Exploration fog fully revealed after first completed move.");
    }

    private static bool TryRevealAllExploreFog(ExploreController? controller)
    {
        if (controller == null)
        {
            return false;
        }

        try
        {
            controller.SeeAllTile();
            return true;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to reveal full exploration fog after Step(1): {ex.Message}");
            return false;
        }
    }

    private static ItemData? TryCreateTreasureChestBonusItem(ItemData sourceItem, HeroData targetHero)
    {
        try
        {
            var gameController = GameController.Instance;
            if (gameController != null)
            {
                var generated = gameController.GenerateRandomItemValue(
                    Math.Max(1f, sourceItem.value),
                    Math.Max(1f, sourceItem.itemLv),
                    targetHero);

                if (generated != null)
                {
                    return generated;
                }
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to reroll bonus treasure chest item: {ex.Message}");
        }

        try
        {
            return sourceItem.Clone() as ItemData;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to clone treasure chest item: {ex.Message}");
            return null;
        }
    }

    private static void ResetExploreFullReveal(string source)
    {
        if (_exploreFullRevealConsumed)
        {
            LoggerInstance.LogInfo($"Exploration full-reveal state reset from {source}.");
        }

        _exploreFullRevealConsumed = false;
    }

    private static bool TryClearHeroInjuryValue(HeroData hero, float currentValue, Func<HeroData, float, float> applyChange, string memberName)
    {
        if (currentValue <= 0.001f)
        {
            return false;
        }

        try
        {
            applyChange(hero, currentValue);
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to clear {memberName} via change call: {ex.Message}");
        }

        return TrySetFloatMembers(hero, new[] { memberName, UppercaseFirst(memberName) }, 0f) || currentValue > 0.001f;
    }

    private static string DescribeExploreTile(ExploreTileData? tile)
    {
        if (tile == null)
        {
            return "null";
        }

        var column = TryConvertToInt(SafeProperty(tile, "column") ?? SafeField(tile, "column"));
        var row = TryConvertToInt(SafeProperty(tile, "row") ?? SafeField(tile, "row"));
        var eventTypeValue = TryConvertToInt(SafeProperty(tile, "exploreTileEventType") ?? SafeField(tile, "exploreTileEventType"));
        var eventHandled = TryConvertToBool(SafeProperty(tile, "eventHappen") ?? SafeField(tile, "eventHappen"));
        return $"pos=({column?.ToString() ?? "?"},{row?.ToString() ?? "?"}), event={eventTypeValue?.ToString() ?? "?"}, eventHappen={eventHandled?.ToString() ?? "?"}";
    }
}
