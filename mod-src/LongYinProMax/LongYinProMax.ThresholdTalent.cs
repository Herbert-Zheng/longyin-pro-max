public sealed partial class LongYinProMaxPlugin
{
    private static void TryEvaluateThresholdTalent()
    {
        if (Time.realtimeSinceStartup < _nextThresholdTalentEvaluationAt)
        {
            return;
        }

        _nextThresholdTalentEvaluationAt = Time.realtimeSinceStartup + ThresholdTalentEvaluationIntervalSeconds;

        var player = TryGetPlayerHero();
        if (player == null)
        {
            return;
        }

        if (!IsThresholdTalentFeatureActive())
        {
            _thresholdTalentTagName = GetConfiguredThresholdTalentName();
            _thresholdTalentTagId = -1;
            RemoveLegacyThresholdTalentInstances(player);
            RemoveThresholdTalent(player, "legacy-test-disabled");
            return;
        }

        if (!EnsureThresholdTalentRegistered("GameController.Update"))
        {
            return;
        }

        if (_thresholdTalentTagId < 0)
        {
            return;
        }

        RemoveLegacyThresholdTalentInstances(player);

        var alreadyHasTag = CountThresholdTalentInstances(player) > 0;
        if (!_thresholdTalentEnabled.Value)
        {
            if (alreadyHasTag)
            {
                RemoveThresholdTalent(player, "feature-disabled");
            }

            return;
        }

        var currentValue = TryReadHeroAttribute(player, _thresholdTalentRequirementAttribute.Value);
        if (!currentValue.HasValue)
        {
            return;
        }

        var meetsThreshold = currentValue.Value >= _thresholdTalentRequirementValue.Value;
        if (meetsThreshold == alreadyHasTag)
        {
            return;
        }

        if (meetsThreshold)
        {
            GrantThresholdTalent(player, currentValue.Value);
        }
        else
        {
            RemoveThresholdTalent(player, "threshold-lost");
        }
    }

    private static bool EnsureThresholdTalentRegistered(string source)
    {
        _thresholdTalentTagName = GetConfiguredThresholdTalentName();

        if (!IsThresholdTalentFeatureActive())
        {
            _thresholdTalentTagId = -1;
            return false;
        }

        if (!TryGetHeroTagDatabase(source, out var database) || database == null)
        {
            _thresholdTalentTagId = -1;
            if (!_thresholdTalentRegistrationWarned && _thresholdTalentEnabled.Value)
            {
                LoggerInstance.LogWarning($"Threshold talent registration safely skipped from {source} because the hero tag database capability is unavailable.");
                _thresholdTalentRegistrationWarned = true;
            }

            return false;
        }

        _thresholdTalentRegistrationWarned = false;

        var existingId = FindThresholdTagId(database);
        if (existingId >= 0)
        {
            _thresholdTalentTagId = existingId;

            try
            {
                if (TryGetHeroTagDatabaseEntry(database, existingId, out var existing) && existing != null)
                {
                    ApplyThresholdTalentDefinition(existing, existingId);
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.LogWarning($"Threshold talent definition refresh failed for existing tag {_thresholdTalentTagName} (id={existingId}): {ex.Message}");
            }

            return true;
        }

        try
        {
            var customTag = new HeroTagDataBase();
            var newId = GetNextHeroTagDatabaseId(database);
            ApplyThresholdTalentDefinition(customTag, newId);
            if (!TryAddHeroTagDatabaseEntry(database, newId, customTag))
            {
                throw new InvalidOperationException($"runtime {DescribeHeroTagDatabaseShape(database)} adapter rejected id {newId}");
            }

            _thresholdTalentTagId = newId;
            LoggerInstance.LogInfo(
                $"Registered threshold talent '{_thresholdTalentTagName}' with runtime id={_thresholdTalentTagId}, " +
                $"buff={_thresholdTalentBuffType.Value}:{SafeFormatValue(_thresholdTalentBuffValue.Value)}, " +
                $"requirement={_thresholdTalentRequirementAttribute.Value}>={SafeFormatValue(_thresholdTalentRequirementValue.Value)}.");
            return true;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to register threshold talent '{_thresholdTalentTagName}' from {source}: {ex.Message}");
            return false;
        }
    }

    private static void ApplyThresholdTalentDefinition(HeroTagDataBase tag, int order)
    {
        if (tag == null)
        {
            return;
        }

        tag.name = _thresholdTalentTagName;
        tag.value = 0;
        tag.effectTarget = SkillTargetType.Self;
        tag.sameMeaning = ThresholdTalentMarker;
        tag.oppositeMeaning = string.Empty;
        tag.canRandom = false;
        tag.category = ThresholdTalentCategory;
        tag.showRightLine = true;
        tag.order = Math.Max(0, order);
        tag.requirement = new Il2CppSystem.Collections.Generic.List<string>();
        tag.replaceTag = new Il2CppSystem.Collections.Generic.List<string>();

        var buffData = new HeroSpeAddData();
        buffData.Set(_thresholdTalentBuffType.Value, _thresholdTalentBuffValue.Value);
        tag.buffData = buffData;
    }

    private static int FindThresholdTagId(object database)
    {
        if (database == null)
        {
            return -1;
        }

        try
        {
            foreach (var pair in EnumerateHeroTagDatabaseEntries(database))
            {
                var entry = pair.Value;
                if (MatchesThresholdTalentDefinition(entry))
                {
                    return pair.Key;
                }
            }
        }
        catch
        {
        }

        return -1;
    }

    private static void GrantThresholdTalent(HeroData hero, float currentValue)
    {
        try
        {
            if (CountThresholdTalentInstances(hero) > 0)
            {
                return;
            }

            var definition = TryGetThresholdTalentDefinition();
            if (definition == null)
            {
                LoggerInstance.LogWarning($"Could not grant threshold talent {_thresholdTalentTagName} because its definition was unavailable.");
                return;
            }

            hero.AddTempTag(
                definition,
                ResolveThresholdTalentDurationDays(),
                _thresholdTalentShowInfo.Value);

            var appliedCount = CountThresholdTalentInstances(hero);
            if (appliedCount <= 0 && _thresholdTalentTagId >= 0)
            {
                hero.AddTag(
                    _thresholdTalentTagId,
                    Mathf.Max(1f, _thresholdTalentDuration.Value),
                    ThresholdTalentSource,
                    _thresholdTalentShowInfo.Value,
                    true);
                appliedCount = CountThresholdTalentInstances(hero);
            }

            if (appliedCount <= 0)
            {
                LoggerInstance.LogWarning($"Threshold talent {_thresholdTalentTagName} grant did not produce a visible hero tag entry for {TryGetHeroName(hero)}.");
                return;
            }

            LoggerInstance.LogInfo(
                $"Threshold talent granted to {TryGetHeroName(hero)}: " +
                $"tag={_thresholdTalentTagName} (id={_thresholdTalentTagId}), " +
                $"current={SafeFormatValue(currentValue)}, requirement={_thresholdTalentRequirementAttribute.Value}>={SafeFormatValue(_thresholdTalentRequirementValue.Value)}.");
            PushPlayerSideTabLog($"{_thresholdTalentTagName} 生效");
            TryRefreshHeroDetail(hero);
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to grant threshold talent {_thresholdTalentTagName} to {TryGetHeroName(hero)}: {ex.Message}");
        }
    }

    private static void RemoveThresholdTalent(HeroData hero, string reason)
    {
        try
        {
            var removedAny = false;
            for (var attempt = 0; attempt < 32; attempt++)
            {
                var tagId = TryGetFirstThresholdTalentTagId(hero);
                if (!tagId.HasValue)
                {
                    break;
                }

                hero.RemoveTag(tagId.Value, _thresholdTalentShowInfo.Value);
                removedAny = true;
            }

            if (!removedAny)
            {
                return;
            }

            LoggerInstance.LogInfo(
                $"Threshold talent removed from {TryGetHeroName(hero)}: " +
                $"tag={_thresholdTalentTagName} (id={_thresholdTalentTagId}), reason={reason}.");
            PushPlayerSideTabLog($"{_thresholdTalentTagName} 失效");
            TryRefreshHeroDetail(hero);
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to remove threshold talent {_thresholdTalentTagName} from {TryGetHeroName(hero)}: {ex.Message}");
        }
    }

    private static void TryRefreshHeroDetail(HeroData hero)
    {
        try
        {
            hero.RefreshMaxAttriAndSkill();
        }
        catch
        {
        }

        try
        {
            hero.CheckHeroDetailDirty(true);
        }
        catch
        {
        }
    }

    private static HeroTagDataBase? TryGetThresholdTalentDefinition()
    {
        try
        {
            if (!TryGetHeroTagDatabase("threshold talent lookup", out var database) || database == null)
            {
                _thresholdTalentTagId = -1;
                return null;
            }

            if (_thresholdTalentTagId >= 0 &&
                TryGetHeroTagDatabaseEntry(database, _thresholdTalentTagId, out var runtimeEntry) &&
                runtimeEntry != null)
            {
                return runtimeEntry;
            }

            var existingId = FindThresholdTagId(database);
            if (existingId >= 0)
            {
                _thresholdTalentTagId = existingId;
                return TryGetHeroTagDatabaseEntry(database, existingId, out var existingEntry)
                    ? existingEntry
                    : null;
            }
        }
        catch
        {
        }

        return null;
    }

    private static int ResolveThresholdTalentDurationDays()
    {
        return Math.Max(1, Mathf.RoundToInt(_thresholdTalentDuration.Value));
    }

    private static int CountThresholdTalentInstances(HeroData hero)
    {
        var count = 0;

        try
        {
            var tagData = hero.heroTagData;
            if (tagData == null)
            {
                return 0;
            }

            for (var i = 0; i < tagData.Count; i++)
            {
                if (MatchesThresholdTalent(tagData[i]))
                {
                    count++;
                }
            }
        }
        catch
        {
        }

        return count;
    }

    private static int? TryGetFirstThresholdTalentTagId(HeroData hero)
    {
        try
        {
            var tagData = hero.heroTagData;
            if (tagData == null)
            {
                return null;
            }

            for (var i = 0; i < tagData.Count; i++)
            {
                var tag = tagData[i];
                if (MatchesThresholdTalent(tag))
                {
                    return tag.tagID;
                }
            }
        }
        catch
        {
        }

        return null;
    }

    private static bool MatchesThresholdTalent(HeroTagData? tag)
    {
        return MatchesCurrentThresholdTalent(tag);
    }

    private static bool MatchesCurrentThresholdTalent(HeroTagData? tag)
    {
        if (tag == null)
        {
            return false;
        }

        try
        {
            var dataBase = tag.DataBase();
            return dataBase != null &&
                string.Equals(dataBase.sameMeaning, ThresholdTalentMarker, StringComparison.Ordinal) &&
                string.Equals(dataBase.category, ThresholdTalentCategory, StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    private static bool MatchesAnyThresholdTalent(HeroTagData? tag)
    {
        if (tag == null)
        {
            return false;
        }

        try
        {
            return MatchesThresholdTalentDefinition(tag.DataBase());
        }
        catch
        {
            return false;
        }
    }

    private static bool MatchesThresholdTalentDefinition(HeroTagDataBase? dataBase)
    {
        return dataBase != null &&
            (string.Equals(dataBase.sameMeaning, ThresholdTalentMarker, StringComparison.Ordinal) ||
             string.Equals(dataBase.category, ThresholdTalentCategory, StringComparison.Ordinal));
    }

    private static void RemoveLegacyThresholdTalentInstances(HeroData hero)
    {
        try
        {
            var removedAny = false;
            for (var attempt = 0; attempt < 32; attempt++)
            {
                var tagData = hero.heroTagData;
                if (tagData == null)
                {
                    break;
                }

                int? staleTagId = null;
                for (var i = 0; i < tagData.Count; i++)
                {
                    var tag = tagData[i];
                    if (MatchesAnyThresholdTalent(tag) && !MatchesCurrentThresholdTalent(tag))
                    {
                        staleTagId = tag.tagID;
                        break;
                    }
                }

                if (!staleTagId.HasValue)
                {
                    break;
                }

                hero.RemoveTag(staleTagId.Value, false);
                removedAny = true;
            }

            if (removedAny)
            {
                LoggerInstance.LogInfo($"Removed stale threshold talent instances from {TryGetHeroName(hero)}.");
                TryRefreshHeroDetail(hero);
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to remove stale threshold talents from {TryGetHeroName(hero)}: {ex.Message}");
        }
    }

    private static string GetConfiguredThresholdTalentName()
    {
        var configured = _thresholdTalentName.Value?.Trim();
        if (string.IsNullOrWhiteSpace(configured))
        {
            return LegacyThresholdTalentName;
        }

        if (configured.Contains('�'))
        {
            return LegacyThresholdTalentName;
        }

        for (var i = 0; i < configured.Length; i++)
        {
            if (char.IsControl(configured[i]))
            {
                return LegacyThresholdTalentName;
            }
        }

        return configured;
    }

    private static bool IsThresholdTalentFeatureActive()
    {
        if (!_thresholdTalentEnabled.Value)
        {
            return false;
        }

        var configuredName = GetConfiguredThresholdTalentName();
        return !string.IsNullOrWhiteSpace(configuredName) &&
            !string.Equals(configuredName, LegacyThresholdTalentName, StringComparison.Ordinal);
    }
}
