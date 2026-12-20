public sealed partial class LongYinProMaxPlugin
{
    private static void LoadAllGameDataPostfix()
    {
        ResetDeferredRelationshipBonusLogs("GameDataController.LoadAllGameData");
        ResetBreakthroughRerollState("GameDataController.LoadAllGameData");
        ResetCraftRerollState("GameDataController.LoadAllGameData");
        ResetSpeEnhanceRerollState("GameDataController.LoadAllGameData");
        ResetYellowCraneCandidateRefreshState("GameDataController.LoadAllGameData");
        LoadCustomTalentPackFromDisk();
        TryGetHeroTagDatabase("LoadAllGameData", out _);

        var customTalentsCompatible = EnsureCustomTalentDefinitionsRegistered("LoadAllGameData");
        LoggerInstance.LogInfo(
            $"[Compatibility] Custom talents: {(_customTalents.Count == 0 ? "DISABLED (no definitions)" : customTalentsCompatible ? "ENABLED" : "DEGRADED (database unavailable or unsupported)")}.");

        var thresholdTalentCompatible = EnsureThresholdTalentRegistered("LoadAllGameData");
        LoggerInstance.LogInfo(
            $"[Compatibility] Threshold talent: {(!IsThresholdTalentFeatureActive() ? "DISABLED by configuration" : thresholdTalentCompatible ? "ENABLED" : "DEGRADED (database unavailable or unsupported)")}.");
    }

    private static void LoadCustomTalentPackFromDisk()
    {
        _customTalents.Clear();

        var configPath = GetCustomTalentConfigPath();
        if (!File.Exists(configPath))
        {
            LoggerInstance.LogInfo($"Custom talent config not found at {configPath}. Starting with no JSON-driven custom talents.");
            return;
        }

        try
        {
            var text = File.ReadAllText(configPath);
            var pack = JsonSerializer.Deserialize<CustomTalentPackFile>(
                text,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

            if (pack == null)
            {
                LoggerInstance.LogWarning($"Custom talent config was empty at {configPath}.");
                return;
            }

            if (pack.version != 1)
            {
                LoggerInstance.LogWarning($"Custom talent config version {pack.version} is unsupported. Expected version 1.");
                return;
            }

            if (pack.talents == null || pack.talents.Count == 0)
            {
                LoggerInstance.LogInfo("Custom talent config loaded successfully with 0 talents.");
                return;
            }

            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < pack.talents.Count; i++)
            {
                var talentFile = pack.talents[i];
                if (!TryBuildRegisteredCustomTalent(talentFile, seenIds, out var registered, out var error))
                {
                    LoggerInstance.LogWarning($"Skipped custom talent entry #{i + 1}: {error}");
                    continue;
                }

                _customTalents.Add(registered);
            }

            LoggerInstance.LogInfo($"Loaded {_customTalents.Count} JSON-driven custom talents from {configPath}.");
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to load custom talent config from {configPath}: {ex.Message}");
        }
    }

    private static string GetCustomTalentConfigPath()
    {
        return Path.Combine(Paths.ConfigPath, CustomTalentConfigFileName);
    }

    private static bool TryBuildRegisteredCustomTalent(
        CustomTalentDefinitionFile? talentFile,
        HashSet<string> seenIds,
        out RegisteredCustomTalent registered,
        out string error)
    {
        registered = null!;
        error = string.Empty;

        if (talentFile == null)
        {
            error = "entry was null";
            return false;
        }

        var id = talentFile.id?.Trim();
        if (string.IsNullOrWhiteSpace(id))
        {
            error = "missing id";
            return false;
        }

        if (!seenIds.Add(id))
        {
            error = $"duplicate id '{id}'";
            return false;
        }

        var name = talentFile.name?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            error = $"talent '{id}' is missing name";
            return false;
        }

        if (talentFile.conditions == null || talentFile.conditions.Count == 0)
        {
            error = $"talent '{id}' has no conditions";
            return false;
        }

        if (talentFile.effects == null || talentFile.effects.Count == 0)
        {
            error = $"talent '{id}' has no effects";
            return false;
        }

        var conditions = new List<RegisteredCustomTalentCondition>();
        for (var i = 0; i < talentFile.conditions.Count; i++)
        {
            var conditionFile = talentFile.conditions[i];
            if (conditionFile == null)
            {
                error = $"talent '{id}' has null condition #{i + 1}";
                return false;
            }

            CustomTalentConditionKind conditionKind;
            if (string.Equals(conditionFile.type, "stat_min", StringComparison.Ordinal))
            {
                conditionKind = CustomTalentConditionKind.PlayerStatMin;
            }
            else if (string.Equals(conditionFile.type, "team_stat_sum_min", StringComparison.Ordinal))
            {
                conditionKind = CustomTalentConditionKind.TeamStatSumMin;
            }
            else
            {
                error = $"talent '{id}' has unsupported condition type '{conditionFile.type}'";
                return false;
            }

            if (!Enum.TryParse(conditionFile.stat, ignoreCase: false, out BaseAttriType stat))
            {
                error = $"talent '{id}' has invalid stat '{conditionFile.stat}'";
                return false;
            }

            conditions.Add(
                new RegisteredCustomTalentCondition
                {
                    Kind = conditionKind,
                    Stat = stat,
                    Minimum = conditionFile.min
                });
        }

        var buffData = new HeroSpeAddData();
        for (var i = 0; i < talentFile.effects.Count; i++)
        {
            var effectFile = talentFile.effects[i];
            if (effectFile == null)
            {
                error = $"talent '{id}' has null effect #{i + 1}";
                return false;
            }

            if (!Enum.TryParse(effectFile.effectType, ignoreCase: false, out HeroSpeAddDataType effectType))
            {
                error = $"talent '{id}' has invalid effect type '{effectFile.effectType}'";
                return false;
            }

            buffData.Set(effectType, effectFile.value);
        }

        registered = new RegisteredCustomTalent
        {
            Id = id,
            Enabled = talentFile.enabled,
            Name = name,
            DurationDays = Math.Max(1, talentFile.durationDays),
            Marker = CustomTalentMarkerPrefix + id,
            BuffData = buffData,
            Conditions = conditions
        };
        return true;
    }

    private static bool TryGetHeroTagDatabase(string source, out object? database)
    {
        database = null;

        GameDataController? gameData;
        try
        {
            gameData = GameDataController.Instance;
        }
        catch (Exception ex)
        {
            UpdateHeroTagDatabaseCompatibility(
                "DEGRADED",
                $"GameDataController instance lookup failed: {DescribeCompatibilityException(ex)}",
                source);
            return false;
        }

        if (gameData == null)
        {
            UpdateHeroTagDatabaseCompatibility("PENDING", "GameDataController instance is not ready", source);
            return false;
        }

        const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        try
        {
            var runtimeType = gameData.GetType();
            var property = runtimeType.GetProperty("heroTagDataBase", Flags);
            if (property != null && property.CanRead)
            {
                database = property.GetValue(gameData);
            }
            else
            {
                database = runtimeType.GetField("heroTagDataBase", Flags)?.GetValue(gameData);
            }
        }
        catch (Exception ex)
        {
            UpdateHeroTagDatabaseCompatibility(
                "DEGRADED",
                $"dynamic accessor failed: {DescribeCompatibilityException(ex)}",
                source);
            database = null;
            return false;
        }

        if (database == null)
        {
            UpdateHeroTagDatabaseCompatibility("DEGRADED", "dynamic accessor is absent or returned null", source);
            return false;
        }

        if (database is Il2CppSystem.Collections.Generic.List<HeroTagDataBase> ||
            database is Il2CppSystem.Collections.Generic.Dictionary<int, HeroTagDataBase>)
        {
            UpdateHeroTagDatabaseCompatibility("ENABLED", $"dynamic {DescribeHeroTagDatabaseShape(database)} adapter", source);
            return true;
        }

        UpdateHeroTagDatabaseCompatibility(
            "DEGRADED",
            $"unsupported runtime collection {database.GetType().FullName ?? database.GetType().Name}",
            source);
        database = null;
        return false;
    }

    private static void UpdateHeroTagDatabaseCompatibility(string state, string detail, string source)
    {
        if (string.Equals(_heroTagDatabaseCompatibilityState, state, StringComparison.Ordinal) &&
            string.Equals(_heroTagDatabaseCompatibilityDetail, detail, StringComparison.Ordinal))
        {
            return;
        }

        _heroTagDatabaseCompatibilityState = state;
        _heroTagDatabaseCompatibilityDetail = detail;
        var message = $"[Compatibility] Hero tag database: {state} from {source}; {detail}.";
        if (string.Equals(state, "DEGRADED", StringComparison.Ordinal))
        {
            LoggerInstance.LogWarning(message);
        }
        else
        {
            LoggerInstance.LogInfo(message);
        }
    }

    private static string DescribeHeroTagDatabaseShape(object database)
    {
        if (database is Il2CppSystem.Collections.Generic.List<HeroTagDataBase>)
        {
            return "List<HeroTagDataBase>";
        }

        if (database is Il2CppSystem.Collections.Generic.Dictionary<int, HeroTagDataBase>)
        {
            return "Dictionary<Int32, HeroTagDataBase>";
        }

        return database.GetType().FullName ?? database.GetType().Name;
    }

    private static IEnumerable<KeyValuePair<int, HeroTagDataBase>> EnumerateHeroTagDatabaseEntries(object database)
    {
        if (database is Il2CppSystem.Collections.Generic.List<HeroTagDataBase> list)
        {
            for (var index = 0; index < list.Count; index++)
            {
                yield return new KeyValuePair<int, HeroTagDataBase>(index, list[index]);
            }

            yield break;
        }

        if (database is Il2CppSystem.Collections.Generic.Dictionary<int, HeroTagDataBase> dictionary)
        {
            foreach (var pair in dictionary)
            {
                yield return new KeyValuePair<int, HeroTagDataBase>(pair.Key, pair.Value);
            }
        }
    }

    private static bool TryGetHeroTagDatabaseEntry(object database, int tagId, out HeroTagDataBase? entry)
    {
        entry = null;
        try
        {
            if (database is Il2CppSystem.Collections.Generic.List<HeroTagDataBase> list)
            {
                if (tagId < 0 || tagId >= list.Count)
                {
                    return false;
                }

                entry = list[tagId];
                return entry != null;
            }

            if (database is Il2CppSystem.Collections.Generic.Dictionary<int, HeroTagDataBase> dictionary &&
                dictionary.TryGetValue(tagId, out var dictionaryEntry))
            {
                entry = dictionaryEntry;
                return entry != null;
            }
        }
        catch
        {
        }

        return false;
    }

    private static int GetNextHeroTagDatabaseId(object database)
    {
        var nextId = 0;
        foreach (var pair in EnumerateHeroTagDatabaseEntries(database))
        {
            if (pair.Key >= nextId && pair.Key < int.MaxValue)
            {
                nextId = pair.Key + 1;
            }
        }

        return nextId;
    }

    private static bool TryAddHeroTagDatabaseEntry(object database, int tagId, HeroTagDataBase entry)
    {
        try
        {
            if (database is Il2CppSystem.Collections.Generic.List<HeroTagDataBase> list)
            {
                if (tagId != list.Count)
                {
                    return false;
                }

                list.Add(entry);
                return true;
            }

            if (database is Il2CppSystem.Collections.Generic.Dictionary<int, HeroTagDataBase> dictionary)
            {
                if (dictionary.ContainsKey(tagId))
                {
                    return false;
                }

                dictionary.Add(tagId, entry);
                return true;
            }
        }
        catch
        {
        }

        return false;
    }

    private static bool EnsureCustomTalentDefinitionsRegistered(string source)
    {
        if (_customTalents.Count == 0)
        {
            return true;
        }

        if (!TryGetHeroTagDatabase(source, out var database) || database == null)
        {
            foreach (var talent in _customTalents)
            {
                talent.RuntimeTagId = -1;
            }

            LoggerInstance.LogWarning($"Custom talent registration safely skipped from {source} because the hero tag database capability is unavailable.");
            return false;
        }

        var allRegistered = true;
        foreach (var talent in _customTalents)
        {
            try
            {
                var existingId = FindTagIdByMarker(database, talent.Marker);
                if (existingId >= 0)
                {
                    talent.RuntimeTagId = existingId;
                    if (TryGetHeroTagDatabaseEntry(database, existingId, out var existing) && existing != null)
                    {
                        ApplyCustomTalentDefinition(existing, talent, existingId);
                    }
                }
                else
                {
                    var customTag = new HeroTagDataBase();
                    var newId = GetNextHeroTagDatabaseId(database);
                    ApplyCustomTalentDefinition(customTag, talent, newId);
                    if (!TryAddHeroTagDatabaseEntry(database, newId, customTag))
                    {
                        throw new InvalidOperationException($"runtime {DescribeHeroTagDatabaseShape(database)} adapter rejected id {newId}");
                    }

                    talent.RuntimeTagId = newId;
                }
            }
            catch (Exception ex)
            {
                talent.RuntimeTagId = -1;
                allRegistered = false;
                LoggerInstance.LogWarning($"Failed to register custom talent '{talent.Name}' ({talent.Id}) from {source}: {ex.Message}");
            }
        }

        return allRegistered;
    }

    private static int FindTagIdByMarker(object database, string marker)
    {
        if (database == null || string.IsNullOrWhiteSpace(marker))
        {
            return -1;
        }

        try
        {
            foreach (var pair in EnumerateHeroTagDatabaseEntries(database))
            {
                var entry = pair.Value;
                if (entry != null &&
                    string.Equals(entry.category, CustomTalentCategory, StringComparison.Ordinal) &&
                    string.Equals(entry.sameMeaning, marker, StringComparison.Ordinal))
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

    private static void ApplyCustomTalentDefinition(HeroTagDataBase tag, RegisteredCustomTalent talent, int order)
    {
        if (tag == null)
        {
            return;
        }

        tag.name = talent.Name;
        tag.value = 0;
        tag.effectTarget = SkillTargetType.Self;
        tag.sameMeaning = talent.Marker;
        tag.oppositeMeaning = string.Empty;
        tag.canRandom = false;
        tag.category = CustomTalentCategory;
        tag.showRightLine = true;
        tag.order = Math.Max(0, order);
        tag.requirement = new Il2CppSystem.Collections.Generic.List<string>();
        tag.replaceTag = new Il2CppSystem.Collections.Generic.List<string>();
        tag.buffData = talent.BuffData;
    }

    private static void TryEvaluateCustomTalents()
    {
        if (Time.realtimeSinceStartup < _nextCustomTalentEvaluationAt)
        {
            return;
        }

        _nextCustomTalentEvaluationAt = Time.realtimeSinceStartup + CustomTalentEvaluationIntervalSeconds;

        if (_customTalents.Count == 0)
        {
            return;
        }

        var player = TryGetPlayerHero();
        if (player == null)
        {
            return;
        }

        foreach (var talent in _customTalents)
        {
            if (talent.RuntimeTagId < 0)
            {
                continue;
            }

            var alreadyHasTag = CountCustomTalentInstances(player, talent) > 0;
            var shouldHaveTag = talent.Enabled && AreCustomTalentConditionsMet(player, talent);

            if (shouldHaveTag == alreadyHasTag)
            {
                continue;
            }

            if (shouldHaveTag)
            {
                GrantCustomTalent(player, talent);
            }
            else
            {
                RemoveCustomTalent(player, talent, talent.Enabled ? "conditions-failed" : "disabled");
            }
        }
    }

    private static bool AreCustomTalentConditionsMet(HeroData hero, RegisteredCustomTalent talent)
    {
        if (talent.Conditions.Count == 0)
        {
            return false;
        }

        foreach (var condition in talent.Conditions)
        {
            float? currentValue;
            switch (condition.Kind)
            {
                case CustomTalentConditionKind.TeamStatSumMin:
                    currentValue = TryReadTeamAttributeSum(hero, condition.Stat);
                    break;
                default:
                    currentValue = TryReadHeroAttribute(hero, condition.Stat);
                    break;
            }

            if (!currentValue.HasValue || currentValue.Value < condition.Minimum)
            {
                return false;
            }
        }

        return true;
    }

    private static float? TryReadTeamAttributeSum(HeroData player, BaseAttriType attriType)
    {
        var teamMembers = new List<HeroData> { player };
        teamMembers.AddRange(GetPlayerTeamMembers(player));

        var total = 0f;
        var foundAny = false;
        foreach (var member in teamMembers)
        {
            var currentValue = TryReadHeroAttribute(member, attriType);
            if (!currentValue.HasValue)
            {
                continue;
            }

            total += currentValue.Value;
            foundAny = true;
        }

        return foundAny ? total : null;
    }

    private static void GrantCustomTalent(HeroData hero, RegisteredCustomTalent talent)
    {
        try
        {
            if (CountCustomTalentInstances(hero, talent) > 0)
            {
                return;
            }

            var definition = TryGetCustomTalentDefinition(talent);
            if (definition == null)
            {
                LoggerInstance.LogWarning($"Could not grant custom talent {talent.Name} because its definition was unavailable.");
                return;
            }

            hero.AddTempTag(definition, talent.DurationDays, false);

            var appliedCount = CountCustomTalentInstances(hero, talent);
            if (appliedCount <= 0 && talent.RuntimeTagId >= 0)
            {
                hero.AddTag(talent.RuntimeTagId, talent.DurationDays, CustomTalentSource, false, true);
                appliedCount = CountCustomTalentInstances(hero, talent);
            }

            if (appliedCount <= 0)
            {
                LoggerInstance.LogWarning($"Custom talent {talent.Name} grant did not produce a visible hero tag entry for {TryGetHeroName(hero)}.");
                return;
            }

            LoggerInstance.LogInfo($"Custom talent granted to {TryGetHeroName(hero)}: {talent.Name} ({talent.Id}).");
            PushPlayerSideTabLog($"{talent.Name} 生效");
            TryRefreshHeroDetail(hero);
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to grant custom talent {talent.Name} ({talent.Id}) to {TryGetHeroName(hero)}: {ex.Message}");
        }
    }

    private static void RemoveCustomTalent(HeroData hero, RegisteredCustomTalent talent, string reason)
    {
        try
        {
            var removedAny = false;
            for (var attempt = 0; attempt < 32; attempt++)
            {
                var tagId = TryGetFirstCustomTalentTagId(hero, talent);
                if (!tagId.HasValue)
                {
                    break;
                }

                hero.RemoveTag(tagId.Value, false);
                removedAny = true;
            }

            if (!removedAny)
            {
                return;
            }

            LoggerInstance.LogInfo($"Custom talent removed from {TryGetHeroName(hero)}: {talent.Name} ({talent.Id}), reason={reason}.");
            PushPlayerSideTabLog($"{talent.Name} 失效");
            TryRefreshHeroDetail(hero);
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to remove custom talent {talent.Name} ({talent.Id}) from {TryGetHeroName(hero)}: {ex.Message}");
        }
    }

    private static HeroTagDataBase? TryGetCustomTalentDefinition(RegisteredCustomTalent talent)
    {
        try
        {
            if (!TryGetHeroTagDatabase("custom talent lookup", out var database) || database == null)
            {
                talent.RuntimeTagId = -1;
                return null;
            }

            if (talent.RuntimeTagId >= 0 &&
                TryGetHeroTagDatabaseEntry(database, talent.RuntimeTagId, out var runtimeEntry) &&
                runtimeEntry != null)
            {
                return runtimeEntry;
            }

            var existingId = FindTagIdByMarker(database, talent.Marker);
            if (existingId >= 0)
            {
                talent.RuntimeTagId = existingId;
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

    private static int CountCustomTalentInstances(HeroData hero, RegisteredCustomTalent talent)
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
                if (MatchesCustomTalent(tagData[i], talent))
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

    private static int? TryGetFirstCustomTalentTagId(HeroData hero, RegisteredCustomTalent talent)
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
                if (MatchesCustomTalent(tag, talent))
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

    private static bool MatchesCustomTalent(HeroTagData? tag, RegisteredCustomTalent talent)
    {
        if (tag == null)
        {
            return false;
        }

        try
        {
            var dataBase = tag.DataBase();
            return dataBase != null &&
                string.Equals(dataBase.category, CustomTalentCategory, StringComparison.Ordinal) &&
                string.Equals(dataBase.sameMeaning, talent.Marker, StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }
}
