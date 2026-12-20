public sealed partial class LongYinProMaxPlugin
{
    private static void GameControllerUpdatePostfix()
    {
        try
        {
            ApplyConfiguredMaxLoverCount("GameController.Update");
            TryObservePlayerMoneyChange();
            RepairLoverAchievementProgressIfEndingTriggered();
            EnsureDailySkillInsightBaseline();
            TryRunRealtimeSkillInsight();
            TryEvaluateCustomTalents();
            TryEvaluateThresholdTalent();
            TryUpdateBookWriterScaling("GameController.Update");
            TryUpdateContinuousBookCombineUi();
            TryRunPendingContinuousBookCombines();
            TryRunPendingBatchRoadUpgrade();
            TryUpdateBatchAreaUpgradeUi();
            UpdateTreasureChestChoiceSession();
            UpdateDialogFastForwardAssist();
            KeepPlayerHorseTurboReady("Update");
            ApplyPlayerCarryWeightOverride("Update");
            UpdateTreasureTradeUiState();
            UpdateGovernmentStorageRefreshAssist();
            UpdateYellowCraneCandidateRefreshAssist();
            UpdateBountyRefreshAssist();
            UpdateAuctionPreviewRefreshAssist();
            UpdateTreasureIdentifyBestValueAssist();
            UpdateBreakthroughRerollAssist();
            UpdateCraftRerollAssist();
            TrySyncExternalOverlay();

            if (Input.GetKeyDown(_dialogFastForwardAssistHotkey.Value))
            {
                ToggleDialogFastForwardAssist("hotkey");
            }

            if (Input.GetKeyDown(_freezeDateHotkey.Value))
            {
                ToggleFreezeDate("hotkey");
            }

            if (Input.GetKeyDown(_outsideBattleSpeedHotkey.Value))
            {
                CycleOutsideBattleSpeed();
            }

            if (_relationshipFeaturesEnabled.Value && _characterDataTestHotkeyEnabled.Value &&
                Input.GetKeyDown(CharacterDataTestHotkey))
            {
                GrantTeamIntelligenceMoneyTest();
                ApplyViewedHeroCharacterDataTest();
            }
        }
        finally
        {
            FlushDeferredRelationshipBonusLogs();
        }
    }
}
