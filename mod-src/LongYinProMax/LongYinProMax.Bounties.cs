public sealed partial class LongYinProMaxPlugin
{
    private static void BountyContributionRewardPrefix(
        MissionData targetMission,
        out BountyContributionRewardState __state)
    {
        __state = new BountyContributionRewardState();
        if (!_bountyContributionRewardHookReady ||
            targetMission == null ||
            targetMission.missionSourceType != MissionSourceType.Bounty ||
            (targetMission.missionBountyType != BountyType.ForceBounty &&
             targetMission.missionBountyType != BountyType.GovernBounty))
        {
            return;
        }

        var originalReward = targetMission.missionFameReward;
        if (originalReward <= 0f || float.IsNaN(originalReward) || float.IsInfinity(originalReward))
        {
            return;
        }

        var multiplier = GetBountyContributionMultiplier();
        if (Math.Abs(multiplier - 1f) < 0.0001f)
        {
            return;
        }

        var appliedReward = (float)Math.Min(float.MaxValue, originalReward * (double)multiplier);
        __state = new BountyContributionRewardState
        {
            Mission = targetMission,
            OriginalReward = originalReward,
            AppliedReward = appliedReward,
            IsApplied = true
        };
        targetMission.missionFameReward = appliedReward;

        LoggerInstance.LogInfo(
            $"[BountyReward] Scaled {targetMission.missionBountyType} contribution " +
            $"{SafeFormatValue(originalReward)} -> {SafeFormatValue(appliedReward)} (x{FormatConfigFloat(multiplier)}).");
    }

    private static void BountyContributionRewardPostfix(BountyContributionRewardState __state)
    {
        RestoreBountyContributionReward(__state);
    }

    private static Exception? BountyContributionRewardFinalizer(
        Exception? __exception,
        BountyContributionRewardState __state)
    {
        RestoreBountyContributionReward(__state);
        return __exception;
    }

    private static void RestoreBountyContributionReward(BountyContributionRewardState state)
    {
        if (!state.IsApplied || state.IsRestored || state.Mission == null)
        {
            return;
        }

        state.Mission.missionFameReward = state.OriginalReward;
        state.IsRestored = true;
    }

    private static float GetBountyContributionMultiplier()
    {
        var configured = _bountyContributionMultiplier.Value;
        if (float.IsNaN(configured) || float.IsInfinity(configured))
        {
            return 2f;
        }

        return Mathf.Clamp(configured, 0f, 999f);
    }

    private static void UpdateBountyRefreshAssist()
    {
        if (!_bountyRefreshHooksReady)
        {
            return;
        }

        var controller = BountyUIController.Instance;
        var panel = controller?.bountyUIPanel;
        if (controller == null ||
            panel == null ||
            !panel.activeInHierarchy ||
            !TryResolveBountyType(controller, out var bountyType) ||
            !IsBountyRefreshEnabled(bountyType))
        {
            return;
        }

        var freshButton = TryGetBountyFreshButton(controller);
        if (freshButton == null || freshButton.gameObject == null)
        {
            return;
        }

        freshButton.gameObject.SetActive(true);
        freshButton.interactable = true;

        if (Input.GetKeyDown(_bountyRefreshHotkey.Value))
        {
            controller.FreshBountyButtonClicked();
        }
    }

    private static Button? TryGetBountyFreshButton(BountyUIController controller)
    {
        var panel = controller?.bountyUIPanel;
        if (panel == null)
        {
            return null;
        }

        var directButton = panel.transform.Find("FreshButton")?.GetComponent<Button>();
        if (directButton != null)
        {
            return directButton;
        }

        var buttons = panel.GetComponentsInChildren<Button>(includeInactive: true);
        if (buttons == null)
        {
            return null;
        }

        foreach (var button in buttons)
        {
            if (button != null &&
                button.gameObject != null &&
                string.Equals(button.gameObject.name, "FreshButton", StringComparison.Ordinal))
            {
                return button;
            }
        }

        return null;
    }

    private static bool BountyFreshButtonClickedPrefix(BountyUIController __instance)
    {
        if (_bountyRefreshReentry ||
            !_bountyRefreshHooksReady ||
            __instance == null ||
            !TryResolveBountyType(__instance, out var bountyType) ||
            !IsBountyRefreshEnabled(bountyType))
        {
            return true;
        }

        var worldData = GameController.Instance?.worldData;
        var targetBuilding = __instance.targetBuildingData;
        if (worldData == null || targetBuilding == null)
        {
            return true;
        }

        var originalRefreshCount = worldData.monthFreshBountyTime;
        AreaBuildingData? buildingSnapshot;
        try
        {
            buildingSnapshot = targetBuilding.Clone() as AreaBuildingData;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning(
                $"[BountyRefresh] Snapshot failed for {bountyType}; leaving this click on the vanilla path: {DescribeCompatibilityException(ex)}");
            return true;
        }

        _bountyRefreshReentry = true;
        try
        {
            // Vanilla increments the counter before rebuilding the list, then disables
            // FreshButton whenever the resulting value is above zero. Starting at -1
            // lets the unmodified original path generate, clear, rebuild, and play its
            // sound while keeping the button usable for this invocation.
            worldData.monthFreshBountyTime = -1;
            __instance.FreshBountyButtonClicked();
            PushPlayerLog("委托列表已刷新");
            LoggerInstance.LogInfo(
                $"[BountyRefresh] Refreshed {bountyType} through the original button path; " +
                $"monthFreshBountyTime preserved at {originalRefreshCount}.");
            return false;
        }
        catch (Exception ex)
        {
            if (buildingSnapshot != null)
            {
                targetBuilding.missionDatas = buildingSnapshot.missionDatas;
                targetBuilding.missionNumCount = buildingSnapshot.missionNumCount;
            }

            try
            {
                __instance.FreshBounty();
            }
            catch (Exception rollbackEx)
            {
                LoggerInstance.LogWarning(
                    $"[BountyRefresh] Rollback UI rebuild failed: {DescribeCompatibilityException(rollbackEx)}");
            }

            PushPlayerLog(buildingSnapshot != null
                ? "委托刷新失败，原列表已恢复"
                : "委托刷新失败，请关闭窗口后重试");
            LoggerInstance.LogWarning(
                $"[BountyRefresh] Refresh failed for {bountyType}: {DescribeCompatibilityException(ex)}");
            return false;
        }
        finally
        {
            worldData.monthFreshBountyTime = originalRefreshCount;
            _bountyRefreshReentry = false;
        }
    }

    private static void BountyFreshPostfix(BountyUIController __instance)
    {
        if (!_bountyRefreshHooksReady ||
            __instance == null ||
            !TryResolveBountyType(__instance, out var bountyType) ||
            !IsBountyRefreshEnabled(bountyType))
        {
            return;
        }

        try
        {
            var freshButton = TryGetBountyFreshButton(__instance);
            if (freshButton != null)
            {
                freshButton.gameObject.SetActive(true);
                freshButton.interactable = true;
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning(
                $"[BountyRefresh] Could not keep the original {bountyType} refresh button enabled: {DescribeCompatibilityException(ex)}");
        }
    }

    private static bool TryResolveBountyType(BountyUIController controller, out BountyType bountyType)
    {
        bountyType = BountyType.NpcBounty;
        var targetBuilding = controller?.targetBuildingData;
        if (targetBuilding == null)
        {
            return false;
        }

        BountyType expectedType;
        switch (targetBuilding.buildingID)
        {
            case 0:
                expectedType = BountyType.ForceBounty;
                break;
            case 15:
                expectedType = BountyType.GovernBounty;
                break;
            case 18:
                expectedType = BountyType.CommonBounty;
                break;
            default:
                return false;
        }

        var missions = targetBuilding.missionDatas;
        if (missions != null && missions.Count > 0)
        {
            for (var i = 0; i < missions.Count; i++)
            {
                var mission = missions[i];
                if (mission == null)
                {
                    continue;
                }

                if (mission.missionBountyType != expectedType)
                {
                    return false;
                }
            }
        }

        bountyType = expectedType;
        return true;
    }

    private static bool IsBountyRefreshEnabled(BountyType bountyType)
    {
        return bountyType switch
        {
            BountyType.ForceBounty => _forceBountyRefreshEnabled.Value,
            BountyType.CommonBounty => _commonBountyRefreshEnabled.Value,
            BountyType.GovernBounty => _governBountyRefreshEnabled.Value,
            _ => false
        };
    }
}
