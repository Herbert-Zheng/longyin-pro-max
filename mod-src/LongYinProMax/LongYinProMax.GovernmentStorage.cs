public sealed partial class LongYinProMaxPlugin
{
    private static bool TryGetActiveGovernmentStorageTradeUi(out TradeUIController tradeUi)
    {
        tradeUi = null!;
        try
        {
            var candidate = TradeUIController.Instance;
            if (candidate == null ||
                candidate.tradeUI == null ||
                !candidate.tradeUI.activeInHierarchy ||
                candidate.tradeUIType != TradeUIType.GovernStorage)
            {
                return false;
            }

            _governmentStorageActiveLookupFailureLogged = false;
            tradeUi = candidate;
            return true;
        }
        catch (Exception ex)
        {
            if (!_governmentStorageActiveLookupFailureLogged)
            {
                _governmentStorageActiveLookupFailureLogged = true;
                LoggerInstance.LogWarning(
                    $"[Compatibility] Government storage page detection failed: {DescribeCompatibilityException(ex)}");
            }

            return false;
        }
    }

    private static void ResetGovernmentStorageRefreshUiState(string source)
    {
        _governmentStoragePlotController = null;
        _governmentStorageRefreshCreationFailed = false;
        _governmentStorageRefreshButtonReadyAt = 0f;
        SetOverlayObjectActive(_governmentStorageRefreshButtonRoot, false);

        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo($"[GovernmentStorage] UI reset from {source}.");
        }
    }

    private static void EnsureGovernmentStorageRefreshButton(TradeUIController tradeUi)
    {
        if (!_governmentStorageRefreshEnabled.Value || _governmentStorageRefreshCreationFailed)
        {
            return;
        }

        if (!TryResolveGovernmentStorageRefreshButtonLayout(
                tradeUi,
                out var expectedParent,
                out var buttonAnchor,
                out var buttonAnchoredPosition) ||
            expectedParent == null)
        {
            return;
        }

        if (_governmentStorageRefreshButtonRoot != null &&
            _governmentStorageRefreshButton != null &&
            _governmentStorageRefreshButtonLabel != null &&
            _governmentStorageRefreshButtonHost == expectedParent &&
            _governmentStorageRefreshButtonRoot.transform.parent == expectedParent)
        {
            _governmentStorageRefreshButton.interactable = !_governmentStorageRefreshBusy;
            _governmentStorageRefreshButtonLabel.text = _governmentStorageRefreshBusy ? "刷新中…" : "刷新";
            return;
        }

        DestroyGovernmentStorageRefreshButton();
        var buttonTemplate = FindTradeActionButtonTemplate(tradeUi);
        if (buttonTemplate == null)
        {
            return;
        }

        if (!TryCreateButtonTemplateButton(
                GovernmentStorageRefreshButtonName,
                expectedParent,
                buttonTemplate,
                buttonAnchor,
                buttonAnchor,
                new Vector2(0.5f, 0.5f),
                buttonAnchoredPosition,
                new Vector2(120f, 42f),
                "刷新",
                out _governmentStorageRefreshButtonRoot,
                out _governmentStorageRefreshButton,
                out _governmentStorageRefreshButtonLabel) ||
            _governmentStorageRefreshButtonRoot == null ||
            _governmentStorageRefreshButton == null ||
            _governmentStorageRefreshButtonLabel == null)
        {
            _governmentStorageRefreshCreationFailed = true;
            DestroyGovernmentStorageRefreshButton();
            LoggerInstance.LogWarning("[GovernmentStorage] Could not create the refresh button below the government item list.");
            return;
        }

        _governmentStorageRefreshButtonHost = expectedParent;
        ConfigureMaterialControlButtonLabel(_governmentStorageRefreshButtonLabel, 18);
        _governmentStorageRefreshButton.interactable = !_governmentStorageRefreshBusy;
        LoggerInstance.LogInfo("[GovernmentStorage] Refresh button created at the centered position below the government item list.");
    }

    private static bool TryResolveGovernmentStorageRefreshButtonLayout(
        TradeUIController tradeUi,
        out Transform? expectedParent,
        out Vector2 buttonAnchor,
        out Vector2 buttonAnchoredPosition)
    {
        expectedParent = null;
        buttonAnchor = new Vector2(0.5f, 0f);
        buttonAnchoredPosition = default;

        try
        {
            var storageList = tradeUi.rightList;
            var storageListObject = storageList?.gameObject;
            var storageListRect = storageListObject?.GetComponent<RectTransform>();
            var parentRect = storageListRect?.parent?.GetComponent<RectTransform>();
            if (storageListObject == null ||
                storageListRect == null ||
                parentRect == null ||
                !storageListObject.activeInHierarchy)
            {
                return false;
            }

            var canvas = storageListRect.GetComponentInParent<Canvas>();
            var camera = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : canvas.worldCamera;
            if (!TryGetAuctionPreviewScreenRect(storageListRect, camera, out var storageBounds))
            {
                return false;
            }

            var targetScreenPoint = new Vector2(storageBounds.center.x, storageBounds.yMin - 32f);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    parentRect,
                    targetScreenPoint,
                    camera,
                    out var targetLocalPoint))
            {
                return false;
            }

            var anchorReferenceLocalPoint = new Vector2(
                (buttonAnchor.x - parentRect.pivot.x) * parentRect.rect.width,
                (buttonAnchor.y - parentRect.pivot.y) * parentRect.rect.height);
            buttonAnchoredPosition = targetLocalPoint - anchorReferenceLocalPoint;
            expectedParent = parentRect.transform;
            return true;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning(
                $"[GovernmentStorage] Refresh button layout lookup failed: {DescribeCompatibilityException(ex)}");
            return false;
        }
    }

    private static void DestroyGovernmentStorageRefreshButton()
    {
        if (_governmentStorageRefreshButtonRoot != null)
        {
            try
            {
                _governmentStorageRefreshButtonRoot.SetActive(false);
                UnityEngine.Object.Destroy(_governmentStorageRefreshButtonRoot);
            }
            catch (Exception ex)
            {
                LoggerInstance.LogWarning($"[GovernmentStorage] Could not destroy stale refresh button: {ex.Message}");
            }
        }

        _governmentStorageRefreshButtonRoot = null;
        _governmentStorageRefreshButton = null;
        _governmentStorageRefreshButtonLabel = null;
        _governmentStorageRefreshButtonHost = null;
    }

    private static bool TryRefreshGovernmentStorage(string source)
    {
        if (_governmentStorageRefreshBusy ||
            !_governmentStorageRefreshHooksReady ||
            !_governmentStorageRefreshEnabled.Value ||
            !TryGetActiveGovernmentStorageTradeUi(out var tradeUi))
        {
            return false;
        }

        var plotController = _governmentStoragePlotController ?? PlotController.Instance;
        var gameController = GameController.Instance;
        var worldData = gameController?.worldData;
        if (plotController == null || gameController == null || worldData == null)
        {
            PushPlayerLog("官府仓库刷新失败：当前版本缺少兼容控制器");
            LoggerInstance.LogWarning("[GovernmentStorage] Refresh skipped because a required controller was unavailable.");
            return false;
        }

        _governmentStorageRefreshBusy = true;
        if (_governmentStorageRefreshButton != null)
        {
            _governmentStorageRefreshButton.interactable = false;
        }

        ItemListData? storageSnapshot = null;
        var itemsBefore = "unavailable";
        try
        {
            var storageBefore = worldData.governStorage;
            storageSnapshot = storageBefore?.Clone() as ItemListData;
            itemsBefore = DescribeGovernmentStorageItems(storageBefore);
            gameController.RefreshGovernStorage();
            var storageAfter = worldData.governStorage;
            if (storageAfter == null || TryGetCollectionCount(storageAfter.allItem) <= 0)
            {
                throw new InvalidOperationException("the original refresh generated an empty government storage list");
            }

            tradeUi.HideTradeUI();
            plotController.ShowGovernStorage();
            _governmentStoragePlotController = plotController;
            _governmentStorageRefreshButtonReadyAt = Time.unscaledTime + 0.2f;

            if (!TryGetActiveGovernmentStorageTradeUi(out _))
            {
                throw new InvalidOperationException("the government storage UI did not reopen after refresh");
            }

            var itemsAfter = DescribeGovernmentStorageItems(worldData.governStorage);
            PushPlayerLog("官府仓库已刷新");
            LoggerInstance.LogInfo(
                $"[GovernmentStorage] Refreshed from {source}: before=[{itemsBefore}], after=[{itemsAfter}]. " +
                "The trade cart was reset and no contribution was spent by the mod.");
            return true;
        }
        catch (Exception ex)
        {
            if (storageSnapshot != null)
            {
                worldData.governStorage = storageSnapshot;
            }

            try
            {
                tradeUi.HideTradeUI();
                plotController.ShowGovernStorage();
                _governmentStoragePlotController = plotController;
            }
            catch (Exception reopenEx)
            {
                LoggerInstance.LogWarning(
                    $"[GovernmentStorage] Rollback UI reopen also failed: {DescribeCompatibilityException(reopenEx)}");
            }

            PushPlayerLog(storageSnapshot != null
                ? "官府仓库刷新失败，原物品已恢复"
                : "官府仓库刷新失败，请退出后重新进入");
            LoggerInstance.LogWarning(
                $"[GovernmentStorage] Refresh failed from {source}: {DescribeCompatibilityException(ex)}");
            return false;
        }
        finally
        {
            _governmentStorageRefreshBusy = false;
            if (_governmentStorageRefreshButton != null)
            {
                _governmentStorageRefreshButton.interactable = true;
            }
        }
    }

    private static string DescribeGovernmentStorageItems(ItemListData? itemList)
    {
        if (itemList?.allItem == null)
        {
            return "none";
        }

        var items = new List<string>();
        foreach (var item in itemList.allItem)
        {
            if (item == null)
            {
                continue;
            }

            items.Add($"{item.name ?? "?"}#{item.itemID}/L{item.itemLv}/R{item.rareLv}");
        }

        return items.Count > 0 ? string.Join(",", items) : "empty";
    }

    private static void UpdateGovernmentStorageRefreshAssist()
    {
        if (!_governmentStorageRefreshHooksReady ||
            !_governmentStorageRefreshEnabled.Value ||
            !TryGetActiveGovernmentStorageTradeUi(out var tradeUi))
        {
            SetOverlayObjectActive(_governmentStorageRefreshButtonRoot, false);
            return;
        }

        if (Input.GetKeyDown(_governmentStorageRefreshHotkey.Value))
        {
            TryRefreshGovernmentStorage("hotkey");
            return;
        }

        if (Time.unscaledTime < _governmentStorageRefreshButtonReadyAt)
        {
            return;
        }

        EnsureGovernmentStorageRefreshButton(tradeUi);
        SetOverlayObjectActive(_governmentStorageRefreshButtonRoot, true);
    }

    private static void ShowGovernmentStoragePostfix(PlotController __instance)
    {
        if (__instance == null)
        {
            return;
        }

        _governmentStoragePlotController = __instance;
        _governmentStorageRefreshCreationFailed = false;
        _governmentStorageActiveLookupFailureLogged = false;
        _governmentStorageRefreshButtonReadyAt = Time.unscaledTime + 0.2f;
    }
}
