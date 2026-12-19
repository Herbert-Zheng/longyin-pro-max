public sealed partial class LongYinProMaxPlugin
{
    private static bool ReadBookTracePrefix(MethodBase __originalMethod, object[] __args)
    {
        if (IsReadBookCountdownStartMethod(__originalMethod))
        {
            ArmReadBookCountdownOverride(DescribeMethod(__originalMethod));
        }

        return true;
    }

    private static void ArmReadBookCountdownOverride(string source)
    {
        _readBookCountdownOverrideArmed = true;
        _readBookCountdownStartDate = TryGetWorldDateSnapshot();
    }

    private static void ReadBookFinishPostfix()
    {
        _readBookCountdownOverrideArmed = false;
        _readBookCountdownStartDate = null;
    }

    private static bool IsReadBookCountdownStartMethod(MethodBase originalMethod)
    {
        return string.Equals(originalMethod.Name, nameof(ReadBookController.StartReadBook), StringComparison.Ordinal) ||
            string.Equals(originalMethod.Name, nameof(ReadBookController.SureStartReadBook), StringComparison.Ordinal) ||
            string.Equals(originalMethod.Name, nameof(ReadBookController.RealStartReadBook), StringComparison.Ordinal) ||
            string.Equals(originalMethod.Name, nameof(PlotController.RealStartReadBook), StringComparison.Ordinal);
    }

    private static void TryForceReadBookCountdown(MailData mailData, string? mailTitle, string? mailText, string source)
    {
        if (!_readBookCountdownOverrideArmed)
        {
            return;
        }

        var startDate = _readBookCountdownStartDate ?? TryGetWorldDateSnapshot();
        if (startDate == null)
        {
            return;
        }

        var targetDate = TryBuildDateFromDelta(startDate, 1);
        if (targetDate == null)
        {
            return;
        }

        var originalDate = mailData.mailTime;
        mailData.mailTime = targetDate;
        _readBookCountdownOverrideArmed = false;
        _readBookCountdownStartDate = null;
    }

    private static void ReadBookUpdatePostfix(ReadBookController __instance)
    {
        if (__instance == null)
        {
            return;
        }

        TraceReadBookState(__instance, "Update");
    }

    private static void TraceReadBookState(ReadBookController __instance, string source)
    {
    }

    private static void FinishStudySkillPostfix(float expNum)
    {
        if (!_studySkillTimeScalingActive)
        {
            return;
        }

        _studySkillTaskScalingActive = false;
        _studySkillTaskStartDate = null;
        _studySkillTimeScalingActive = false;
        _studySkillInjectingExtraDay = false;
        _studySkillUnitDayBudget = 0f;
        _studySkillExtraDayCarry = 0f;
    }

    private static void GetAutoPracticeCostPostfix(ref int __result)
    {
        ScaleStudySkillCostResult(ref __result, "Martial-skill transcription auto practice cost");
    }

    private static void StudyMoneyCostPostfix(ref int __result)
    {
        ScaleStudySkillCostResult(ref __result, "Martial-skill transcription money cost");
    }

    private static void StudyDayCostPostfix(ref int __result)
    {
        ScaleStudySkillCostResult(ref __result, "Martial-skill transcription day cost");
    }

    private static bool StudySkillTracePrefix(MethodBase __originalMethod, object[] __args)
    {
        if (IsStudyTaskCreationMethod(__originalMethod))
        {
            BeginStudyTaskScaling(DescribeMethod(__originalMethod));
        }

        return true;
    }

    private static bool IsStudyTaskCreationMethod(MethodBase originalMethod)
    {
        return string.Equals(originalMethod.Name, "PlayerStudySkill", StringComparison.Ordinal) ||
            string.Equals(originalMethod.Name, "StartStudySkill", StringComparison.Ordinal) ||
            string.Equals(originalMethod.Name, "StartStudyFightSkill", StringComparison.Ordinal) ||
            string.Equals(originalMethod.Name, "StartStudyDodgeSkill", StringComparison.Ordinal) ||
            string.Equals(originalMethod.Name, "StartStudyInternalSkill", StringComparison.Ordinal) ||
            string.Equals(originalMethod.Name, "StartStudyUniqueSkill", StringComparison.Ordinal);
    }

    private static void BeginStudyTaskScaling(string source)
    {
        if (_studySkillTaskScalingActive)
        {
            return;
        }

        _studySkillTaskScalingActive = true;
        _studySkillTaskStartDate = TryGetWorldDateSnapshot();
    }

    private static void GetNewMailPostfix(MailData? targetMail, HeroData sourceHero)
    {
        if (targetMail == null)
        {
            return;
        }

        var mailTitle = SafeProperty(targetMail, "mailTitle") as string;
        var mailText = SafeProperty(targetMail, "mailText") as string;
        TryForceReadBookCountdown(targetMail, mailTitle, mailText, "GameController.GetNewMail");
    }

    private static TimeData? TryBuildDateFromDelta(TimeData startDate, int deltaDays)
    {
        if (deltaDays <= 0)
        {
            return new TimeData(startDate.year, startDate.month, startDate.day);
        }

        var monthLengths = new[] { 30, 31, 29, 28 };
        foreach (var monthLength in monthLengths)
        {
            var year = startDate.year;
            var month = startDate.month;
            var day = startDate.day + deltaDays;

            while (day > monthLength)
            {
                day -= monthLength;
                month++;
                if (month > 12)
                {
                    month = 1;
                    year++;
                }
            }

            try
            {
                var candidate = new TimeData(year, month, day);
                if (GetElapsedDayCount(startDate, candidate) == deltaDays)
                {
                    return candidate;
                }
            }
            catch
            {
            }
        }

        return null;
    }

    private static void StudySkillGetTimeNeedPostfix(MethodBase __originalMethod, object[] __args, object __result)
    {
        TraceStudySkillResult("GetTimeNeed", __originalMethod, __args, __result);
    }

    private static void StudySkillTimePostfix(MethodBase __originalMethod, object[] __args, object __result)
    {
        TraceStudySkillResult("StudySkillTime", __originalMethod, __args, __result);
    }

    private static void BuildingStudySkillCostRatePostfix(MethodBase __originalMethod, object[] __args, object __result)
    {
        TraceStudySkillResult("BuildingStudySkillCostRate", __originalMethod, __args, __result);
    }

    private static void TraceStudySkillResult(string label, MethodBase __originalMethod, object[] __args, object __result)
    {
    }

    private static void ScaleStudySkillCostResult(ref int __result, string traceLabel)
    {
    }

    private static void BattleChangeSkillFightExpPrefix(HeroData __instance, ref float num, KungfuSkillLvData targetSkill, bool showInfo)
    {
        var originalExp = num;
        var multiplier = Mathf.Max(1, _battleSkillExpMultiplier.Value);
        if (multiplier <= 1 || num <= 0f)
        {
            if (_traceMode.Value && _traceBattleSkillExp.Value && originalExp > 0f)
            {
                LoggerInstance.LogInfo(
                    $"Battle skill EXP trace: hero={TryGetHeroName(__instance)}, skill={TryGetSkillName(targetSkill)}, " +
                    $"baseExp={SafeFormatValue(originalExp)}, finalExp={SafeFormatValue(originalExp)}, multiplier=x{multiplier}, showInfo={showInfo}.");
            }
            return;
        }

        num *= multiplier;

        if (_traceMode.Value && _traceBattleSkillExp.Value)
        {
            LoggerInstance.LogInfo(
                $"Battle skill EXP trace: hero={TryGetHeroName(__instance)}, skill={TryGetSkillName(targetSkill)}, " +
                $"baseExp={SafeFormatValue(originalExp)}, finalExp={SafeFormatValue(num)}, multiplier=x{multiplier}, showInfo={showInfo}.");
        }
    }

    private static bool TryApplyStudySkillTimeScaling(MethodBase originalMethod, object[] args, out bool skipOriginalCall)
    {
        skipOriginalCall = false;
        return false;
    }

    private static bool TryApplyStudyHourScaling(MethodBase originalMethod, object[] args)
    {
        return false;
    }

    private static bool IsStudyDayChangeMethod(MethodBase originalMethod)
    {
        return string.Equals(originalMethod.Name, nameof(GameController.ChangeDay), StringComparison.Ordinal) ||
            string.Equals(originalMethod.Name, nameof(GameController.ChangeDayDirect), StringComparison.Ordinal);
    }

    private static void ResetStudySkillTimeScalingState(string source)
    {
        if (!_studySkillTimeScalingActive && Math.Abs(_studySkillUnitDayBudget) < 0.001f && Math.Abs(_studySkillExtraDayCarry) < 0.001f)
        {
            return;
        }

        _studySkillTimeScalingActive = false;
        _studySkillInjectingExtraDay = false;
        _studySkillUnitDayBudget = 0f;
        _studySkillExtraDayCarry = 0f;
    }
}
