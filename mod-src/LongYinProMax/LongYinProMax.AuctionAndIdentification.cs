public sealed partial class LongYinProMaxPlugin
{
    private static bool TryRefreshAuctionPreview(string source, bool requireVisible = true)
    {
        if (_auctionPreviewRefreshBusy ||
            !_auctionPreviewRefreshEnabled.Value ||
            requireVisible && !IsAuctionPreviewVisible())
        {
            return false;
        }

        var controller = _auctionPreviewController;
        if (controller == null)
        {
            return false;
        }

        if (!TryGetAuctionPreviewChooseItemContainer(out var chooseItemContainer) || chooseItemContainer == null)
        {
            PushPlayerLog("拍卖展品刷新失败：当前版本缺少兼容展品容器");
            LoggerInstance.LogWarning(
                "Auction preview refresh safely skipped because ChooseController.targetGrid was unavailable.");
            return false;
        }

        _auctionPreviewRefreshBusy = true;
        var player = TryGetPlayerHero();
        var moneyBefore = TryGetHeroMoney(player);
        var itemsBefore = DescribeAuctionPreviewItems(controller);
        EventData? eventDataBefore = null;
        ItemListData? eventItemsBefore = null;
        ItemListData? tempPlotShopBefore = null;
        var randomSeedBefore = 0;
        var snapshotCaptured = false;
        var previewReopenAttempted = false;

        try
        {
            eventDataBefore = controller.nowEvent;
            eventItemsBefore = eventDataBefore?.eventItemList;
            tempPlotShopBefore = controller.tempPlotShop;
            randomSeedBefore = eventDataBefore?.randomSeed ?? 0;
            snapshotCaptured = true;

            var refreshed = TryRegenerateAuctionPreviewDirect(controller);
            if (!refreshed)
            {
                TryRestoreAuctionPreviewState(
                    controller,
                    eventDataBefore,
                    eventItemsBefore,
                    tempPlotShopBefore,
                    randomSeedBefore);
                PushPlayerLog("拍卖展品刷新失败：当前版本缺少兼容刷新接口");
                LoggerInstance.LogWarning("Auction preview refresh safely skipped because direct regeneration was unavailable.");
                return false;
            }

            previewReopenAttempted = true;
            ReopenAuctionPreview(controller, chooseItemContainer);
            _auctionPreviewController = controller;
            _auctionPreviewOpen = true;

            var itemsAfter = DescribeAuctionPreviewItems(controller);
            PushPlayerLog("拍卖展品已免费刷新");
            LoggerInstance.LogInfo(
                $"Auction preview refreshed for free from {source}: money={SafeFormatValue(moneyBefore)}->{SafeFormatValue(TryGetHeroMoney(player))}, " +
                $"before=[{itemsBefore}], after=[{itemsAfter}].");
            return true;
        }
        catch (Exception ex)
        {
            var restored = !snapshotCaptured ||
                TryRestoreAuctionPreviewState(
                    controller,
                    eventDataBefore,
                    eventItemsBefore,
                    tempPlotShopBefore,
                    randomSeedBefore);
            var previewRestored = !previewReopenAttempted ||
                restored && TryReopenAuctionPreviewAfterRollback(controller, chooseItemContainer);
            PushPlayerLog(
                restored && previewRestored
                    ? "拍卖展品刷新失败，原展品已恢复"
                    : "拍卖展品刷新失败，请退出后重新打开展品预览");
            LoggerInstance.LogWarning($"Auction preview refresh failed from {source}: {DescribeCompatibilityException(ex)}");
            return false;
        }
        finally
        {
            _auctionPreviewRefreshBusy = false;
        }
    }

    private static bool TryRestoreAuctionPreviewState(
        PlotController controller,
        EventData? eventData,
        ItemListData? eventItems,
        ItemListData? tempPlotShop,
        int randomSeed)
    {
        try
        {
            if (eventData != null)
            {
                eventData.eventItemList = eventItems;
                eventData.randomSeed = randomSeed;
            }

            controller.tempPlotShop = tempPlotShop;
            return true;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Auction preview rollback failed: {DescribeCompatibilityException(ex)}");
            return false;
        }
    }

    private static bool TryReopenAuctionPreviewAfterRollback(
        PlotController controller,
        Transform chooseItemContainer)
    {
        try
        {
            ReopenAuctionPreview(controller, chooseItemContainer);
            _auctionPreviewController = controller;
            _auctionPreviewOpen = true;
            return true;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Auction preview UI could not be reopened after rollback: {DescribeCompatibilityException(ex)}");
            return false;
        }
    }

    private static bool TryRegenerateAuctionPreviewDirect(PlotController controller)
    {
        EventData? eventData = null;
        var originalRandomSeed = 0;
        try
        {
            eventData = controller.nowEvent;
            originalRandomSeed = eventData?.randomSeed ?? 0;
            var itemList = eventData?.eventItemList ?? controller.tempPlotShop;
            if (itemList == null)
            {
                return false;
            }

            if (eventData != null)
            {
                eventData.randomSeed = eventData.randomSeed >= int.MaxValue - 1
                    ? 1
                    : Math.Max(1, eventData.randomSeed + 1);
            }

            var regeneratedItems = new ItemListData();
            var difficulty = eventData?.difficulty ?? controller.GetNowEventDifficulty();
            controller.GenerateAuctionItem(regeneratedItems, difficulty, null, -1);
            if (TryGetCollectionCount(regeneratedItems.allItem) <= 0)
            {
                if (eventData != null)
                {
                    eventData.randomSeed = originalRandomSeed;
                }

                return false;
            }

            if (eventData != null)
            {
                eventData.eventItemList = regeneratedItems;
            }

            controller.tempPlotShop = regeneratedItems;
            return TryGetCollectionCount(regeneratedItems.allItem) > 0;
        }
        catch (Exception ex)
        {
            if (eventData != null)
            {
                eventData.randomSeed = originalRandomSeed;
            }

            LoggerInstance.LogWarning($"Direct auction preview regeneration failed: {DescribeCompatibilityException(ex)}");
            return false;
        }
    }

    private static void ReopenAuctionPreview(
        PlotController controller,
        Transform chooseItemContainer)
    {
        var chooseItemRowsBefore = GetAuctionPreviewChooseItemRowCount(chooseItemContainer);
        var hideMethod = FindCompatibleTargetMethod(controller.GetType(), nameof(PlotController.HidePlotItem), Type.EmptyTypes);
        hideMethod?.Invoke(controller, Array.Empty<object>());

        var clearMethod = FindCompatibleTargetMethod(controller.GetType(), nameof(PlotController.ClearPlotItem), Type.EmptyTypes);
        if (clearMethod == null)
        {
            throw new MissingMethodException(controller.GetType().FullName, nameof(PlotController.ClearPlotItem));
        }

        clearMethod.Invoke(controller, Array.Empty<object>());
        ClearAuctionPreviewChooseItemsImmediately(chooseItemContainer);
        var chooseItemRowsAfterCleanup = GetAuctionPreviewChooseItemRowCount(chooseItemContainer);

        var showMethod = FindCompatibleTargetMethod(controller.GetType(), nameof(PlotController.ShowAuctionItem), Type.EmptyTypes);
        if (showMethod == null)
        {
            throw new MissingMethodException(controller.GetType().FullName, nameof(PlotController.ShowAuctionItem));
        }

        showMethod.Invoke(controller, Array.Empty<object>());
        LoggerInstance.LogInfo(
            $"Auction preview UI rebuilt: targetGridRows={chooseItemRowsBefore}->{chooseItemRowsAfterCleanup}->{GetAuctionPreviewChooseItemRowCount(chooseItemContainer)}, " +
            $"items={TryGetCollectionCount(controller.tempPlotShop?.allItem)}.");
    }

    private static bool TryGetAuctionPreviewChooseItemContainer(out Transform? chooseItemContainer)
    {
        chooseItemContainer = null;
        try
        {
            var chooseController = ChooseController.Instance;
            var targetGrid = chooseController?.targetGrid;
            if (targetGrid == null)
            {
                return false;
            }

            chooseItemContainer = targetGrid.transform;
            return chooseItemContainer != null;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning(
                $"Auction preview ChooseController.targetGrid lookup failed: {DescribeCompatibilityException(ex)}");
            return false;
        }
    }

    private static void ClearAuctionPreviewChooseItemsImmediately(Transform chooseItemContainer)
    {
        for (var index = chooseItemContainer.childCount - 1; index >= 0; index--)
        {
            var child = chooseItemContainer.GetChild(index);
            if (child == null)
            {
                continue;
            }

            child.gameObject.SetActive(false);
            child.SetParent(null, false);
            UnityEngine.Object.Destroy(child.gameObject);
        }
    }

    private static int GetAuctionPreviewChooseItemRowCount(Transform? chooseItemContainer)
    {
        try
        {
            return chooseItemContainer?.childCount ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    private static string DescribeAuctionPreviewItems(PlotController controller)
    {
        try
        {
            var eventItems = controller.nowEvent?.eventItemList;
            var tempItems = controller.tempPlotShop;
            var itemList = eventItems ?? tempItems;
            var count = TryGetCollectionCount(itemList?.allItem);
            if (count <= 0)
            {
                return $"count={count}";
            }

            var summaries = new List<string>();
            var summaryCount = Math.Min(count, 12);
            for (var index = 0; index < summaryCount; index++)
            {
                var item = TryGetIndexedValue(itemList!.allItem, index) as ItemData;
                summaries.Add(DescribeItemSummary(item));
            }

            return $"count={count}; {string.Join(" | ", summaries)}";
        }
        catch (Exception ex)
        {
            return $"unavailable: {DescribeCompatibilityException(ex)}";
        }
    }

    private static bool TrySelectHighestValueIdentifyTreasure(IdentifyMatchController? controller, string source)
    {
        if (!_treasureIdentifyBestValueAssistEnabled.Value ||
            controller?.identifyMatchUIPanel == null ||
            !IsIdentifyMatchVisible())
        {
            return false;
        }

        ItemIconController[]? icons;
        try
        {
            icons = controller.identifyMatchUIPanel.GetComponentsInChildren<ItemIconController>(includeInactive: true);
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Treasure identify selection could not enumerate appraisal items from {source}: {DescribeCompatibilityException(ex)}");
            return false;
        }

        ItemIconController? bestIcon = null;
        var bestValue = int.MinValue;
        if (icons != null)
        {
            foreach (var icon in icons)
            {
                if (icon?.itemData == null || !IsActiveIdentifyTreasureIcon(icon))
                {
                    continue;
                }

                if (!TryGetTreasureAppraisedValue(icon.itemData, out var appraisedValue))
                {
                    continue;
                }

                if (bestIcon == null ||
                    appraisedValue > bestValue ||
                    appraisedValue == bestValue && CompareTreasureChestChoicePriority(icon.itemData, bestIcon.itemData) > 0)
                {
                    bestIcon = icon;
                    bestValue = appraisedValue;
                }
            }
        }

        if (bestIcon == null)
        {
            PushPlayerLog("自动鉴宝：当前没有可选择的宝物");
            LoggerInstance.LogWarning($"Treasure identify best-value selection found no active treasure icons from {source}.");
            return false;
        }

        try
        {
            controller.SetNowChooseTreasure(bestIcon.gameObject);
            PushPlayerLog($"自动鉴宝已选中最高价：{bestIcon.itemData.Name(false)}（括号价 {bestValue}）");
            LoggerInstance.LogInfo(
                $"Treasure identify selected highest hover-appraised-value item from {source}: appraisedValue={bestValue}, item={DescribeItemSummary(bestIcon.itemData)}. " +
                "The player must still confirm manually.");
            return true;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Treasure identify best-value selection failed from {source}: {DescribeCompatibilityException(ex)}");
            return false;
        }
    }

    private static bool IsActiveIdentifyTreasureIcon(ItemIconController icon)
    {
        try
        {
            return icon.gameObject != null &&
                icon.gameObject.activeInHierarchy &&
                icon.itemData != null &&
                icon.itemData.type == ItemType.Treasure;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsAuctionPreviewVisible()
    {
        try
        {
            if (!_auctionPreviewOpen || _auctionPreviewController?.plotPanel == null)
            {
                return false;
            }

            if (_auctionPreviewVisibilityMarker?.gameObject != null &&
                _auctionPreviewVisibilityMarker.gameObject.activeInHierarchy)
            {
                return true;
            }

            var plotPanel = _auctionPreviewController.plotPanel;
            var canvas = plotPanel.GetComponentInParent<Canvas>();
            var searchRoot = canvas?.rootCanvas?.gameObject ?? canvas?.gameObject ?? plotPanel;
            var labels = searchRoot.GetComponentsInChildren<Text>(includeInactive: true);
            Text? firstMarker = null;
            var openAllCount = 0;
            var closeAllCount = 0;
            foreach (var label in labels)
            {
                if (label?.gameObject == null || !label.gameObject.activeInHierarchy)
                {
                    continue;
                }

                var markerText = label.text?.Trim();
                if (string.Equals(markerText, "全开", StringComparison.Ordinal))
                {
                    firstMarker ??= label;
                    openAllCount++;
                }
                else if (string.Equals(markerText, "全关", StringComparison.Ordinal))
                {
                    firstMarker ??= label;
                    closeAllCount++;
                }
            }

            if (firstMarker != null && openAllCount >= 2 && closeAllCount >= 2)
            {
                _auctionPreviewVisibilityMarker = firstMarker;
                _auctionPreviewVisibilityConfirmed = true;
                return true;
            }

            return false;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsIdentifyMatchVisible()
    {
        try
        {
            return _identifyMatchController?.identifyMatchUIPanel != null &&
                _identifyMatchController.identifyMatchUIPanel.activeInHierarchy;
        }
        catch
        {
            return false;
        }
    }

    private static void ScheduleAuctionPreviewRefreshButton()
    {
        if (_auctionPreviewRefreshButtonRoot != null)
        {
            try
            {
                _auctionPreviewRefreshButtonRoot.SetActive(false);
                UnityEngine.Object.Destroy(_auctionPreviewRefreshButtonRoot);
            }
            catch
            {
                // The original preview may already have destroyed its children.
            }
        }

        _auctionPreviewRefreshButtonRoot = null;
        _auctionPreviewRefreshButton = null;
        _auctionPreviewRefreshButtonLabel = null;
        _auctionPreviewRefreshButtonHost = null;
        _auctionPreviewVisibilityMarker = null;
        _auctionPreviewVisibilityConfirmed = false;
        _auctionPreviewVisualBoundsDiagnosticLogged = false;
        _auctionPreviewRefreshButtonReadyAt = Time.unscaledTime + 0.35f;
    }

    private static void EnsureAuctionPreviewRefreshButton(PlotController controller)
    {
        if (!_auctionPreviewRefreshEnabled.Value)
        {
            SetOverlayObjectActive(_auctionPreviewRefreshButtonRoot, false);
            return;
        }

        if (_auctionPreviewRefreshButtonRoot != null &&
            _auctionPreviewRefreshButton != null &&
            _auctionPreviewRefreshButtonLabel != null &&
            _auctionPreviewVisibilityMarker?.gameObject != null &&
            _auctionPreviewVisibilityMarker.gameObject.activeInHierarchy &&
            _auctionPreviewRefreshButtonHost?.gameObject != null &&
            _auctionPreviewRefreshButtonHost.gameObject.activeInHierarchy &&
            _auctionPreviewRefreshButtonRoot.transform.parent == _auctionPreviewRefreshButtonHost.transform)
        {
            _auctionPreviewRefreshButtonLabel.text = "免费刷新展品";
            SetOverlayObjectActive(_auctionPreviewRefreshButtonRoot, true);
            return;
        }

        if (!TryResolveAuctionPreviewExhibitHost(controller, out var exhibitHost) || exhibitHost == null)
        {
            SetOverlayObjectActive(_auctionPreviewRefreshButtonRoot, false);
            return;
        }

        if (!TryResolveAuctionPreviewVisualBounds(
                exhibitHost,
                out var visualFrame,
                out var visualBounds,
                out var buttonAnchoredPosition))
        {
            SetOverlayObjectActive(_auctionPreviewRefreshButtonRoot, false);
            if (!_auctionPreviewVisualBoundsDiagnosticLogged)
            {
                LoggerInstance.LogWarning(
                    $"Auction preview refresh button hidden because no reliable visible exhibit bounds were found inside " +
                    $"{GetAuctionPreviewTransformPath(exhibitHost.transform)}.");
                _auctionPreviewVisualBoundsDiagnosticLogged = true;
            }
            return;
        }

        if (_auctionPreviewRefreshButtonRoot != null &&
            _auctionPreviewRefreshButtonRoot.transform.parent != exhibitHost.transform)
        {
            _auctionPreviewRefreshButtonRoot.SetActive(false);
            UnityEngine.Object.Destroy(_auctionPreviewRefreshButtonRoot);
            _auctionPreviewRefreshButtonRoot = null;
            _auctionPreviewRefreshButton = null;
            _auctionPreviewRefreshButtonLabel = null;
            _auctionPreviewRefreshButtonHost = null;
        }

        if (_auctionPreviewRefreshButtonRoot != null &&
            _auctionPreviewRefreshButton != null &&
            _auctionPreviewRefreshButtonLabel != null)
        {
            _auctionPreviewRefreshButtonLabel.text = "免费刷新展品";
            SetOverlayObjectActive(_auctionPreviewRefreshButtonRoot, true);
            return;
        }

        var plotPanel = controller.plotPanel;
        var buttonParent = exhibitHost.transform;
        var buttonTemplate = FindUiButtonTemplate(plotPanel ?? exhibitHost.gameObject);
        const string buttonText = "免费刷新展品";
        var created = buttonTemplate != null &&
            TryCreateButtonTemplateButton(
                AuctionPreviewRefreshButtonName,
                buttonParent,
                buttonTemplate,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                buttonAnchoredPosition,
                new Vector2(190f, 54f),
                buttonText,
                out _auctionPreviewRefreshButtonRoot,
                out _auctionPreviewRefreshButton,
                out _auctionPreviewRefreshButtonLabel);

        if (!created)
        {
            var labelTemplate = FindUiTextTemplate(exhibitHost.gameObject);
            created = labelTemplate != null &&
                TryCreateTextTemplateButton(
                    AuctionPreviewRefreshButtonName,
                    buttonParent,
                    labelTemplate,
                    new Vector2(0.5f, 0f),
                    new Vector2(0.5f, 0f),
                    new Vector2(0.5f, 0f),
                    buttonAnchoredPosition,
                    new Vector2(190f, 54f),
                    buttonText,
                    out _auctionPreviewRefreshButtonRoot,
                    out _auctionPreviewRefreshButton,
                    out _auctionPreviewRefreshButtonLabel);
        }

        if (!created)
        {
            LoggerInstance.LogWarning("Auction preview refresh button could not be created.");
            return;
        }

        _auctionPreviewRefreshButtonHost = exhibitHost;
        var hostRect = exhibitHost.rect;
        LoggerInstance.LogInfo(
            $"Auction preview refresh button created inside exhibit host {GetAuctionPreviewTransformPath(exhibitHost.transform)} " +
            $"rect=({hostRect.x:0.#},{hostRect.y:0.#},{hostRect.width:0.#},{hostRect.height:0.#}), " +
            $"visualFrame={GetAuctionPreviewTransformPath(visualFrame!.transform)}, " +
            $"visualBounds=({visualBounds.x:0.#},{visualBounds.y:0.#},{visualBounds.width:0.#},{visualBounds.height:0.#}), " +
            $"anchoredPosition=({buttonAnchoredPosition.x:0.#},{buttonAnchoredPosition.y:0.#}).");
    }

    private static bool TryResolveAuctionPreviewExhibitHost(
        PlotController controller,
        out RectTransform? exhibitHost)
    {
        exhibitHost = null;
        try
        {
            var plotPanel = controller.plotPanel;
            var marker = _auctionPreviewVisibilityMarker;
            if (plotPanel == null || marker?.gameObject == null || !marker.gameObject.activeInHierarchy)
            {
                return false;
            }

            var rootCanvas = plotPanel.GetComponentInParent<Canvas>()?.rootCanvas;
            for (var candidate = marker.transform; candidate != null; candidate = candidate.parent)
            {
                var candidateRect = candidate.GetComponent<RectTransform>();
                if (candidateRect == null || !candidate.gameObject.activeInHierarchy ||
                    candidate == plotPanel.transform || candidate == rootCanvas?.transform)
                {
                    continue;
                }

                var openAllCount = 0;
                var closeAllCount = 0;
                foreach (var label in candidate.GetComponentsInChildren<Text>(includeInactive: true))
                {
                    if (label?.gameObject == null || !label.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    var markerText = label.text?.Trim();
                    if (string.Equals(markerText, "全开", StringComparison.Ordinal))
                    {
                        openAllCount++;
                    }
                    else if (string.Equals(markerText, "全关", StringComparison.Ordinal))
                    {
                        closeAllCount++;
                    }
                }

                if (openAllCount < 2 || closeAllCount < 2)
                {
                    continue;
                }

                var hasActiveItemIcon = candidate
                    .GetComponentsInChildren<ItemIconController>(includeInactive: true)
                    .Any(icon => icon?.gameObject != null && icon.gameObject.activeInHierarchy);
                if (!hasActiveItemIcon)
                {
                    continue;
                }

                exhibitHost = candidateRect;
                return true;
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning(
                $"Auction preview exhibit host lookup failed: {DescribeCompatibilityException(ex)}");
        }

        return false;
    }

    private static bool TryResolveAuctionPreviewVisualBounds(
        RectTransform exhibitHost,
        out RectTransform? visualFrame,
        out Rect visualBounds,
        out Vector2 buttonAnchoredPosition)
    {
        visualFrame = null;
        visualBounds = default;
        buttonAnchoredPosition = default;

        try
        {
            var canvas = exhibitHost.GetComponentInParent<Canvas>();
            var camera = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : canvas.worldCamera;
            var iconCenters = new List<Vector2>();
            foreach (var icon in exhibitHost.GetComponentsInChildren<ItemIconController>(includeInactive: true))
            {
                if (icon?.gameObject == null || !icon.gameObject.activeInHierarchy)
                {
                    continue;
                }

                var iconRect = icon.GetComponent<RectTransform>();
                if (iconRect != null)
                {
                    iconCenters.Add(RectTransformUtility.WorldToScreenPoint(
                        camera,
                        iconRect.TransformPoint(iconRect.rect.center)));
                }
            }

            if (iconCenters.Count == 0)
            {
                return false;
            }

            // The live hierarchy keeps the item icons under ChoosePanelRoot, but the
            // visible white frame is owned by its ChoosePanel parent (or one of that
            // parent's sibling background objects). Search that visual panel while
            // retaining the structural host as the button parent for tooltip ordering.
            var visualSearchRoot = exhibitHost.parent?.GetComponent<RectTransform>() ?? exhibitHost;
            var bestArea = float.MaxValue;
            foreach (var candidate in visualSearchRoot.GetComponentsInChildren<RectTransform>(includeInactive: true))
            {
                if (candidate == null || candidate == exhibitHost || !candidate.gameObject.activeInHierarchy)
                {
                    continue;
                }

                // ChoosePanel is the structurally verified direct parent of the live
                // exhibit root, but the game's panel itself does not carry a Graphic.
                // Admit only this exact parent as a non-Graphic candidate; all other
                // transparent layout rectangles remain excluded.
                var isTrustedChoosePanel = candidate == visualSearchRoot &&
                    string.Equals(candidate.name, "ChoosePanel", StringComparison.Ordinal);
                var graphic = candidate.GetComponent<Graphic>();
                var hasScreenBounds = TryGetAuctionPreviewScreenRect(candidate, camera, out var candidateBounds);
                var containsAllIcons = hasScreenBounds && iconCenters.All(center =>
                    center.x >= candidateBounds.xMin - 1f && center.x <= candidateBounds.xMax + 1f &&
                    center.y >= candidateBounds.yMin - 1f && center.y <= candidateBounds.yMax + 1f);
                if ((!isTrustedChoosePanel && graphic == null) || candidate.GetComponent<Text>() != null ||
                    candidate.GetComponent<Button>() != null || !hasScreenBounds ||
                    candidateBounds.width < 210f || candidateBounds.height < 100f)
                {
                    continue;
                }

                var area = candidateBounds.width * candidateBounds.height;
                if (!containsAllIcons || area >= bestArea)
                {
                    continue;
                }

                visualFrame = candidate;
                visualBounds = candidateBounds;
                bestArea = area;
            }

            if (visualFrame == null)
            {
                return false;
            }

            var targetScreenPoint = new Vector2(visualBounds.center.x, visualBounds.yMin + 42f);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    exhibitHost,
                    targetScreenPoint,
                    camera,
                    out var targetLocalPoint))
            {
                return false;
            }

            var bottomCenterAnchorLocalPoint = new Vector2(
                (0.5f - exhibitHost.pivot.x) * exhibitHost.rect.width,
                -exhibitHost.pivot.y * exhibitHost.rect.height);
            buttonAnchoredPosition = targetLocalPoint - bottomCenterAnchorLocalPoint;
            return true;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning(
                $"Auction preview visual bounds lookup failed: {DescribeCompatibilityException(ex)}");
            return false;
        }
    }

    private static bool TryGetAuctionPreviewScreenRect(
        RectTransform rectTransform,
        Camera? camera,
        out Rect screenRect)
    {
        screenRect = default;
        var localRect = rectTransform.rect;
        var bottomLeft = RectTransformUtility.WorldToScreenPoint(
            camera,
            rectTransform.TransformPoint(new Vector3(localRect.xMin, localRect.yMin, 0f)));
        var topLeft = RectTransformUtility.WorldToScreenPoint(
            camera,
            rectTransform.TransformPoint(new Vector3(localRect.xMin, localRect.yMax, 0f)));
        var topRight = RectTransformUtility.WorldToScreenPoint(
            camera,
            rectTransform.TransformPoint(new Vector3(localRect.xMax, localRect.yMax, 0f)));
        var bottomRight = RectTransformUtility.WorldToScreenPoint(
            camera,
            rectTransform.TransformPoint(new Vector3(localRect.xMax, localRect.yMin, 0f)));
        var xMin = Math.Min(Math.Min(bottomLeft.x, topLeft.x), Math.Min(topRight.x, bottomRight.x));
        var xMax = Math.Max(Math.Max(bottomLeft.x, topLeft.x), Math.Max(topRight.x, bottomRight.x));
        var yMin = Math.Min(Math.Min(bottomLeft.y, topLeft.y), Math.Min(topRight.y, bottomRight.y));
        var yMax = Math.Max(Math.Max(bottomLeft.y, topLeft.y), Math.Max(topRight.y, bottomRight.y));
        var width = xMax - xMin;
        var height = yMax - yMin;
        if (width <= 0f || height <= 0f)
        {
            return false;
        }

        screenRect = new Rect(xMin, yMin, width, height);
        return true;
    }

    private static string GetAuctionPreviewTransformPath(Transform transform)
    {
        var path = new Stack<string>();
        for (var current = transform; current != null; current = current.parent)
        {
            path.Push(current.name);
        }

        return string.Join("/", path);
    }

    private static void EnsureIdentifyBestTreasureButton(IdentifyMatchController controller)
    {
        if (!_treasureIdentifyBestValueAssistEnabled.Value)
        {
            SetOverlayObjectActive(_identifyBestTreasureButtonRoot, false);
            return;
        }

        if (_identifyBestTreasureButtonRoot != null &&
            _identifyBestTreasureButton != null &&
            _identifyBestTreasureButtonLabel != null)
        {
            _identifyBestTreasureButtonLabel.text = "自动选择最高估价";
            SetOverlayObjectActive(_identifyBestTreasureButtonRoot, true);
            return;
        }

        var sureButton = controller.sureButton;
        var sureButtonRect = sureButton?.GetComponent<RectTransform>();
        var parent = sureButton?.transform.parent;
        var template = sureButton?.GetComponent<Button>() ??
            (sureButton == null ? null : FindUiButtonTemplate(sureButton));
        if (sureButtonRect == null || parent == null || template == null)
        {
            LoggerInstance.LogWarning("Treasure identify assist button is waiting for the appraisal confirm-button UI template.");
            return;
        }

        var width = Mathf.Max(190f, sureButtonRect.sizeDelta.x);
        var height = Mathf.Max(48f, sureButtonRect.sizeDelta.y);
        var position = sureButtonRect.anchoredPosition + new Vector2(-(width + 24f), 0f);
        if (!TryCreateButtonTemplateButton(
                IdentifyBestTreasureButtonName,
                parent,
                template,
                sureButtonRect.anchorMin,
                sureButtonRect.anchorMax,
                sureButtonRect.pivot,
                position,
                new Vector2(width, height),
                "自动选择最高估价",
                out _identifyBestTreasureButtonRoot,
                out _identifyBestTreasureButton,
                out _identifyBestTreasureButtonLabel))
        {
            LoggerInstance.LogWarning("Treasure identify assist button could not be created.");
            return;
        }

        LoggerInstance.LogInfo("Treasure identify best-value button created beside the appraisal confirm button.");
    }

    private static bool IsAuctionWorldEvent(WorldEventDataBase targetWorldEventDataBase)
    {
        if (targetWorldEventDataBase == null)
        {
            return false;
        }

        var templateName = targetWorldEventDataBase.name?.Trim();
        var eventName = targetWorldEventDataBase.eventData?.eventName?.Trim();
        return string.Equals(templateName, "拍卖大会", StringComparison.Ordinal) ||
               string.Equals(eventName, "拍卖大会", StringComparison.Ordinal);
    }

    private static bool AuctionWorldEventDifficultyPrefix(WorldEventDataBase targetWorldEventDataBase, ref float __result)
    {
        if (!_auctionEventAlwaysRedEnabled.Value || !IsAuctionWorldEvent(targetWorldEventDataBase))
        {
            return true;
        }

        __result = AuctionRedEventDifficulty;
        return false;
    }

    private static void ShowAuctionItemPostfix(PlotController __instance)
    {
        if (__instance == null)
        {
            return;
        }

        _auctionPreviewController = __instance;
        _auctionPreviewOpen = true;
        ScheduleAuctionPreviewRefreshButton();
    }

    private static bool FreshAuctionItemPrefix(PlotController __instance)
    {
        if (!_auctionPreviewRefreshEnabled.Value)
        {
            return true;
        }

        if (__instance == null)
        {
            LoggerInstance.LogWarning("Original auction refresh was suppressed because the preview controller was unavailable.");
            return false;
        }

        if (_auctionPreviewRefreshBusy)
        {
            return false;
        }

        _auctionPreviewController = __instance;
        var handled = TryRefreshAuctionPreview("original-refresh-gate", requireVisible: false);
        if (handled)
        {
            LoggerInstance.LogInfo("Original auction refresh cost/count gate was bypassed by the unlimited preview refresh path.");
        }
        else
        {
            LoggerInstance.LogWarning("Original auction refresh cost/count gate remained suppressed after the replacement refresh failed.");
        }

        return false;
    }

    private static void HidePlotItemPostfix(PlotController __instance)
    {
        _auctionPreviewOpen = false;
        _auctionPreviewVisibilityMarker = null;
        _auctionPreviewVisibilityConfirmed = false;
        _auctionPreviewRefreshButtonReadyAt = 0f;
        SetOverlayObjectActive(_auctionPreviewRefreshButtonRoot, false);
    }

    private static void ShowIdentifyMatchUiPostfix(IdentifyMatchController __instance, float _difficulty, string _fightEndCallFuc)
    {
        if (__instance == null)
        {
            return;
        }

        _identifyMatchController = __instance;
        _identifyMatchOpen = true;
        EnsureIdentifyBestTreasureButton(__instance);
    }

    private static void HideIdentifyMatchUiPostfix(IdentifyMatchController __instance)
    {
        _identifyMatchOpen = false;
        SetOverlayObjectActive(_identifyBestTreasureButtonRoot, false);
    }

    private static void UpdateAuctionPreviewRefreshAssist()
    {
        if (!_auctionPreviewRefreshEnabled.Value || !_auctionPreviewOpen)
        {
            SetOverlayObjectActive(_auctionPreviewRefreshButtonRoot, false);
            return;
        }

        if (!IsAuctionPreviewVisible())
        {
            SetOverlayObjectActive(_auctionPreviewRefreshButtonRoot, false);
            if (_auctionPreviewVisibilityConfirmed)
            {
                _auctionPreviewOpen = false;
                _auctionPreviewVisibilityMarker = null;
            }

            return;
        }

        var controller = _auctionPreviewController;
        if (controller == null)
        {
            _auctionPreviewOpen = false;
            return;
        }

        if (Input.GetKeyDown(_auctionPreviewRefreshHotkey.Value))
        {
            TryRefreshAuctionPreview("hotkey");
            return;
        }

        if (Time.unscaledTime < _auctionPreviewRefreshButtonReadyAt)
        {
            return;
        }

        EnsureAuctionPreviewRefreshButton(controller);
        SetOverlayObjectActive(_auctionPreviewRefreshButtonRoot, true);
    }

    private static void UpdateTreasureIdentifyBestValueAssist()
    {
        if (!_treasureIdentifyBestValueAssistEnabled.Value || !_identifyMatchOpen || !IsIdentifyMatchVisible())
        {
            SetOverlayObjectActive(_identifyBestTreasureButtonRoot, false);
            return;
        }

        var controller = _identifyMatchController;
        if (controller == null)
        {
            _identifyMatchOpen = false;
            return;
        }

        EnsureIdentifyBestTreasureButton(controller);
        SetOverlayObjectActive(_identifyBestTreasureButtonRoot, true);
    }
}
