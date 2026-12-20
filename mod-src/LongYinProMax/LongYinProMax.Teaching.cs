public sealed partial class LongYinProMaxPlugin
{
    private static int ApplyTeachSkillSameSectAreaShare(HeroData sourceHero, HeroData directTarget, int skillId, float baseExp, bool useFightExp, out List<TeachSkillRecipientResult> recipientResults)
    {
        recipientResults = new List<TeachSkillRecipientResult>();
        if (!_relationshipFeaturesEnabled.Value || !_teachSkillSameSectAreaShareEnabled.Value || baseExp <= 0f)
        {
            return 0;
        }

        var candidateHeroes = GetHeroesInSameArea(sourceHero);
        if (candidateHeroes.Count == 0)
        {
            return 0;
        }

        var minPercent = ClampTeachSkillSplashPercent(_teachSkillSameSectAreaShareMinPercent.Value);
        var maxPercent = ClampTeachSkillSplashPercent(_teachSkillSameSectAreaShareMaxPercent.Value);
        if (maxPercent < minPercent)
        {
            (minPercent, maxPercent) = (maxPercent, minPercent);
        }

        var recipientCount = 0;
        foreach (var candidate in candidateHeroes)
        {
            if (candidate == null || candidate == sourceHero || candidate == directTarget)
            {
                continue;
            }

            bool sameForce;
            try
            {
                sameForce = sourceHero.SameForce(candidate);
            }
            catch
            {
                sameForce = false;
            }

            if (!sameForce)
            {
                continue;
            }

            var recipientSkill = TryFindHeroSkill(candidate, skillId);
            if (recipientSkill == null)
            {
                if (_traceMode.Value)
                {
                    LoggerInstance.LogInfo($"Teach splash candidate skipped: {TryGetHeroName(candidate)} does not know skill {skillId}.");
                }

                continue;
            }

            if (useFightExp ? !CanGainFightExp(recipientSkill) : !CanGainBookExp(recipientSkill))
            {
                if (_traceMode.Value)
                {
                    LoggerInstance.LogInfo(
                        $"Teach splash candidate skipped: {TryGetHeroName(candidate)} cannot gain more {(useFightExp ? "fight" : "book")} EXP for {TryGetSkillName(recipientSkill)}.");
                }

                continue;
            }

            var sharePercent = Random.Next(minPercent, maxPercent + 1);
            var sharedExp = baseExp * (sharePercent / 100f);
            if (sharedExp <= 0f)
            {
                continue;
            }

            try
            {
                if (useFightExp)
                {
                    candidate.AddSkillFightExp(sharedExp, recipientSkill, false);
                }
                else
                {
                    candidate.AddSkillBookExp(sharedExp, recipientSkill, false);
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.LogWarning(
                    $"Teach splash failed for {TryGetHeroName(candidate)} on skill {TryGetSkillName(recipientSkill)}: {ex.Message}");
                continue;
            }

            recipientCount++;
            recipientResults.Add(new TeachSkillRecipientResult
            {
                HeroName = TryGetHeroName(candidate),
                SkillName = TryGetSkillName(recipientSkill),
                Exp = sharedExp,
                Percent = sharePercent
            });
        }

        return recipientCount;
    }

    private static void PublishTeachSkillRecipientSideTabs(List<TeachSkillRecipientResult> recipientResults, bool useFightExp)
    {
        if (recipientResults.Count == 0)
        {
            return;
        }

        foreach (var result in recipientResults)
        {
            PushPlayerSideTabLog(BuildTeachSkillRecipientSideTabText(result, useFightExp));
        }
    }

    private static string BuildTeachSkillRecipientSideTabText(TeachSkillRecipientResult result, bool useFightExp)
    {
        var expLabel = useFightExp ? "实战经验" : "理论经验";
        return $"<color=#78BE00>{result.HeroName}</color><color=#8C8C8C>{result.SkillName}</color><color=#00B400>{expLabel}+{FormatTeachSkillExp(result.Exp)}</color>({result.Percent}%)";
    }

    private static string FormatTeachSkillRecipientSummary(TeachSkillRecipientResult result)
    {
        return $"{result.HeroName}:{SafeFormatValue(result.Exp)}({result.Percent}%)";
    }

    private static string FormatTeachSkillExp(float exp)
    {
        return Math.Abs(exp - Mathf.Round(exp)) <= 0.001f
            ? Mathf.RoundToInt(exp).ToString()
            : exp.ToString("0.##");
    }

    private static List<HeroData> GetHeroesInSameArea(HeroData sourceHero)
    {
        var results = new List<HeroData>();
        var seenHeroIds = new HashSet<int>();

        void AddHero(HeroData? hero)
        {
            if (hero == null)
            {
                return;
            }

            var heroId = TryGetHeroId(hero);
            if (!heroId.HasValue)
            {
                results.Add(hero);
                return;
            }

            if (seenHeroIds.Add(heroId.Value))
            {
                results.Add(hero);
            }
        }

        try
        {
            var area = sourceHero.GetArea();
            if (area != null)
            {
                var insideHeros = area.insideHeros;
                if (insideHeros != null)
                {
                    for (var i = 0; i < insideHeros.Count; i++)
                    {
                        AddHero(GameController.Instance?.worldData?.GetHero(insideHeros[i]));
                    }
                }
            }
        }
        catch
        {
        }

        if (results.Count > 0)
        {
            return results;
        }

        var sourceAreaId = TryGetHeroAreaId(sourceHero);
        if (!sourceAreaId.HasValue)
        {
            return results;
        }

        try
        {
            var worldHeroes = GameController.Instance?.worldData?.Heros;
            if (worldHeroes != null)
            {
                for (var i = 0; i < worldHeroes.Count; i++)
                {
                    var hero = worldHeroes[i];
                    if (hero != null && TryGetHeroAreaId(hero) == sourceAreaId)
                    {
                        AddHero(hero);
                    }
                }
            }
        }
        catch
        {
        }

        return results;
    }

    private static KungfuSkillLvData? TryFindHeroSkill(HeroData? hero, int skillId)
    {
        if (hero == null)
        {
            return null;
        }

        try
        {
            return hero.FindSkill(skillId);
        }
        catch
        {
            return null;
        }
    }

    private static int ClampTeachSkillSplashPercent(int value)
    {
        return Mathf.Clamp(value, TeachSkillSplashMinPercentFloor, TeachSkillSplashMaxPercentCeiling);
    }

    private static float ResolveSkillExpProgress(KungfuSkillLvData? skill, bool useFightExp)
    {
        if (skill == null)
        {
            return 0f;
        }

        int level;
        try
        {
            level = Math.Max(1, skill.lv);
        }
        catch
        {
            level = 1;
        }

        var progress = 0f;
        for (var currentLevel = 1; currentLevel < level; currentLevel++)
        {
            progress += TryGetSkillLevelMaxExp(skill, currentLevel);
        }

        try
        {
            progress += Mathf.Max(0f, useFightExp ? skill.fightExp : skill.bookExp);
        }
        catch
        {
        }

        return progress;
    }

    private static float TryGetSkillLevelMaxExp(KungfuSkillLvData skill, int level)
    {
        try
        {
            return Mathf.Max(0f, skill.SkillGetMaxExp(Math.Max(1, level)));
        }
        catch
        {
            return 0f;
        }
    }

    private static bool CanGainFightExp(KungfuSkillLvData skill)
    {
        try
        {
            return !skill.FightExpFull();
        }
        catch
        {
            return true;
        }
    }

    private static void ManageTeachSkillPrefix(HeroData sourceHero, HeroData targetHero, int skillID, float rate, bool showInfo, out TeachSkillSplashState __state)
    {
        __state = new TeachSkillSplashState();

        if (!_relationshipFeaturesEnabled.Value || !_teachSkillSameSectAreaShareEnabled.Value)
        {
            return;
        }

        if (!IsPlayerHero(sourceHero))
        {
            return;
        }

        if (sourceHero == null || targetHero == null)
        {
            return;
        }

        var sourceForceId = ResolveHeroForceId(sourceHero);
        if (sourceForceId <= 0)
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo($"Teach splash skipped: source hero {TryGetHeroName(sourceHero)} is not in a sect.");
            }

            return;
        }

        bool sameForce;
        try
        {
            sameForce = sourceHero.SameForce(targetHero);
        }
        catch
        {
            sameForce = false;
        }

        if (!sameForce)
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo(
                    $"Teach splash skipped: target {TryGetHeroName(targetHero)} is not in the same sect as {TryGetHeroName(sourceHero)}.");
            }

            return;
        }

        var targetSkill = TryFindHeroSkill(targetHero, skillID);
        if (targetSkill == null)
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo(
                    $"Teach splash skipped: target {TryGetHeroName(targetHero)} does not already know skill {skillID}.");
            }

            return;
        }

        __state = new TeachSkillSplashState
        {
            IsEligible = true,
            SourceHero = sourceHero,
            TargetHero = targetHero,
            SkillId = skillID,
            SkillName = TryGetSkillName(targetSkill),
            TargetBookProgressBefore = ResolveSkillExpProgress(targetSkill, useFightExp: false),
            TargetFightProgressBefore = ResolveSkillExpProgress(targetSkill, useFightExp: true)
        };

        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo(
                $"Teach splash trace enter: source={TryGetHeroName(sourceHero)}, target={TryGetHeroName(targetHero)}, " +
                $"skill={__state.SkillName}/{skillID}, rate={SafeFormatValue(rate)}, showInfo={showInfo}, area={TryGetAreaName(sourceHero)}.");
        }
    }

    private static void ManageTeachSkillPostfix(HeroData sourceHero, HeroData targetHero, int skillID, float rate, bool showInfo, TeachSkillSplashState __state)
    {
        if (!_relationshipFeaturesEnabled.Value || !_teachSkillSameSectAreaShareEnabled.Value ||
            !__state.IsEligible || __state.SourceHero == null || __state.TargetHero == null)
        {
            return;
        }

        var targetSkill = TryFindHeroSkill(__state.TargetHero, __state.SkillId);
        if (targetSkill == null)
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo(
                    $"Teach splash skipped after teach: target {TryGetHeroName(__state.TargetHero)} no longer has skill {__state.SkillId}.");
            }

            return;
        }

        var bookDelta = ResolveSkillExpProgress(targetSkill, useFightExp: false) - __state.TargetBookProgressBefore;
        var fightDelta = ResolveSkillExpProgress(targetSkill, useFightExp: true) - __state.TargetFightProgressBefore;
        var useFightExp = fightDelta > bookDelta;
        var baseExp = Mathf.Max(bookDelta, fightDelta);
        if (baseExp <= 0.001f)
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo(
                    $"Teach splash skipped: target {TryGetHeroName(__state.TargetHero)} gained no tracked EXP for {__state.SkillName}/{__state.SkillId}.");
            }

            return;
        }

        var recipients = ApplyTeachSkillSameSectAreaShare(__state.SourceHero, __state.TargetHero, __state.SkillId, baseExp, useFightExp, out var recipientResults);
        if (recipients <= 0)
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo(
                    $"Teach splash found no extra recipients: source={TryGetHeroName(__state.SourceHero)}, target={TryGetHeroName(__state.TargetHero)}, " +
                    $"skill={__state.SkillName}/{__state.SkillId}, baseExp={SafeFormatValue(baseExp)}, area={TryGetAreaName(__state.SourceHero)}.");
            }

            return;
        }

        PublishTeachSkillRecipientSideTabs(recipientResults, useFightExp);

        LoggerInstance.LogInfo(
            $"Teach splash applied: source={TryGetHeroName(__state.SourceHero)}, target={TryGetHeroName(__state.TargetHero)}, " +
            $"skill={__state.SkillName}/{__state.SkillId}, baseExp={SafeFormatValue(baseExp)}, expType={(useFightExp ? "fight" : "book")}, " +
            $"recipients={recipients}, area={TryGetAreaName(__state.SourceHero)}, detail=[{string.Join(", ", recipientResults.ConvertAll(FormatTeachSkillRecipientSummary))}].");
    }
}
