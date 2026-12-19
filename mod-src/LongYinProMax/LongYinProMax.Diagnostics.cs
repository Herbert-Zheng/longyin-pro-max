public sealed partial class LongYinProMaxPlugin
{
    private static bool IsTreasureChestTraceEnabled()
    {
        return _traceMode.Value && _traceTreasureChestEvents.Value;
    }

    private static bool ShouldSkipTreasureChestChoiceForOriginalReward(ItemData? item)
    {
        if (item == null)
        {
            return false;
        }

        try
        {
            if (item.type == ItemType.Book)
            {
                return true;
            }
        }
        catch
        {
        }

        var itemTypeName = TryGetItemTypeName(item);
        if (string.Equals(itemTypeName, nameof(ItemType.Book), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var itemName = item.name;
        return !string.IsNullOrWhiteSpace(itemName) &&
               (itemName.Contains("秘籍", StringComparison.Ordinal) ||
                itemName.Contains("秘笈", StringComparison.Ordinal) ||
                itemName.Contains("功法", StringComparison.Ordinal));
    }

    private static string? TryGetItemTypeName(ItemData? item)
    {
        if (item == null)
        {
            return null;
        }

        try
        {
            return Enum.GetName(typeof(ItemType), item.type) ?? item.type.ToString();
        }
        catch
        {
        }

        return SafeGetMemberValue(item, "type")?.ToString();
    }

    private static void TraceTreasureChestEvent(string stage, HeroData? targetHero, ItemData? itemData, int treasureChestClickTime, bool? skipManageItemPoison, string? extra = null)
    {
        if (!IsTreasureChestTraceEnabled())
        {
            return;
        }

        var player = TryGetPlayerHero();
        var plotController = PlotController.Instance;
        var session = _activeTreasureChestChoiceSession;
        var sessionSummary = session == null
            ? "inactive"
            : $"active(resolved={session.Resolved}, options={session.Options.Count}, pending={session.PendingClickConfirm}, lastChoice={SafeFormatValue(session.LastObservedChoiceParam)})";
        var plotSummary = plotController == null
            ? "plot=unavailable"
            : $"plotChoiceNow={SafeFormatValue(TryGetChoiceParam(plotController.nowChoice))}, plotChoiceNew={SafeFormatValue(TryGetChoiceParam(plotController.newChoice))}, plotText={SafeFormatValue(TryReadPlotText(plotController))}";

        LoggerInstance.LogInfo(
            $"[TRACE][TreasureChest] {stage}: " +
            $"target={TryGetHeroName(targetHero)}/{SafeFormatValue(TryGetHeroId(targetHero))}, " +
            $"player={TryGetHeroName(player)}/{SafeFormatValue(TryGetHeroId(player))}, " +
            $"item={DescribeItemSummary(itemData)}, chestClick={treasureChestClickTime}, " +
            $"skipManageItemPoison={SafeFormatValue(skipManageItemPoison)}, session={sessionSummary}, {plotSummary}" +
            $"{(string.IsNullOrWhiteSpace(extra) ? string.Empty : $", {extra}")}");
    }

    private static void TraceDialogFastForwardEvent(string stage, PlotController? plotController, string? extra = null)
    {
        if (!IsDialogFastForwardTraceEnabled())
        {
            return;
        }

        var summary = plotController == null
            ? "plot=unavailable"
            : $"skipButtonActive={SafeFormatValue(plotController.plotSkipButton != null && plotController.plotSkipButton.activeInHierarchy)}, " +
              $"plotSkipping={SafeFormatValue(plotController.plotSkipping)}, plotChoiceShowing={SafeFormatValue(plotController.plotChoiceShowing)}, " +
              $"choiceNow={SafeFormatValue(TryGetChoiceParam(plotController.nowChoice))}, choiceNew={SafeFormatValue(TryGetChoiceParam(plotController.newChoice))}, " +
              $"plotText={SafeFormatValue(TryReadPlotText(plotController))}";

        LoggerInstance.LogInfo(
            $"[TRACE][DialogFastForward] {stage}: {summary}" +
            $"{(string.IsNullOrWhiteSpace(extra) ? string.Empty : $", {extra}")}");
    }

    private static bool IsLoverBattlePrepTraceEnabled()
    {
        return _traceMode.Value && _traceLoverBattlePrep.Value;
    }

    private static bool ShouldTraceLoverBattlePrepare(string? fightEndCall)
    {
        return IsLoverBattlePrepTraceEnabled() &&
               string.Equals(fightEndCall, nameof(PlotController.PlotStartLoverResultFightResult), StringComparison.Ordinal);
    }

    private static bool TryBypassOverflowLoverHomeBattle(BattleController? controller, string? fightEndCall, string source)
    {
        if (!_relationshipFeaturesEnabled.Value || !_blockOverflowLoverHomeBattle.Value ||
            !string.Equals(fightEndCall, nameof(PlotController.PlotStartLoverResultFightResult), StringComparison.Ordinal))
        {
            return false;
        }

        var player = TryGetPlayerHero();
        if (player == null)
        {
            return false;
        }

        var loverCount = GetPlayerLoverCount(player);

        var plotController = PlotController.Instance;
        if (plotController == null)
        {
            LoggerInstance.LogWarning(
                $"Overflow lover home battle bypass could not resolve because PlotController.Instance is unavailable from {source}. loverCount={loverCount}.");
            return false;
        }

        var playerTeamId = 0;
        try
        {
            if (controller != null)
            {
                playerTeamId = controller.GetPlayerControlTeamID();
            }
        }
        catch
        {
        }

        var winTeamId = playerTeamId.ToString();
        try
        {
            LoggerInstance.LogWarning(
                $"Blocked lover home battle from {source}: loverCount={loverCount}, syntheticWinTeamID={winTeamId}.");
            PushPlayerLog("Mod: 已拦截回家情缘围攻事件");
            plotController.PlotStartLoverResultFightResult(winTeamId);
            return true;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning(
                $"Lover home battle bypass failed from {source}: loverCount={loverCount}, syntheticWinTeamID={winTeamId}, error={ex.Message}.");
            return false;
        }
    }

    private static string DescribeBattleControllerForLoverBattleTrace(BattleController? controller)
    {
        if (controller == null)
        {
            return "battle=unavailable";
        }

        var maxHeroNum = TryConvertToInt(SafeGetMemberValue(controller, "maxHeroNum"));
        var fightEndCall = TryReadStringMember(controller, new[] { "fightEndCallFuc" });
        return
            $"fightEndCall={SafeFormatValue(fightEndCall)}, " +
            $"maxHeroNum={SafeFormatValue(maxHeroNum)}, " +
            $"teamMemJoinBattleNum={DescribeSimpleCollectionForLoverBattleTrace(SafeGetMemberValue(controller, "teamMemJoinBattleNum"))}";
    }

    private static string DescribeHeroGroupListForLoverBattleTrace(object? groups)
    {
        if (groups == null)
        {
            return "null";
        }

        if (groups is not System.Collections.IEnumerable enumerable)
        {
            return SafeFormatValue(groups);
        }

        var parts = new List<string>();
        var index = 0;
        foreach (var group in enumerable)
        {
            parts.Add($"{index}:{DescribeHeroListForLoverBattleTrace(group)}");
            index++;
        }

        var count = TryGetCollectionCount(groups);
        return $"count={(count >= 0 ? count : index)}, groups=[{string.Join(" || ", parts)}]";
    }

    private static string DescribeHeroListForLoverBattleTrace(object? heroes)
    {
        if (heroes == null)
        {
            return "null";
        }

        if (heroes is not System.Collections.IEnumerable enumerable)
        {
            return SafeFormatValue(heroes);
        }

        var parts = new List<string>();
        var index = 0;
        foreach (var entry in enumerable)
        {
            parts.Add($"{index}:{DescribeHeroForLoverBattleTrace(entry as HeroData)}");
            index++;
        }

        var count = TryGetCollectionCount(heroes);
        return $"count={(count >= 0 ? count : index)}, heroes=[{string.Join(" || ", parts)}]";
    }

    private static string DescribeTeamPrepareDataForLoverBattleTrace(object? prepareData)
    {
        if (prepareData == null)
        {
            return "null";
        }

        if (prepareData is not System.Collections.IEnumerable enumerable)
        {
            return SafeFormatValue(prepareData);
        }

        var parts = new List<string>();
        var index = 0;
        foreach (var entry in enumerable)
        {
            var hero = SafeGetMemberValue(entry, "heroData") as HeroData;
            var teamId = TryConvertToInt(SafeGetMemberValue(entry, "teamID"));
            var enterBattle = TryConvertToBool(SafeGetMemberValue(entry, "enterBattle"));
            var enterBattleTime = TryConvertToFloat(SafeGetMemberValue(entry, "enterBattleTime"));
            parts.Add(
                $"{index}:team={SafeFormatValue(teamId)}, enter={SafeFormatValue(enterBattle)}, " +
                $"enterTime={SafeFormatValue(enterBattleTime)}, hero={DescribeHeroForLoverBattleTrace(hero)}");
            index++;
        }

        var count = TryGetCollectionCount(prepareData);
        return $"count={(count >= 0 ? count : index)}, entries=[{string.Join(" || ", parts)}]";
    }

    private static string DescribeSimpleCollectionForLoverBattleTrace(object? value)
    {
        if (value == null)
        {
            return "null";
        }

        if (value is not System.Collections.IEnumerable enumerable || value is string)
        {
            return SafeFormatValue(value);
        }

        var parts = new List<string>();
        foreach (var entry in enumerable)
        {
            parts.Add(SafeFormatValue(entry));
        }

        var count = TryGetCollectionCount(value);
        return $"count={(count >= 0 ? count : parts.Count)}, values=[{string.Join(", ", parts)}]";
    }

    private static string DescribeHeroForLoverBattleTrace(HeroData? hero)
    {
        if (hero == null)
        {
            return "null";
        }

        var dead = TryConvertToBool(SafeGetMemberValue(hero, "dead"));
        var lover = TryConvertToBool(SafeGetMemberValue(hero, "Lover"));
        var preLovers = SafeGetMemberValue(hero, "PreLovers");
        var preLoverCount = TryGetCollectionCount(preLovers);
        var teamLeader = TryConvertToInt(SafeGetMemberValue(hero, "teamLeader"));

        return
            $"{TryGetHeroName(hero)}/{SafeFormatValue(TryGetHeroId(hero))}" +
            $"(inTeam={SafeFormatValue(TryIsHeroInTeam(hero))}, recruit={SafeFormatValue(TryIsHeroRecruitedByPlayer(hero))}, " +
            $"dead={SafeFormatValue(dead)}, lover={SafeFormatValue(lover)}, preLovers={SafeFormatValue(preLoverCount >= 0 ? preLoverCount : null)}, " +
            $"teamLeader={SafeFormatValue(teamLeader)})";
    }

    private static string? TryReadPlotText(PlotController? plotController)
    {
        if (plotController == null)
        {
            return null;
        }

        var directText = TryReadStringMember(plotController, new[] { "plotText", "PlotText" });
        if (!string.IsNullOrWhiteSpace(directText))
        {
            return directText;
        }

        foreach (var memberName in new[] { "nowPlot", "newPlot", "plotData", "nowPlotData", "showPlotData" })
        {
            var plotData = SafeGetMemberValue(plotController, memberName);
            var plotText = TryReadStringMember(plotData, new[] { "plotText", "PlotText" });
            if (!string.IsNullOrWhiteSpace(plotText))
            {
                return plotText;
            }
        }

        return null;
    }

    private static int GetCraftMajorTier(ItemData? item)
    {
        if (item == null)
        {
            return int.MinValue;
        }

        return item.itemLv + 1;
    }
}
