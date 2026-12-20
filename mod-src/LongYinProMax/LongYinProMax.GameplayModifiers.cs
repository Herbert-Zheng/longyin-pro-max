public sealed partial class LongYinProMaxPlugin
{
    private static void DebateChangePatientPrefix(bool isPlayer, ref float num)
    {
        if (num >= 0f)
        {
            return;
        }

        var multiplier = Mathf.Max(0f, isPlayer
            ? _debatePlayerDamageTakenMultiplier.Value
            : _debateEnemyDamageTakenMultiplier.Value);
        if (Math.Abs(multiplier - 1f) < 0.001f)
        {
            return;
        }

        var original = num;
        num *= multiplier;

        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo(
                $"Debate damage scaled for {(isPlayer ? "player" : "enemy")}: {SafeFormatValue(original)} -> {SafeFormatValue(num)} with x{FormatConfigFloat(multiplier)}.");
        }
    }

    private static void DrinkShowUiPostfix(DrinkUIController __instance)
    {
        ResetDrinkTracking(__instance);
    }

    private static void DrinkHideUiPostfix(DrinkUIController __instance)
    {
        ResetDrinkTracking(null);
    }

    private static void DrinkGetCostPostfix(DrinkUIController __instance, float fillAmount, ref float __result)
    {
        if (__result >= 0f)
        {
            UpdateDrinkTracking(__instance);
            return;
        }

        var targetIsPlayer = ResolveDrinkCostTargetIsPlayer(__instance, fillAmount);
        var multiplier = ResolveDrinkPowerCostMultiplier(targetIsPlayer);
        UpdateDrinkTracking(__instance);

        if (Math.Abs(multiplier - 1f) < 0.001f)
        {
            return;
        }

        var original = __result;
        __result *= multiplier;

        if (_traceMode.Value)
        {
            var targetLabel = targetIsPlayer.HasValue
                ? (targetIsPlayer.Value ? "player" : "enemy")
                : "unknown";
            LoggerInstance.LogInfo(
                $"Drink Qi cost scaled for {targetLabel}: {SafeFormatValue(original)} -> {SafeFormatValue(__result)} with x{FormatConfigFloat(multiplier)} at fill {SafeFormatValue(fillAmount)}.");
        }
    }

    private static void SetAttriPresetPostfix(StartMenuController __instance, int presetID)
    {
        ApplyCharacterCreationPointMultiplier(__instance, $"preset {presetID}");
    }

    private static void ResetPlayerAttriPostfix(StartMenuController __instance)
    {
        ApplyCharacterCreationPointMultiplier(__instance, "reset");
    }

    private static void BattleTimeScaleButtonClickedPostfix()
    {
        var multiplier = Math.Max(1, _battleSpeedMultiplier.Value);
        if (multiplier <= 1)
        {
            return;
        }

        var worldData = GameController.Instance?.worldData;
        if (worldData == null)
        {
            return;
        }

        var selectedSpeed = worldData.battleTimeScale;
        var adjustedSpeed = Mathf.Max(1f, selectedSpeed * multiplier);
        if (Math.Abs(adjustedSpeed - selectedSpeed) < 0.01f)
        {
            return;
        }

        worldData.battleTimeScale = adjustedSpeed;
        RememberPreferredBattleTimeScale(adjustedSpeed, "BattleTimeScaleButtonClicked");
        LoggerInstance.LogInfo($"Battle speed adjusted from x{selectedSpeed:0.###} to x{adjustedSpeed:0.###} using multiplier x{multiplier}.");
    }

    private static void HorseStartSprintPostfix(HorseData __instance)
    {
        if (!IsPlayerHorse(__instance))
        {
            return;
        }

        var durationMultiplier = Math.Max(0.01f, _horseTurboDurationMultiplier.Value);
        var cooldownMultiplier = Math.Max(0.01f, _horseTurboCooldownMultiplier.Value);
        var originalDuration = __instance.sprintTimeLeft;
        var originalCooldown = __instance.sprintTimeCd;
        var changed = false;

        if (Math.Abs(durationMultiplier - 1f) > 0.001f && originalDuration > 0f)
        {
            __instance.sprintTimeLeft = Mathf.Max(0f, originalDuration * durationMultiplier);
            changed = true;
        }

        if (Math.Abs(cooldownMultiplier - 1f) > 0.001f && originalCooldown > 0f)
        {
            __instance.sprintTimeCd = Mathf.Max(0f, originalCooldown * cooldownMultiplier);
            changed = true;
        }

        if (!changed)
        {
            return;
        }

        LoggerInstance.LogInfo(
            $"Horse turbo adjusted: duration {originalDuration:0.###}->{__instance.sprintTimeLeft:0.###}, " +
            $"cooldown {originalCooldown:0.###}->{__instance.sprintTimeCd:0.###}, " +
            $"base x{FormatConfigFloat(_horseBaseSpeedMultiplier.Value)}, turbo x{FormatConfigFloat(_horseTurboSpeedMultiplier.Value)}.");

        KeepPlayerHorseTurboReady("StartSprint");
    }

    private static void GetHorseTravelSpeedPostfix(HeroData __instance, ref float __result)
    {
        if (!IsPlayerHero(__instance))
        {
            return;
        }

        __result = ApplyHorseTravelMultiplier(__instance, __result, IsHorseTurboActive(TryGetPlayerHorse()));
    }

    private static void GetHorseTravelSpeedWithFlagsPostfix(HeroData __instance, bool havePower, bool isSprint, ref float __result)
    {
        if (!IsPlayerHero(__instance))
        {
            return;
        }

        __result = ApplyHorseTravelMultiplier(__instance, __result, ResolveHorseTurboTravelState(havePower, isSprint));
    }

    private static void RefreshHorseStatePostfix(HeroData __instance)
    {
        if (!IsPlayerHero(__instance))
        {
            return;
        }

        KeepPlayerHorseTurboReady("RefreshHorseState");
    }

    private static bool CalendarChangePrefix(MethodBase __originalMethod, object[] __args, out CalendarChangeState __state)
    {
        __state = new CalendarChangeState
        {
            BeforeText = GetWorldDateText(includeHour: true),
            BeforeDate = TryGetWorldDateSnapshot()
        };

        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo($"TRACE DATE ENTER {DescribeMethod(__originalMethod)} dateBefore={__state.BeforeText} args={DescribeArgs(__args)}");
        }

        if (_freezeDate.Value)
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo($"Freeze Date blocked {DescribeMethod(__originalMethod)} at {__state.BeforeText}.");
            }

            return false;
        }

        if (TryApplyStudySkillTimeScaling(__originalMethod, __args, out var skipOriginalCall))
        {
            if (skipOriginalCall)
            {
                return false;
            }
        }

        return true;
    }

    private static void CalendarChangePostfix(MethodBase __originalMethod, object[] __args, CalendarChangeState __state)
    {
        var afterText = GetWorldDateText(includeHour: true);
        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo($"TRACE DATE EXIT  {DescribeMethod(__originalMethod)} dateBefore={__state.BeforeText} dateAfter={afterText}");
        }

        HandleDailySkillInsightDateProgress(__state.BeforeDate, TryGetWorldDateSnapshot(), DescribeMethod(__originalMethod));
        HandleTeamAutoFavorDateProgress(__state.BeforeDate, TryGetWorldDateSnapshot(), DescribeMethod(__originalMethod));

    }

    private static bool HourChangePrefix(MethodBase __originalMethod, object[] __args, out string __state)
    {
        __state = GetWorldDateText(includeHour: true);

        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo($"TRACE TIME ENTER {DescribeMethod(__originalMethod)} dateBefore={__state} args={DescribeArgs(__args)}");
        }

        TryApplyStudyHourScaling(__originalMethod, __args);

        return true;
    }

    private static void HourChangePostfix(MethodBase __originalMethod, object[] __args, string __state)
    {
        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo($"TRACE TIME EXIT  {DescribeMethod(__originalMethod)} dateBefore={__state} dateAfter={GetWorldDateText(includeHour: true)}");
        }
    }

    private static bool ResolveHorseTurboTravelState(bool havePower, bool isSprint)
    {
        if (isSprint)
        {
            return havePower || _lockHorseTurboStamina.Value;
        }

        return _lockHorseTurboStamina.Value && IsHorseTurboActive(TryGetPlayerHorse());
    }

    private static float ApplyHorseTravelMultiplier(HeroData hero, float speed, bool turboActive)
    {
        if (speed <= 0f)
        {
            return speed;
        }

        var multiplier = Math.Max(0.01f, _horseBaseSpeedMultiplier.Value);
        if (turboActive)
        {
            multiplier *= Math.Max(0.01f, _horseTurboSpeedMultiplier.Value);
        }

        return speed * multiplier;
    }

    private static void ResetDrinkTracking(DrinkUIController? controller)
    {
        _lastDrinkControllerInstanceId = controller == null ? 0 : controller.GetInstanceID();
        _lastDrinkPlayerFillAmount = TryReadFloatMember(controller, DrinkPlayerFillAmountMemberNames) ?? float.NaN;
        _lastDrinkEnemyFillAmount = TryReadFloatMember(controller, DrinkEnemyFillAmountMemberNames) ?? float.NaN;
        _lastResolvedDrinkTargetIsPlayer = null;
    }

    private static void UpdateDrinkTracking(DrinkUIController? controller)
    {
        if (controller == null)
        {
            return;
        }

        EnsureDrinkTracking(controller);
        _lastDrinkPlayerFillAmount = TryReadFloatMember(controller, DrinkPlayerFillAmountMemberNames) ?? float.NaN;
        _lastDrinkEnemyFillAmount = TryReadFloatMember(controller, DrinkEnemyFillAmountMemberNames) ?? float.NaN;
    }

    private static bool? ResolveDrinkCostTargetIsPlayer(DrinkUIController? controller, float fillAmount)
    {
        if (controller == null)
        {
            return _lastResolvedDrinkTargetIsPlayer;
        }

        EnsureDrinkTracking(controller);

        var playerFillAmount = TryReadFloatMember(controller, DrinkPlayerFillAmountMemberNames);
        var enemyFillAmount = TryReadFloatMember(controller, DrinkEnemyFillAmountMemberNames);
        bool? resolved = null;

        var playerMatch = playerFillAmount.HasValue && Math.Abs(playerFillAmount.Value - fillAmount) <= DrinkFillMatchTolerance;
        var enemyMatch = enemyFillAmount.HasValue && Math.Abs(enemyFillAmount.Value - fillAmount) <= DrinkFillMatchTolerance;
        if (playerMatch ^ enemyMatch)
        {
            resolved = playerMatch;
        }

        if (!resolved.HasValue)
        {
            var playerDelta = playerFillAmount.HasValue && !float.IsNaN(_lastDrinkPlayerFillAmount)
                ? Math.Abs(playerFillAmount.Value - _lastDrinkPlayerFillAmount)
                : 0f;
            var enemyDelta = enemyFillAmount.HasValue && !float.IsNaN(_lastDrinkEnemyFillAmount)
                ? Math.Abs(enemyFillAmount.Value - _lastDrinkEnemyFillAmount)
                : 0f;

            var playerChanged = playerDelta > DrinkFillDeltaTolerance;
            var enemyChanged = enemyDelta > DrinkFillDeltaTolerance;
            if (playerChanged ^ enemyChanged)
            {
                resolved = playerChanged;
            }
            else if (playerChanged && enemyChanged)
            {
                resolved = playerDelta >= enemyDelta;
            }
        }

        if (!resolved.HasValue && playerFillAmount.HasValue && enemyFillAmount.HasValue)
        {
            var playerDiff = Math.Abs(playerFillAmount.Value - fillAmount);
            var enemyDiff = Math.Abs(enemyFillAmount.Value - fillAmount);
            if (playerDiff + DrinkFillMatchTolerance < enemyDiff)
            {
                resolved = true;
            }
            else if (enemyDiff + DrinkFillMatchTolerance < playerDiff)
            {
                resolved = false;
            }
        }

        if (resolved.HasValue)
        {
            _lastResolvedDrinkTargetIsPlayer = resolved;
        }

        return resolved ?? _lastResolvedDrinkTargetIsPlayer;
    }

    private static void EnsureDrinkTracking(DrinkUIController controller)
    {
        var instanceId = controller.GetInstanceID();
        if (_lastDrinkControllerInstanceId == instanceId)
        {
            return;
        }

        ResetDrinkTracking(controller);
    }

    private static void CaptureOrRestorePreferredBattleTimeScale(string source)
    {
        var worldData = GameController.Instance?.worldData;
        if (worldData == null)
        {
            return;
        }

        var current = Mathf.Max(0.01f, worldData.battleTimeScale);
        if (!_preferredBattleTimeScaleCaptured)
        {
            RememberPreferredBattleTimeScale(current, $"{source}-initial");
            return;
        }

        if (Math.Abs(current - _preferredBattleTimeScale) < 0.01f)
        {
            return;
        }

        worldData.battleTimeScale = _preferredBattleTimeScale;
        LoggerInstance.LogInfo(
            $"Battle speed restored from x{current:0.###} to x{_preferredBattleTimeScale:0.###} at {source}.");
    }

    private static void RememberPreferredBattleTimeScale(float speed, string source)
    {
        var normalized = Mathf.Max(0.01f, speed);
        var changed = !_preferredBattleTimeScaleCaptured || Math.Abs(_preferredBattleTimeScale - normalized) >= 0.01f;
        _preferredBattleTimeScale = normalized;
        _preferredBattleTimeScaleCaptured = true;

        if (changed)
        {
            LoggerInstance.LogInfo($"Battle speed preference captured at x{normalized:0.###} from {source}.");
        }
    }

    private static float ResolveDrinkPowerCostMultiplier(bool? targetIsPlayer)
    {
        if (!targetIsPlayer.HasValue)
        {
            var sharedMultiplier = Mathf.Max(0f, _drinkPlayerPowerCostMultiplier.Value);
            return Math.Abs(sharedMultiplier - Mathf.Max(0f, _drinkEnemyPowerCostMultiplier.Value)) < 0.001f
                ? sharedMultiplier
                : 1f;
        }

        return Mathf.Max(0f, targetIsPlayer.Value
            ? _drinkPlayerPowerCostMultiplier.Value
            : _drinkEnemyPowerCostMultiplier.Value);
    }

    private static float GetNextOutsideBattleSpeed(float current)
    {
        for (var i = 0; i < OutsideBattleSpeedCycle.Length; i++)
        {
            if (Math.Abs(current - OutsideBattleSpeedCycle[i]) < 0.01f)
            {
                return OutsideBattleSpeedCycle[(i + 1) % OutsideBattleSpeedCycle.Length];
            }
        }

        return OutsideBattleSpeedCycle[0];
    }

    private static bool IsBattleUiActive()
    {
        try
        {
            var battleUi = BattleController.Instance?.battleTimeUI;
            return battleUi != null && battleUi.activeInHierarchy;
        }
        catch
        {
            return false;
        }
    }

    private static void ApplyCharacterCreationPointMultiplier(StartMenuController? controller, string source)
    {
        var multiplier = Math.Max(1, _creationPointMultiplier.Value);
        if (controller == null || multiplier <= 1)
        {
            return;
        }

        var attri = controller.leftAttriPoint;
        var fight = controller.leftFightSkillPoint;
        var living = controller.leftLivingSkillPoint;

        controller.leftAttriPoint = attri * multiplier;
        controller.leftFightSkillPoint = fight * multiplier;
        controller.leftLivingSkillPoint = living * multiplier;

        LoggerInstance.LogInfo(
            $"Character creation points multiplied x{multiplier} from {source}: " +
            $"Attri {attri}->{controller.leftAttriPoint}, " +
            $"Fight {fight}->{controller.leftFightSkillPoint}, " +
            $"Living {living}->{controller.leftLivingSkillPoint}.");
    }
}
