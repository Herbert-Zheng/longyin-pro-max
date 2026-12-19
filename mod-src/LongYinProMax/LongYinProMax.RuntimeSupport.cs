public sealed partial class LongYinProMaxPlugin
{
    private static bool ApplyConfiguredMaxLoverCount(string source)
    {
        var configured = Math.Max(1, _maxLoverCount.Value);
        if (TrySetStaticMemberValue(typeof(GlobalData), "MaxLoverNum", configured))
        {
            if (_maxLoverMemberUnavailableWarned)
            {
                LoggerInstance.LogInfo($"[Compatibility] Max lover override recovered via direct GlobalData member synchronization from {source}.");
                _maxLoverMemberUnavailableWarned = false;
            }

            return true;
        }

        if (!_maxLoverMemberUnavailableWarned)
        {
            LoggerInstance.LogWarning($"[Compatibility] Max lover override DEGRADED: GlobalData.MaxLoverNum is unavailable or read-only ({source}).");
            _maxLoverMemberUnavailableWarned = true;
        }

        return false;
    }

    private static int GetPlayerLoverCount(HeroData player)
    {
        var loverIds = new HashSet<int>();

        try
        {
            if (player.Lover > 0)
            {
                loverIds.Add(player.Lover);
            }
        }
        catch
        {
            var loverId = TryConvertToInt(SafeProperty(player, "Lover") ?? SafeField(player, "Lover") ?? SafeProperty(player, "lover") ?? SafeField(player, "lover"));
            if (loverId.GetValueOrDefault() > 0)
            {
                loverIds.Add(loverId.Value);
            }
        }

        try
        {
            var preLovers = player.PreLovers;
            if (preLovers != null)
            {
                for (var i = 0; i < preLovers.Count; i++)
                {
                    if (preLovers[i] > 0)
                    {
                        loverIds.Add(preLovers[i]);
                    }
                }
            }
        }
        catch
        {
            var preLovers = SafeProperty(player, "PreLovers") ?? SafeField(player, "PreLovers");
            if (preLovers != null)
            {
                try
                {
                    var count = TryConvertToInt(SafeProperty(preLovers, "Count") ?? SafeField(preLovers, "_size"));
                    if (count.HasValue)
                    {
                        for (var i = 0; i < count.Value; i++)
                        {
                            var entry = TryGetIndexedValue(preLovers, i);
                            var loverId = TryConvertToInt(entry);
                            if (loverId.GetValueOrDefault() > 0)
                            {
                                loverIds.Add(loverId.Value);
                            }
                        }
                    }
                }
                catch
                {
                }
            }
        }

        return loverIds.Count;
    }

    private static HorseData? TryGetPlayerHorse()
    {
        var player = TryGetPlayerHero();
        if (player == null)
        {
            return null;
        }

        return SafeProperty(player, "horse") as HorseData
               ?? SafeField(player, "horse") as HorseData
               ?? SafeProperty(player, "Horse") as HorseData
               ?? SafeField(player, "Horse") as HorseData;
    }

    private static bool IsPlayerHorse(HorseData? horse)
    {
        var playerHorse = TryGetPlayerHorse();
        return playerHorse != null && horse != null && playerHorse == horse;
    }

    private static bool IsHorseTurboActive(HorseData? horse)
    {
        return horse != null && horse.sprintTimeLeft > 0f;
    }

    private static void KeepPlayerHorseTurboReady(string source)
    {
        if (!_lockHorseTurboStamina.Value)
        {
            return;
        }

        var horse = TryGetPlayerHorse();
        if (horse == null)
        {
            return;
        }

        var changed = false;
        var maxPower = TryReadFloatMember(horse, HorseMaxPowerMemberNames);
        if (maxPower.HasValue && maxPower.Value > 0f)
        {
            changed |= TrySetFloatMembers(horse, HorseCurrentPowerMemberNames, maxPower.Value);
            changed |= TrySetFloatMembers(TryGetPlayerHero(), new[] { "horsePower" }, maxPower.Value);
        }
        else
        {
            var currentPower = TryReadFloatMember(horse, HorseCurrentPowerMemberNames);
            if (currentPower.HasValue && currentPower.Value < 1f)
            {
                changed |= TrySetFloatMembers(horse, HorseCurrentPowerMemberNames, 1f);
                changed |= TrySetFloatMembers(TryGetPlayerHero(), new[] { "horsePower" }, 1f);
            }
        }

        changed |= TrySetBoolMembers(horse, new[] { "havePower" }, true);

        if (_traceMode.Value && changed && source != "Update")
        {
            LoggerInstance.LogInfo($"Horse turbo stamina refreshed from {source}.");
        }
    }

    private static int? TryGetHeroMoney(HeroData? hero)
    {
        if (hero == null)
        {
            return null;
        }

        foreach (var memberName in new[] { "money", "Money", "nowMoney", "coin", "Coin", "gold", "Gold" })
        {
            var value = SafeProperty(hero, memberName) ?? SafeField(hero, memberName);
            var intValue = TryConvertToInt(value);
            if (intValue.HasValue)
            {
                return intValue.Value;
            }
        }

        var inventoryMoney = TryGetItemListMoney(
            SafeProperty(hero, "itemListData") as ItemListData
            ?? SafeField(hero, "itemListData") as ItemListData
            ?? SafeProperty(hero, "ItemListData") as ItemListData
            ?? SafeField(hero, "ItemListData") as ItemListData);
        if (inventoryMoney.HasValue)
        {
            return inventoryMoney.Value;
        }

        if (IsPlayerHero(hero))
        {
            var playerInventoryMoney = TryGetItemListMoney(TryGetPlayerHero()?.itemListData);
            if (playerInventoryMoney.HasValue)
            {
                return playerInventoryMoney.Value;
            }
        }

        return null;
    }

    private static int? TryGetItemListMoney(ItemListData? itemList)
    {
        if (itemList == null)
        {
            return null;
        }

        var value = SafeProperty(itemList, "money") ?? SafeField(itemList, "money") ?? SafeProperty(itemList, "Money") ?? SafeField(itemList, "Money");
        return TryConvertToInt(value);
    }

    private static float? TryGetItemListWeight(ItemListData? itemList)
    {
        if (itemList == null)
        {
            return null;
        }

        var value = SafeProperty(itemList, "weight") ?? SafeField(itemList, "weight") ?? SafeProperty(itemList, "Weight") ?? SafeField(itemList, "Weight");
        return TryConvertToFloat(value);
    }

    private static float? TryGetItemListMaxWeight(ItemListData? itemList)
    {
        if (itemList == null)
        {
            return null;
        }

        var value = SafeProperty(itemList, "maxWeight") ?? SafeField(itemList, "maxWeight") ?? SafeProperty(itemList, "MaxWeight") ?? SafeField(itemList, "MaxWeight");
        return TryConvertToFloat(value);
    }

    private static int? TryConvertToInt(object? value)
    {
        return value switch
        {
            null => null,
            int intValue => intValue,
            float floatValue => Mathf.RoundToInt(floatValue),
            double doubleValue => (int)Math.Round(doubleValue),
            long longValue when longValue <= int.MaxValue && longValue >= int.MinValue => (int)longValue,
            _ => null
        };
    }

    private static bool? TryConvertToBool(object? value)
    {
        return value switch
        {
            null => null,
            bool boolValue => boolValue,
            int intValue => intValue != 0,
            long longValue => longValue != 0,
            float floatValue => Math.Abs(floatValue) > 0.001f,
            double doubleValue => Math.Abs(doubleValue) > 0.001,
            _ => null
        };
    }

    private static float? TryReadFloatMember(object? target, IEnumerable<string> memberNames)
    {
        if (target == null)
        {
            return null;
        }

        foreach (var memberName in memberNames)
        {
            var value = SafeProperty(target, memberName) ?? SafeField(target, memberName);
            var floatValue = TryConvertToFloat(value);
            if (floatValue.HasValue)
            {
                return floatValue.Value;
            }
        }

        return null;
    }

    private static string? TryReadStringMember(object? target, IEnumerable<string> memberNames)
    {
        if (target == null)
        {
            return null;
        }

        foreach (var memberName in memberNames)
        {
            var value = SafeProperty(target, memberName) ?? SafeField(target, memberName);
            var stringValue = value?.ToString();
            if (!string.IsNullOrWhiteSpace(stringValue))
            {
                return stringValue;
            }
        }

        return null;
    }

    private static float? TryConvertToFloat(object? value)
    {
        return value switch
        {
            null => null,
            float floatValue => floatValue,
            double doubleValue => (float)doubleValue,
            int intValue => intValue,
            long longValue => longValue,
            _ => null
        };
    }

    private static string TryGetHeroName(HeroData? hero)
    {
        if (hero == null)
        {
            return "unknown";
        }

        var nameValue = SafeProperty(hero, "heroName") ?? SafeProperty(hero, "HeroName") ?? SafeField(hero, "heroName");
        return nameValue?.ToString() ?? "unknown";
    }

    private static float? TryReadFavor(HeroData? hero)
    {
        if (hero == null)
        {
            return null;
        }

        try
        {
            return hero.favor;
        }
        catch
        {
        }

        try
        {
            return hero.Favor(false);
        }
        catch
        {
        }

        var value = SafeProperty(hero, "favor") ?? SafeField(hero, "favor") ?? SafeProperty(hero, "Favor");
        return TryConvertToFloat(value);
    }

    private static float? TryReadHeroAttribute(HeroData? hero, BaseAttriType attriType)
    {
        if (hero == null)
        {
            return null;
        }

        var attriIndex = (int)attriType;
        if (attriIndex >= 0)
        {
            try
            {
                var totalAttri = hero.totalAttri;
                if (totalAttri != null && attriIndex < totalAttri.Count)
                {
                    return totalAttri[attriIndex];
                }
            }
            catch
            {
            }
        }

        try
        {
            return hero.GetBaseAttriNum(attriType);
        }
        catch
        {
        }

        if (attriIndex >= 0)
        {
            try
            {
                var baseAttri = hero.baseAttri;
                if (baseAttri != null && attriIndex < baseAttri.Count)
                {
                    return baseAttri[attriIndex];
                }
            }
            catch
            {
            }
        }

        return null;
    }

    private static int? TryGetHeroId(HeroData? hero)
    {
        if (hero == null)
        {
            return null;
        }

        var value = SafeProperty(hero, "heroID") ?? SafeField(hero, "heroID") ?? SafeProperty(hero, "HeroID") ?? SafeField(hero, "HeroID");
        return TryConvertToInt(value);
    }

    private static bool TryIsHeroInTeam(HeroData? hero)
    {
        if (hero == null)
        {
            return false;
        }

        try
        {
            return hero.inTeam;
        }
        catch
        {
            var value = SafeProperty(hero, "inTeam") ?? SafeField(hero, "inTeam");
            return TryConvertToBool(value) ?? false;
        }
    }

    private static bool TryIsHeroRecruitedByPlayer(HeroData? hero)
    {
        if (hero == null)
        {
            return false;
        }

        try
        {
            return hero.recruitByPlayer;
        }
        catch
        {
            var value = SafeProperty(hero, "recruitByPlayer") ?? SafeField(hero, "recruitByPlayer");
            return TryConvertToBool(value) ?? false;
        }
    }

    private static int? TryGetHeroTeamLeaderId(HeroData? hero)
    {
        if (hero == null)
        {
            return null;
        }

        try
        {
            return hero.teamLeader;
        }
        catch
        {
            var value = SafeProperty(hero, "teamLeader") ?? SafeField(hero, "teamLeader");
            return TryConvertToInt(value);
        }
    }

    private static int? TryGetHeroAreaId(HeroData? hero)
    {
        if (hero == null)
        {
            return null;
        }

        try
        {
            return hero.atAreaID;
        }
        catch
        {
            var value = SafeProperty(hero, "atAreaID") ?? SafeField(hero, "atAreaID");
            return TryConvertToInt(value);
        }
    }

    private static int ResolveHeroForceId(HeroData? hero)
    {
        if (hero == null)
        {
            return 0;
        }

        try
        {
            if (hero.belongForceID > 0)
            {
                return hero.belongForceID;
            }

            if (hero.servantForceID > 0)
            {
                return hero.servantForceID;
            }
        }
        catch
        {
        }

        var belongForce = TryConvertToInt(SafeProperty(hero, "belongForceID") ?? SafeField(hero, "belongForceID"));
        if (belongForce.GetValueOrDefault() > 0)
        {
            return belongForce.GetValueOrDefault();
        }

        var servantForce = TryConvertToInt(SafeProperty(hero, "servantForceID") ?? SafeField(hero, "servantForceID"));
        return Math.Max(0, servantForce.GetValueOrDefault());
    }

    private static string TryGetAreaName(HeroData? hero)
    {
        if (hero == null)
        {
            return "unknown";
        }

        try
        {
            var area = hero.GetArea();
            if (area != null && !string.IsNullOrWhiteSpace(area.areaName))
            {
                return area.areaName;
            }
        }
        catch
        {
        }

        try
        {
            var areaName = hero.AtAreaName();
            if (!string.IsNullOrWhiteSpace(areaName))
            {
                return areaName;
            }
        }
        catch
        {
        }

        return "unknown";
    }

    private static object? SafeGetMemberValue(object? target, string name)
    {
        if (target == null)
        {
            return null;
        }

        return SafeProperty(target, name) ?? SafeField(target, name);
    }

    private static object? SafeProperty(object target, string name)
    {
        try
        {
            var property = target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            return property?.GetValue(target);
        }
        catch
        {
            return null;
        }
    }

    private static object? SafeField(object target, string name)
    {
        try
        {
            var field = target.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            return field?.GetValue(target);
        }
        catch
        {
            return null;
        }
    }

    private static bool TrySetFloatMembers(object? target, IEnumerable<string> memberNames, float value)
    {
        var changed = false;
        foreach (var memberName in memberNames)
        {
            changed |= TrySetMemberValue(target, memberName, value);
        }

        return changed;
    }

    private static bool TrySetBoolMembers(object? target, IEnumerable<string> memberNames, bool value)
    {
        var changed = false;
        foreach (var memberName in memberNames)
        {
            changed |= TrySetMemberValue(target, memberName, value);
        }

        return changed;
    }

    private static bool TrySetMemberValue(object? target, string name, object value)
    {
        if (target == null)
        {
            return false;
        }

        const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        try
        {
            var property = target.GetType().GetProperty(name, Flags);
            if (property != null && property.CanWrite && TryConvertMemberValue(property.PropertyType, value, out var convertedPropertyValue))
            {
                property.SetValue(target, convertedPropertyValue);
                return true;
            }
        }
        catch
        {
        }

        try
        {
            var field = target.GetType().GetField(name, Flags);
            if (field != null && TryConvertMemberValue(field.FieldType, value, out var convertedFieldValue))
            {
                field.SetValue(target, convertedFieldValue);
                return true;
            }
        }
        catch
        {
        }

        return false;
    }

    private static bool TrySetStaticMemberValue(Type targetType, string name, object value)
    {
        const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

        try
        {
            var property = targetType.GetProperty(name, Flags);
            if (property != null && property.CanWrite && TryConvertMemberValue(property.PropertyType, value, out var convertedPropertyValue))
            {
                property.SetValue(null, convertedPropertyValue);
                return true;
            }
        }
        catch
        {
        }

        try
        {
            var field = targetType.GetField(name, Flags);
            if (field != null && TryConvertMemberValue(field.FieldType, value, out var convertedFieldValue))
            {
                field.SetValue(null, convertedFieldValue);
                return true;
            }
        }
        catch
        {
        }

        return false;
    }

    private static bool TrySetIndexedValue(object list, int index, object value)
    {
        try
        {
            var property = list.GetType().GetProperty("Item", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property != null && property.CanWrite)
            {
                property.SetValue(list, value, new object[] { index });
                return true;
            }
        }
        catch
        {
        }

        try
        {
            var method = list.GetType().GetMethod("set_Item", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (method != null)
            {
                method.Invoke(list, new object[] { index, value });
                return true;
            }
        }
        catch
        {
        }

        return false;
    }

    private static object? TryGetIndexedValue(object? list, int index)
    {
        if (list == null)
        {
            return null;
        }

        try
        {
            var property = list.GetType().GetProperty("Item", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property != null && property.CanRead)
            {
                return property.GetValue(list, new object[] { index });
            }
        }
        catch
        {
        }

        try
        {
            var method = list.GetType().GetMethod("get_Item", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (method != null)
            {
                return method.Invoke(list, new object[] { index });
            }
        }
        catch
        {
        }

        return null;
    }

    private static void ApplyMerchantCarryCash(TradeUIType targetType, ItemListData? merchantItemList, string source)
    {
        var targetCash = Math.Max(0, _merchantCarryCash.Value);
        if (targetCash <= 0 || targetType != TradeUIType.Shop || merchantItemList == null)
        {
            return;
        }

        var currentCash = TryGetItemListMoney(merchantItemList) ?? 0;
        if (currentCash >= targetCash)
        {
            return;
        }

        if (!TrySetMemberValue(merchantItemList, "money", targetCash))
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogWarning($"Merchant cash floor could not be applied from {source}.");
            }

            return;
        }

        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo($"Merchant cash floor applied from {currentCash} to {targetCash} via {source}.");
        }
    }

    private static void ApplyPlayerCarryWeightOverride(string source)
    {
        var playerInventory = TryGetPlayerHero()?.itemListData;
        if (playerInventory == null)
        {
            return;
        }

        var changed = false;
        var carryWeightCap = Math.Max(0f, _carryWeightCap.Value);
        var currentMaxWeight = TryGetItemListMaxWeight(playerInventory) ?? 0f;
        if (carryWeightCap > 0f && currentMaxWeight < carryWeightCap)
        {
            changed |= TrySetMemberValue(playerInventory, "maxWeight", carryWeightCap);
        }

        if (_ignoreCarryWeight.Value)
        {
            var currentWeight = TryGetItemListWeight(playerInventory) ?? 0f;
            if (Math.Abs(currentWeight) > 0.001f)
            {
                changed |= TrySetMemberValue(playerInventory, "weight", 0f);
            }
        }

        if (changed && _traceMode.Value && source != "Update")
        {
            LoggerInstance.LogInfo(
                $"Player carry weight override applied from {source}: weight={SafeFormatValue(TryGetItemListWeight(playerInventory))}, max={SafeFormatValue(TryGetItemListMaxWeight(playerInventory))}.");
        }
    }

    private static bool TryConvertMemberValue(Type targetType, object value, out object? convertedValue)
    {
        convertedValue = null;

        if (targetType == typeof(float))
        {
            var floatValue = TryConvertToFloat(value);
            if (floatValue.HasValue)
            {
                convertedValue = floatValue.Value;
                return true;
            }
        }
        else if (targetType == typeof(double))
        {
            var floatValue = TryConvertToFloat(value);
            if (floatValue.HasValue)
            {
                convertedValue = (double)floatValue.Value;
                return true;
            }
        }
        else if (targetType == typeof(int))
        {
            var intValue = TryConvertToInt(value);
            if (intValue.HasValue)
            {
                convertedValue = intValue.Value;
                return true;
            }
        }
        else if (targetType == typeof(long))
        {
            var intValue = TryConvertToInt(value);
            if (intValue.HasValue)
            {
                convertedValue = (long)intValue.Value;
                return true;
            }
        }
        else if (targetType == typeof(bool) && value is bool boolValue)
        {
            convertedValue = boolValue;
            return true;
        }

        return false;
    }

    private static string DescribeMethod(MethodBase method)
    {
        return $"{method.DeclaringType?.Name}.{method.Name}";
    }

    private static int ClampPercent(int value)
    {
        return Mathf.Clamp(value, 0, 100);
    }

    private static HeroData? TryGetPlayerHero()
    {
        try
        {
            return GameController.Instance?.worldData?.Player();
        }
        catch
        {
            return null;
        }
    }

    private static bool IsPlayerHero(HeroData? hero)
    {
        var player = TryGetPlayerHero();
        return player != null && hero != null && player == hero;
    }

    private static string GetWorldDateText(bool includeHour)
    {
        try
        {
            var worldData = GameController.Instance?.worldData;
            var worldTime = worldData?.worldTime;
            if (worldTime == null)
            {
                return "Date: unavailable";
            }

            var dateText = $"Date: Y{worldTime.year} M{worldTime.month} D{worldTime.day}";
            if (!includeHour)
            {
                return dateText;
            }

            return $"{dateText} H{worldData?.hour.ToString("0.##") ?? "?"}";
        }
        catch
        {
            return "Date: unavailable";
        }
    }

    private static string SafeFormatValue(object? value)
    {
        if (value == null)
        {
            return "null";
        }

        return value switch
        {
            float f => f.ToString("0.###"),
            double d => d.ToString("0.###"),
            _ => value.ToString() ?? "<null-string>"
        };
    }

    private static string FormatConfigFloat(float value)
    {
        return value.ToString("0.###");
    }

    private static int TryGetCollectionCount(object? value)
    {
        if (value == null)
        {
            return -1;
        }

        if (value is System.Collections.ICollection collection)
        {
            return collection.Count;
        }

        try
        {
            var countProperty = value.GetType().GetProperty(
                "Count",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            var reflectedCount = TryConvertToInt(countProperty?.GetValue(value));
            if (reflectedCount.HasValue)
            {
                return reflectedCount.Value;
            }
        }
        catch
        {
        }

        return -1;
    }

    private static string DescribeArgs(object[]? args)
    {
        if (args == null || args.Length == 0)
        {
            return "[]";
        }

        var parts = new string[args.Length];
        for (var i = 0; i < args.Length; i++)
        {
            parts[i] = $"{i}:{SafeFormatValue(args[i])}";
        }

        return "[" + string.Join(", ", parts) + "]";
    }
}
