public sealed partial class LongYinProMaxPlugin
{
    private static void ShowBuildingShopPostfix(BuildingUIController __instance)
    {
        ApplyPlayerCarryWeightOverride("BuildingUI.ShowBuildingShop");
        ApplyMerchantCarryCash(TradeUIType.Shop, __instance?.targetBuildingData?.shopItemList, "BuildingUI.ShowBuildingShop");
        HandleTreasureTradeUiShown(TradeUIType.Shop, "BuildingUI.ShowBuildingShop");
    }

    private static void TreasurePavilionCapacityGetMaxValuePostfix(ref int __result)
    {
        if (!_treasurePavilionCapacityHooksReady)
        {
            return;
        }

        var vanillaCapacity = Math.Max(0, __result);
        var multiplier = GetTreasurePavilionCapacityMultiplier();
        var scaledCapacity = Math.Round(
            vanillaCapacity * (double)multiplier,
            MidpointRounding.AwayFromZero);
        var appliedCapacity = (int)Math.Min(int.MaxValue, Math.Max(0d, scaledCapacity));
        __result = appliedCapacity;

        if (_lastTreasurePavilionVanillaCapacity == vanillaCapacity &&
            _lastTreasurePavilionAppliedCapacity == appliedCapacity &&
            Math.Abs(_lastTreasurePavilionCapacityMultiplier - multiplier) < 0.0001f)
        {
            return;
        }

        _lastTreasurePavilionVanillaCapacity = vanillaCapacity;
        _lastTreasurePavilionAppliedCapacity = appliedCapacity;
        _lastTreasurePavilionCapacityMultiplier = multiplier;
        LoggerInstance.LogInfo(
            $"[TreasurePavilion] Item-value capacity {vanillaCapacity} -> {appliedCapacity} " +
            $"(x{FormatConfigFloat(multiplier)}; computed return value only, save data unchanged).");
    }

    private static float GetTreasurePavilionCapacityMultiplier()
    {
        var configured = _treasurePavilionCapacityMultiplier.Value;
        if (float.IsNaN(configured) || float.IsInfinity(configured))
        {
            return 10f;
        }

        return Mathf.Clamp(configured, 0.1f, 999f);
    }

    private static void ShowTradeUiBasicPostfix(TradeUIType targetType, ItemListData leftItemList, ItemListData rightItemList, bool _useAreaItemPrice)
    {
        ApplyPlayerCarryWeightOverride("TradeUI.ShowTradeUI/basic");
        ApplyMerchantCarryCash(targetType, rightItemList, "TradeUI.ShowTradeUI/basic");
        HandleTreasureTradeUiShown(targetType, "TradeUI.ShowTradeUI/basic");
    }

    private static void ShowTradeUiTypedPostfix(TradeUIType targetType, ItemListType targetItemListType, ItemListData leftItemList, ItemListData rightItemList)
    {
        ApplyPlayerCarryWeightOverride("TradeUI.ShowTradeUI/typed");
        ApplyMerchantCarryCash(targetType, rightItemList, "TradeUI.ShowTradeUI/typed");
        HandleTreasureTradeUiShown(targetType, "TradeUI.ShowTradeUI/typed");
    }

    private static void ShowTradeUiLevelRangePostfix(TradeUIType targetType, ItemListData leftItemList, ItemListData rightItemList, int _minItemLv, int _maxItemLv)
    {
        ApplyPlayerCarryWeightOverride("TradeUI.ShowTradeUI/level-range");
        ApplyMerchantCarryCash(targetType, rightItemList, "TradeUI.ShowTradeUI/level-range");
        HandleTreasureTradeUiShown(targetType, "TradeUI.ShowTradeUI/level-range");
    }

    private static void ShowTradeUiFullPostfix(TradeUIType targetType, ItemListType targetItemListType, ItemListData leftItemList, ItemListData rightItemList, int _minItemLv, int _maxItemLv, bool _useAreaItemPrice, bool _noSell, float _speSellValueRate, float _speBuyValueRate)
    {
        ApplyPlayerCarryWeightOverride("TradeUI.ShowTradeUI/full");
        ApplyMerchantCarryCash(targetType, rightItemList, "TradeUI.ShowTradeUI/full");
        HandleTreasureTradeUiShown(targetType, "TradeUI.ShowTradeUI/full");
    }

    private static void HideTradeUiPostfix()
    {
        ResetGovernmentStorageRefreshUiState("TradeUI.HideTradeUI");
        ResetTreasureTradeUiState("TradeUI.HideTradeUI");
        ResetShopOwnershipUiState("TradeUI.HideTradeUI");
        ResetMaterialAutoBuyUiState("TradeUI.HideTradeUI");
    }

    private static void ItemIconOnClickPostfix(ItemIconController __instance)
    {
        CaptureTreasureTradeSelection(__instance);
    }

    private static void HandleTreasureTradeUiShown(TradeUIType targetType, string source)
    {
        if (targetType != TradeUIType.Shop)
        {
            ResetTreasureTradeUiState(source + "/non-shop");
            ResetShopOwnershipUiState(source + "/non-shop");
            ResetMaterialAutoBuyUiState(source + "/non-shop");
            return;
        }

        _treasureTradeShopOpenedAtRealtime = Time.realtimeSinceStartup;
        _treasureTradeAutoRetryAtRealtime = -1f;
        _treasureTradeAutoProcessed = false;
        _treasureTradeBusy = false;
        _selectedTreasureTradeIcon = null;
        _materialFilterDropdownOpen = false;
        _materialAutoBuyBusy = false;
        _materialAutoBuyControlCreationFailed = false;
    }

    private static void ResetTreasureTradeUiState(string source)
    {
        _selectedTreasureTradeIcon = null;
        _treasureTradeShopOpenedAtRealtime = -1f;
        _treasureTradeAutoRetryAtRealtime = -1f;
        _treasureTradeAutoProcessed = false;
        _treasureTradeBusy = false;
        HideTreasureTradeOverlay();
    }

    private static void CaptureTreasureTradeSelection(ItemIconController? icon)
    {
        if (icon == null || !TryGetActiveShopTradeUi(out _))
        {
            return;
        }

        switch (icon.tradeIconType)
        {
            case TradeIconType.TradeLeft:
            case TradeIconType.TradeRight:
            case TradeIconType.TradeLeftOut:
            case TradeIconType.TradeRightOut:
                _selectedTreasureTradeIcon = icon;
                break;
        }
    }

    private static void UpdateTreasureTradeUiState()
    {
        UpdateMaterialAutoBuyUiState();
        UpdateShopOwnershipUiState();

        if (!_treasureTradeHelperEnabled.Value && !_treasureAutoTradeEnabled.Value)
        {
            HideTreasureTradeOverlay();
            return;
        }

        if (!TryGetActiveShopTradeUi(out var tradeUi))
        {
            HideTreasureTradeOverlay();
            return;
        }

        if (_treasureTradeHelperEnabled.Value)
        {
            UpdateTreasureTradeOverlay(tradeUi);
        }
        else
        {
            HideTreasureTradeOverlay();
        }

        TryRunTreasureAutoTrade(tradeUi);
    }

    private static bool TryGetActiveShopTradeUi(out TradeUIController tradeUi)
    {
        tradeUi = TradeUIController.Instance;
        if (tradeUi == null)
        {
            return false;
        }

        try
        {
            if (tradeUi.tradeUIType != TradeUIType.Shop)
            {
                return false;
            }
        }
        catch
        {
            return false;
        }

        try
        {
            return tradeUi.tradeUI != null && tradeUi.tradeUI.activeInHierarchy;
        }
        catch
        {
            return false;
        }
    }

    private static void UpdateTreasureTradeOverlay(TradeUIController tradeUi)
    {
        EnsureTreasureTradeOverlay(tradeUi);
        if (_treasureTradeOverlayLabel == null)
        {
            return;
        }

        var summary = BuildTreasureTradeCartSummary(tradeUi);
        var overlayText = BuildTreasureTradeCartSummaryText(summary);
        var moneyMarker = summary.TreasureItemCount > 0 ? $"买入{TradeInfoMoneyGap}" : null;
        SetTradeInfoLabelText(
            _treasureTradeOverlayLabel,
            _treasureTradeOverlayIcon,
            overlayText,
            moneyMarker,
            verticalOffset: -13f);
        _treasureTradeOverlayLabel.gameObject.SetActive(true);
    }

    private static TreasureTradeCartSummary BuildTreasureTradeCartSummary(TradeUIController tradeUi)
    {
        var summary = new TreasureTradeCartSummary
        {
            CartItemCount = CountItemListItems(tradeUi.rightOutList?.targetItemList)
        };

        foreach (var icon in EnumerateTradeIconsMatchingTargetList(tradeUi.rightOutList))
        {
            var item = icon.itemData;
            if (!IsTreasureItem(item))
            {
                continue;
            }

            summary.TreasureItemCount++;
            var buyPrice = Math.Max(0, TryGetTradePriceForItem(icon, item, buy: true, fallback: 0));
            var estimatedSellPrice = Math.Max(0, TryGetTradePriceForItem(icon, item, buy: false, fallback: 0));

            if (IsUnidentifiedTreasure(item))
            {
                summary.UnidentifiedTreasureCount++;
                if (TryGetTreasureAppraisedValue(item, out var appraisedValue))
                {
                    estimatedSellPrice = EstimateTreasureSellPriceFromAppraisedValue(
                        icon,
                        item,
                        appraisedValue);
                }
            }

            summary.BuyTotal += buyPrice;
            summary.EstimatedSellTotal += estimatedSellPrice;
        }

        return summary;
    }

    private static string BuildTreasureTradeCartSummaryText(TreasureTradeCartSummary summary)
    {
        return
            $"<b><color=#E8B45B>珍宝购物车</color></b>　共 {summary.CartItemCount} 件／珍宝 {summary.TreasureItemCount} 件／未鉴定 {summary.UnidentifiedTreasureCount} 件\n" +
            $"买入{TradeInfoMoneyGap}{summary.BuyTotal}　预计鉴后卖出(括号估价代入原版卖价) {summary.EstimatedSellTotal}　预计利润 {FormatSignedLong(summary.EstimatedProfit)}";
    }

    private static bool TryAnalyzeTreasureTradeIcon(ItemIconController? icon, out TreasureTradeOpportunity? opportunity)
    {
        opportunity = null;
        if (icon == null)
        {
            return false;
        }

        var item = icon.itemData;
        if (!IsUnidentifiedTreasure(item))
        {
            return false;
        }

        if (!CanPlayerIdentifyTreasure(item, out var playerKnowledge, out var identifyKnowledgeNeed))
        {
            return false;
        }

        var buyPrice = Math.Max(0, TryGetTradePriceForItem(icon, item, buy: true, fallback: 0));
        var currentSellPrice = Math.Max(0, TryGetTradePriceForItem(icon, item, buy: false, fallback: 0));
        if (buyPrice <= 0)
        {
            return false;
        }

        if (!TryGetTreasureAppraisedValue(item, out var appraisedValue))
        {
            return false;
        }

        var identifiedSellPrice = EstimateTreasureSellPriceFromAppraisedValue(
            icon,
            item,
            appraisedValue);

        opportunity = new TreasureTradeOpportunity
        {
            Item = item,
            Icon = icon,
            IconType = icon.tradeIconType,
            BuyPrice = buyPrice,
            CurrentSellPrice = currentSellPrice,
            IdentifiedSellPrice = identifiedSellPrice,
            AppraisedValue = Math.Max(0, appraisedValue),
            PlayerKnowledge = playerKnowledge,
            IdentifyKnowledgeNeed = identifyKnowledgeNeed
        };

        return true;
    }

    private static int EstimateTreasureSellPriceFromAppraisedValue(ItemIconController icon, ItemData item, int appraisedValue)
    {
        if (icon == null || item == null || appraisedValue <= 0)
        {
            return 0;
        }

        var originalValue = item.value;
        try
        {
            // GetItemPrice(false) is the authoritative game formula. Substituting the
            // player's parenthesized appraisal as value makes speech, favor, current
            // town safety, local treasure pricing, and UI rates apply exactly once.
            item.value = Math.Max(0, appraisedValue);
            return TryGetTradePriceForItem(icon, item, buy: false, fallback: 0);
        }
        finally
        {
            item.value = originalValue;
            try
            {
                icon.needRefreshPriceIcon = true;
            }
            catch
            {
            }
        }
    }

    private static void EnsureTreasureTradeOverlay(TradeUIController tradeUi)
    {
        if (tradeUi == null)
        {
            return;
        }

        if (_treasureTradeOverlayLabel != null)
        {
            return;
        }

        var template = tradeUi.deltaResourceLabel ?? tradeUi.leftResourceLabel ?? tradeUi.rightResourceLabel;
        if (template == null)
        {
            return;
        }

        try
        {
            var overlayObject = UnityEngine.Object.Instantiate(template.gameObject, template.transform.parent);
            overlayObject.name = "CodexTreasureTradeOverlay";
            var overlayLabel = overlayObject.GetComponent<Text>();
            if (overlayLabel == null)
            {
                UnityEngine.Object.Destroy(overlayObject);
                return;
            }

            if (!ConfigureTradeInfoLabel(
                    tradeUi,
                    template,
                    overlayLabel,
                    new Vector2(0f, 735f),
                    new Vector2(900f, 58f),
                    22,
                    new Color(1f, 0.93f, 0.76f, 1f),
                    TextAnchor.MiddleCenter))
            {
                UnityEngine.Object.Destroy(overlayObject);
                return;
            }

            overlayObject.transform.SetAsLastSibling();
            _treasureTradeOverlayLabel = overlayLabel;
            _treasureTradeOverlayIcon = FindTradeInfoMoneyIcon(overlayLabel, overlayObject.name);

            LoggerInstance.LogInfo(
                "Treasure trade helper moved to the upper trade information panel with native Chinese typography.");
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Could not create treasure trade overlay: {ex.Message}");
        }
    }

    private static Text? FindReadableTradeTextTemplate(TradeUIController tradeUi)
    {
        Text? best = null;
        var bestScore = int.MinValue;

        try
        {
            var labels = tradeUi.tradeUI?.GetComponentsInChildren<Text>(includeInactive: true);
            if (labels == null)
            {
                LoggerInstance.LogWarning("Could not enumerate native trade text templates.");
                return null;
            }

            foreach (var candidate in labels)
            {
                if (candidate == null || candidate.font == null ||
                    candidate.gameObject.name.StartsWith("Codex", StringComparison.Ordinal))
                {
                    continue;
                }

                var text = candidate.text?.Trim() ?? string.Empty;
                var isPreferredButtonLabel = text == "成交" || text == "撤销";
                var hasChineseText = text.Any(static ch => ch >= '\u4e00' && ch <= '\u9fff');
                var score = (isPreferredButtonLabel ? 1000 : 0) +
                    (hasChineseText ? 100 : 0) -
                    Math.Abs(candidate.fontSize - 20);
                if (score <= bestScore)
                {
                    continue;
                }

                best = candidate;
                bestScore = score;
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Could not inspect native trade text templates: {ex.Message}");
            return null;
        }

        if (best == null)
        {
            LoggerInstance.LogWarning("Could not find a native Chinese trade text template.");
        }

        return best;
    }

    private static bool ConfigureTradeInfoLabel(
        TradeUIController tradeUi,
        Text template,
        Text label,
        Vector2 positionOffset,
        Vector2 size,
        int fontSize,
        Color color,
        TextAnchor alignment)
    {
        var templateRect = template.GetComponent<RectTransform>();
        var labelRect = label.GetComponent<RectTransform>();
        if (templateRect == null || labelRect == null)
        {
            return false;
        }

        var readableTemplate = FindReadableTradeTextTemplate(tradeUi);
        if (readableTemplate == null || readableTemplate.font == null)
        {
            return false;
        }

        label.font = readableTemplate.font;
        label.fontStyle = readableTemplate.fontStyle;
        label.fontSize = fontSize;
        label.resizeTextForBestFit = false;
        label.raycastTarget = false;
        label.supportRichText = true;
        label.color = color;
        label.alignment = alignment;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        label.lineSpacing = 1.08f;

        var labelObject = label.gameObject;
        var layoutElement = labelObject.GetComponent<LayoutElement>() ?? labelObject.AddComponent<LayoutElement>();
        layoutElement.ignoreLayout = true;

        var contentSizeFitter = labelObject.GetComponent<ContentSizeFitter>();
        if (contentSizeFitter != null)
        {
            contentSizeFitter.enabled = false;
        }

        foreach (var shadow in labelObject.GetComponents<Shadow>())
        {
            shadow.enabled = false;
        }

        labelRect.anchorMin = templateRect.anchorMin;
        labelRect.anchorMax = templateRect.anchorMax;
        labelRect.pivot = templateRect.pivot;
        labelRect.anchoredPosition = templateRect.anchoredPosition + positionOffset;
        labelRect.sizeDelta = size;
        labelRect.localScale = Vector3.one;
        labelRect.localRotation = Quaternion.identity;
        return true;
    }

    private static Image? FindTradeInfoMoneyIcon(Text label, string overlayName)
    {
        try
        {
            var candidates = label.gameObject
                .GetComponentsInChildren<Image>(includeInactive: true)
                .Where(candidate => candidate != null && candidate.gameObject != label.gameObject)
                .ToArray();
            var directChildren = candidates
                .Where(candidate => candidate.transform.parent == label.transform)
                .ToArray();

            if (directChildren.Length == 1)
            {
                return directChildren[0];
            }

            if (directChildren.Length == 0 && candidates.Length == 1)
            {
                return candidates[0];
            }

            LoggerInstance.LogWarning(
                $"Could not uniquely resolve the money icon for {overlayName}: " +
                $"direct={directChildren.Length}, total={candidates.Length}.");
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Could not resolve the money icon for {overlayName}: {ex.Message}");
        }

        return null;
    }

    private static void SetTradeInfoLabelText(
        Text label,
        Image? icon,
        string text,
        string? moneyMarker,
        float verticalOffset)
    {
        if (!string.Equals(label.text, text, StringComparison.Ordinal))
        {
            label.text = text;
        }

        AlignTradeInfoIcon(label, icon, moneyMarker, verticalOffset);
    }

    private static void AlignTradeInfoIcon(Text label, Image? icon, string? moneyMarker, float verticalOffset)
    {
        try
        {
            var labelRect = label.GetComponent<RectTransform>();
            if (labelRect == null || icon == null)
            {
                return;
            }

            var text = label.text ?? string.Empty;
            string? moneyLine = null;
            var markerIndex = -1;
            if (!string.IsNullOrEmpty(moneyMarker))
            {
                foreach (var line in text.Split('\n'))
                {
                    markerIndex = line.IndexOf(moneyMarker, StringComparison.Ordinal);
                    if (markerIndex >= 0)
                    {
                        moneyLine = line;
                        break;
                    }
                }
            }

            if (moneyLine == null || markerIndex < 0 || string.IsNullOrEmpty(moneyMarker))
            {
                icon.gameObject.SetActive(false);
                return;
            }

            if (icon.transform.parent != label.transform)
            {
                icon.transform.SetParent(label.transform, worldPositionStays: false);
            }

            var iconRect = icon.GetComponent<RectTransform>();
            if (iconRect == null)
            {
                return;
            }

            const float iconSize = 26f;
            const float textGap = 3f;
            var markerEnd = markerIndex + moneyMarker.Length;
            var prefixThroughGap = moneyLine.Substring(0, markerEnd);
            var generator = label.cachedTextGeneratorForLayout;
            var settings = label.GetGenerationSettings(new Vector2(10000f, 1000f));
            var pixelsPerUnit = Mathf.Max(0.001f, label.pixelsPerUnit);
            var lineWidth = generator.GetPreferredWidth(moneyLine, settings) / pixelsPerUnit;
            var prefixWidth = generator.GetPreferredWidth(prefixThroughGap, settings) / pixelsPerUnit;
            var numberStartX = (-lineWidth * 0.5f) + prefixWidth;
            var iconX = numberStartX - textGap - (iconSize * 0.5f);
            var halfLabelWidth = Mathf.Max(iconSize * 0.5f, labelRect.rect.width * 0.5f);
            iconX = Mathf.Clamp(
                iconX,
                -halfLabelWidth + (iconSize * 0.5f),
                halfLabelWidth - (iconSize * 0.5f));

            icon.gameObject.SetActive(true);
            icon.enabled = true;
            icon.raycastTarget = false;
            iconRect.anchorMin = new Vector2(0.5f, 0.5f);
            iconRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = new Vector2(iconX, verticalOffset);
            iconRect.sizeDelta = new Vector2(iconSize, iconSize);
            iconRect.localScale = Vector3.one;
            iconRect.localRotation = Quaternion.identity;
            icon.transform.SetAsLastSibling();

            var iconLayout = icon.gameObject.GetComponent<LayoutElement>();
            if (iconLayout != null)
            {
                iconLayout.ignoreLayout = true;
            }
        }
        catch (Exception ex)
        {
            if (icon != null)
            {
                icon.gameObject.SetActive(false);
            }

            LoggerInstance.LogWarning($"Could not align a trade information money icon: {ex.Message}");
        }
    }

    private static void HideTreasureTradeOverlay()
    {
        if (_treasureTradeOverlayLabel != null)
        {
            try
            {
                _treasureTradeOverlayLabel.gameObject.SetActive(false);
            }
            catch
            {
            }
        }
    }

    private static void TryRunTreasureAutoTrade(TradeUIController tradeUi)
    {
        if (!_treasureAutoTradeEnabled.Value || _treasureTradeBusy || _treasureTradeAutoProcessed)
        {
            return;
        }

        if (_treasureTradeShopOpenedAtRealtime >= 0f &&
            Time.realtimeSinceStartup < _treasureTradeShopOpenedAtRealtime + 0.35f)
        {
            return;
        }

        if (_treasureTradeAutoRetryAtRealtime >= 0f &&
            Time.realtimeSinceStartup < _treasureTradeAutoRetryAtRealtime)
        {
            return;
        }

        var shopTargetCount = CountItemListItems(tradeUi.rightList?.targetItemList);
        var shopIconCount = EnumerateTradeIcons(tradeUi.rightList).Count();
        if (shopTargetCount <= 0 && shopIconCount <= 0)
        {
            _treasureTradeAutoRetryAtRealtime = Time.realtimeSinceStartup + 0.25f;
            return;
        }

        if (shopTargetCount > 0 && shopIconCount < shopTargetCount)
        {
            _treasureTradeAutoRetryAtRealtime = Time.realtimeSinceStartup + 0.25f;
            return;
        }

        var opportunities = new List<TreasureTradeOpportunity>();
        foreach (var icon in EnumerateTradeIcons(tradeUi.rightList))
        {
            if (!TryAnalyzeTreasureTradeIcon(icon, out var opportunity) || opportunity == null)
            {
                continue;
            }

            if (opportunity.NetProfit > 0)
            {
                opportunities.Add(opportunity);
            }
        }

        if (opportunities.Count <= 0)
        {
            _treasureTradeAutoRetryAtRealtime = Time.realtimeSinceStartup + 0.75f;
            return;
        }

        _treasureTradeAutoProcessed = QueueTreasureTradeCartItems(tradeUi, opportunities);
        if (!_treasureTradeAutoProcessed)
        {
            _treasureTradeAutoRetryAtRealtime = Time.realtimeSinceStartup + 0.35f;
        }
    }

    private static bool QueueTreasureTradeCartItems(TradeUIController tradeUi, List<TreasureTradeOpportunity> opportunities)
    {
        if (tradeUi == null || opportunities.Count == 0)
        {
            return false;
        }

        _treasureTradeBusy = true;
        var verifiedCount = 0;
        var failedCount = 0;

        try
        {
            foreach (var opportunity in opportunities.OrderByDescending(static entry => entry.NetProfit))
            {
                if (opportunity.Icon == null || opportunity.Icon.gameObject == null)
                {
                    failedCount++;
                    continue;
                }

                var matchingCountBefore = CountMatchingItems(tradeUi.rightOutList?.targetItemList, opportunity.Item);
                var cartCountBefore = CountItemListItems(tradeUi.rightOutList?.targetItemList);
                tradeUi.TradeIconClicked(opportunity.Icon.gameObject);
                var cartCountAfter = CountItemListItems(tradeUi.rightOutList?.targetItemList);
                var matchingCountAfter = CountMatchingItems(tradeUi.rightOutList?.targetItemList, opportunity.Item);
                var addedToCart = cartCountAfter > cartCountBefore && matchingCountAfter > matchingCountBefore;
                if (!addedToCart)
                {
                    failedCount++;
                    LoggerInstance.LogWarning(
                        $"Treasure trade cart add was not reflected by rightOutList: item={TryGetItemDisplayName(opportunity.Item)}, " +
                        $"cart={cartCountBefore}->{cartCountAfter}, matching={matchingCountBefore}->{matchingCountAfter}.");
                    continue;
                }

                verifiedCount++;
                LoggerInstance.LogInfo(
                    $"Treasure trade cart add verified: item={TryGetItemDisplayName(opportunity.Item)}, buy={opportunity.BuyPrice}, " +
                    $"baseValue={Math.Max(0, opportunity.Item.value)}, currentSell={opportunity.CurrentSellPrice}, " +
                    $"appraised={opportunity.AppraisedValue}, identifyKnowledge={opportunity.IdentifyKnowledgeNeed:0.###}/{opportunity.PlayerKnowledge:0.###}, " +
                    $"sellIdentified={opportunity.IdentifiedSellPrice}, net={opportunity.NetProfit}, cart={cartCountBefore}->{cartCountAfter}.");
            }
        }
        catch (Exception ex)
        {
            failedCount++;
            LoggerInstance.LogWarning($"Treasure cart auto-queue failed: {ex.Message}");
        }
        finally
        {
            _treasureTradeBusy = false;
            RefreshTradeUi(tradeUi);
        }

        var verifiedCartCount = CountItemListItems(tradeUi.rightOutList?.targetItemList);
        if (verifiedCount > 0)
        {
            PushPlayerLog($"【珍宝购物车】：已确认加入 {verifiedCount} 件可盈利珍宝（购物车共 {verifiedCartCount} 件）");
            LoggerInstance.LogInfo(
                $"Treasure cart auto-queue finished: verified={verifiedCount}, failed={failedCount}, cartCount={verifiedCartCount}.");
        }

        return verifiedCount > 0 && failedCount == 0;
    }
}
