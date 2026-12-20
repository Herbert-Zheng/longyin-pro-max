public sealed partial class LongYinProMaxPlugin
{
    private static void EnsureDailySkillInsightBaseline()
    {
        if (_dailySkillInsightBaselineReady)
        {
            return;
        }

        var currentDate = TryGetWorldDateSnapshot();
        if (currentDate == null)
        {
            return;
        }

        _lastObservedWorldDate = currentDate;
        _dailySkillInsightBaselineReady = true;

        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo($"Daily skill insight baseline initialized at {FormatDate(currentDate)}.");
        }
    }

    private static void HandleDailySkillInsightDateProgress(TimeData? beforeDate, TimeData? afterDate, string source)
    {
        if (afterDate == null)
        {
            return;
        }

        if (!_dailySkillInsightBaselineReady || _lastObservedWorldDate == null)
        {
            _lastObservedWorldDate = afterDate;
            _dailySkillInsightBaselineReady = true;
            return;
        }

        if (beforeDate != null && !AreDatesEqual(beforeDate, _lastObservedWorldDate) && !AreDatesEqual(afterDate, _lastObservedWorldDate))
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo(
                    $"Daily skill insight baseline resynced from {FormatDate(_lastObservedWorldDate)} to {FormatDate(afterDate)} because {source} started from {FormatDate(beforeDate)}.");
            }

            _lastObservedWorldDate = afterDate;
            return;
        }

        var elapsedDays = GetElapsedDayCount(_lastObservedWorldDate, afterDate);
        _lastObservedWorldDate = afterDate;
        if (elapsedDays <= 0)
        {
            return;
        }

        for (var i = 0; i < elapsedDays; i++)
        {
            TryRollDailySkillInsight(i + 1, elapsedDays, source);
        }
    }

    private static void HandleTeamAutoFavorDateProgress(TimeData? beforeDate, TimeData? afterDate, string source)
    {
        if (!_relationshipFeaturesEnabled.Value || !_teamAutoFavorEnabled.Value || beforeDate == null || afterDate == null)
        {
            return;
        }

        var elapsedDays = GetElapsedDayCount(beforeDate, afterDate);
        if (elapsedDays <= 0)
        {
            return;
        }

        TryApplyTeamAutoFavor(elapsedDays, source);
    }

    private static void TryApplyTeamAutoFavor(int elapsedDays, string source)
    {
        if (!_relationshipFeaturesEnabled.Value || !_teamAutoFavorEnabled.Value)
        {
            return;
        }

        var perDayFavor = Math.Max(0f, _teamAutoFavorPerDay.Value);
        if (elapsedDays <= 0 || perDayFavor <= 0f)
        {
            return;
        }

        var player = TryGetPlayerHero();
        if (player == null)
        {
            return;
        }

        var teammates = GetPlayerTeamMembers(player);
        if (teammates.Count == 0)
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo($"Team auto favor skipped from {source}: no current player teammates for {elapsedDays} elapsed days.");
            }

            return;
        }

        var favorToGrant = perDayFavor * elapsedDays;
        var affectedCount = 0;
        var totalApplied = 0f;
        var preview = new List<string>();

        foreach (var teammate in teammates)
        {
            var applied = TryApplyAutoFavorGain(teammate, favorToGrant);
            if (applied <= 0.001f)
            {
                continue;
            }

            affectedCount++;
            totalApplied += applied;
            if (preview.Count < 3)
            {
                preview.Add($"{TryGetHeroName(teammate)}+{SafeFormatValue(applied)}");
            }
        }

        if (affectedCount <= 0)
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo(
                    $"Team auto favor found teammates but no favor changed from {source}: days={elapsedDays}, perDay={SafeFormatValue(perDayFavor)}.");
            }

            return;
        }

        var previewText = preview.Count == 0 ? $"共{affectedCount}人" : string.Join("、", preview);
        if (affectedCount > preview.Count)
        {
            previewText += $"等{affectedCount}人";
        }

        PushPlayerLog($"【同伴情谊】：{previewText}（{elapsedDays}天）");
        LoggerInstance.LogInfo(
            $"Team auto favor applied from {source}: days={elapsedDays}, perDay={SafeFormatValue(perDayFavor)}, recipients={affectedCount}, totalApplied={SafeFormatValue(totalApplied)}.");
    }

    private static float TryApplyAutoFavorGain(HeroData teammate, float favorToGrant)
    {
        if (!_relationshipFeaturesEnabled.Value || !_teamAutoFavorEnabled.Value ||
            teammate == null || favorToGrant <= 0f)
        {
            return 0f;
        }

        var beforeFavor = TryReadFavor(teammate);
        if (!beforeFavor.HasValue)
        {
            return 0f;
        }

        var targetFavor = beforeFavor.Value + favorToGrant;
        try
        {
            var maxFavor = teammate.GetMaxFavor(targetFavor);
            if (maxFavor > 0f)
            {
                targetFavor = Mathf.Min(targetFavor, maxFavor);
            }
        }
        catch
        {
        }

        try
        {
            _applyingTeamAutoFavor = true;
            teammate.SetFavor(targetFavor, false);
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Team auto favor failed for {TryGetHeroName(teammate)}: {ex.Message}");
            return 0f;
        }
        finally
        {
            _applyingTeamAutoFavor = false;
        }

        var afterFavor = TryReadFavor(teammate);
        if (afterFavor.HasValue)
        {
            return Mathf.Max(0f, afterFavor.Value - beforeFavor.Value);
        }

        return 0f;
    }

    private static List<HeroData> GetPlayerTeamMembers(HeroData player)
    {
        var results = new List<HeroData>();
        var seenHeroIds = new HashSet<int>();
        var playerId = TryGetHeroId(player);

        void AddHero(HeroData? hero, bool listedByPlayer)
        {
            if (hero == null || IsPlayerHero(hero))
            {
                return;
            }

            if (!TryIsHeroInTeam(hero))
            {
                return;
            }

            if (!listedByPlayer && !IsCurrentPlayerTeamMate(hero, playerId))
            {
                return;
            }

            var heroId = TryGetHeroId(hero);
            if (heroId.HasValue && !seenHeroIds.Add(heroId.Value))
            {
                return;
            }

            results.Add(hero);
        }

        try
        {
            var teamMateIds = player.teamMates;
            if (teamMateIds != null)
            {
                for (var i = 0; i < teamMateIds.Count; i++)
                {
                    AddHero(GameController.Instance?.worldData?.GetHero(teamMateIds[i]), listedByPlayer: true);
                }
            }
        }
        catch
        {
        }

        try
        {
            var worldHeroes = GameController.Instance?.worldData?.Heros;
            if (worldHeroes != null)
            {
                for (var i = 0; i < worldHeroes.Count; i++)
                {
                    AddHero(worldHeroes[i], listedByPlayer: false);
                }
            }
        }
        catch
        {
        }

        return results;
    }

    private static bool IsCurrentPlayerTeamMate(HeroData hero, int? playerId)
    {
        if (hero == null || !TryIsHeroInTeam(hero))
        {
            return false;
        }

        if (TryIsHeroRecruitedByPlayer(hero))
        {
            return true;
        }

        var teamLeader = TryGetHeroTeamLeaderId(hero);
        return playerId.HasValue && teamLeader.HasValue && teamLeader.Value == playerId.Value;
    }

    private static float ResolvePositiveFloatGain(float requestedDelta, float? beforeValue, float? afterValue)
    {
        if (beforeValue.HasValue && afterValue.HasValue)
        {
            return Mathf.Max(0f, afterValue.Value - beforeValue.Value);
        }

        return Mathf.Max(0f, requestedDelta);
    }

    private static void TryApplyTeamFameShare(HeroData player, float playerFameGain)
    {
        if (!_relationshipFeaturesEnabled.Value || !_teamFameShareEnabled.Value ||
            player == null || playerFameGain <= 0.001f)
        {
            return;
        }

        var teammates = GetPlayerTeamMembers(player);
        if (teammates.Count == 0)
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo($"Team fame share skipped: no current player teammates for fame gain {SafeFormatValue(playerFameGain)}.");
            }

            return;
        }

        var shareRatio = Mathf.Clamp(_teamFameSharePercent.Value, 0f, 100f) / 100f;
        var sharePerTeammate = playerFameGain * shareRatio;
        if (sharePerTeammate <= 0.001f)
        {
            return;
        }

        var affectedCount = 0;
        var totalApplied = 0f;
        var preview = new List<string>();

        foreach (var teammate in teammates)
        {
            var applied = TryApplySharedFameGain(teammate, sharePerTeammate);
            if (applied <= 0.001f)
            {
                continue;
            }

            affectedCount++;
            totalApplied += applied;
            if (preview.Count < 3)
            {
                preview.Add($"{TryGetHeroName(teammate)}+{SafeFormatValue(applied)}");
            }
        }

        if (affectedCount <= 0)
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo(
                    $"Team fame share found teammates but no fame changed: playerGain={SafeFormatValue(playerFameGain)}, share={SafeFormatValue(sharePerTeammate)}.");
            }

            return;
        }

        var previewText = preview.Count == 0 ? $"共{affectedCount}人" : string.Join("、", preview);
        if (affectedCount > preview.Count)
        {
            previewText += $"等{affectedCount}人";
        }

        PushPlayerLog($"【同队声望】：{previewText}（主角+{SafeFormatValue(playerFameGain)}）");
        LoggerInstance.LogInfo(
            $"Team fame share applied: player={TryGetHeroName(player)}, playerGain={SafeFormatValue(playerFameGain)}, share={SafeFormatValue(sharePerTeammate)}, recipients={affectedCount}, totalApplied={SafeFormatValue(totalApplied)}.");
    }

    private static float TryApplySharedFameGain(HeroData teammate, float fameToGrant)
    {
        if (!_relationshipFeaturesEnabled.Value || !_teamFameShareEnabled.Value ||
            teammate == null || fameToGrant <= 0.001f)
        {
            return 0f;
        }

        var beforeFame = TryReadFame(teammate);
        if (!beforeFame.HasValue)
        {
            return 0f;
        }

        var beforeForceLv = TryReadHeroForceLv(teammate);
        try
        {
            _applyingTeamFameShare = true;
            if (!TryInvokeChangeFame(teammate, fameToGrant, false))
            {
                return 0f;
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Team fame share failed for {TryGetHeroName(teammate)}: {ex.Message}");
            return 0f;
        }
        finally
        {
            _applyingTeamFameShare = false;
        }

        try
        {
            teammate.CheckHeroFameForceLv();
        }
        catch
        {
        }

        TryPromoteSectlessHeroForceLvFromFame(teammate, beforeForceLv, out _);

        var afterFame = TryReadFame(teammate);
        if (afterFame.HasValue)
        {
            return Mathf.Max(0f, afterFame.Value - beforeFame.Value);
        }

        return 0f;
    }

    private static bool TryInvokeChangeFame(HeroData hero, float fameToGrant, bool showInfo)
    {
        if (hero == null || _heroChangeFameMethod == null)
        {
            return false;
        }

        var parameters = _heroChangeFameMethod.GetParameters();
        if (parameters.Length != 2)
        {
            return false;
        }

        object amount;
        var amountType = parameters[0].ParameterType;
        if (amountType == typeof(int))
        {
            var roundedAmount = Mathf.RoundToInt(fameToGrant);
            if (roundedAmount <= 0)
            {
                return false;
            }

            amount = roundedAmount;
        }
        else if (amountType == typeof(double))
        {
            amount = (double)fameToGrant;
        }
        else
        {
            amount = fameToGrant;
        }

        _heroChangeFameMethod.Invoke(hero, new[] { amount, (object)showInfo });
        return true;
    }

    private static void TryRollDailySkillInsight(int dayIndex, int totalDays, string source)
    {
        var hitChancePercent = ClampPercent(_dailySkillInsightHitChancePercent.Value);
        var expPercent = Math.Max(0f, _dailySkillInsightExpPercent.Value);
        if (hitChancePercent <= 0 || expPercent <= 0f)
        {
            return;
        }

        var player = TryGetPlayerHero();
        if (player == null)
        {
            return;
        }

        var eligibleSkills = GetDailySkillInsightCandidates(player);
        if (eligibleSkills.Count == 0)
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo($"Daily skill insight skipped on day {dayIndex}/{totalDays} from {source}: no eligible skills.");
            }

            return;
        }

        var roll = Random.Next(1, 101);
        if (roll > hitChancePercent)
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo($"Daily skill insight miss on day {dayIndex}/{totalDays} from {source}: roll {roll} > {hitChancePercent}.");
            }

            return;
        }

        if (!TryAwardDailySkillInsightExp(player, eligibleSkills, out var skillName, out var awardedExp, out var usedSkill))
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo($"Daily skill insight hit on day {dayIndex}/{totalDays} from {source}, but no candidate accepted EXP.");
            }

            return;
        }

        var skillTierText = GetSkillTierText(usedSkill);
        PushPlayerLog($"【心得涌现】：【{skillTierText}{skillName}】获得 {FormatInsightExp(awardedExp)} 经验值");
        LoggerInstance.LogInfo(
            $"Daily skill insight applied on day {dayIndex}/{totalDays} from {source}: skill={skillName}, exp={SafeFormatValue(awardedExp)}, chance={hitChancePercent}, roll={roll}.");
    }

    private static void TryRunRealtimeSkillInsight()
    {
        var intervalSeconds = Math.Max(0f, _dailySkillInsightRealtimeIntervalSeconds.Value);
        if (intervalSeconds <= 0f)
        {
            _nextRealtimeDailySkillInsightAt = -1f;
            return;
        }

        var now = Time.realtimeSinceStartup;
        if (_nextRealtimeDailySkillInsightAt < 0f)
        {
            _nextRealtimeDailySkillInsightAt = now + intervalSeconds;
            return;
        }

        if (now < _nextRealtimeDailySkillInsightAt)
        {
            return;
        }

        _nextRealtimeDailySkillInsightAt = now + intervalSeconds;
        TryTriggerRealtimeSkillInsight(intervalSeconds);
    }

    private static void TryTriggerRealtimeSkillInsight(float intervalSeconds)
    {
        var expPercent = Math.Max(0f, _dailySkillInsightExpPercent.Value);
        if (expPercent <= 0f)
        {
            return;
        }

        var player = TryGetPlayerHero();
        if (player == null)
        {
            return;
        }

        FillDailySkillInsightCandidates(player, _dailySkillInsightCandidateBuffer);
        if (_dailySkillInsightCandidateBuffer.Count == 0)
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo($"Realtime skill insight skipped: no eligible skills at interval {intervalSeconds:0.###} seconds.");
            }

            return;
        }

        if (!TryAwardDailySkillInsightExp(player, _dailySkillInsightCandidateBuffer, out var skillName, out var awardedExp, out var usedSkill))
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo($"Realtime skill insight interval {intervalSeconds:0.###} seconds fired, but no candidate accepted EXP.");
            }

            return;
        }

        var skillTierText = GetSkillTierText(usedSkill);
        PushPlayerLog($"【心得涌现】：【{skillTierText}{skillName}】获得 {FormatInsightExp(awardedExp)} 经验值");
        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo($"Realtime skill insight applied: interval={intervalSeconds:0.###}s, skill={skillName}, exp={SafeFormatValue(awardedExp)}.");
        }
    }

    private static List<KungfuSkillLvData> GetDailySkillInsightCandidates(HeroData player)
    {
        var candidates = new List<KungfuSkillLvData>();
        FillDailySkillInsightCandidates(player, candidates);
        return candidates;
    }

    private static void FillDailySkillInsightCandidates(HeroData player, List<KungfuSkillLvData> candidates)
    {
        candidates.Clear();

        try
        {
            var skills = player.kungfuSkills;
            if (skills == null)
            {
                return;
            }

            for (var i = 0; i < skills.Count; i++)
            {
                var skill = skills[i];
                if (skill == null || skill.lv >= DailySkillInsightMaxLevel)
                {
                    continue;
                }

                if (!CanGainBookExp(skill))
                {
                    continue;
                }

                candidates.Add(skill);
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to collect daily skill insight candidates: {ex.Message}");
        }
    }

    private static bool CanGainBookExp(KungfuSkillLvData skill)
    {
        try
        {
            return !skill.BookExpFull();
        }
        catch
        {
            return true;
        }
    }

    private static bool TryAwardDailySkillInsightExp(HeroData player, List<KungfuSkillLvData> candidates, out string skillName, out float awardedExp, out KungfuSkillLvData? usedSkill)
    {
        skillName = string.Empty;
        awardedExp = 0f;
        usedSkill = null;
        if (candidates.Count == 0)
        {
            return false;
        }

        var startIndex = candidates.Count == 1 ? 0 : Random.Next(candidates.Count);
        for (var offset = 0; offset < candidates.Count; offset++)
        {
            var skill = candidates[(startIndex + offset) % candidates.Count];
            var plannedExp = ResolveDailySkillInsightExp(player, skill);
            if (plannedExp <= 0f)
            {
                continue;
            }

            var beforeLevel = skill.lv;
            var beforeBookExp = skill.bookExp;

            try
            {
                _applyingDailySkillInsightExp = true;
                player.AddSkillBookExp(plannedExp, skill, false);
            }
            catch (Exception ex)
            {
                LoggerInstance.LogWarning($"Daily skill insight failed for skill {TryGetSkillName(skill)}: {ex.Message}");
                continue;
            }
            finally
            {
                _applyingDailySkillInsightExp = false;
            }

            if (skill.lv != beforeLevel || Math.Abs(skill.bookExp - beforeBookExp) > 0.001f)
            {
                skillName = TryGetSkillName(skill);
                awardedExp = plannedExp;
                usedSkill = skill;
                return true;
            }
        }

        return false;
    }

    private static float ResolveDailySkillInsightExp(HeroData player, KungfuSkillLvData skill)
    {
        var expPercent = Math.Max(0f, _dailySkillInsightExpPercent.Value);
        if (expPercent <= 0f)
        {
            return 0f;
        }

        float maxExp;
        try
        {
            maxExp = skill.SkillGetMaxExp(Math.Max(1, skill.lv));
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Could not read max EXP for skill {TryGetSkillName(skill)}: {ex.Message}");
            return 0f;
        }

        if (maxExp <= 0f)
        {
            return 0f;
        }

        var rarityMultiplier = 1f;
        if (_dailySkillInsightUseRarityScaling.Value)
        {
            rarityMultiplier = ResolveSkillRarityExpRate(player, skill);
        }

        var result = maxExp * (expPercent / 100f) * rarityMultiplier;
        return Mathf.Max(1f, result);
    }

    private static float ResolveSkillRarityExpRate(HeroData player, KungfuSkillLvData skill)
    {
        try
        {
            var skillData = skill.DataBase();
            if (skillData == null)
            {
                return 1f;
            }

            var rate = player.GetSkillRareLvExpRate(skillData.rareLv);
            return rate > 0f ? rate : 1f;
        }
        catch
        {
            return 1f;
        }
    }

    private static string GetSkillTierText(KungfuSkillLvData? skill)
    {
        if (skill == null)
        {
            return string.Empty;
        }

        try
        {
            var skillData = skill.DataBase();
            if (skillData == null)
            {
                return string.Empty;
            }

            return $"【{skillData.rareLv}阶】";
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string TryGetSkillName(KungfuSkillLvData? skill)
    {
        if (skill == null)
        {
            return "未知技能";
        }

        try
        {
            var name = skill.Name(false);
            if (!string.IsNullOrWhiteSpace(name))
            {
                return name;
            }
        }
        catch
        {
        }

        return $"技能{skill.skillID}";
    }

    private static TimeData? TryGetWorldDateSnapshot()
    {
        try
        {
            var worldTime = GameController.Instance?.worldData?.worldTime;
            if (worldTime == null)
            {
                return null;
            }

            return new TimeData(worldTime.year, worldTime.month, worldTime.day);
        }
        catch
        {
            return null;
        }
    }

    private static int GetElapsedDayCount(TimeData fromDate, TimeData toDate)
    {
        if (CompareDates(toDate, fromDate) <= 0)
        {
            return 0;
        }

        try
        {
            var delta = toDate.DeltaDay(fromDate);
            if (delta > 0)
            {
                return delta;
            }
        }
        catch
        {
        }

        return ApproximateElapsedDayCount(fromDate, toDate);
    }

    private static int ApproximateElapsedDayCount(TimeData fromDate, TimeData toDate)
    {
        var fromSerial = ApproximateDateSerial(fromDate);
        var toSerial = ApproximateDateSerial(toDate);
        return Math.Max(0, toSerial - fromSerial);
    }

    private static int ApproximateDateSerial(TimeData date)
    {
        return (date.year * 372) + (date.month * 31) + date.day;
    }

    private static int CompareDates(TimeData left, TimeData right)
    {
        var yearCompare = left.year.CompareTo(right.year);
        if (yearCompare != 0)
        {
            return yearCompare;
        }

        var monthCompare = left.month.CompareTo(right.month);
        if (monthCompare != 0)
        {
            return monthCompare;
        }

        return left.day.CompareTo(right.day);
    }

    private static bool AreDatesEqual(TimeData? left, TimeData? right)
    {
        return left != null && right != null
            && left.year == right.year
            && left.month == right.month
            && left.day == right.day;
    }

    private static string UppercaseFirst(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        if (value.Length == 1)
        {
            return value.ToUpperInvariant();
        }

        return char.ToUpperInvariant(value[0]) + value.Substring(1);
    }

    private static string FormatDate(TimeData? date)
    {
        return date == null ? "Date: unavailable" : $"Y{date.year} M{date.month} D{date.day}";
    }

    private static string FormatInsightExp(float value)
    {
        return value >= 10f || Math.Abs(value - Mathf.Round(value)) < 0.001f
            ? Mathf.RoundToInt(value).ToString()
            : value.ToString("0.###");
    }
}
