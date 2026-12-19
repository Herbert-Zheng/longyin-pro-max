public sealed partial class LongYinProMaxPlugin
{
    private static void DialogHeroContextPostfix(HeroData __0)
    {
        CacheActiveDialogHero(__0);
    }

    private static void LoverAchievementCheckPrefix(out bool __state)
    {
        RepairLoverAchievementProgressIfEndingTriggered();
        __state = TrySetStaticMemberValue(
            typeof(GlobalData),
            "MaxLoverNum",
            VanillaLoverAchievementRelationshipCount);
        if (!__state && !_loverAchievementRepairWarningLogged)
        {
            LoggerInstance.LogWarning(
                "[LoverAchievement] Could not isolate the vanilla lover threshold because GlobalData.MaxLoverNum is unavailable or read-only.");
            _loverAchievementRepairWarningLogged = true;
        }
    }

    private static Exception? LoverAchievementCheckFinalizer(Exception? __exception, bool __state)
    {
        if (__state)
        {
            ApplyConfiguredMaxLoverCount("GameController.CheckGameResultTrigger restore");
        }

        return __exception;
    }

    private static void ResetLoverAchievementRepairState()
    {
        _loverAchievementRepairCheckedForSession = false;
        _loverAchievementRepairWarningLogged = false;
    }

    private static void RepairLoverAchievementProgressIfEndingTriggered()
    {
        if (_loverAchievementRepairCheckedForSession)
        {
            return;
        }

        try
        {
            var worldData = GameController.Instance?.worldData;
            var playerPrefs = GameDataController.playerPrefData?.playerPrefData;
            if (worldData == null || playerPrefs == null)
            {
                return;
            }

            _loverAchievementRepairCheckedForSession = true;
            if (!worldData.HaveGameResultTriggered(LoverEndingResultIndex))
            {
                return;
            }

            var achievementKey = "ach" + LoverAchievementId;
            var currentProgress = playerPrefs.ContainsKey(achievementKey)
                ? playerPrefs.GetFloat(achievementKey)
                : 0f;
            if (currentProgress >= 1f)
            {
                return;
            }

            var gameDataController = GameDataController.Instance;
            if (gameDataController == null)
            {
                _loverAchievementRepairCheckedForSession = false;
                return;
            }

            gameDataController.ChangeAchStats(LoverAchievementId, 1f - currentProgress);
            gameDataController.CheckAch(LoverAchievementId);
            LoggerInstance.LogInfo(
                $"[LoverAchievement] Reconciled achievement {LoverAchievementId} from ending result {LoverEndingResultIndex}: {currentProgress:0.###} -> 1.");
        }
        catch (Exception ex)
        {
            if (!_loverAchievementRepairWarningLogged)
            {
                LoggerInstance.LogWarning($"[LoverAchievement] Existing-save reconciliation deferred: {ex.Message}");
                _loverAchievementRepairWarningLogged = true;
            }

            _loverAchievementRepairCheckedForSession = false;
        }
    }

    private static void MaxLoverCountSyncPrefix()
    {
        ApplyConfiguredMaxLoverCount("lover-flow");
    }

    private static void LoverBattlePlotStartPrefix(PlotController __instance)
    {
        var player = TryGetPlayerHero();
        var loverCount = player == null ? -1 : GetPlayerLoverCount(player);
        if (player != null && _relationshipFeaturesEnabled.Value && _blockOverflowLoverHomeBattle.Value)
        {
            LoggerInstance.LogWarning(
                $"Lover home battle detected at PlotStartLoverResultFight: loverCount={loverCount}. Battle prep will be bypassed when PrepareBattleMap runs.");
        }

        if (!IsLoverBattlePrepTraceEnabled())
        {
            return;
        }

        LoggerInstance.LogInfo(
            $"[TRACE][LoverBattle] PlotStartLoverResultFight: " +
            $"player={DescribeHeroForLoverBattleTrace(player)}, loverCount={loverCount}, " +
            $"playerList={DescribeHeroListForLoverBattleTrace(SafeGetMemberValue(__instance, "playerList"))}, " +
            $"playerSupportList={DescribeHeroListForLoverBattleTrace(SafeGetMemberValue(__instance, "playerSupportList"))}, " +
            $"enemyList={DescribeHeroListForLoverBattleTrace(SafeGetMemberValue(__instance, "enemyList"))}, " +
            $"enemySupportList={DescribeHeroListForLoverBattleTrace(SafeGetMemberValue(__instance, "enemySupportList"))}.");
    }

    private static void LoverBattlePlotResultPrefix(string winTeamID)
    {
        if (!ShouldTraceLoverBattlePrepare(nameof(PlotController.PlotStartLoverResultFightResult)))
        {
            return;
        }

        LoggerInstance.LogInfo($"[TRACE][LoverBattle] PlotStartLoverResultFightResult: winTeamID={SafeFormatValue(winTeamID)}.");
    }

    private static bool LoverBattlePrepareBattleMapDirectPrefix(
        BattleController __instance,
        Il2CppSystem.Collections.Generic.List<HeroData>? __1,
        Il2CppSystem.Collections.Generic.List<HeroData>? __2,
        Il2CppSystem.Collections.Generic.List<HeroData>? __3,
        Il2CppSystem.Collections.Generic.List<HeroData>? __4,
        string? __6,
        int __10)
    {
        if (TryBypassOverflowLoverHomeBattle(__instance, __6, "PrepareBattleMap-direct"))
        {
            return false;
        }

        if (!ShouldTraceLoverBattlePrepare(__6))
        {
            return true;
        }

        LoggerInstance.LogInfo(
            $"[TRACE][LoverBattle] PrepareBattleMap-direct: " +
            $"fightEndCall={SafeFormatValue(__6)}, maxHeroNum={__10}, " +
            $"player={DescribeHeroListForLoverBattleTrace(__1)}, playerSupport={DescribeHeroListForLoverBattleTrace(__2)}, " +
            $"enemy={DescribeHeroListForLoverBattleTrace(__3)}, enemySupport={DescribeHeroListForLoverBattleTrace(__4)}, " +
            $"battleState={DescribeBattleControllerForLoverBattleTrace(__instance)}.");
        return true;
    }

    private static bool LoverBattlePrepareBattleMapGroupedPrefix(
        BattleController __instance,
        Il2CppSystem.Collections.Generic.List<Il2CppSystem.Collections.Generic.List<HeroData>>? __1,
        Il2CppSystem.Collections.Generic.List<Il2CppSystem.Collections.Generic.List<HeroData>>? __2,
        string? __4,
        int __7)
    {
        if (TryBypassOverflowLoverHomeBattle(__instance, __4, "PrepareBattleMap-grouped"))
        {
            return false;
        }

        if (!ShouldTraceLoverBattlePrepare(__4))
        {
            return true;
        }

        LoggerInstance.LogInfo(
            $"[TRACE][LoverBattle] PrepareBattleMap-grouped: " +
            $"fightEndCall={SafeFormatValue(__4)}, maxHeroNum={__7}, " +
            $"fightMemData={DescribeHeroGroupListForLoverBattleTrace(__1)}, " +
            $"fightSupportData={DescribeHeroGroupListForLoverBattleTrace(__2)}, " +
            $"battleState={DescribeBattleControllerForLoverBattleTrace(__instance)}.");
        return true;
    }

    private static void LoverBattleTeamPreparePrefix(BattleController __instance)
    {
        CaptureOrRestorePreferredBattleTimeScale("BattleTeamPrepare");

        if (!ShouldTraceLoverBattlePrepare(TryReadStringMember(__instance, new[] { "fightEndCallFuc" })))
        {
            return;
        }

        LoggerInstance.LogInfo(
            $"[TRACE][LoverBattle] BattleTeamPrepare: {DescribeBattleControllerForLoverBattleTrace(__instance)}, " +
            $"teamMemPrepareData={DescribeTeamPrepareDataForLoverBattleTrace(SafeGetMemberValue(__instance, "teamMemPrepareData"))}, " +
            $"teamSupportPrepareData={DescribeTeamPrepareDataForLoverBattleTrace(SafeGetMemberValue(__instance, "teamSupportPrepareData"))}.");
    }

    private static void CheckChoiceMeetRequirePostfix(ref bool __result)
    {
        ApplyConfiguredMaxLoverCount("PlotController.CheckChoiceMeetRequire");
        if (__result)
        {
            return;
        }

        var choice = PlotController.Instance?.newChoice ?? PlotController.Instance?.nowChoice;
        if (!IsLoverChoice(choice))
        {
            return;
        }

        var player = TryGetPlayerHero();
        if (player == null)
        {
            return;
        }

        var configured = Math.Max(1, _maxLoverCount.Value);
        var currentCount = GetPlayerLoverCount(player);
        if (currentCount < configured)
        {
            __result = true;
            TrySanitizeLoverChoiceDescribe(choice);
            LoggerInstance.LogInfo($"Lover choice meet requirement override allowed romance choice: current={currentCount}, configuredMax={configured}.");
        }
    }

    private static void DialogChoiceRowPostfix(PlotInteractController __instance)
    {
        if (__instance?.choiceData == null)
        {
            return;
        }

        ApplyDialogMonthlyQuota(__instance, __instance.choiceData, consume: false);
        TryOverrideLoverChoiceAvailability(__instance, __instance.choiceData, sanitizeDescribe: true);
    }

    private static bool DialogChoiceClickPrefix(PlotInteractController __instance)
    {
        if (__instance?.choiceData == null)
        {
            return true;
        }

        ApplyDialogMonthlyQuota(__instance, __instance.choiceData, consume: true);
        TryOverrideLoverChoiceAvailability(__instance, __instance.choiceData, sanitizeDescribe: true);
        if (TryHandleTreasureChestChoiceClick(__instance.choiceData))
        {
            return false;
        }

        return true;
    }

    private static void DialogFastForwardShowPlotPostfix(PlotController __instance)
    {
        TraceDialogFastForwardEvent("ShowPlot", __instance);
    }

    private static void DialogFastForwardShowSinglePlotPostfix(PlotController __instance)
    {
        TraceDialogFastForwardEvent("ShowSinglePlot", __instance);
    }

    private static void DialogFastForwardPlotTextShowFinishedPostfix(PlotController __instance)
    {
        TraceDialogFastForwardEvent("PlotTextShowFinished", __instance);
    }

    private static void DialogFastForwardPlotChoiceShowFinishedPostfix(PlotController __instance)
    {
        TraceDialogFastForwardEvent("PlotChoiceShowFinished", __instance);
    }

    private static void DialogFastForwardSkipPlotButtonClickedPostfix(PlotController __instance)
    {
        TraceDialogFastForwardEvent("SkipPlotButtonClicked", __instance);
    }

    private static void DialogFastForwardSetSkipPlotPostfix(PlotController __instance, bool _skip)
    {
        TraceDialogFastForwardEvent("SetSkipPlot", __instance, $"requestedSkip={_skip}");
    }

    private static void CacheActiveDialogHero(HeroData? hero)
    {
        _activeDialogHero = hero;
        _activeDialogHeroId = TryGetHeroId(hero) ?? -1;
    }

    private static HeroData? TryGetViewedHeroDetailHero()
    {
        try
        {
            var heroDetailController = HeroDetailController.Instance;
            if (heroDetailController == null || heroDetailController.gameObject == null ||
                !heroDetailController.gameObject.activeInHierarchy)
            {
                return null;
            }

            foreach (var memberName in new[] { "nowShowHero", "targetHero", "mainShowHero", "nowChooseHero" })
            {
                var hero = SafeProperty(heroDetailController, memberName) as HeroData
                           ?? SafeField(heroDetailController, memberName) as HeroData;
                if (hero != null)
                {
                    return hero;
                }
            }

            return null;
        }
        catch
        {
            return null;
        }
    }

    private static float? TryReadFame(HeroData? hero)
    {
        if (hero == null)
        {
            return null;
        }

        foreach (var memberName in new[] { "fame", "Fame", "hornor", "Hornor" })
        {
            var value = SafeProperty(hero, memberName) ?? SafeField(hero, memberName);
            var floatValue = TryConvertToFloat(value);
            if (floatValue.HasValue)
            {
                return floatValue.Value;
            }
        }

        return null;
    }

    private static int? TryReadHeroForceLv(HeroData? hero)
    {
        if (hero == null)
        {
            return null;
        }

        var value = SafeProperty(hero, "heroForceLv") ?? SafeField(hero, "heroForceLv");
        return TryConvertToInt(value);
    }

    private static bool IsSectlessHero(HeroData? hero)
    {
        if (hero == null)
        {
            return false;
        }

        try
        {
            if (hero.GetForce(false) == null)
            {
                return true;
            }
        }
        catch
        {
        }

        var belongForceId = TryConvertToInt(SafeProperty(hero, "belongForceID") ?? SafeField(hero, "belongForceID"));
        if (belongForceId.GetValueOrDefault() <= 0)
        {
            return true;
        }

        var outsideForce = TryConvertToBool(SafeProperty(hero, "outsideForce") ?? SafeField(hero, "outsideForce"));
        return outsideForce == true;
    }

    private static bool TryPromoteSectlessHeroForceLvFromFame(HeroData hero, int? beforeForceLv, out int? targetForceLv)
    {
        targetForceLv = beforeForceLv;
        if (hero == null || !beforeForceLv.HasValue || !IsSectlessHero(hero))
        {
            return false;
        }

        float computedForceLv;
        try
        {
            computedForceLv = hero.GetFameForceLv();
        }
        catch
        {
            return false;
        }

        var desiredForceLv = Mathf.Max(beforeForceLv.Value, Mathf.FloorToInt(computedForceLv + 0.001f));
        if (desiredForceLv <= beforeForceLv.Value)
        {
            return false;
        }

        try
        {
            hero.ChangeHeroForceLv(desiredForceLv - beforeForceLv.Value, false);
        }
        catch
        {
            try
            {
                hero.SetHeroForceLv(desiredForceLv);
            }
            catch
            {
                return false;
            }
        }

        targetForceLv = TryReadHeroForceLv(hero) ?? desiredForceLv;
        return targetForceLv.Value > beforeForceLv.Value;
    }

    private static bool TryHandleTreasureChestChoiceClick(SinglePlotChoiceData choice)
    {
        var choiceParam = TryGetChoiceParam(choice);
        if (string.IsNullOrWhiteSpace(choiceParam) ||
            !choiceParam.StartsWith(TreasureChestChoiceParamPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        TryResolveTreasureChestChoiceFromPlot(choiceParam);

        var plotController = PlotController.Instance;
        if (plotController != null)
        {
            TryCloseTreasureChestChoicePlot(plotController);
        }

        return true;
    }

    private static void ApplyDialogMonthlyQuota(PlotInteractController controller, SinglePlotChoiceData choice, bool consume)
    {
        var timeNeedValue = SafeGetMemberValue(choice, "playerInteractionTimeNeed");
        var timeNeed = SafeFormatValue(timeNeedValue);
        if (string.IsNullOrEmpty(timeNeed) || string.Equals(timeNeed, "None", StringComparison.Ordinal))
        {
            return;
        }

        var heroId = _activeDialogHeroId;
        if (heroId < 0)
        {
            return;
        }

        var monthKey = GetCurrentWorldMonthKey();
        var key = $"{monthKey}|hero={heroId}|type={timeNeed}";
        var used = _dialogMonthlyUseCounts.TryGetValue(key, out var currentUsed) ? currentUsed : 0;
        var limit = GetDialogMonthlyLimit(heroId, timeNeed);
        var allowed = used < limit;

        if (consume && allowed)
        {
            used++;
            _dialogMonthlyUseCounts[key] = used;
        }

        SyncVanillaDialogMonthlyUsage(choice, timeNeedValue, Math.Max(0, limit - used));
        controller.meetCost = allowed;
    }

    private static void TryOverrideLoverChoiceAvailability(PlotInteractController controller, SinglePlotChoiceData choice, bool sanitizeDescribe)
    {
        if (!IsLoverChoice(choice))
        {
            return;
        }

        var player = TryGetPlayerHero();
        if (player == null)
        {
            return;
        }

        var configured = Math.Max(1, _maxLoverCount.Value);
        var currentCount = GetPlayerLoverCount(player);
        if (currentCount >= configured)
        {
            return;
        }

        controller.meetRequire = true;
        if (sanitizeDescribe)
        {
            TrySanitizeLoverChoiceDescribe(choice);
        }
    }

    private static bool IsLoverChoice([NotNullWhen(true)] SinglePlotChoiceData? choice)
    {
        if (choice == null)
        {
            return false;
        }

        var choiceText = TryReadStringMember(choice, new[] { "choiceText" });
        if (!string.IsNullOrWhiteSpace(choiceText) &&
            choiceText.Contains(LoverChoiceTextKeyword, StringComparison.Ordinal))
        {
            return true;
        }

        var callFuc = TryReadStringMember(choice, new[] { "callFuc" });
        if (!string.IsNullOrWhiteSpace(callFuc) &&
            callFuc.IndexOf("Lover", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return true;
        }

        var callParam = TryReadStringMember(choice, new[] { "callParam" });
        if (!string.IsNullOrWhiteSpace(callParam) &&
            callParam.IndexOf("Lover", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return true;
        }

        var describe = TryReadStringMember(choice, new[] { "describe" });
        return !string.IsNullOrWhiteSpace(describe) &&
               describe.Contains(LoverLimitReachedText, StringComparison.Ordinal);
    }

    private static void TrySanitizeLoverChoiceDescribe(SinglePlotChoiceData choice)
    {
        var describe = TryReadStringMember(choice, new[] { "describe" });
        if (string.IsNullOrWhiteSpace(describe) ||
            !describe.Contains(LoverLimitReachedText, StringComparison.Ordinal))
        {
            return;
        }

        var sanitized = describe.Replace(LoverLimitReachedText + "!", string.Empty, StringComparison.Ordinal)
                                .Replace(LoverLimitReachedText, string.Empty, StringComparison.Ordinal)
                                .Replace("，，", "，", StringComparison.Ordinal)
                                .Trim();

        sanitized = sanitized.TrimEnd('，', ',', ' ', '\t');
        TrySetMemberValue(choice, "describe", sanitized);
    }

    private static int GetDialogMonthlyLimit(int heroId, string timeNeed)
    {
        var multiplier = _dialogMonthlyLimitMultiplier.Value;
        if (multiplier <= 0f)
        {
            return 0;
        }

        var scaled = (int)Math.Ceiling(multiplier);
        return Math.Max(1, scaled);
    }

    private static string GetCurrentWorldMonthKey()
    {
        try
        {
            var worldData = GameController.Instance?.worldData;
            var worldTime = SafeGetMemberValue(worldData, "worldTime");
            if (worldTime == null)
            {
                return "unknown-month";
            }

            var year = SafeGetMemberValue(worldTime, "year");
            var month = SafeGetMemberValue(worldTime, "month");
            return $"{SafeFormatValue(year)}-{SafeFormatValue(month)}";
        }
        catch
        {
            return "unknown-month";
        }
    }

    private static void SyncVanillaDialogMonthlyUsage(SinglePlotChoiceData choice, object? timeNeedValue, int remaining)
    {
        var playerInteractionTimeData = SafeGetMemberValue(_activeDialogHero, "playerInteractionTimeData");
        if (playerInteractionTimeData == null || timeNeedValue == null)
        {
            return;
        }

        var list = SafeGetMemberValue(playerInteractionTimeData, "playerInteractTimeList");
        if (list == null)
        {
            return;
        }

        var timeNeedName = SafeFormatValue(timeNeedValue);
        if (string.IsNullOrEmpty(timeNeedName) || string.Equals(timeNeedName, "None", StringComparison.Ordinal))
        {
            return;
        }

        if (!Enum.TryParse(timeNeedName, out PlayerInteractionTimeType parsedType))
        {
            return;
        }

        TrySetIndexedValue(list, (int)parsedType, Math.Max(0, remaining));
    }

    private static void UpdateDialogFastForwardAssist()
    {
        var plotController = PlotController.Instance;
        if (plotController == null)
        {
            _dialogFastForwardAssistOwnsSkip = false;
            return;
        }

        var shouldEnableSkip = _dialogFastForwardAssistEnabled.Value && IsDialogFastForwardCurrentlyAvailable(plotController);
        var isCurrentlySkipping = plotController.plotSkipping;
        TraceDialogFastForwardEvent(
            "AssistUpdate",
            plotController,
            $"assistEnabled={_dialogFastForwardAssistEnabled.Value}, shouldEnable={shouldEnableSkip}, ownsSkip={_dialogFastForwardAssistOwnsSkip}, isCurrentlySkipping={isCurrentlySkipping}");

        if (shouldEnableSkip)
        {
            if (!isCurrentlySkipping)
            {
                TriggerDialogFastForward(plotController, enable: true);
                _dialogFastForwardAssistOwnsSkip = true;
            }

            return;
        }

        if (_dialogFastForwardAssistOwnsSkip && isCurrentlySkipping)
        {
            TriggerDialogFastForward(plotController, enable: false);
        }

        _dialogFastForwardAssistOwnsSkip = false;
    }

    private static void TriggerDialogFastForward(PlotController plotController, bool enable)
    {
        try
        {
            var skipButton = plotController.plotSkipButton;
            var canUseButtonPath = skipButton != null && skipButton.activeInHierarchy;
            TraceDialogFastForwardEvent(
                "AssistTrigger",
                plotController,
                $"enable={enable}, canUseButtonPath={canUseButtonPath}, currentSkipping={plotController.plotSkipping}");
            if (enable && canUseButtonPath)
            {
                plotController.SkipPlotButtonClicked();
                return;
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Dialog fast-forward assist button path failed: {ex.Message}");
        }

        plotController.SetSkipPlot(enable);
    }

    private static bool IsDialogFastForwardTraceEnabled()
    {
        return _traceMode.Value && _traceDialogFastForward.Value;
    }

    private static bool IsDialogFastForwardCurrentlyAvailable(PlotController plotController)
    {
        try
        {
            var skipButton = plotController.plotSkipButton;
            return skipButton != null && skipButton.activeInHierarchy;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Dialog fast-forward assist availability check failed: {ex.Message}");
            return false;
        }
    }

    private static void ToggleDialogFastForwardAssist(string source)
    {
        _dialogFastForwardAssistEnabled.Value = !_dialogFastForwardAssistEnabled.Value;
        if (!_dialogFastForwardAssistEnabled.Value)
        {
            UpdateDialogFastForwardAssist();
        }

        TraceDialogFastForwardEvent(
            "AssistToggle",
            PlotController.Instance,
            $"source={source}, enabled={_dialogFastForwardAssistEnabled.Value}, ownsSkip={_dialogFastForwardAssistOwnsSkip}");
        LoggerInstance.LogInfo($"Dialog fast-forward assist {(_dialogFastForwardAssistEnabled.Value ? "enabled" : "disabled")} from {source}.");
        PushPlayerLog($"Mod: 快进辅助 {(_dialogFastForwardAssistEnabled.Value ? "ON" : "OFF")}");
    }

    private static void ToggleFreezeDate(string source)
    {
        _freezeDate.Value = !_freezeDate.Value;
        LoggerInstance.LogInfo($"Freeze Date {(_freezeDate.Value ? "enabled" : "disabled")} from {source} at {GetWorldDateText(includeHour: true)}.");
        PushPlayerLog($"Mod: Freeze Date {(_freezeDate.Value ? "ON" : "OFF")}");
    }

    private static void CycleOutsideBattleSpeed()
    {
        var worldData = GameController.Instance?.worldData;
        if (worldData == null)
        {
            LoggerInstance.LogWarning("Outside-battle speed hotkey ignored because world data is unavailable.");
            return;
        }

        if (IsBattleUiActive())
        {
            LoggerInstance.LogInfo("Outside-battle speed hotkey ignored because battle UI is active.");
            PushPlayerLog("Mod: Outside battle speed only works outside battle");
            return;
        }

        var current = worldData.battleTimeScale;
        var next = GetNextOutsideBattleSpeed(current);
        worldData.battleTimeScale = next;

        LoggerInstance.LogInfo($"Outside-battle speed changed from x{current:0.###} to x{next:0.###}.");
        PushPlayerLog($"Mod: Outside battle speed x{next:0.###}");
    }

    private static void GrantTeamIntelligenceMoneyTest()
    {
        if (!_relationshipFeaturesEnabled.Value || !_characterDataTestHotkeyEnabled.Value)
        {
            return;
        }

        var player = TryGetPlayerHero();
        if (player == null)
        {
            LoggerInstance.LogWarning("Team intelligence money test hotkey ignored because the player hero is unavailable.");
            PushPlayerLog("Mod测试: 当前无法找到玩家角色");
            return;
        }

        var teamMembers = new List<HeroData> { player };
        teamMembers.AddRange(GetPlayerTeamMembers(player));

        var totalIntelligence = 0;
        var contributors = 0;
        var preview = new List<string>();
        foreach (var member in teamMembers)
        {
            var intelligence = TryReadHeroAttribute(member, BaseAttriType.Inte);
            if (!intelligence.HasValue)
            {
                continue;
            }

            var roundedIntelligence = Mathf.Max(0, Mathf.RoundToInt(intelligence.Value));
            totalIntelligence += roundedIntelligence;
            contributors++;

            if (preview.Count < 6)
            {
                preview.Add($"{TryGetHeroName(member)}:{roundedIntelligence}");
            }
        }

        if (contributors <= 0 || totalIntelligence <= 0)
        {
            LoggerInstance.LogWarning("Team intelligence money test hotkey found no readable intelligence values.");
            PushPlayerLog("Mod测试: 当前队伍无法读取智慧属性");
            return;
        }

        try
        {
            _applyingLuckyMoneyBonus = true;
            player.ChangeMoney(totalIntelligence, true);
            _lastObservedPlayerMoney = TryGetHeroMoney(player);
            _lastObservedPlayerMoneyHeroId = TryGetHeroId(player) ?? int.MinValue;
        }
        finally
        {
            _applyingLuckyMoneyBonus = false;
        }

        LoggerInstance.LogInfo(
            $"Team intelligence money test granted {totalIntelligence} money from {contributors} contributors: {string.Join(", ", preview)}.");
        PushPlayerLog($"Mod测试: 队伍智慧总和 {totalIntelligence}，获得 {totalIntelligence} 文钱");
    }

    private static void ApplyViewedHeroCharacterDataTest()
    {
        if (!_relationshipFeaturesEnabled.Value || !_characterDataTestHotkeyEnabled.Value)
        {
            return;
        }

        var viewedHero = TryGetViewedHeroDetailHero();
        if (viewedHero == null)
        {
            LoggerInstance.LogWarning("Character-data test skipped because the current character-detail target could not be resolved.");
            PushPlayerLog("Mod测试: 无法识别当前人物详情目标，未修改任何人物数据");
            return;
        }

        var heroId = TryGetHeroId(viewedHero);
        var beforeValue = TryReadFame(viewedHero);
        var beforeForceLv = TryReadHeroForceLv(viewedHero);
        string? beforeForceLvText = null;
        try
        {
            beforeForceLvText = viewedHero.GetHeroForceLvDescribeSimplify();
        }
        catch
        {
        }

        if (!beforeValue.HasValue)
        {
            LoggerInstance.LogWarning($"Character-data test could not read fame for {TryGetHeroName(viewedHero)}.");
            PushPlayerLog($"Mod测试: 无法读取当前角色 {TryGetHeroName(viewedHero)} 的声望");
            return;
        }

        var reputationDelta = Random.Next(200, 601);

        try
        {
            viewedHero.ChangeFame(reputationDelta, false);
            viewedHero.CheckHeroFameForceLv();
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Character-data test failed to change fame for {TryGetHeroName(viewedHero)}: {ex.Message}");
            PushPlayerLog($"Mod测试: 修改 {TryGetHeroName(viewedHero)} 的声望失败");
            return;
        }

        var sectlessTierPromotionApplied = TryPromoteSectlessHeroForceLvFromFame(viewedHero, beforeForceLv, out _);

        try
        {
            var heroDetailController = HeroDetailController.Instance;
            if (heroDetailController != null)
            {
                heroDetailController.FreshNowHeroDetail(viewedHero, false);
            }
        }
        catch
        {
        }

        var afterValue = TryReadFame(viewedHero);
        var afterForceLv = TryReadHeroForceLv(viewedHero);
        string? afterForceLvText = null;
        try
        {
            afterForceLvText = viewedHero.GetHeroForceLvDescribeSimplify();
        }
        catch
        {
        }

        if (!afterValue.HasValue)
        {
            afterValue = beforeValue.Value + reputationDelta;
        }

        var appliedDelta = afterValue.Value - beforeValue.Value;
        var appliedDeltaText = appliedDelta >= 0f
            ? $"+{SafeFormatValue(appliedDelta)}"
            : SafeFormatValue(appliedDelta);
        var tierChanged = afterForceLv.HasValue && beforeForceLv.HasValue && afterForceLv.Value != beforeForceLv.Value;
        var tierSummary = $"tier {SafeFormatValue(beforeForceLv)} {SafeFormatValue(beforeForceLvText)} -> {SafeFormatValue(afterForceLv)} {SafeFormatValue(afterForceLvText)}";

        LoggerInstance.LogInfo(
            $"Character-data test applied to {TryGetHeroName(viewedHero)} (id={SafeFormatValue(heroId)}): " +
            $"kind=fame, before={SafeFormatValue(beforeValue.Value)}, requestedDelta={reputationDelta}, after={SafeFormatValue(afterValue.Value)}, appliedDelta={SafeFormatValue(appliedDelta)}, {tierSummary}, tierChanged={tierChanged}, sectlessPromotionApplied={sectlessTierPromotionApplied}.");
        PushPlayerLog(
            $"Mod测试: 当前查看角色 {TryGetHeroName(viewedHero)}(ID {SafeFormatValue(heroId)}) 声望 {SafeFormatValue(beforeValue.Value)} -> {SafeFormatValue(afterValue.Value)} ({appliedDeltaText})，{tierSummary}");
    }

    private static void PushPlayerLog(string text)
    {
        var delivered = false;
        var deliveredChannels = new List<string>();

        try
        {
            var infoController = InfoController.Instance;
            if (infoController != null)
            {
                infoController.AddInfo(InfoType.WorldInfo, text);
                infoController.AddInfo(InfoType.PersonalInfo, text);
                infoController.BuildInfoList();
                delivered = true;
                deliveredChannels.Add("InfoController");
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Player log via InfoController failed: {ex.Message}");
        }

        try
        {
            var gameController = GameController.Instance;
            if (gameController != null)
            {
                gameController.ShowTextOnMouse(text, 28, Color.yellow);
                delivered = true;
                deliveredChannels.Add("ShowTextOnMouse");
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Player log via ShowTextOnMouse failed: {ex.Message}");
        }

        try
        {
            var player = TryGetPlayerHero();
            if (player != null)
            {
                player.AddLog(text);
                delivered = true;
                deliveredChannels.Add("HeroData");
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Player log via HeroData failed: {ex.Message}");
        }

        try
        {
            var areaController = AreaController.Instance;
            var areaData = areaController?.areaData;
            if (areaController != null && areaData != null)
            {
                areaData.AddLog(text);
                areaData.areaInfoDirty = true;
                var areaLog = areaController.areaLog;
                if (areaLog != null)
                {
                    areaLog.text = areaData.GetRecordLog();
                }

                areaController.FreshAreaInfo(true);
                delivered = true;
                deliveredChannels.Add("AreaData");
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Player log via AreaData failed: {ex.Message}");
        }

        if (!delivered)
        {
            LoggerInstance.LogWarning($"PLAYER LOG SKIPPED: {text}");
            return;
        }

        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo($"PLAYER LOG DELIVERED via {string.Join(", ", deliveredChannels)}: {text}");
        }
    }

    private static void PushPlayerSideTabLog(string text)
    {
        var delivered = false;

        try
        {
            var infoController = InfoController.Instance;
            if (infoController != null)
            {
                infoController.AddInfoTab(
                    text,
                    TeachSkillSideTabAtlasName,
                    TeachSkillSideTabIconName,
                    TeachSkillSideTabSoundName,
                    TeachSkillSideTabSoundVolume,
                    TeachSkillSideTabDurationSeconds,
                    Color.clear);
                delivered = true;
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Player side-tab log failed: {ex.Message}");
        }

        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo($"{(delivered ? "PLAYER SIDE TAB DELIVERED" : "PLAYER SIDE TAB SKIPPED")}: {text}");
        }
    }
}
