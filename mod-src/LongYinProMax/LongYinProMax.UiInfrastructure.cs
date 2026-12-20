public sealed partial class LongYinProMaxPlugin
{
    private static Button? FindUiButtonTemplate(GameObject root)
    {
        Button? fallback = null;
        Transform? current = root.transform;
        for (var depth = 0; current != null && depth < 4; depth++, current = current.parent)
        {
            Button[]? buttons;
            try
            {
                buttons = current.gameObject.GetComponentsInChildren<Button>(includeInactive: true);
            }
            catch
            {
                continue;
            }

            if (buttons == null)
            {
                continue;
            }

            foreach (var button in buttons)
            {
                var buttonName = button?.gameObject?.name;
                if (button == null ||
                    string.Equals(buttonName, AuctionPreviewRefreshButtonName, StringComparison.Ordinal) ||
                    string.Equals(buttonName, GovernmentStorageRefreshButtonName, StringComparison.Ordinal) ||
                    string.Equals(buttonName, YellowCraneCandidateRefreshButtonName, StringComparison.Ordinal) ||
                    string.Equals(buttonName, IdentifyBestTreasureButtonName, StringComparison.Ordinal) ||
                    string.Equals(buttonName, BreakthroughRerollButtonName, StringComparison.Ordinal) ||
                    string.Equals(buttonName, CraftRerollButtonName, StringComparison.Ordinal) ||
                    string.Equals(buttonName, SpeEnhanceRerollButtonName, StringComparison.Ordinal) ||
                    string.Equals(buttonName, BatchAreaUpgradeButtonName, StringComparison.Ordinal) ||
                    string.Equals(buttonName, ContinuousBookCombineButtonName, StringComparison.Ordinal) ||
                    string.Equals(buttonName, ShopOwnershipBuyButtonName, StringComparison.Ordinal) ||
                    string.Equals(buttonName, MaterialAutoBuyButtonName, StringComparison.Ordinal) ||
                    string.Equals(buttonName, MaterialFilterDropdownButtonName, StringComparison.Ordinal) ||
                    string.Equals(buttonName, MaterialFilterDropdownPanelName, StringComparison.Ordinal) ||
                    string.Equals(buttonName, MaterialAffixFilterButtonName, StringComparison.Ordinal) ||
                    string.Equals(buttonName, MaterialAffixFilterPanelName, StringComparison.Ordinal) ||
                    string.Equals(buttonName, MaterialAffixFilterEnabledButtonName, StringComparison.Ordinal) ||
                    string.Equals(buttonName, MaterialAffixFilterAllButtonName, StringComparison.Ordinal) ||
                    string.Equals(buttonName, MaterialAffixFilterAnyButtonName, StringComparison.Ordinal) ||
                    string.Equals(buttonName, MaterialAffixFilterComposerKindButtonName, StringComparison.Ordinal) ||
                    string.Equals(buttonName, MaterialAffixFilterAddButtonName, StringComparison.Ordinal) ||
                    string.Equals(buttonName, MaterialAffixFilterCloseButtonName, StringComparison.Ordinal) ||
                    string.Equals(buttonName, MaterialAffixFilterApplyButtonName, StringComparison.Ordinal) ||
                    string.Equals(buttonName, MaterialAffixFilterCancelButtonName, StringComparison.Ordinal) ||
                    IsMaterialFilterOptionButtonName(buttonName) ||
                    TryParseMaterialAffixRuleButton(buttonName, out _, out _) ||
                    IsButtonInsideKnownOverlayRoot(button))
                {
                    continue;
                }

                try
                {
                    if (button.GetComponent<RectTransform>() == null ||
                        (button.targetGraphic == null &&
                            button.GetComponentInChildren<Graphic>(includeInactive: true) == null))
                    {
                        continue;
                    }

                    fallback ??= button;
                    if (button.GetComponentInChildren<Text>(includeInactive: true) != null)
                    {
                        return button;
                    }
                }
                catch
                {
                    continue;
                }
            }
        }

        return fallback;
    }

    private static bool IsButtonInsideKnownOverlayRoot(Button button)
    {
        if (button == null)
        {
            return false;
        }

        return IsTransformInsideOverlayRoot(button.transform, _auctionPreviewRefreshButtonRoot) ||
            IsTransformInsideOverlayRoot(button.transform, _governmentStorageRefreshButtonRoot) ||
            IsTransformInsideOverlayRoot(button.transform, _identifyBestTreasureButtonRoot) ||
            IsTransformInsideOverlayRoot(button.transform, _breakthroughRerollButtonRoot) ||
            IsTransformInsideOverlayRoot(button.transform, _craftRerollButtonRoot) ||
            IsTransformInsideOverlayRoot(button.transform, _speEnhanceRerollButtonRoot) ||
            IsTransformInsideOverlayRoot(button.transform, _shopOwnershipBuyButton?.gameObject) ||
            IsTransformInsideOverlayRoot(button.transform, _materialAutoBuyButtonRoot) ||
            IsTransformInsideOverlayRoot(button.transform, _materialFilterDropdownButtonRoot) ||
            IsTransformInsideOverlayRoot(button.transform, _materialFilterDropdownPanelRoot) ||
            IsTransformInsideOverlayRoot(button.transform, _materialAffixFilterButtonRoot) ||
            IsTransformInsideOverlayRoot(button.transform, _materialAffixFilterPanelRoot);
    }

    private static bool IsTransformInsideOverlayRoot(Transform candidate, GameObject? root)
    {
        if (candidate == null || root == null)
        {
            return false;
        }

        try
        {
            return candidate == root.transform || candidate.IsChildOf(root.transform);
        }
        catch
        {
            return false;
        }
    }

    private static Button? FindTradeActionButtonTemplate(TradeUIController tradeUi)
    {
        if (tradeUi.tradeUI == null)
        {
            return null;
        }

        try
        {
            var candidate = FindUiButtonTemplate(tradeUi.tradeUI);
            if (candidate == null)
            {
                if (!_tradeActionButtonLookupWarningLogged)
                {
                    _tradeActionButtonLookupWarningLogged = true;
                    LoggerInstance.LogWarning("Could not locate a structure-validated native trade button template.");
                }

                return null;
            }

            LoggerInstance.LogInfo(
                $"Using structure-validated native trade button template name={candidate.gameObject.name}; " +
                "direct semantic validation is unavailable on this IL2CPP runtime.");
            return candidate;
        }
        catch (Exception ex)
        {
            if (!_tradeActionButtonLookupWarningLogged)
            {
                _tradeActionButtonLookupWarningLogged = true;
                LoggerInstance.LogWarning($"Could not resolve a native trade action button: {ex.Message}");
            }

            return null;
        }
    }

    private static Text? FindUiTextTemplate(GameObject root)
    {
        Text? fallback = null;
        Transform? current = root.transform;
        for (var depth = 0; current != null && depth < 5; depth++, current = current.parent)
        {
            Text[]? labels;
            try
            {
                labels = current.gameObject.GetComponentsInChildren<Text>(includeInactive: true);
            }
            catch
            {
                continue;
            }

            if (labels == null)
            {
                continue;
            }

            foreach (var candidate in labels)
            {
                if (candidate == null ||
                    (_auctionPreviewRefreshButtonRoot != null &&
                        candidate.transform.IsChildOf(_auctionPreviewRefreshButtonRoot.transform)) ||
                    (_governmentStorageRefreshButtonRoot != null &&
                        candidate.transform.IsChildOf(_governmentStorageRefreshButtonRoot.transform)) ||
                    (_identifyBestTreasureButtonRoot != null &&
                        candidate.transform.IsChildOf(_identifyBestTreasureButtonRoot.transform)) ||
                    (_breakthroughRerollButtonRoot != null &&
                        candidate.transform.IsChildOf(_breakthroughRerollButtonRoot.transform)) ||
                    (_craftRerollButtonRoot != null &&
                        candidate.transform.IsChildOf(_craftRerollButtonRoot.transform)) ||
                    (_speEnhanceRerollButtonRoot != null &&
                        candidate.transform.IsChildOf(_speEnhanceRerollButtonRoot.transform)) ||
                    (_materialAffixFilterButtonRoot != null &&
                        candidate.transform.IsChildOf(_materialAffixFilterButtonRoot.transform)) ||
                    (_materialAffixFilterPanelRoot != null &&
                        candidate.transform.IsChildOf(_materialAffixFilterPanelRoot.transform)))
                {
                    continue;
                }

                fallback ??= candidate;
                return candidate;
            }
        }

        return fallback;
    }

    private static bool TryCreateSafeStyledButton(
        string name,
        Transform parent,
        Button? visualButtonTemplate,
        Text visualTextTemplate,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPosition,
        Vector2 size,
        string text,
        [NotNullWhen(true)] out GameObject? buttonRoot,
        [NotNullWhen(true)] out Button? button,
        [NotNullWhen(true)] out Text? label)
    {
        buttonRoot = null;
        button = null;
        label = null;

        try
        {
            var buttonObject = new GameObject(
                name,
                Il2CppType.Of<RectTransform>(),
                Il2CppType.Of<CanvasRenderer>(),
                Il2CppType.Of<Image>(),
                Il2CppType.Of<Button>(),
                Il2CppType.Of<LayoutElement>());
            buttonRoot = buttonObject;
            buttonObject.SetActive(false);
            buttonObject.transform.SetParent(parent, false);

            var buttonRect = buttonObject.GetComponent<RectTransform>();
            var background = buttonObject.GetComponent<Image>();
            button = buttonObject.GetComponent<Button>();
            var layoutElement = buttonObject.GetComponent<LayoutElement>();
            if (buttonRect == null || background == null || button == null || layoutElement == null)
            {
                UnityEngine.Object.Destroy(buttonObject);
                buttonRoot = null;
                button = null;
                return false;
            }

            layoutElement.ignoreLayout = true;
            buttonRect.anchorMin = anchorMin;
            buttonRect.anchorMax = anchorMax;
            buttonRect.pivot = pivot;
            buttonRect.anchoredPosition = anchoredPosition;
            buttonRect.sizeDelta = size;
            buttonRect.localScale = Vector3.one;
            buttonRect.localRotation = Quaternion.identity;

            var visualGraphicTemplate = visualButtonTemplate?.targetGraphic;
            if (visualGraphicTemplate != null)
            {
                background.material = visualGraphicTemplate.material;
                background.color = visualGraphicTemplate.color;
            }
            else
            {
                background.color = new Color(0.58f, 0.32f, 0.12f, 0.96f);
            }

            background.enabled = true;
            background.raycastTarget = true;
            button.targetGraphic = background;
            button.interactable = true;
            button.transition = Selectable.Transition.ColorTint;
            if (visualButtonTemplate != null)
            {
                button.colors = visualButtonTemplate.colors;
            }

            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            button.onClick = new Button.ButtonClickedEvent();

            var labelObject = new GameObject(
                $"{name}Label",
                Il2CppType.Of<RectTransform>(),
                Il2CppType.Of<CanvasRenderer>(),
                Il2CppType.Of<Text>());
            labelObject.transform.SetParent(buttonObject.transform, false);
            var labelRect = labelObject.GetComponent<RectTransform>();
            label = labelObject.GetComponent<Text>();
            if (labelRect == null || label == null)
            {
                UnityEngine.Object.Destroy(buttonObject);
                buttonRoot = null;
                button = null;
                label = null;
                return false;
            }

            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.pivot = new Vector2(0.5f, 0.5f);
            labelRect.anchoredPosition = Vector2.zero;
            labelRect.sizeDelta = new Vector2(-16f, -8f);
            labelRect.localScale = Vector3.one;
            labelRect.localRotation = Quaternion.identity;

            label.font = visualTextTemplate.font;
            label.fontStyle = visualTextTemplate.fontStyle;
            label.fontSize = Math.Max(16, visualTextTemplate.fontSize);
            label.lineSpacing = visualTextTemplate.lineSpacing;
            label.supportRichText = visualTextTemplate.supportRichText;
            label.alignment = TextAnchor.MiddleCenter;
            label.alignByGeometry = visualTextTemplate.alignByGeometry;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 14;
            label.resizeTextMaxSize = Math.Max(20, visualTextTemplate.fontSize + 2);
            label.material = visualTextTemplate.material;
            label.color = Color.white;
            label.raycastTarget = false;
            label.text = text;

            buttonObject.transform.SetAsLastSibling();
            buttonObject.SetActive(true);
            return true;
        }
        catch (Exception ex)
        {
            if (buttonRoot != null)
            {
                UnityEngine.Object.Destroy(buttonRoot);
            }

            buttonRoot = null;
            button = null;
            label = null;
            LoggerInstance.LogWarning($"Failed to create safe visual-only UI button {name}: {ex.Message}");
            return false;
        }
    }

    private static bool TryCreateTextTemplateButton(
        string name,
        Transform parent,
        Text template,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPosition,
        Vector2 size,
        string text,
        out GameObject? buttonRoot,
        out Button? button,
        out Text? label)
    {
        buttonRoot = null;
        button = null;
        label = null;

        try
        {
            var buttonObject = UnityEngine.Object.Instantiate(template.gameObject, parent);
            buttonRoot = buttonObject;
            buttonObject.name = name;
            buttonObject.SetActive(false);

            var buttonRect = buttonObject.GetComponent<RectTransform>();
            label = buttonObject.GetComponent<Text>() ??
                buttonObject.GetComponentInChildren<Text>(includeInactive: true);
            button = buttonObject.GetComponent<Button>() ?? buttonObject.AddComponent<Button>();
            var layoutElement = buttonObject.GetComponent<LayoutElement>() ?? buttonObject.AddComponent<LayoutElement>();
            if (buttonRect == null || label == null || button == null || layoutElement == null)
            {
                UnityEngine.Object.Destroy(buttonObject);
                button = null;
                label = null;
                return false;
            }

            var contentSizeFitter = buttonObject.GetComponent<ContentSizeFitter>();
            if (contentSizeFitter != null)
            {
                contentSizeFitter.enabled = false;
            }

            layoutElement.ignoreLayout = true;
            buttonRect.anchorMin = anchorMin;
            buttonRect.anchorMax = anchorMax;
            buttonRect.pivot = pivot;
            buttonRect.anchoredPosition = anchoredPosition;
            buttonRect.sizeDelta = size;
            buttonRect.localScale = Vector3.one;
            buttonRect.localRotation = Quaternion.identity;

            label.enabled = true;
            label.text = text;
            label.fontSize = Math.Max(16, label.fontSize);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 14;
            label.resizeTextMaxSize = Math.Max(20, label.fontSize + 2);
            label.color = new Color(1f, 0.78f, 0.2f, 1f);
            label.raycastTarget = true;

            button.targetGraphic = label;
            button.interactable = true;
            button.transition = Selectable.Transition.ColorTint;
            button.onClick = new Button.ButtonClickedEvent();

            buttonObject.transform.SetAsLastSibling();
            buttonObject.SetActive(true);
            buttonRoot = buttonObject;
            return true;
        }
        catch (Exception ex)
        {
            if (buttonRoot != null)
            {
                UnityEngine.Object.Destroy(buttonRoot);
            }

            buttonRoot = null;
            button = null;
            label = null;
            LoggerInstance.LogWarning($"Failed to create text-template UI button {name}: {ex.Message}");
            return false;
        }
    }

    private static bool TryCreateButtonTemplateButton(
        string name,
        Transform parent,
        Button template,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPosition,
        Vector2 size,
        string text,
        out GameObject? buttonRoot,
        out Button? button,
        out Text? label)
    {
        buttonRoot = null;
        button = null;
        label = null;

        try
        {
            var buttonObject = UnityEngine.Object.Instantiate(template.gameObject, parent);
            buttonRoot = buttonObject;
            buttonObject.name = name;
            buttonObject.SetActive(false);

            var buttonRect = buttonObject.GetComponent<RectTransform>();
            label = buttonObject.GetComponentInChildren<Text>(includeInactive: true);
            if (label == null)
            {
                var labelTemplate = FindUiTextTemplate(template.gameObject);
                if (labelTemplate != null)
                {
                    var labelObject = UnityEngine.Object.Instantiate(labelTemplate.gameObject, buttonObject.transform);
                    labelObject.name = $"{name}Label";
                    labelObject.SetActive(true);
                    label = labelObject.GetComponent<Text>() ??
                        labelObject.GetComponentInChildren<Text>(includeInactive: true);

                    var labelRect = labelObject.GetComponent<RectTransform>();
                    if (labelRect != null)
                    {
                        labelRect.anchorMin = Vector2.zero;
                        labelRect.anchorMax = Vector2.one;
                        labelRect.pivot = new Vector2(0.5f, 0.5f);
                        labelRect.anchoredPosition = Vector2.zero;
                        labelRect.sizeDelta = new Vector2(-16f, -8f);
                        labelRect.localScale = Vector3.one;
                        labelRect.localRotation = Quaternion.identity;
                    }

                    var labelLayout = labelObject.GetComponent<LayoutElement>();
                    if (labelLayout != null)
                    {
                        labelLayout.ignoreLayout = true;
                    }
                }
            }

            button = buttonObject.GetComponent<Button>();
            var layoutElement = buttonObject.GetComponent<LayoutElement>() ?? buttonObject.AddComponent<LayoutElement>();
            var targetGraphic = button?.targetGraphic ?? buttonObject.GetComponentInChildren<Graphic>(includeInactive: true);
            if (buttonRect == null || label == null || button == null || layoutElement == null || targetGraphic == null)
            {
                UnityEngine.Object.Destroy(buttonObject);
                button = null;
                label = null;
                return false;
            }

            layoutElement.ignoreLayout = true;
            buttonRect.anchorMin = anchorMin;
            buttonRect.anchorMax = anchorMax;
            buttonRect.pivot = pivot;
            buttonRect.anchoredPosition = anchoredPosition;
            buttonRect.sizeDelta = size;
            buttonRect.localScale = Vector3.one;
            buttonRect.localRotation = Quaternion.identity;

            targetGraphic.gameObject.SetActive(true);
            targetGraphic.enabled = true;
            targetGraphic.color = new Color(0.58f, 0.32f, 0.12f, 0.96f);
            targetGraphic.raycastTarget = true;
            var targetGraphicRect = targetGraphic.GetComponent<RectTransform>();
            if (targetGraphicRect != null &&
                targetGraphicRect != buttonRect &&
                targetGraphicRect.IsChildOf(buttonObject.transform))
            {
                targetGraphicRect.anchorMin = Vector2.zero;
                targetGraphicRect.anchorMax = Vector2.one;
                targetGraphicRect.pivot = new Vector2(0.5f, 0.5f);
                targetGraphicRect.anchoredPosition = Vector2.zero;
                targetGraphicRect.sizeDelta = Vector2.zero;
                targetGraphicRect.localScale = Vector3.one;
                targetGraphicRect.localRotation = Quaternion.identity;
            }

            button.targetGraphic = targetGraphic;
            button.interactable = true;
            button.onClick = new Button.ButtonClickedEvent();

            label.text = text;
            label.fontSize = Math.Max(14, label.fontSize);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = Math.Max(18, label.fontSize + 2);
            label.color = Color.white;
            label.raycastTarget = false;

            buttonObject.transform.SetAsLastSibling();
            buttonObject.SetActive(true);
            buttonRoot = buttonObject;
            return true;
        }
        catch (Exception ex)
        {
            if (buttonRoot != null)
            {
                UnityEngine.Object.Destroy(buttonRoot);
            }

            buttonRoot = null;
            button = null;
            label = null;
            LoggerInstance.LogWarning($"Failed to create UI button {name}: {ex.Message}");
            return false;
        }
    }

    private static void SetOverlayObjectActive(GameObject? target, bool active)
    {
        if (target == null)
        {
            return;
        }

        try
        {
            target.SetActive(active);
            if (active)
            {
                target.transform.SetAsLastSibling();
            }
        }
        catch
        {
        }
    }

    private static bool OverlayButtonOnPointerClickPrefix(Button __instance, PointerEventData eventData)
    {
        if (__instance?.gameObject == null)
        {
            return true;
        }

        var buttonName = __instance.gameObject.name;
        var isAuctionRefresh = string.Equals(buttonName, AuctionPreviewRefreshButtonName, StringComparison.Ordinal);
        var isGovernmentStorageRefresh = string.Equals(buttonName, GovernmentStorageRefreshButtonName, StringComparison.Ordinal) &&
            __instance == _governmentStorageRefreshButton;
        var isYellowCraneCandidateRefresh = string.Equals(buttonName, YellowCraneCandidateRefreshButtonName, StringComparison.Ordinal) &&
            __instance == _yellowCraneCandidateRefreshButton;
        var isIdentifyAssist = string.Equals(buttonName, IdentifyBestTreasureButtonName, StringComparison.Ordinal);
        var isBreakthroughReroll = string.Equals(buttonName, BreakthroughRerollButtonName, StringComparison.Ordinal) &&
            __instance == _breakthroughRerollButton;
        var isCraftReroll = string.Equals(buttonName, CraftRerollButtonName, StringComparison.Ordinal) &&
            __instance == _craftRerollButton;
        var isSpeEnhanceReroll = string.Equals(buttonName, SpeEnhanceRerollButtonName, StringComparison.Ordinal) &&
            __instance == _speEnhanceRerollButton;
        var isBatchAreaUpgrade = string.Equals(buttonName, BatchAreaUpgradeButtonName, StringComparison.Ordinal) &&
            __instance == _batchAreaUpgradeButton;
        var isContinuousBookCombine = string.Equals(buttonName, ContinuousBookCombineButtonName, StringComparison.Ordinal) &&
            __instance == _continuousBookCombineButton;
        var isShopOwnershipBuy = string.Equals(buttonName, ShopOwnershipBuyButtonName, StringComparison.Ordinal);
        var isMaterialAutoBuy = string.Equals(buttonName, MaterialAutoBuyButtonName, StringComparison.Ordinal);
        var isMaterialFilterDropdown = string.Equals(buttonName, MaterialFilterDropdownButtonName, StringComparison.Ordinal);
        var isMaterialFilterOption = TryParseMaterialFilterOptionButton(
            buttonName,
            out var materialFilterIsRare,
            out var materialFilterLevel);
        var isMaterialAffixFilter = string.Equals(buttonName, MaterialAffixFilterButtonName, StringComparison.Ordinal);
        var isMaterialAffixEnabled = string.Equals(buttonName, MaterialAffixFilterEnabledButtonName, StringComparison.Ordinal);
        var isMaterialAffixAll = string.Equals(buttonName, MaterialAffixFilterAllButtonName, StringComparison.Ordinal);
        var isMaterialAffixAny = string.Equals(buttonName, MaterialAffixFilterAnyButtonName, StringComparison.Ordinal);
        var isMaterialAffixComposerKind = string.Equals(buttonName, MaterialAffixFilterComposerKindButtonName, StringComparison.Ordinal);
        var isMaterialAffixAdd = string.Equals(buttonName, MaterialAffixFilterAddButtonName, StringComparison.Ordinal);
        var isMaterialAffixClose = string.Equals(buttonName, MaterialAffixFilterCloseButtonName, StringComparison.Ordinal);
        var isMaterialAffixApply = string.Equals(buttonName, MaterialAffixFilterApplyButtonName, StringComparison.Ordinal);
        var isMaterialAffixCancel = string.Equals(buttonName, MaterialAffixFilterCancelButtonName, StringComparison.Ordinal);
        var isMaterialAffixRuleButton = TryParseMaterialAffixRuleButton(
            buttonName,
            out var materialAffixRuleIsDelete,
            out var materialAffixRuleIndex);
        if (!isAuctionRefresh &&
            !isGovernmentStorageRefresh &&
            !isYellowCraneCandidateRefresh &&
            !isIdentifyAssist &&
            !isBreakthroughReroll &&
            !isCraftReroll &&
            !isSpeEnhanceReroll &&
            !isBatchAreaUpgrade &&
            !isContinuousBookCombine &&
            !isShopOwnershipBuy &&
            !isMaterialAutoBuy &&
            !isMaterialFilterDropdown &&
            !isMaterialFilterOption &&
            !isMaterialAffixFilter &&
            !isMaterialAffixEnabled &&
            !isMaterialAffixAll &&
            !isMaterialAffixAny &&
            !isMaterialAffixComposerKind &&
            !isMaterialAffixAdd &&
            !isMaterialAffixClose &&
            !isMaterialAffixApply &&
            !isMaterialAffixCancel &&
            !isMaterialAffixRuleButton)
        {
            return true;
        }

        if (!__instance.IsActive() || !__instance.IsInteractable())
        {
            return false;
        }

        if ((isAuctionRefresh || isGovernmentStorageRefresh || isYellowCraneCandidateRefresh || isIdentifyAssist || isBreakthroughReroll || isCraftReroll || isSpeEnhanceReroll || isBatchAreaUpgrade || isContinuousBookCombine) &&
            (eventData == null || eventData.button != PointerEventData.InputButton.Left))
        {
            return false;
        }

        var isLeftOrSyntheticClick = eventData == null;
        if (eventData != null)
        {
            isLeftOrSyntheticClick = eventData.button == PointerEventData.InputButton.Left;
        }

        if (isLeftOrSyntheticClick)
        {
            if (isAuctionRefresh)
            {
                if (_auctionPreviewRefreshEnabled.Value)
                {
                    TryRefreshAuctionPreview("button");
                }
            }
            else if (isGovernmentStorageRefresh)
            {
                if (_governmentStorageRefreshEnabled.Value)
                {
                    TryRefreshGovernmentStorage("button");
                }
            }
            else if (isYellowCraneCandidateRefresh)
            {
                if (_yellowCraneCandidateRefreshEnabled.Value)
                {
                    TryRefreshYellowCraneCandidates();
                }
            }
            else if (isIdentifyAssist)
            {
                if (_treasureIdentifyBestValueAssistEnabled.Value)
                {
                    TrySelectHighestValueIdentifyTreasure(_identifyMatchController, "button");
                }
            }
            else if (isBreakthroughReroll)
            {
                if (_breakthroughRerollEnabled.Value)
                {
                    TryRerollBreakthroughChoices();
                }
            }
            else if (isCraftReroll)
            {
                if (_craftRerollEnabled.Value)
                {
                    TryRerollCraftResults();
                }
            }
            else if (isSpeEnhanceReroll)
            {
                if (_craftRerollEnabled.Value)
                {
                    TryRerollSpeEnhanceChoices();
                }
            }
            else if (isBatchAreaUpgrade)
            {
                if (_batchAreaUpgradeEnabled.Value)
                {
                    TryBatchUpgradeCurrentArea();
                }
            }
            else if (isContinuousBookCombine)
            {
                ToggleContinuousBookCombine();
            }
            else if (isShopOwnershipBuy)
            {
                if (_shopOwnershipEnabled.Value)
                {
                    OnShopOwnershipBuyButtonClicked();
                }
            }
            else if (isMaterialAutoBuy)
            {
                if (_materialAutoBuyEnabled.Value)
                {
                    OnMaterialAutoBuyButtonClicked();
                }
            }
            else if (isMaterialFilterDropdown)
            {
                if (_materialAutoBuyEnabled.Value)
                {
                    ToggleMaterialFilterDropdown();
                }
            }
            else if (isMaterialFilterOption)
            {
                if (_materialAutoBuyEnabled.Value)
                {
                    SetMaterialFilterLevel(materialFilterIsRare, materialFilterLevel);
                }
            }
            else if (isMaterialAffixFilter)
            {
                ToggleMaterialAffixFilterPopup();
            }
            else if (isMaterialAffixEnabled)
            {
                SetMaterialAffixFilterDraftEnabled(!_materialAffixFilterDraftEnabled);
            }
            else if (isMaterialAffixAll)
            {
                SetMaterialAffixFilterDraftCombineMode(MaterialAffixCombineMode.All);
            }
            else if (isMaterialAffixAny)
            {
                SetMaterialAffixFilterDraftCombineMode(MaterialAffixCombineMode.Any);
            }
            else if (isMaterialAffixComposerKind)
            {
                ToggleMaterialAffixFilterComposerKind();
            }
            else if (isMaterialAffixAdd)
            {
                TryAddMaterialAffixFilterDraftRule();
            }
            else if (isMaterialAffixApply)
            {
                ApplyMaterialAffixFilterDraft();
            }
            else if (isMaterialAffixClose || isMaterialAffixCancel)
            {
                CloseMaterialAffixFilterPopup(discardDraft: true);
            }
            else if (isMaterialAffixRuleButton)
            {
                if (materialAffixRuleIsDelete)
                {
                    DeleteMaterialAffixFilterDraftRule(materialAffixRuleIndex);
                }
                else
                {
                    ToggleMaterialAffixFilterDraftRuleKind(materialAffixRuleIndex);
                }
            }
        }

        return false;
    }
}
