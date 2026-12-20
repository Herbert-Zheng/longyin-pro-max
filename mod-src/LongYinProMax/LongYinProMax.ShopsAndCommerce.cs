public sealed partial class LongYinProMaxPlugin
{
    private static void ResetShopOwnershipUiState(string source)
    {
        HideShopOwnershipOverlay();
    }

    private static void HideShopOwnershipOverlay()
    {
        if (_shopOwnershipOverlayRoot != null)
        {
            try
            {
                _shopOwnershipOverlayRoot.SetActive(false);
            }
            catch
            {
            }
        }

        if (_shopOwnershipBuyButton != null)
        {
            try
            {
                _shopOwnershipBuyButton.gameObject.SetActive(false);
            }
            catch
            {
            }
        }
    }

    private static void UpdateShopOwnershipUiState()
    {
        if (!_shopOwnershipEnabled.Value || !TryResolveCurrentShopOwnershipContext(out var context))
        {
            HideShopOwnershipOverlay();
            return;
        }

        EnsureShopOwnershipOverlay(context.TradeUi);
        if (_shopOwnershipOverlayRoot == null ||
            _shopOwnershipOverlayLabel == null ||
            _shopOwnershipBuyButton == null ||
            _shopOwnershipBuyButtonLabel == null)
        {
            return;
        }

        _shopOwnershipOverlayRoot.SetActive(true);
        _shopOwnershipBuyButton.gameObject.SetActive(true);

        var isOwned = _ownedShops.TryGetValue(context.ShopKey, out var ownedRecord);
        var currentMoney = TryGetHeroMoney(context.Player) ?? 0;
        var canBuy = !isOwned && context.Player != null && currentMoney >= ShopOwnershipBuyPrice;

        SetTradeInfoLabelText(
            _shopOwnershipOverlayLabel,
            _shopOwnershipOverlayIcon,
            BuildShopOwnershipOverlayText(context, ownedRecord),
            ownedRecord == null ? $"现银{TradeInfoMoneyGap}" : null,
            verticalOffset: 0f);
        _shopOwnershipBuyButton.interactable = canBuy;
        _shopOwnershipBuyButtonLabel.text = isOwned
            ? "已买下此店"
            : canBuy
                ? $"花费 {ShopOwnershipBuyPrice} 文钱买下此店"
                : $"银钱不足 ({currentMoney}/{ShopOwnershipBuyPrice})";

        var buttonGraphic = _shopOwnershipBuyButton.targetGraphic;
        if (buttonGraphic != null)
        {
            buttonGraphic.color = isOwned
                ? new Color(0.28f, 0.32f, 0.22f, 0.95f)
                : canBuy
                    ? new Color(0.62f, 0.33f, 0.12f, 0.95f)
                    : new Color(0.26f, 0.26f, 0.26f, 0.95f);
        }

        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo(
                $"Shop ownership UI refreshed: shop={context.ShopKey}, owned={isOwned}, money={currentMoney}, slot={_currentShopOwnershipSaveSlotId}.");
        }
    }

    private static bool TryResolveCurrentShopOwnershipContext(out ShopOwnershipContext context)
    {
        context = null!;
        if (!TryGetActiveShopTradeUi(out var tradeUi))
        {
            return false;
        }

        var building = BuildingUIController.Instance?.targetBuildingData;
        if (building == null)
        {
            return false;
        }

        var areaId = Math.Max(0, building.areaID);
        var buildingId = Math.Max(0, building.buildingID);
        var shopName = TryGetShopDisplayName(building);
        var shopKey = $"area-{areaId}-building-{buildingId}";

        context = new ShopOwnershipContext
        {
            TradeUi = tradeUi,
            Building = building,
            Player = TryGetPlayerHero(),
            ShopKey = shopKey,
            ShopName = shopName,
            AreaId = areaId,
            BuildingId = buildingId
        };
        return true;
    }

    private static string TryGetShopDisplayName(AreaBuildingData? building)
    {
        if (building == null)
        {
            return "未知店铺";
        }

        try
        {
            var name = building.Name(false);
            if (!string.IsNullOrWhiteSpace(name))
            {
                return name;
            }
        }
        catch
        {
        }

        try
        {
            var detail = building.GetBuildingText(true, false, false);
            if (!string.IsNullOrWhiteSpace(detail))
            {
                return detail;
            }
        }
        catch
        {
        }

        return $"店铺 area={building.areaID} building={building.buildingID}";
    }

    private static string BuildShopOwnershipOverlayText(ShopOwnershipContext context, OwnedShopRecord? ownedRecord)
    {
        var currentMoney = TryGetHeroMoney(context.Player) ?? 0;
        var ownershipText = ownedRecord == null
            ? "<color=#F08A6A>未买下</color>"
            : "<color=#8FD17A>已买下</color>";
        var priceText = ownedRecord == null
            ? $"现银{TradeInfoMoneyGap}{currentMoney}　买断 {ShopOwnershipBuyPrice} 文"
            : $"买断 {ownedRecord.BuyPrice} 文";
        var saveSlotText = _currentShopOwnershipSaveSlotId >= 0
            ? _currentShopOwnershipSaveSlotId.ToString()
            : _loadedShopOwnershipSourceSlotId >= 0
                ? $"未绑定（读取自 {_loadedShopOwnershipSourceSlotId}）"
                : "未绑定";
        var purchasedText = ownedRecord == null || string.IsNullOrWhiteSpace(ownedRecord.PurchasedOn)
            ? string.Empty
            : $"　记录 {ownedRecord.PurchasedOn}";

        return
            $"<b><color=#E8B45B>店铺产业</color></b>　{context.ShopName}　产权 {ownershipText}\n" +
            $"{priceText}\n" +
            $"存档 {saveSlotText}{purchasedText}";
    }

    private static void EnsureShopOwnershipOverlay(TradeUIController tradeUi)
    {
        if (!_shopOwnershipEnabled.Value || tradeUi == null)
        {
            return;
        }

        if (_shopOwnershipOverlayRoot != null &&
            _shopOwnershipOverlayLabel != null &&
            _shopOwnershipBuyButton != null &&
            _shopOwnershipBuyButtonLabel != null)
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
            var templateRect = template.GetComponent<RectTransform>();
            if (templateRect == null)
            {
                return;
            }

            var labelObject = UnityEngine.Object.Instantiate(template.gameObject, template.transform.parent);
            labelObject.name = ShopOwnershipOverlayPanelName;
            labelObject.SetActive(false);

            var label = labelObject.GetComponent<Text>();
            if (label == null ||
                !ConfigureTradeInfoLabel(
                    tradeUi,
                    template,
                    label,
                    new Vector2(0f, -105f),
                    new Vector2(650f, 70f),
                    20,
                    new Color(1f, 0.93f, 0.76f, 1f),
                    TextAnchor.MiddleCenter))
            {
                UnityEngine.Object.Destroy(labelObject);
                return;
            }

            var buttonTemplate = FindTradeActionButtonTemplate(tradeUi);
            if (buttonTemplate == null ||
                !TryCreateButtonTemplateButton(
                    ShopOwnershipBuyButtonName,
                    template.transform.parent,
                    buttonTemplate,
                    templateRect.anchorMin,
                    templateRect.anchorMax,
                    templateRect.pivot,
                    templateRect.anchoredPosition + new Vector2(0f, -175f),
                    new Vector2(300f, 42f),
                    $"花费 {ShopOwnershipBuyPrice} 文钱买下此店",
                    out var buttonObject,
                    out var button,
                    out var buttonLabel) ||
                buttonObject == null || button == null || buttonLabel == null)
            {
                UnityEngine.Object.Destroy(labelObject);
                return;
            }

            var buttonRect = buttonObject.GetComponent<RectTransform>();
            var buttonLabelRect = buttonLabel.GetComponent<RectTransform>();
            if (buttonRect != null && buttonLabelRect != null && buttonLabelRect != buttonRect)
            {
                buttonLabelRect.anchorMin = Vector2.zero;
                buttonLabelRect.anchorMax = Vector2.one;
                buttonLabelRect.pivot = new Vector2(0.5f, 0.5f);
                buttonLabelRect.anchoredPosition = Vector2.zero;
                buttonLabelRect.sizeDelta = new Vector2(-20f, -8f);
                buttonLabelRect.localScale = Vector3.one;
                buttonLabelRect.localRotation = Quaternion.identity;
            }

            var buttonLabelLayout = buttonLabel.gameObject.GetComponent<LayoutElement>();
            if (buttonLabelLayout != null)
            {
                buttonLabelLayout.ignoreLayout = true;
            }

            buttonLabel.fontSize = 20;
            buttonLabel.resizeTextForBestFit = true;
            buttonLabel.resizeTextMinSize = 14;
            buttonLabel.resizeTextMaxSize = 22;
            buttonLabel.alignment = TextAnchor.MiddleCenter;
            buttonLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            buttonLabel.verticalOverflow = VerticalWrapMode.Truncate;
            buttonLabel.color = Color.white;
            buttonLabel.raycastTarget = false;

            labelObject.transform.SetAsLastSibling();
            buttonObject.transform.SetAsLastSibling();
            buttonObject.SetActive(false);

            _shopOwnershipOverlayRoot = labelObject;
            _shopOwnershipOverlayLabel = label;
            _shopOwnershipOverlayIcon = FindTradeInfoMoneyIcon(label, labelObject.name);
            _shopOwnershipBuyButton = button;
            _shopOwnershipBuyButtonLabel = buttonLabel;

            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo("Shop ownership information placed below the treasure helper with a native trade button.");
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Could not create shop ownership overlay: {ex.Message}");
        }
    }

    private static void OnShopOwnershipBuyButtonClicked()
    {
        if (!_shopOwnershipEnabled.Value)
        {
            HideShopOwnershipOverlay();
            return;
        }

        var bought = TryBuyCurrentShop(expectedShopKey: null, out var message, out var tradeUi);
        PushPlayerLog(message);

        if (tradeUi != null)
        {
            RefreshTradeUi(tradeUi);
        }

        if (!bought)
        {
            UpdateShopOwnershipUiState();
            return;
        }

        UpdateShopOwnershipUiState();
    }

    private static bool TryBuyCurrentShop(string? expectedShopKey, out string message, out TradeUIController? tradeUi)
    {
        tradeUi = null;
        if (!_shopOwnershipEnabled.Value)
        {
            message = "产业试验：店铺买断功能当前已关闭。";
            SetExternalOverlayStatusMessage(message);
            HideShopOwnershipOverlay();
            return false;
        }

        if (!TryResolveCurrentShopOwnershipContext(out var context))
        {
            message = "产业试验：当前无法识别店铺，买断失败。";
            SetExternalOverlayStatusMessage(message);
            return false;
        }

        tradeUi = context.TradeUi;

        if (!string.IsNullOrWhiteSpace(expectedShopKey) &&
            !string.Equals(expectedShopKey, context.ShopKey, StringComparison.Ordinal))
        {
            message = $"产业试验：当前店铺已切换为【{context.ShopName}】，请在目标店铺重新尝试。";
            SetExternalOverlayStatusMessage(message);
            return false;
        }

        return TryBuyShop(context, out message);
    }

    private static bool TryBuyShop(ShopOwnershipContext context, out string message)
    {
        if (_ownedShops.ContainsKey(context.ShopKey))
        {
            message = $"产业试验：你已经买下了【{context.ShopName}】。";
            SetExternalOverlayStatusMessage(message);
            return false;
        }

        var player = context.Player;
        if (player == null)
        {
            message = "产业试验：当前无法识别玩家角色，买断失败。";
            SetExternalOverlayStatusMessage(message);
            return false;
        }

        var currentMoney = TryGetHeroMoney(player) ?? 0;
        if (currentMoney < ShopOwnershipBuyPrice)
        {
            message = $"产业试验：买下【{context.ShopName}】需要 {ShopOwnershipBuyPrice} 文钱。";
            SetExternalOverlayStatusMessage(message);
            return false;
        }

        try
        {
            player.ChangeMoney(-ShopOwnershipBuyPrice, true);
        }
        catch (Exception ex)
        {
            message = $"产业试验：扣除买断费用失败，原因：{ex.Message}";
            SetExternalOverlayStatusMessage(message);
            return false;
        }

        _ownedShops[context.ShopKey] = new OwnedShopRecord
        {
            ShopKey = context.ShopKey,
            ShopName = context.ShopName,
            AreaId = context.AreaId,
            BuildingId = context.BuildingId,
            BuyPrice = ShopOwnershipBuyPrice,
            PurchasedOn = FormatDate(TryGetWorldDateSnapshot())
        };

        if (_currentShopOwnershipSaveSlotId >= 0)
        {
            SaveOwnedShopsForSlot(_currentShopOwnershipSaveSlotId, "ShopBuyout");
            message = $"产业试验：你已花费 {ShopOwnershipBuyPrice} 文钱买下【{context.ShopName}】。";
        }
        else
        {
            message = $"产业试验：你已花费 {ShopOwnershipBuyPrice} 文钱买下【{context.ShopName}】。当前尚未绑定存档槽，保存游戏后会写入模组存档。";
        }

        SetExternalOverlayStatusMessage(message);
        return true;
    }

    private static void RefreshTradeUi(TradeUIController? tradeUi)
    {
        if (tradeUi == null)
        {
            return;
        }

        try
        {
            tradeUi.leftList?.RefreshItemList(resetPos: false);
        }
        catch
        {
        }

        try
        {
            tradeUi.rightList?.RefreshItemList(resetPos: false);
        }
        catch
        {
        }

        try
        {
            tradeUi.leftOutList?.RefreshItemList(resetPos: false);
        }
        catch
        {
        }

        try
        {
            tradeUi.rightOutList?.RefreshItemList(resetPos: false);
        }
        catch
        {
        }

        try
        {
            tradeUi.FreshResourceLabel();
        }
        catch
        {
        }
    }

    private static IEnumerable<ItemIconController> EnumerateTradeIcons(ItemListController? listController)
    {
        if (listController?.itemGrid == null)
        {
            yield break;
        }

        ItemIconController[]? icons;
        try
        {
            icons = listController.itemGrid.GetComponentsInChildren<ItemIconController>(includeInactive: true);
        }
        catch
        {
            yield break;
        }

        if (icons == null)
        {
            yield break;
        }

        foreach (var icon in icons)
        {
            if (icon != null && icon.itemData != null)
            {
                yield return icon;
            }
        }
    }

    private static int TryGetTradePriceForItem(ItemIconController? probeIcon, ItemData? item, bool buy, int fallback)
    {
        if (probeIcon == null || item == null)
        {
            return fallback;
        }

        ItemData? originalItem = null;
        try
        {
            originalItem = probeIcon.itemData;
            probeIcon.itemData = item;
            return Math.Max(0, probeIcon.GetItemPrice(buy));
        }
        catch
        {
            return fallback;
        }
        finally
        {
            try
            {
                if (originalItem != null)
                {
                    probeIcon.itemData = originalItem;
                }

                probeIcon.needRefreshPriceIcon = true;
            }
            catch
            {
            }
        }
    }

    private static bool IsUnidentifiedTreasure(ItemData? item)
    {
        return IsTreasureItem(item) && !IsTreasureFullyIdentified(item);
    }

    private static bool IsTreasureItem(ItemData? item)
    {
        if (item == null)
        {
            return false;
        }

        try
        {
            return item.type == ItemType.Treasure;
        }
        catch
        {
            return string.Equals(TryGetItemTypeName(item), nameof(ItemType.Treasure), StringComparison.OrdinalIgnoreCase);
        }
    }

    private static bool IsTreasureFullyIdentified(ItemData? item)
    {
        var treasureData = item?.treasureData;
        if (treasureData == null)
        {
            return false;
        }

        try
        {
            if (treasureData.fullIdentified)
            {
                return true;
            }
        }
        catch
        {
        }

        var identifiedList = treasureData.identified;
        var count = TryGetCollectionCount(identifiedList);
        if (count <= 0)
        {
            return false;
        }

        for (var i = 0; i < count; i++)
        {
            if (!(TryConvertToBool(TryGetIndexedValue(identifiedList, i)) ?? false))
            {
                return false;
            }
        }

        return true;
    }

    private static bool CanPlayerIdentifyTreasure(
        ItemData? item,
        out float playerKnowledge,
        out float identifyKnowledgeNeed)
    {
        playerKnowledge = 0f;
        identifyKnowledgeNeed = float.PositiveInfinity;
        var player = TryGetPlayerHero();
        var treasureData = item?.treasureData;
        if (player == null || treasureData == null)
        {
            return false;
        }

        try
        {
            playerKnowledge = player.GetIdentifyKnowledge();
            identifyKnowledgeNeed = treasureData.identifyKnowledgeNeed;
            if (float.IsNaN(playerKnowledge) ||
                float.IsInfinity(playerKnowledge) ||
                float.IsNaN(identifyKnowledgeNeed) ||
                float.IsInfinity(identifyKnowledgeNeed))
            {
                return false;
            }

            return identifyKnowledgeNeed <= playerKnowledge;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning(
                $"Treasure identification knowledge check failed for {TryGetItemDisplayName(item)}: " +
                DescribeCompatibilityException(ex));
            return false;
        }
    }

    private static bool TryGetTreasureAppraisedValue(ItemData? item, out int appraisedValue)
    {
        appraisedValue = 0;
        if (item == null)
        {
            return false;
        }

        try
        {
            // QuickDetail renders its parenthesized "({value}?)" appraisal from
            // GetTreasureValue(true). GetTreasureRealValue() exposes the hidden
            // actual value and must not drive player-facing selection or commerce.
            appraisedValue = Math.Max(0, item.GetTreasureValue(guess: true));
            return true;
        }
        catch (Exception ex)
        {
            var signature = $"{ex.GetType().FullName}: {ex.Message}";
            if (_treasureAppraisedValueFailureSignatures.Add(signature))
            {
                LoggerInstance.LogWarning(
                    $"Player-appraised treasure value is unavailable; the item will be skipped instead of falling back to its raw value. " +
                    $"{DescribeCompatibilityException(ex)}");
            }

            return false;
        }
    }

    private static IEnumerable<ItemIconController> EnumerateTradeIconsMatchingTargetList(ItemListController? listController)
    {
        var allItems = listController?.targetItemList?.allItem;
        var itemCount = TryGetCollectionCount(allItems);
        if (itemCount <= 0)
        {
            yield break;
        }

        var unmatchedItems = new List<ItemData>(itemCount);
        for (var index = 0; index < itemCount; index++)
        {
            if (TryGetIndexedValue(allItems!, index) is ItemData item)
            {
                unmatchedItems.Add(item);
            }
        }

        foreach (var icon in EnumerateTradeIcons(listController))
        {
            var matchingIndex = -1;
            for (var index = 0; index < unmatchedItems.Count; index++)
            {
                if (AreItemsEquivalent(unmatchedItems[index], icon.itemData))
                {
                    matchingIndex = index;
                    break;
                }
            }

            if (matchingIndex < 0)
            {
                continue;
            }

            unmatchedItems.RemoveAt(matchingIndex);
            yield return icon;
            if (unmatchedItems.Count == 0)
            {
                yield break;
            }
        }
    }

    private static int CountItemListItems(ItemListData? itemList)
    {
        return itemList?.allItem == null ? 0 : Math.Max(0, TryGetCollectionCount(itemList.allItem));
    }

    private static bool ItemListContainsItem(ItemListData? itemList, ItemData? targetItem)
    {
        if (itemList == null || targetItem == null)
        {
            return false;
        }

        var allItems = itemList.allItem;
        var count = TryGetCollectionCount(allItems);
        if (count <= 0)
        {
            return false;
        }

        for (var i = 0; i < count; i++)
        {
            if (ReferenceEquals(TryGetIndexedValue(allItems, i), targetItem))
            {
                return true;
            }
        }

        return false;
    }

    private static int CountMatchingItems(ItemListData? itemList, ItemData? targetItem)
    {
        if (itemList == null || targetItem == null)
        {
            return 0;
        }

        var allItems = itemList.allItem;
        var count = TryGetCollectionCount(allItems);
        if (count <= 0)
        {
            return 0;
        }

        var matches = 0;
        for (var i = 0; i < count; i++)
        {
            if (AreItemsEquivalent(TryGetIndexedValue(allItems, i) as ItemData, targetItem))
            {
                matches++;
            }
        }

        return matches;
    }

    private static bool AreItemsEquivalent(ItemData? left, ItemData? right)
    {
        if (left == null || right == null)
        {
            return false;
        }

        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left.itemID > 0 && right.itemID > 0)
        {
            return left.itemID == right.itemID && left.itemLv == right.itemLv && left.rareLv == right.rareLv;
        }

        return string.Equals(left.name, right.name, StringComparison.Ordinal) &&
               left.itemLv == right.itemLv &&
               left.rareLv == right.rareLv;
    }

    private static void AdjustItemListMoney(ItemListData? itemList, int delta)
    {
        if (itemList == null || delta == 0)
        {
            return;
        }

        var currentMoney = TryGetItemListMoney(itemList) ?? 0;
        var targetMoney = Math.Max(0, currentMoney + delta);
        TrySetMemberValue(itemList, "money", targetMoney);
    }

    private static string TryGetItemDisplayName(ItemData? item)
    {
        if (item == null)
        {
            return "未知珍宝";
        }

        try
        {
            var name = item.Name(false);
            if (!string.IsNullOrWhiteSpace(name))
            {
                return name;
            }
        }
        catch
        {
        }

        return string.IsNullOrWhiteSpace(item.name) ? $"珍宝{item.itemID}" : item.name;
    }

    private static string FormatSignedInt(int value)
    {
        return value > 0 ? $"+{value}" : value.ToString();
    }

    private static string FormatSignedLong(long value)
    {
        return value > 0 ? $"+{value}" : value.ToString();
    }
}
