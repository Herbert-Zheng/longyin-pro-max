public sealed partial class LongYinProMaxPlugin
{
    private static void TryUpdateBatchAreaUpgradeUi()
    {
        if (!_batchAreaUpgradeEnabled.Value)
        {
            DestroyBatchAreaUpgradeButton();
            return;
        }

        AreaBuildController? buildController;
        AreaController? areaController;
        try
        {
            buildController = AreaBuildController.Instance;
            areaController = AreaController.Instance;
        }
        catch
        {
            DestroyBatchAreaUpgradeButton();
            return;
        }

        var originalButton = buildController?.buildModeButton;
        var area = areaController?.areaData;
        if (buildController == null || originalButton == null || area == null)
        {
            if (_batchAreaUpgradeButtonRoot != null)
            {
                _batchAreaUpgradeButtonRoot.SetActive(false);
            }
            return;
        }

        var hammerVisible = originalButton.activeInHierarchy;
        var buildManagementVisible = hammerVisible && buildController.buildMode;
        if (!buildManagementVisible)
        {
            if (_batchAreaUpgradeButtonRoot != null)
            {
                _batchAreaUpgradeButtonRoot.SetActive(false);
            }
            return;
        }

        if (!EnsureBatchAreaUpgradeButton(buildController))
        {
            return;
        }

        _batchAreaUpgradeButtonRoot?.SetActive(buildManagementVisible);
        if (_batchAreaUpgradeButton != null)
        {
            _batchAreaUpgradeButton.interactable = !_batchAreaUpgradeBusy;
        }
    }

    private static bool EnsureBatchAreaUpgradeButton(AreaBuildController buildController)
    {
        var originalButton = buildController.buildModeButton;
        var parent = originalButton?.transform?.parent;
        var hammerRect = originalButton?.GetComponent<RectTransform>();
        if (originalButton == null || parent == null || hammerRect == null)
        {
            return false;
        }

        var buttonSize = new Vector2(150f, 44f);
        var buttonPosition = hammerRect.anchoredPosition + new Vector2(
            hammerRect.rect.width * (1f - hammerRect.pivot.x) +
                buttonSize.x * hammerRect.pivot.x +
                160f,
            (hammerRect.rect.height - buttonSize.y) * (0.5f - hammerRect.pivot.y));

        if (_batchAreaUpgradeButtonRoot != null &&
            _batchAreaUpgradeButton != null &&
            _batchAreaUpgradeButtonLabel != null &&
            _batchAreaUpgradeButtonRoot.transform.parent == parent)
        {
            var buttonRect = _batchAreaUpgradeButtonRoot.GetComponent<RectTransform>();
            if (buttonRect != null)
            {
                buttonRect.anchorMin = hammerRect.anchorMin;
                buttonRect.anchorMax = hammerRect.anchorMax;
                buttonRect.pivot = hammerRect.pivot;
                buttonRect.anchoredPosition = buttonPosition;
                buttonRect.sizeDelta = buttonSize;
            }
            return true;
        }

        DestroyBatchAreaUpgradeButton();
        var templateText = FindUiTextTemplate(originalButton) ?? FindUiTextTemplate(parent.gameObject);
        if (templateText == null)
        {
            return false;
        }

        var created = TryCreateSafeStyledButton(
            BatchAreaUpgradeButtonName,
            parent,
            null,
            templateText,
            hammerRect.anchorMin,
            hammerRect.anchorMax,
            hammerRect.pivot,
            buttonPosition,
            buttonSize,
            "全部升级",
            out _batchAreaUpgradeButtonRoot,
            out _batchAreaUpgradeButton,
            out _batchAreaUpgradeButtonLabel);
        if (created)
        {
            LoggerInstance.LogInfo(
                $"[Construction] Compact batch upgrade button created to the right of hammer under {parent.gameObject.name}.");
        }

        return created;
    }

    private static void DestroyBatchAreaUpgradeButton()
    {
        if (_batchAreaUpgradeButtonRoot != null)
        {
            UnityEngine.Object.Destroy(_batchAreaUpgradeButtonRoot);
        }

        _batchAreaUpgradeButtonRoot = null;
        _batchAreaUpgradeButton = null;
        _batchAreaUpgradeButtonLabel = null;
    }

    private static void TryBatchUpgradeCurrentArea()
    {
        if (_batchAreaUpgradeBusy)
        {
            return;
        }

        var area = AreaController.Instance?.areaData;
        var gameController = GameController.Instance;
        if (area == null || gameController == null)
        {
            PushPlayerLog("【一键建设】：当前城市或门派建设数据尚未就绪。");
            return;
        }

        var candidates = new List<AreaUpgradeCandidate>();
        CollectAreaUpgradeCandidates(area, candidates);
        AddNativeRoadUpgradeCandidate(area, gameController, candidates);

        candidates.Sort(CompareAreaUpgradeCandidates);
        var upgradedCount = 0;
        _batchAreaUpgradeBusy = true;
        foreach (var candidate in candidates)
        {
            try
            {
                if (TryUpgradeAreaCandidateLikeHammer(candidate))
                {
                    upgradedCount++;
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.LogWarning(
                    $"[Construction] Skipped one batch candidate at ({candidate.Row},{candidate.Column}): {DescribeCompatibilityException(ex)}");
            }
        }

        if (_pendingBatchRoadUpgradeData != null)
        {
            _pendingBatchAreaUpgradedCount = upgradedCount;
            return;
        }

        FinishBatchAreaUpgrade(upgradedCount);
    }

    private static void FinishBatchAreaUpgrade(int upgradedCount)
    {
        _pendingBatchRoadUpgradeData = null;
        _pendingBatchRoadUpgradeReadyFrame = -1;
        _pendingBatchRoadUpgradeAttemptsRemaining = 0;
        _pendingBatchAreaUpgradedCount = 0;
        _batchAreaUpgradeBusy = false;
        AreaController.Instance?.RefreshAreaBuildingChoiceInfo();
        AreaController.Instance?.FreshAreaInfo(true);
        PushPlayerLog(upgradedCount > 0
            ? $"【一键建设】：已按优先级安排 {upgradedCount} 项建筑或道路升级。"
            : "【一键建设】：当前没有可选中升级的建筑或道路。");
    }

    private static void CollectAreaUpgradeCandidates(
        AreaData area,
        List<AreaUpgradeCandidate> candidates)
    {
        var buildingTiles = area.areaTiles;
        if (buildingTiles != null)
        {
            for (var tileIndex = 0; tileIndex < buildingTiles.Count; tileIndex++)
            {
                var tile = buildingTiles[tileIndex];
                if (tile?.building == null)
                {
                    continue;
                }

                AddAreaUpgradeCandidate(candidates, new AreaUpgradeCandidate
                {
                    Tile = tile,
                    Tier = GetAreaBatchUpgradeTier(tile),
                    Row = tile.row,
                    Column = tile.column,
                    IsRoad = false
                });
            }
        }

        var roadTiles = area.roadTiles;
        if (roadTiles == null)
        {
            return;
        }

        for (var tileIndex = 0; tileIndex < roadTiles.Count; tileIndex++)
        {
            var roadTileId = roadTiles[tileIndex];
            var tile = ResolveAreaRoadTile(area, roadTileId);
            if (tile == null || tile.tileType != AreaTileType.Road || tile.areaRoadData == null)
            {
                continue;
            }

            AddAreaUpgradeCandidate(candidates, new AreaUpgradeCandidate
            {
                Tile = tile,
                Tier = 3,
                Row = tile.row,
                Column = tile.column,
                IsRoad = true
            });
        }
    }

    private static void AddNativeRoadUpgradeCandidate(
        AreaData area,
        GameController gameController,
        List<AreaUpgradeCandidate> candidates)
    {
        AreaTileData? targetRoadTile;
        try
        {
            targetRoadTile = gameController.GetAreaRandomRoadTile(area);
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning(
                $"[Construction] Native road candidate selection failed for area {area.areaID}: {DescribeCompatibilityException(ex)}");
            return;
        }

        if (targetRoadTile == null ||
            targetRoadTile.tileType != AreaTileType.Road ||
            targetRoadTile.areaRoadData == null)
        {
            return;
        }

        AddAreaUpgradeCandidate(candidates, new AreaUpgradeCandidate
        {
            Tile = targetRoadTile,
            Tier = 3,
            Row = targetRoadTile.row,
            Column = targetRoadTile.column,
            IsRoad = true
        });
    }

    private static AreaTileData? ResolveAreaRoadTile(AreaData area, int roadTileId)
    {
        var areaTiles = area.areaTiles;
        if (areaTiles == null || roadTileId < 0)
        {
            return null;
        }

        if (roadTileId < areaTiles.Count)
        {
            var indexedTile = areaTiles[roadTileId];
            if (indexedTile != null && indexedTile.tileType == AreaTileType.Road)
            {
                return indexedTile;
            }
        }

        var mapWidth = area.mapWidth;
        if (mapWidth > 0)
        {
            try
            {
                var row = roadTileId / mapWidth;
                var column = roadTileId % mapWidth;
                var coordinateTile = area.GetTile(column, row);
                if (coordinateTile != null && coordinateTile.tileType == AreaTileType.Road)
                {
                    return coordinateTile;
                }
            }
            catch
            {
            }
        }

        for (var index = 0; index < areaTiles.Count; index++)
        {
            var tile = areaTiles[index];
            if (tile == null || tile.tileType != AreaTileType.Road)
            {
                continue;
            }

            if (mapWidth > 0 && tile.row * mapWidth + tile.column == roadTileId)
            {
                return tile;
            }
        }

        return null;
    }

    private static void AddAreaUpgradeCandidate(
        List<AreaUpgradeCandidate> candidates,
        AreaUpgradeCandidate candidate)
    {
        if (candidates.Any(existing =>
                SameAreaTileIdentity(existing.Tile, candidate.Tile) ||
                existing.IsRoad && candidate.IsRoad &&
                SameAreaRoadIdentity(existing.Tile, candidate.Tile)))
        {
            return;
        }

        candidates.Add(candidate);
    }

    private static bool SameAreaRoadIdentity(AreaTileData? left, AreaTileData? right)
    {
        var leftRoad = left?.areaRoadData;
        var rightRoad = right?.areaRoadData;
        if (ReferenceEquals(leftRoad, rightRoad))
        {
            return leftRoad != null;
        }

        if (leftRoad == null || rightRoad == null)
        {
            return false;
        }

        try
        {
            var leftPointer = leftRoad.Pointer;
            var rightPointer = rightRoad.Pointer;
            if (leftPointer != IntPtr.Zero && leftPointer == rightPointer)
            {
                return true;
            }
        }
        catch
        {
        }

        return leftRoad.areaID == rightRoad.areaID;
    }

    private static bool SameAreaTileIdentity(AreaTileData? left, AreaTileData? right)
    {
        if (ReferenceEquals(left, right))
        {
            return left != null;
        }

        if (left == null || right == null)
        {
            return false;
        }

        try
        {
            var leftPointer = left.Pointer;
            var rightPointer = right.Pointer;
            if (leftPointer != IntPtr.Zero && leftPointer == rightPointer)
            {
                return true;
            }
        }
        catch
        {
        }

        return left.areaID == right.areaID &&
            left.row == right.row &&
            left.column == right.column;
    }

    private static bool TryUpgradeAreaCandidateLikeHammer(AreaUpgradeCandidate candidate)
    {
        var buildController = AreaBuildController.Instance;
        var areaController = AreaController.Instance;
        var gameController = GameController.Instance;
        if (buildController == null || areaController == null || gameController == null || candidate?.Tile == null)
        {
            return false;
        }

        if (candidate.IsRoad && candidate.Tile.tileType == AreaTileType.Road)
        {
            var targetRoadTile = candidate.Tile;
            var areaRoadData = targetRoadTile.areaRoadData;
            if (!CanUpgradeAreaRoad(areaRoadData))
            {
                return false;
            }

            var timeBefore = areaRoadData.upgradeTimeLeft;
            var levelBefore = areaRoadData.roadLv;
            var targetGrid = areaController.FindGrid(targetRoadTile);
            if (targetGrid == null)
            {
                return false;
            }

            // Road upgrades are exposed by the native hammer choice menu rather
            // than by a non-null AreaBuildingData. Invoking the native choice
            // preserves the same validation, resource deduction, and scheduling
            // path as a manual road click without passing an invalid null target.
            buildController.SetBuildTarget(targetGrid);
            QueuePendingNativeRoadUpgrade(areaRoadData, timeBefore, levelBefore);
            return false;
        }

        var building = candidate.Tile.building;
        if (building == null || !gameController.BuildingCanUpgrade(building))
        {
            return false;
        }

        var buildingTimeBefore = building.upgradeTimeLeft;
        var buildingLevelBefore = building.lv;
        buildController.PlayerUpgradeBuilding(building);
        return building.upgradeTimeLeft != buildingTimeBefore || building.lv != buildingLevelBefore;
    }

    private static void QueuePendingNativeRoadUpgrade(
        AreaRoadData roadData,
        int timeBefore,
        int levelBefore)
    {
        _pendingBatchRoadUpgradeData = roadData;
        _pendingBatchRoadUpgradeTimeBefore = timeBefore;
        _pendingBatchRoadUpgradeLevelBefore = levelBefore;
        _pendingBatchRoadUpgradeReadyFrame = Time.frameCount + 1;
        _pendingBatchRoadUpgradeAttemptsRemaining = 30;
    }

    private static void TryRunPendingBatchRoadUpgrade()
    {
        var roadData = _pendingBatchRoadUpgradeData;
        if (roadData == null || Time.frameCount < _pendingBatchRoadUpgradeReadyFrame)
        {
            return;
        }

        if (roadData.upgradeTimeLeft != _pendingBatchRoadUpgradeTimeBefore ||
            roadData.roadLv != _pendingBatchRoadUpgradeLevelBefore)
        {
            LoggerInstance.LogInfo(
                $"[Construction] Native road upgrade started: area={roadData.areaID}, " +
                $"level={_pendingBatchRoadUpgradeLevelBefore}->{roadData.roadLv}, " +
                $"time={_pendingBatchRoadUpgradeTimeBefore}->{roadData.upgradeTimeLeft}.");
            FinishBatchAreaUpgrade(_pendingBatchAreaUpgradedCount + 1);
            return;
        }

        var buildController = AreaBuildController.Instance;
        if (buildController != null && TryInvokeNativeRoadUpgradeChoice(buildController))
        {
            // The native choice can finish on the following Unity frame. Do not
            // count a button invocation as a successful road transaction until
            // the native road data actually changes.
            _pendingBatchRoadUpgradeReadyFrame = Time.frameCount + 1;
            _pendingBatchRoadUpgradeAttemptsRemaining--;
            return;
        }

        _pendingBatchRoadUpgradeAttemptsRemaining--;
        if (_pendingBatchRoadUpgradeAttemptsRemaining > 0)
        {
            return;
        }

        LoggerInstance.LogInfo(
            "[Construction] Native road upgrade choice stayed unavailable or disabled; the batch left the road unchanged.");
        FinishBatchAreaUpgrade(_pendingBatchAreaUpgradedCount);
    }

    private static bool TryInvokeNativeRoadUpgradeChoice(AreaBuildController buildController)
    {
        var choiceGrid = buildController?.buildChoiceGrid;
        if (choiceGrid == null)
        {
            return false;
        }

        var buttons = choiceGrid.GetComponentsInChildren<Button>(includeInactive: true);
        if (buttons == null)
        {
            return false;
        }

        foreach (var button in buttons)
        {
            if (button?.gameObject == null || !button.gameObject.activeInHierarchy || !button.interactable)
            {
                continue;
            }

            if ((_batchAreaUpgradeButton != null && button == _batchAreaUpgradeButton) ||
                (_batchAreaUpgradeButtonRoot != null && button.gameObject == _batchAreaUpgradeButtonRoot))
            {
                continue;
            }

            var labels = button.gameObject.GetComponentsInChildren<Text>(includeInactive: true);
            if (labels == null)
            {
                continue;
            }

            var isUpgradeChoice = false;
            foreach (var label in labels)
            {
                var normalized = new string((label?.text ?? string.Empty)
                    .Where(character => !char.IsWhiteSpace(character))
                    .ToArray());
                if (string.Equals(normalized, "升级", StringComparison.Ordinal))
                {
                    isUpgradeChoice = true;
                    break;
                }
            }

            if (!isUpgradeChoice)
            {
                continue;
            }

            // Invoke the original Unity event rather than guessing which
            // GameObject the native callback expects. This is the same path a
            // real pointer click takes, including any prefab-bound argument.
            button.onClick.Invoke();
            return true;
        }

        return false;
    }

    private static bool CanUpgradeAreaRoad(AreaRoadData? areaRoadData)
    {
        if (areaRoadData == null || areaRoadData.upgradeTimeLeft > 0 || areaRoadData.roadLv >= 10)
        {
            return false;
        }

        try
        {
            if (areaRoadData.GetUpgradeTime() <= 0)
            {
                return false;
            }

            var upgradeCosts = areaRoadData.GetUpgradeCostResource();
            return upgradeCosts != null && upgradeCosts.Count > 0;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning(
                $"[Construction] Could not read native road upgrade eligibility for area {areaRoadData.areaID}: {DescribeCompatibilityException(ex)}");
            return false;
        }
    }

    private static int GetAreaBatchUpgradeTier(AreaTileData tile)
    {
        var building = tile.building;
        if (building == null)
        {
            return 3;
        }

        AreaBuildingDataBase? dataBase = null;
        try
        {
            dataBase = building.DataBase();
        }
        catch
        {
        }

        if (tile.tileType == AreaTileType.MainBuilding || dataBase?.forceCenter == true)
        {
            return 0;
        }

        if (building.noCancel)
        {
            return 1;
        }

        return 2;
    }

    private static int CompareAreaUpgradeCandidates(AreaUpgradeCandidate left, AreaUpgradeCandidate right)
    {
        var tierComparison = left.Tier.CompareTo(right.Tier);
        if (tierComparison != 0)
        {
            return tierComparison;
        }

        var rowComparison = left.Row.CompareTo(right.Row);
        return rowComparison != 0 ? rowComparison : left.Column.CompareTo(right.Column);
    }
}
