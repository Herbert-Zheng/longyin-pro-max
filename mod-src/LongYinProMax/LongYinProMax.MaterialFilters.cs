public sealed partial class LongYinProMaxPlugin
{
    private static int ClampMaterialFilterLevel(int level)
    {
        return Math.Max(0, Math.Min(5, level));
    }

    private static int GetMaterialPurchaseRareLevel()
    {
        return ClampMaterialFilterLevel(_materialPurchaseMinRareLv.Value);
    }

    private static int GetMaterialPurchaseItemLevel()
    {
        return ClampMaterialFilterLevel(_materialPurchaseMinItemLv.Value);
    }

    private static string GetMaterialRareLevelName(int level)
    {
        return MaterialRareLevelNames[ClampMaterialFilterLevel(level)];
    }

    private static string GetMaterialItemLevelName(int level)
    {
        return MaterialItemLevelNames[ClampMaterialFilterLevel(level)];
    }

    private static bool IsMaterialFilterOptionButtonName(string? buttonName)
    {
        return !string.IsNullOrEmpty(buttonName) &&
            (buttonName.StartsWith(MaterialRareOptionButtonPrefix, StringComparison.Ordinal) ||
                buttonName.StartsWith(MaterialItemLevelOptionButtonPrefix, StringComparison.Ordinal));
    }

    private static bool TryParseMaterialFilterOptionButton(string? buttonName, out bool isRareLevel, out int level)
    {
        isRareLevel = false;
        level = 0;
        if (string.IsNullOrEmpty(buttonName))
        {
            return false;
        }

        string? numericText = null;
        if (buttonName.StartsWith(MaterialRareOptionButtonPrefix, StringComparison.Ordinal))
        {
            isRareLevel = true;
            numericText = buttonName.Substring(MaterialRareOptionButtonPrefix.Length);
        }
        else if (buttonName.StartsWith(MaterialItemLevelOptionButtonPrefix, StringComparison.Ordinal))
        {
            numericText = buttonName.Substring(MaterialItemLevelOptionButtonPrefix.Length);
        }

        return numericText != null &&
            int.TryParse(numericText, out level) &&
            level >= 0 &&
            level <= 5;
    }

    private static bool TryParseMaterialAffixRuleButton(string? buttonName, out bool isDelete, out int index)
    {
        isDelete = false;
        index = -1;
        if (string.IsNullOrEmpty(buttonName))
        {
            return false;
        }

        string? indexText = null;
        if (buttonName.StartsWith(MaterialAffixFilterRuleKindButtonPrefix, StringComparison.Ordinal))
        {
            indexText = buttonName.Substring(MaterialAffixFilterRuleKindButtonPrefix.Length);
        }
        else if (buttonName.StartsWith(MaterialAffixFilterRuleDeleteButtonPrefix, StringComparison.Ordinal))
        {
            isDelete = true;
            indexText = buttonName.Substring(MaterialAffixFilterRuleDeleteButtonPrefix.Length);
        }

        return indexText != null &&
            int.TryParse(indexText, out index) &&
            index >= 0 &&
            index < MaterialAffixFilterMaxRuleCount;
    }

    private static void LoadMaterialAffixFilterRulesFromConfig()
    {
        _materialAffixFilterAppliedRules.Clear();
        try
        {
            var parsed = JsonSerializer.Deserialize<List<MaterialAffixFilterRule>>(
                string.IsNullOrWhiteSpace(_materialAffixFilterRulesJson.Value)
                    ? "[]"
                    : _materialAffixFilterRulesJson.Value) ?? new List<MaterialAffixFilterRule>();
            foreach (var rule in parsed)
            {
                if (_materialAffixFilterAppliedRules.Count >= MaterialAffixFilterMaxRuleCount)
                {
                    break;
                }

                var normalized = NormalizeMaterialAffixFilterRuleText(rule?.Text);
                if (normalized.Length == 0 ||
                    _materialAffixFilterAppliedRules.Any(existing =>
                        existing.Kind == rule!.Kind &&
                        string.Equals(existing.Text, normalized, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                _materialAffixFilterAppliedRules.Add(new MaterialAffixFilterRule
                {
                    Text = normalized,
                    Kind = Enum.IsDefined(typeof(MaterialAffixMatchKind), rule!.Kind)
                        ? rule.Kind
                        : MaterialAffixMatchKind.Contains
                });
            }
        }
        catch (Exception ex)
        {
            _materialAffixFilterEnabled.Value = false;
            LoggerInstance.LogWarning(
                $"[MaterialSweep] Invalid MaterialAffixFilterRulesJson; affix filtering was disabled safely: {ex.Message}");
        }
    }

    private static string NormalizeMaterialAffixFilterRuleText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var normalized = text
            .Replace('\r', ' ')
            .Replace('\n', ' ')
            .Trim();
        while (normalized.Contains("  ", StringComparison.Ordinal))
        {
            normalized = normalized.Replace("  ", " ", StringComparison.Ordinal);
        }

        return normalized.Length <= MaterialAffixFilterMaxTextLength
            ? normalized
            : normalized.Substring(0, MaterialAffixFilterMaxTextLength);
    }

    private static MaterialAffixFilterRule CloneMaterialAffixFilterRule(MaterialAffixFilterRule rule)
    {
        return new MaterialAffixFilterRule
        {
            Text = rule.Text,
            Kind = rule.Kind
        };
    }

    private static void PersistMaterialAffixFilterRules()
    {
        _materialAffixFilterRulesJson.Value = JsonSerializer.Serialize(_materialAffixFilterAppliedRules);
    }

    private static string GetMaterialAffixFilterSummaryText()
    {
        var count = _materialAffixFilterAppliedRules.Count;
        if (!_materialAffixFilterEnabled.Value)
        {
            return count > 0 ? $"词条：关({count})" : "词条：关";
        }

        return $"词条：{(_materialAffixFilterCombineMode.Value == MaterialAffixCombineMode.All ? "且" : "或")}{count}";
    }

    private static void ResetMaterialAutoBuyUiState(string source)
    {
        _materialAutoBuyBusy = false;
        _materialFilterDropdownOpen = false;
        _materialAffixFilterPopupOpen = false;
        _materialAffixFilterDraftRules.Clear();
        _materialAutoBuyControlCreationFailed = false;
        HideMaterialAutoBuyUi();

        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo($"[MaterialSweep] UI reset from {source}.");
        }
    }

    private static void HideMaterialAutoBuyUi()
    {
        SetOverlayObjectActive(_materialAutoBuyButtonRoot, false);
        SetOverlayObjectActive(_materialFilterDropdownButtonRoot, false);
        SetOverlayObjectActive(_materialAffixFilterButtonRoot, false);
        SetMaterialFilterOptionsVisible(false);
        SetOverlayObjectActive(_materialAffixFilterPanelRoot, false);
    }

    private static void UpdateMaterialAutoBuyUiState()
    {
        if (!_materialAutoBuyEnabled.Value || !TryGetActiveShopTradeUi(out var tradeUi))
        {
            _materialFilterDropdownOpen = false;
            _materialAffixFilterPopupOpen = false;
            _materialAffixFilterDraftRules.Clear();
            HideMaterialAutoBuyUi();
            return;
        }

        EnsureMaterialAutoBuyControls(tradeUi);
        if (_materialAutoBuyButtonRoot == null ||
            _materialAutoBuyButton == null ||
            _materialAutoBuyButtonLabel == null ||
            _materialFilterDropdownButtonRoot == null ||
            _materialFilterDropdownButtonLabel == null ||
            _materialFilterDropdownPanelRoot == null ||
            _materialAffixFilterButtonRoot == null ||
            _materialAffixFilterButton == null ||
            _materialAffixFilterButtonLabel == null ||
            _materialAffixFilterPanelRoot == null)
        {
            return;
        }

        SetOverlayObjectActive(_materialAutoBuyButtonRoot, true);
        SetOverlayObjectActive(_materialFilterDropdownButtonRoot, true);
        SetOverlayObjectActive(_materialAffixFilterButtonRoot, true);
        _materialAutoBuyButton.interactable = !_materialAutoBuyBusy && !_materialAffixFilterPopupOpen;
        _materialAutoBuyButtonLabel.text = _materialAutoBuyBusy ? "正在扫货…" : "材料扫货";
        _materialAffixFilterButton.interactable = !_materialAutoBuyBusy;
        _materialAffixFilterButtonLabel.text = GetMaterialAffixFilterSummaryText();
        if (_materialAffixFilterButton.targetGraphic != null)
        {
            _materialAffixFilterButton.targetGraphic.color = _materialAffixFilterEnabled.Value
                ? new Color(0.22f, 0.52f, 0.26f, 0.98f)
                : new Color(0.48f, 0.28f, 0.12f, 0.96f);
        }

        var dropdownLabel =
            $"品级≥{GetMaterialRareLevelName(GetMaterialPurchaseRareLevel())} / " +
            $"等级≥{GetMaterialItemLevelName(GetMaterialPurchaseItemLevel())} ▼";
        if (!string.Equals(_materialFilterDropdownButtonLabel.text, dropdownLabel, StringComparison.Ordinal))
        {
            _materialFilterDropdownButtonLabel.text = dropdownLabel;
        }

        SetMaterialFilterOptionsVisible(_materialFilterDropdownOpen);
        SetOverlayObjectActive(_materialAffixFilterPanelRoot, _materialAffixFilterPopupOpen);
        if (_materialAffixFilterPopupOpen)
        {
            UpdateMaterialAffixFilterPopupVisuals();
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CloseMaterialAffixFilterPopup(discardDraft: true);
            }
            else if (_materialAffixFilterInput?.isFocused == true &&
                (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            {
                TryAddMaterialAffixFilterDraftRule();
            }
        }
    }

    private static void EnsureMaterialAutoBuyControls(TradeUIController tradeUi)
    {
        if (!_materialAutoBuyEnabled.Value || _materialAutoBuyControlCreationFailed)
        {
            return;
        }

        var template = tradeUi.deltaResourceLabel ?? tradeUi.leftResourceLabel ?? tradeUi.rightResourceLabel;
        var templateRect = template?.GetComponent<RectTransform>();
        var expectedParent = template?.transform?.parent;
        if (template == null || templateRect == null || expectedParent == null)
        {
            return;
        }

        if (_materialAutoBuyButtonRoot != null &&
            _materialAutoBuyButton != null &&
            _materialAutoBuyButtonLabel != null &&
            _materialFilterDropdownButtonRoot != null &&
            _materialFilterDropdownButtonLabel != null &&
            _materialFilterDropdownPanelRoot != null &&
            _materialAffixFilterButtonRoot != null &&
            _materialAffixFilterButton != null &&
            _materialAffixFilterButtonLabel != null &&
            _materialAffixFilterPanelRoot != null &&
            _materialFilterOptionButtons.Count == 12 &&
            _materialFilterOptionLabels.Count == 12 &&
            _materialAffixFilterRuleRowRoots.Count == MaterialAffixFilterMaxRuleCount &&
            _materialAutoBuyButtonRoot.transform.parent == expectedParent &&
            _materialFilterDropdownButtonRoot.transform.parent == expectedParent &&
            _materialFilterDropdownPanelRoot.transform.parent == expectedParent &&
            _materialAffixFilterButtonRoot.transform.parent == expectedParent &&
            _materialAffixFilterPanelRoot.transform.parent == expectedParent)
        {
            return;
        }

        var buttonTemplate = FindTradeActionButtonTemplate(tradeUi);
        if (buttonTemplate == null)
        {
            return;
        }

        DestroyMaterialAutoBuyControls();
        if (_materialAutoBuyControlCreationFailed)
        {
            return;
        }

        var creationStage = "material sweep button";
        try
        {
            if (!TryCreateButtonTemplateButton(
                    MaterialAutoBuyButtonName,
                    template.transform.parent,
                    buttonTemplate,
                    templateRect.anchorMin,
                    templateRect.anchorMax,
                    templateRect.pivot,
                    templateRect.anchoredPosition + new Vector2(-215f, 675f),
                    new Vector2(250f, 42f),
                    "材料扫货",
                    out _materialAutoBuyButtonRoot,
                    out _materialAutoBuyButton,
                    out _materialAutoBuyButtonLabel) ||
                _materialAutoBuyButtonRoot == null ||
                _materialAutoBuyButton == null ||
                _materialAutoBuyButtonLabel == null)
            {
                _materialAutoBuyControlCreationFailed = true;
                DestroyMaterialAutoBuyControls();
                return;
            }

            creationStage = "material filter dropdown button";
            if (!TryCreateButtonTemplateButton(
                    MaterialFilterDropdownButtonName,
                    template.transform.parent,
                    buttonTemplate,
                    templateRect.anchorMin,
                    templateRect.anchorMax,
                    templateRect.pivot,
                    templateRect.anchoredPosition + new Vector2(65f, 675f),
                    new Vector2(300f, 42f),
                    string.Empty,
                    out _materialFilterDropdownButtonRoot,
                    out var materialFilterDropdownButton,
                    out _materialFilterDropdownButtonLabel) ||
                _materialFilterDropdownButtonRoot == null ||
                materialFilterDropdownButton == null ||
                _materialFilterDropdownButtonLabel == null)
            {
                _materialAutoBuyControlCreationFailed = true;
                DestroyMaterialAutoBuyControls();
                return;
            }

            creationStage = "material affix filter button";
            if (!TryCreateButtonTemplateButton(
                    MaterialAffixFilterButtonName,
                    template.transform.parent,
                    buttonTemplate,
                    templateRect.anchorMin,
                    templateRect.anchorMax,
                    templateRect.pivot,
                    templateRect.anchoredPosition + new Vector2(293f, 675f),
                    new Vector2(145f, 42f),
                    GetMaterialAffixFilterSummaryText(),
                    out _materialAffixFilterButtonRoot,
                    out _materialAffixFilterButton,
                    out _materialAffixFilterButtonLabel) ||
                _materialAffixFilterButtonRoot == null ||
                _materialAffixFilterButton == null ||
                _materialAffixFilterButtonLabel == null)
            {
                _materialAutoBuyControlCreationFailed = true;
                DestroyMaterialAutoBuyControls();
                return;
            }

            creationStage = "material control label formatting";
            ConfigureMaterialControlButtonLabel(_materialAutoBuyButtonLabel, 20);
            ConfigureMaterialControlButtonLabel(_materialFilterDropdownButtonLabel, 16);
            ConfigureMaterialControlButtonLabel(_materialAffixFilterButtonLabel, 16);

            creationStage = "material filter dropdown panel";
            if (!TryCreateButtonTemplateButton(
                    MaterialFilterDropdownPanelName,
                    template.transform.parent,
                    buttonTemplate,
                    templateRect.anchorMin,
                    templateRect.anchorMax,
                    templateRect.pivot,
                    templateRect.anchoredPosition + new Vector2(130f, 515f),
                    new Vector2(540f, 230f),
                    string.Empty,
                    out _materialFilterDropdownPanelRoot,
                    out var dropdownPanelButton,
                    out var dropdownPanelLabel) ||
                _materialFilterDropdownPanelRoot == null ||
                dropdownPanelButton == null ||
                dropdownPanelLabel == null)
            {
                _materialAutoBuyControlCreationFailed = true;
                DestroyMaterialAutoBuyControls();
                return;
            }

            dropdownPanelButton.interactable = false;
            if (dropdownPanelButton.targetGraphic != null)
            {
                dropdownPanelButton.targetGraphic.color = new Color(0.16f, 0.10f, 0.05f, 0.92f);
                dropdownPanelButton.targetGraphic.raycastTarget = false;
            }
            dropdownPanelLabel.text = string.Empty;
            dropdownPanelLabel.enabled = false;

            for (var level = 0; level <= 5; level++)
            {
                creationStage = $"rarity option {level}";
                if (!TryCreateMaterialFilterOptionButton(
                        buttonTemplate,
                        isRareLevel: true,
                        level))
                {
                    _materialAutoBuyControlCreationFailed = true;
                    DestroyMaterialAutoBuyControls();
                    return;
                }

                creationStage = $"item-quality option {level}";
                if (!TryCreateMaterialFilterOptionButton(
                        buttonTemplate,
                        isRareLevel: false,
                        level))
                {
                    _materialAutoBuyControlCreationFailed = true;
                    DestroyMaterialAutoBuyControls();
                    return;
                }
            }

            creationStage = "material affix filter popup";
            if (!TryCreateMaterialAffixFilterPopup(
                    template,
                    templateRect,
                    buttonTemplate))
            {
                _materialAutoBuyControlCreationFailed = true;
                DestroyMaterialAutoBuyControls();
                return;
            }

            creationStage = "option visual refresh";
            _materialFilterDropdownOpen = false;
            _materialAffixFilterPopupOpen = false;
            UpdateMaterialFilterOptionVisuals();
            SetOverlayObjectActive(_materialAutoBuyButtonRoot, false);
            SetOverlayObjectActive(_materialFilterDropdownButtonRoot, false);
            SetOverlayObjectActive(_materialFilterDropdownPanelRoot, false);
            SetOverlayObjectActive(_materialAffixFilterButtonRoot, false);
            SetOverlayObjectActive(_materialAffixFilterPanelRoot, false);
            _materialFilterOptionsVisible = false;
            LoggerInstance.LogInfo(
                "[MaterialSweep] Created the sweep button, threshold dropdown, and separate affix filter window.");
        }
        catch (Exception ex)
        {
            _materialAutoBuyControlCreationFailed = true;
            DestroyMaterialAutoBuyControls();
            LoggerInstance.LogWarning(
                $"[MaterialSweep] Could not create shop controls during {creationStage}: {ex}");
        }
    }

    private static bool TryCreateMaterialFilterOptionButton(
        Button buttonTemplate,
        bool isRareLevel,
        int level)
    {
        if (_materialFilterDropdownPanelRoot == null)
        {
            return false;
        }

        var buttonName = (isRareLevel ? MaterialRareOptionButtonPrefix : MaterialItemLevelOptionButtonPrefix) + level;
        var optionText = isRareLevel
            ? $"品级 ≥ {GetMaterialRareLevelName(level)}"
            : $"等级 ≥ {GetMaterialItemLevelName(level)}";
        var optionX = isRareLevel ? -130f : 130f;
        var optionY = 95f - (level * 38f);

        if (!TryCreateButtonTemplateButton(
                buttonName,
                _materialFilterDropdownPanelRoot.transform,
                buttonTemplate,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(optionX, optionY),
                new Vector2(250f, 34f),
                optionText,
                out var optionRoot,
                out var optionButton,
                out var optionLabel) ||
            optionRoot == null || optionButton == null || optionLabel == null)
        {
            return false;
        }

        ConfigureMaterialControlButtonLabel(optionLabel, 16);
        _materialFilterOptionButtons.Add(optionButton);
        _materialFilterOptionLabels.Add(optionLabel);
        return true;
    }

    private static bool TryCreateMaterialAffixFilterPopup(
        Text textTemplate,
        RectTransform templateRect,
        Button buttonTemplate)
    {
        var parent = textTemplate.transform.parent;
        if (parent == null ||
            !TryCreateButtonTemplateButton(
                MaterialAffixFilterPanelName,
                parent,
                buttonTemplate,
                templateRect.anchorMin,
                templateRect.anchorMax,
                templateRect.pivot,
                templateRect.anchoredPosition + new Vector2(0f, 215f),
                new Vector2(560f, 340f),
                string.Empty,
                out _materialAffixFilterPanelRoot,
                out var panelButton,
                out var panelLabel) ||
            _materialAffixFilterPanelRoot == null ||
            panelButton == null ||
            panelLabel == null)
        {
            return false;
        }

        panelButton.interactable = false;
        if (panelButton.targetGraphic != null)
        {
            panelButton.targetGraphic.color = new Color(0.16f, 0.10f, 0.05f, 0.94f);
            panelButton.targetGraphic.raycastTarget = true;
        }

        panelLabel.text = string.Empty;
        panelLabel.enabled = false;
        var panel = _materialAffixFilterPanelRoot.transform;

        if (!TryCreateMaterialAffixText(
                "CodexMaterialAffixFilterTitle",
                panel,
                textTemplate,
                new Vector2(-95f, 145f),
                new Vector2(300f, 30f),
                "材料词条筛选",
                20,
                TextAnchor.MiddleCenter,
                out _,
                out _) ||
            !TryCreateMaterialAffixPopupButton(
                MaterialAffixFilterCloseButtonName,
                panel,
                buttonTemplate,
                new Vector2(250f, 145f),
                new Vector2(32f, 30f),
                "×",
                18,
                out _,
                out _) ||
            !TryCreateMaterialAffixPopupButton(
                MaterialAffixFilterEnabledButtonName,
                panel,
                buttonTemplate,
                new Vector2(-210f, 108f),
                new Vector2(110f, 32f),
                "启用",
                15,
                out _materialAffixFilterEnabledButton,
                out _materialAffixFilterEnabledButtonLabel) ||
            !TryCreateMaterialAffixText(
                "CodexMaterialAffixFilterRelationLabel",
                panel,
                textTemplate,
                new Vector2(-125f, 108f),
                new Vector2(54f, 28f),
                "满足",
                15,
                TextAnchor.MiddleCenter,
                out _,
                out _) ||
            !TryCreateMaterialAffixPopupButton(
                MaterialAffixFilterAllButtonName,
                panel,
                buttonTemplate,
                new Vector2(-35f, 108f),
                new Vector2(118f, 32f),
                "全部（且）",
                15,
                out _materialAffixFilterAllButton,
                out _materialAffixFilterAllButtonLabel) ||
            !TryCreateMaterialAffixPopupButton(
                MaterialAffixFilterAnyButtonName,
                panel,
                buttonTemplate,
                new Vector2(95f, 108f),
                new Vector2(118f, 32f),
                "任一（或）",
                15,
                out _materialAffixFilterAnyButton,
                out _materialAffixFilterAnyButtonLabel) ||
            !TryCreateMaterialAffixPopupButton(
                MaterialAffixFilterComposerKindButtonName,
                panel,
                buttonTemplate,
                new Vector2(-220f, 66f),
                new Vector2(86f, 34f),
                "包含",
                15,
                out _materialAffixFilterComposerKindButton,
                out _materialAffixFilterComposerKindButtonLabel) ||
            !TryCreateMaterialAffixInputField(
                panel,
                textTemplate,
                new Vector2(5f, 66f),
                new Vector2(350f, 34f),
                out _materialAffixFilterInput) ||
            !TryCreateMaterialAffixPopupButton(
                MaterialAffixFilterAddButtonName,
                panel,
                buttonTemplate,
                new Vector2(225f, 66f),
                new Vector2(76f, 34f),
                "＋添加",
                15,
                out _materialAffixFilterAddButton,
                out _))
        {
            return false;
        }

        for (var index = 0; index < MaterialAffixFilterMaxRuleCount; index++)
        {
            var y = 23f - (index * 38f);
            if (!TryCreateMaterialAffixPopupButton(
                    MaterialAffixFilterRuleKindButtonPrefix + index,
                    panel,
                    buttonTemplate,
                    new Vector2(-220f, y),
                    new Vector2(86f, 32f),
                    "包含",
                    14,
                    out var kindButton,
                    out var kindLabel) ||
                kindButton == null || kindLabel == null ||
                !TryCreateMaterialAffixText(
                    $"CodexMaterialAffixFilterRuleText:{index}",
                    panel,
                    textTemplate,
                    new Vector2(5f, y),
                    new Vector2(350f, 32f),
                    string.Empty,
                    15,
                    TextAnchor.MiddleLeft,
                    out var rowRoot,
                    out var rowLabel) ||
                rowRoot == null || rowLabel == null ||
                !TryCreateMaterialAffixPopupButton(
                    MaterialAffixFilterRuleDeleteButtonPrefix + index,
                    panel,
                    buttonTemplate,
                    new Vector2(225f, y),
                    new Vector2(76f, 32f),
                    "删除",
                    14,
                    out var deleteButton,
                    out _) ||
                deleteButton == null)
            {
                return false;
            }

            _materialAffixFilterRuleRowRoots.Add(rowRoot);
            _materialAffixFilterRuleLabels.Add(rowLabel);
            _materialAffixFilterRuleKindButtons.Add(kindButton);
            _materialAffixFilterRuleKindLabels.Add(kindLabel);
            _materialAffixFilterRuleDeleteButtons.Add(deleteButton);
        }

        if (!TryCreateMaterialAffixText(
                "CodexMaterialAffixFilterEmptyLabel",
                panel,
                textTemplate,
                new Vector2(0f, -15f),
                new Vector2(390f, 28f),
                "尚未添加词条条件",
                15,
                TextAnchor.MiddleCenter,
                out _,
                out _materialAffixFilterEmptyLabel) ||
            !TryCreateMaterialAffixText(
                "CodexMaterialAffixFilterMessageLabel",
                panel,
                textTemplate,
                new Vector2(-75f, -117f),
                new Vector2(370f, 24f),
                "词条条件会与品级、等级条件同时生效",
                14,
                TextAnchor.MiddleLeft,
                out _,
                out _materialAffixFilterMessageLabel) ||
            !TryCreateMaterialAffixPopupButton(
                MaterialAffixFilterCancelButtonName,
                panel,
                buttonTemplate,
                new Vector2(95f, -146f),
                new Vector2(110f, 34f),
                "取消",
                15,
                out _,
                out _) ||
            !TryCreateMaterialAffixPopupButton(
                MaterialAffixFilterApplyButtonName,
                panel,
                buttonTemplate,
                new Vector2(215f, -146f),
                new Vector2(110f, 34f),
                "应用",
                15,
                out _,
                out _))
        {
            return false;
        }

        SetOverlayObjectActive(_materialAffixFilterPanelRoot, false);
        return true;
    }

    private static bool TryCreateMaterialAffixPopupButton(
        string name,
        Transform parent,
        Button template,
        Vector2 position,
        Vector2 size,
        string text,
        int fontSize,
        out Button? button,
        out Text? label)
    {
        var created = TryCreateButtonTemplateButton(
            name,
            parent,
            template,
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            position,
            size,
            text,
            out _,
            out button,
            out label);
        if (created && label != null)
        {
            ConfigureMaterialControlButtonLabel(label, fontSize);
        }

        return created && button != null && label != null;
    }

    private static bool TryCreateMaterialAffixText(
        string name,
        Transform parent,
        Text template,
        Vector2 position,
        Vector2 size,
        string text,
        int fontSize,
        TextAnchor alignment,
        out GameObject? root,
        out Text? label)
    {
        root = null;
        label = null;
        try
        {
            root = new GameObject(
                name,
                Il2CppType.Of<RectTransform>(),
                Il2CppType.Of<CanvasRenderer>(),
                Il2CppType.Of<Text>());
            root.transform.SetParent(parent, false);
            var rect = root.GetComponent<RectTransform>();
            label = root.GetComponent<Text>();
            if (rect == null || label == null)
            {
                UnityEngine.Object.Destroy(root);
                root = null;
                label = null;
                return false;
            }

            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;

            label.font = template.font;
            label.material = template.material;
            label.fontStyle = template.fontStyle;
            label.fontSize = fontSize;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 11;
            label.resizeTextMaxSize = fontSize;
            label.alignment = alignment;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.supportRichText = false;
            label.color = Color.white;
            label.raycastTarget = false;
            label.text = text;
            root.SetActive(true);
            return true;
        }
        catch (Exception ex)
        {
            if (root != null)
            {
                UnityEngine.Object.Destroy(root);
            }

            root = null;
            label = null;
            LoggerInstance.LogWarning($"[MaterialSweep] Could not create affix-filter text {name}: {ex.Message}");
            return false;
        }
    }

    private static bool TryCreateMaterialAffixInputField(
        Transform parent,
        Text textTemplate,
        Vector2 position,
        Vector2 size,
        out InputField? inputField)
    {
        inputField = null;
        GameObject? root = null;
        try
        {
            root = new GameObject(
                "CodexMaterialAffixFilterInput",
                Il2CppType.Of<RectTransform>(),
                Il2CppType.Of<CanvasRenderer>(),
                Il2CppType.Of<Image>(),
                Il2CppType.Of<InputField>());
            root.transform.SetParent(parent, false);
            var rect = root.GetComponent<RectTransform>();
            var background = root.GetComponent<Image>();
            inputField = root.GetComponent<InputField>();
            if (rect == null || background == null || inputField == null)
            {
                UnityEngine.Object.Destroy(root);
                inputField = null;
                return false;
            }

            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
            background.color = new Color(0.95f, 0.91f, 0.82f, 0.98f);
            background.raycastTarget = true;

            if (!TryCreateMaterialAffixText(
                    "CodexMaterialAffixFilterInputText",
                    root.transform,
                    textTemplate,
                    Vector2.zero,
                    new Vector2(size.x - 20f, size.y - 6f),
                    string.Empty,
                    16,
                    TextAnchor.MiddleLeft,
                    out _,
                    out var inputText) ||
                inputText == null ||
                !TryCreateMaterialAffixText(
                    "CodexMaterialAffixFilterInputPlaceholder",
                    root.transform,
                    textTemplate,
                    Vector2.zero,
                    new Vector2(size.x - 20f, size.y - 6f),
                    "输入词条文字…",
                    16,
                    TextAnchor.MiddleLeft,
                    out _,
                    out var placeholder) ||
                placeholder == null)
            {
                UnityEngine.Object.Destroy(root);
                inputField = null;
                return false;
            }

            inputText.color = new Color(0.12f, 0.08f, 0.04f, 1f);
            inputText.raycastTarget = false;
            placeholder.color = new Color(0.35f, 0.30f, 0.24f, 0.72f);
            placeholder.fontStyle = FontStyle.Italic;
            placeholder.raycastTarget = false;

            inputField.targetGraphic = background;
            inputField.textComponent = inputText;
            inputField.placeholder = placeholder;
            inputField.characterLimit = MaterialAffixFilterMaxTextLength;
            inputField.contentType = InputField.ContentType.Standard;
            inputField.lineType = InputField.LineType.SingleLine;
            inputField.interactable = true;
            inputField.text = string.Empty;
            root.SetActive(true);
            return true;
        }
        catch (Exception ex)
        {
            if (root != null)
            {
                UnityEngine.Object.Destroy(root);
            }

            inputField = null;
            LoggerInstance.LogWarning($"[MaterialSweep] Could not create affix-filter input: {ex.Message}");
            return false;
        }
    }

    private static void ConfigureMaterialControlButtonLabel(Text label, int fontSize)
    {
        label.fontSize = fontSize;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 12;
        label.resizeTextMaxSize = fontSize;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        label.color = Color.white;
        label.raycastTarget = false;
    }

    private static void DestroyMaterialAutoBuyControls()
    {
        var roots = new GameObject?[]
        {
            _materialAutoBuyButtonRoot,
            _materialFilterDropdownButtonRoot,
            _materialFilterDropdownPanelRoot,
            _materialAffixFilterButtonRoot,
            _materialAffixFilterPanelRoot
        };

        var destroyFailed = false;
        foreach (var root in roots)
        {
            if (root == null)
            {
                continue;
            }

            try
            {
                root.SetActive(false);
                UnityEngine.Object.Destroy(root);
            }
            catch (Exception ex)
            {
                destroyFailed = true;
                LoggerInstance.LogWarning(
                    $"[MaterialSweep] Failed to destroy UI root {root.name}; retaining references to prevent duplicate controls: {ex}");
            }
        }

        if (destroyFailed)
        {
            _materialAutoBuyControlCreationFailed = true;
            return;
        }

        _materialAutoBuyButtonRoot = null;
        _materialAutoBuyButton = null;
        _materialAutoBuyButtonLabel = null;
        _materialFilterDropdownButtonRoot = null;
        _materialFilterDropdownButtonLabel = null;
        _materialFilterDropdownPanelRoot = null;
        _materialAffixFilterButtonRoot = null;
        _materialAffixFilterButton = null;
        _materialAffixFilterButtonLabel = null;
        _materialAffixFilterPanelRoot = null;
        _materialAffixFilterEnabledButton = null;
        _materialAffixFilterEnabledButtonLabel = null;
        _materialAffixFilterAllButton = null;
        _materialAffixFilterAllButtonLabel = null;
        _materialAffixFilterAnyButton = null;
        _materialAffixFilterAnyButtonLabel = null;
        _materialAffixFilterComposerKindButton = null;
        _materialAffixFilterComposerKindButtonLabel = null;
        _materialAffixFilterAddButton = null;
        _materialAffixFilterInput = null;
        _materialAffixFilterMessageLabel = null;
        _materialAffixFilterEmptyLabel = null;
        _materialFilterOptionButtons.Clear();
        _materialFilterOptionLabels.Clear();
        _materialAffixFilterRuleRowRoots.Clear();
        _materialAffixFilterRuleLabels.Clear();
        _materialAffixFilterRuleKindButtons.Clear();
        _materialAffixFilterRuleKindLabels.Clear();
        _materialAffixFilterRuleDeleteButtons.Clear();
        _materialAffixFilterDraftRules.Clear();
        _materialFilterDropdownOpen = false;
        _materialFilterOptionsVisible = false;
        _materialAffixFilterPopupOpen = false;
    }

    private static void SetMaterialFilterOptionsVisible(bool visible)
    {
        if (_materialFilterOptionsVisible == visible)
        {
            return;
        }

        _materialFilterOptionsVisible = visible;
        SetOverlayObjectActive(_materialFilterDropdownPanelRoot, visible);
    }

    private static void UpdateMaterialFilterOptionVisuals()
    {
        var minRareLv = GetMaterialPurchaseRareLevel();
        var minItemLv = GetMaterialPurchaseItemLevel();
        for (var index = 0; index < _materialFilterOptionButtons.Count; index++)
        {
            var button = _materialFilterOptionButtons[index];
            if (button?.gameObject == null ||
                !TryParseMaterialFilterOptionButton(button.gameObject.name, out var isRareLevel, out var level))
            {
                continue;
            }

            var isSelected = level == (isRareLevel ? minRareLv : minItemLv);
            if (button.targetGraphic != null)
            {
                button.targetGraphic.color = isSelected
                    ? new Color(0.22f, 0.52f, 0.26f, 0.98f)
                    : new Color(0.48f, 0.28f, 0.12f, 0.96f);
            }

            var label = index < _materialFilterOptionLabels.Count
                ? _materialFilterOptionLabels[index]
                : null;
            if (label != null)
            {
                var baseText = isRareLevel
                    ? $"品级 ≥ {GetMaterialRareLevelName(level)}"
                    : $"等级 ≥ {GetMaterialItemLevelName(level)}";
                label.text = isSelected ? $"✓ {baseText}" : baseText;
            }
        }
    }

    private static void ToggleMaterialAffixFilterPopup()
    {
        if (!_materialAutoBuyEnabled.Value || !TryGetActiveShopTradeUi(out var tradeUi))
        {
            CloseMaterialAffixFilterPopup(discardDraft: true);
            HideMaterialAutoBuyUi();
            return;
        }

        EnsureMaterialAutoBuyControls(tradeUi);
        if (_materialAffixFilterPopupOpen)
        {
            CloseMaterialAffixFilterPopup(discardDraft: true);
            return;
        }

        _materialFilterDropdownOpen = false;
        SetMaterialFilterOptionsVisible(false);
        _materialAffixFilterDraftRules.Clear();
        _materialAffixFilterDraftRules.AddRange(
            _materialAffixFilterAppliedRules.Select(CloneMaterialAffixFilterRule));
        _materialAffixFilterDraftEnabled = _materialAffixFilterEnabled.Value;
        _materialAffixFilterDraftCombineMode = _materialAffixFilterCombineMode.Value;
        _materialAffixFilterComposerKind = MaterialAffixMatchKind.Contains;
        _materialAffixFilterDraftMessage = "词条条件会与品级、等级条件同时生效";
        if (_materialAffixFilterInput != null)
        {
            _materialAffixFilterInput.text = string.Empty;
        }

        _materialAffixFilterPopupOpen = true;
        SetOverlayObjectActive(_materialAffixFilterPanelRoot, true);
        UpdateMaterialAffixFilterPopupVisuals();
        try
        {
            _materialAffixFilterInput?.ActivateInputField();
        }
        catch
        {
        }
    }

    private static void CloseMaterialAffixFilterPopup(bool discardDraft)
    {
        _materialAffixFilterPopupOpen = false;
        SetOverlayObjectActive(_materialAffixFilterPanelRoot, false);
        try
        {
            _materialAffixFilterInput?.DeactivateInputField();
        }
        catch
        {
        }

        if (discardDraft)
        {
            _materialAffixFilterDraftRules.Clear();
            _materialAffixFilterDraftMessage = string.Empty;
        }

        if (_materialAutoBuyButton != null)
        {
            _materialAutoBuyButton.interactable = !_materialAutoBuyBusy;
        }
    }

    private static void SetMaterialAffixFilterDraftEnabled(bool enabled)
    {
        if (!_materialAffixFilterPopupOpen)
        {
            return;
        }

        _materialAffixFilterDraftEnabled = enabled;
        _materialAffixFilterDraftMessage = enabled && _materialAffixFilterDraftRules.Count == 0
            ? "启用时请至少添加一个词条条件"
            : "词条条件会与品级、等级条件同时生效";
        UpdateMaterialAffixFilterPopupVisuals();
    }

    private static void SetMaterialAffixFilterDraftCombineMode(MaterialAffixCombineMode mode)
    {
        if (!_materialAffixFilterPopupOpen)
        {
            return;
        }

        _materialAffixFilterDraftCombineMode = mode;
        UpdateMaterialAffixFilterPopupVisuals();
    }

    private static void ToggleMaterialAffixFilterComposerKind()
    {
        if (!_materialAffixFilterPopupOpen)
        {
            return;
        }

        _materialAffixFilterComposerKind = _materialAffixFilterComposerKind == MaterialAffixMatchKind.Contains
            ? MaterialAffixMatchKind.Exact
            : MaterialAffixMatchKind.Contains;
        UpdateMaterialAffixFilterPopupVisuals();
    }

    private static bool TryAddMaterialAffixFilterDraftRule()
    {
        if (!_materialAffixFilterPopupOpen || _materialAffixFilterInput == null)
        {
            return false;
        }

        var text = NormalizeMaterialAffixFilterRuleText(_materialAffixFilterInput.text);
        if (text.Length == 0)
        {
            _materialAffixFilterDraftMessage = "请输入词条文字";
            UpdateMaterialAffixFilterPopupVisuals();
            return false;
        }

        if (_materialAffixFilterDraftRules.Count >= MaterialAffixFilterMaxRuleCount)
        {
            _materialAffixFilterDraftMessage = $"最多可添加 {MaterialAffixFilterMaxRuleCount} 条";
            UpdateMaterialAffixFilterPopupVisuals();
            return false;
        }

        if (_materialAffixFilterDraftRules.Any(rule =>
                rule.Kind == _materialAffixFilterComposerKind &&
                string.Equals(rule.Text, text, StringComparison.OrdinalIgnoreCase)))
        {
            _materialAffixFilterDraftMessage = "条件已存在";
            UpdateMaterialAffixFilterPopupVisuals();
            return false;
        }

        _materialAffixFilterDraftRules.Add(new MaterialAffixFilterRule
        {
            Text = text,
            Kind = _materialAffixFilterComposerKind
        });
        _materialAffixFilterInput.text = string.Empty;
        _materialAffixFilterDraftMessage = _materialAffixFilterDraftRules.Count >= MaterialAffixFilterMaxRuleCount
            ? $"最多可添加 {MaterialAffixFilterMaxRuleCount} 条"
            : "已添加词条条件";
        UpdateMaterialAffixFilterPopupVisuals();
        try
        {
            _materialAffixFilterInput.ActivateInputField();
        }
        catch
        {
        }

        return true;
    }

    private static void ToggleMaterialAffixFilterDraftRuleKind(int index)
    {
        if (!_materialAffixFilterPopupOpen || index < 0 || index >= _materialAffixFilterDraftRules.Count)
        {
            return;
        }

        var rule = _materialAffixFilterDraftRules[index];
        rule.Kind = rule.Kind == MaterialAffixMatchKind.Contains
            ? MaterialAffixMatchKind.Exact
            : MaterialAffixMatchKind.Contains;
        _materialAffixFilterDraftMessage = "已修改匹配方式";
        UpdateMaterialAffixFilterPopupVisuals();
    }

    private static void DeleteMaterialAffixFilterDraftRule(int index)
    {
        if (!_materialAffixFilterPopupOpen || index < 0 || index >= _materialAffixFilterDraftRules.Count)
        {
            return;
        }

        _materialAffixFilterDraftRules.RemoveAt(index);
        _materialAffixFilterDraftMessage = _materialAffixFilterDraftRules.Count == 0
            ? "尚未添加词条条件"
            : "已删除词条条件";
        UpdateMaterialAffixFilterPopupVisuals();
    }

    private static void ApplyMaterialAffixFilterDraft()
    {
        if (!_materialAffixFilterPopupOpen)
        {
            return;
        }

        if (_materialAffixFilterInput != null &&
            NormalizeMaterialAffixFilterRuleText(_materialAffixFilterInput.text).Length > 0 &&
            !TryAddMaterialAffixFilterDraftRule())
        {
            return;
        }

        if (_materialAffixFilterDraftEnabled && _materialAffixFilterDraftRules.Count == 0)
        {
            _materialAffixFilterDraftMessage = "启用时请至少添加一个词条条件";
            UpdateMaterialAffixFilterPopupVisuals();
            return;
        }

        _materialAffixFilterAppliedRules.Clear();
        _materialAffixFilterAppliedRules.AddRange(
            _materialAffixFilterDraftRules.Select(CloneMaterialAffixFilterRule));
        _materialAffixFilterEnabled.Value = _materialAffixFilterDraftEnabled;
        _materialAffixFilterCombineMode.Value = _materialAffixFilterDraftCombineMode;
        PersistMaterialAffixFilterRules();

        var modeText = _materialAffixFilterCombineMode.Value == MaterialAffixCombineMode.All ? "全部" : "任一";
        var message = _materialAffixFilterEnabled.Value
            ? $"材料词条筛选已应用：{modeText}，共 {_materialAffixFilterAppliedRules.Count} 条。"
            : $"材料词条筛选已关闭，已保留 {_materialAffixFilterAppliedRules.Count} 条条件。";
        CloseMaterialAffixFilterPopup(discardDraft: true);
        PushPlayerLog(message);
        SetExternalOverlayStatusMessage(message);
        LoggerInstance.LogInfo($"[MaterialSweep] {message}");
        UpdateMaterialAutoBuyUiState();
    }

    private static void UpdateMaterialAffixFilterPopupVisuals()
    {
        if (_materialAffixFilterPanelRoot == null)
        {
            return;
        }

        if (_materialAffixFilterEnabledButtonLabel != null)
        {
            _materialAffixFilterEnabledButtonLabel.text = _materialAffixFilterDraftEnabled ? "✓ 启用" : "启用";
        }

        SetMaterialAffixButtonSelected(_materialAffixFilterEnabledButton, _materialAffixFilterDraftEnabled);
        SetMaterialAffixButtonSelected(
            _materialAffixFilterAllButton,
            _materialAffixFilterDraftCombineMode == MaterialAffixCombineMode.All);
        SetMaterialAffixButtonSelected(
            _materialAffixFilterAnyButton,
            _materialAffixFilterDraftCombineMode == MaterialAffixCombineMode.Any);

        if (_materialAffixFilterComposerKindButtonLabel != null)
        {
            _materialAffixFilterComposerKindButtonLabel.text =
                _materialAffixFilterComposerKind == MaterialAffixMatchKind.Contains ? "包含" : "完全";
        }

        if (_materialAffixFilterAddButton != null)
        {
            _materialAffixFilterAddButton.interactable =
                _materialAffixFilterDraftRules.Count < MaterialAffixFilterMaxRuleCount;
        }

        for (var index = 0; index < MaterialAffixFilterMaxRuleCount; index++)
        {
            var visible = index < _materialAffixFilterDraftRules.Count;
            if (index < _materialAffixFilterRuleRowRoots.Count)
            {
                SetOverlayObjectActive(_materialAffixFilterRuleRowRoots[index], visible);
            }

            if (index < _materialAffixFilterRuleKindButtons.Count)
            {
                SetOverlayObjectActive(_materialAffixFilterRuleKindButtons[index].gameObject, visible);
            }

            if (index < _materialAffixFilterRuleDeleteButtons.Count)
            {
                SetOverlayObjectActive(_materialAffixFilterRuleDeleteButtons[index].gameObject, visible);
            }

            if (!visible)
            {
                continue;
            }

            var rule = _materialAffixFilterDraftRules[index];
            if (index < _materialAffixFilterRuleLabels.Count)
            {
                _materialAffixFilterRuleLabels[index].text = rule.Text;
            }

            if (index < _materialAffixFilterRuleKindLabels.Count)
            {
                _materialAffixFilterRuleKindLabels[index].text =
                    rule.Kind == MaterialAffixMatchKind.Contains ? "包含" : "完全";
            }
        }

        if (_materialAffixFilterEmptyLabel != null)
        {
            _materialAffixFilterEmptyLabel.gameObject.SetActive(_materialAffixFilterDraftRules.Count == 0);
        }

        if (_materialAffixFilterMessageLabel != null)
        {
            _materialAffixFilterMessageLabel.text = string.IsNullOrWhiteSpace(_materialAffixFilterDraftMessage)
                ? "词条条件会与品级、等级条件同时生效"
                : _materialAffixFilterDraftMessage;
        }
    }

    private static void SetMaterialAffixButtonSelected(Button? button, bool selected)
    {
        if (button?.targetGraphic == null)
        {
            return;
        }

        button.targetGraphic.color = selected
            ? new Color(0.22f, 0.52f, 0.26f, 0.98f)
            : new Color(0.48f, 0.28f, 0.12f, 0.96f);
    }

    private static void ToggleMaterialFilterDropdown()
    {
        if (!_materialAutoBuyEnabled.Value || !TryGetActiveShopTradeUi(out var tradeUi))
        {
            _materialFilterDropdownOpen = false;
            HideMaterialAutoBuyUi();
            return;
        }

        EnsureMaterialAutoBuyControls(tradeUi);
        CloseMaterialAffixFilterPopup(discardDraft: true);
        _materialFilterDropdownOpen = !_materialFilterDropdownOpen;
        if (_materialFilterDropdownOpen)
        {
            UpdateMaterialFilterOptionVisuals();
        }

        SetMaterialFilterOptionsVisible(_materialFilterDropdownOpen);
    }

    private static void SetMaterialFilterLevel(bool isRareLevel, int level)
    {
        if (!_materialAutoBuyEnabled.Value)
        {
            _materialFilterDropdownOpen = false;
            HideMaterialAutoBuyUi();
            return;
        }

        var clampedLevel = ClampMaterialFilterLevel(level);
        if (isRareLevel)
        {
            _materialPurchaseMinRareLv.Value = clampedLevel;
        }
        else
        {
            _materialPurchaseMinItemLv.Value = clampedLevel;
        }

        _materialFilterDropdownOpen = false;
        UpdateMaterialFilterOptionVisuals();
        SetMaterialFilterOptionsVisible(false);
        UpdateMaterialAutoBuyUiState();

        var message =
            $"材料扫货条件：品级≥{GetMaterialRareLevelName(GetMaterialPurchaseRareLevel())}，" +
            $"等级≥{GetMaterialItemLevelName(GetMaterialPurchaseItemLevel())}。";
        PushPlayerLog(message);
        SetExternalOverlayStatusMessage(message);
        LoggerInstance.LogInfo($"[MaterialSweep] {message}");
    }

    private static void OnMaterialAutoBuyButtonClicked()
    {
        if (!_materialAutoBuyEnabled.Value)
        {
            _materialFilterDropdownOpen = false;
            HideMaterialAutoBuyUi();
            return;
        }

        if (_materialAutoBuyBusy)
        {
            return;
        }

        _materialFilterDropdownOpen = false;
        SetMaterialFilterOptionsVisible(false);
        CloseMaterialAffixFilterPopup(discardDraft: true);
        if (!TryGetActiveShopTradeUi(out var tradeUi))
        {
            PublishMaterialSweepStatus("材料扫货：当前不在商店交易界面。", warning: true);
            return;
        }

        var minRareLv = GetMaterialPurchaseRareLevel();
        var minItemLv = GetMaterialPurchaseItemLevel();
        var affixSummary = _materialAffixFilterEnabled.Value
            ? $"，词条：{(_materialAffixFilterCombineMode.Value == MaterialAffixCombineMode.All ? "全部" : "任一")}{_materialAffixFilterAppliedRules.Count}条"
            : string.Empty;
        _materialAutoBuyBusy = true;
        UpdateMaterialAutoBuyUiState();

        try
        {
            TryAddFilteredMaterialsToTradeCart(
                tradeUi,
                minRareLv,
                minItemLv,
                out var foundMaterialCount,
                out var selectedCount);

            if (foundMaterialCount <= 0)
            {
                PublishMaterialSweepStatus("材料扫货：当前商店页没有材料，请先切到材料页。", warning: true);
            }
            else if (selectedCount <= 0)
            {
                PublishMaterialSweepStatus(
                    $"材料扫货：没有满足品级≥{GetMaterialRareLevelName(minRareLv)}、等级≥{GetMaterialItemLevelName(minItemLv)}{affixSummary}的材料。",
                    warning: false);
            }
            else
            {
                PublishMaterialSweepStatus(
                    $"材料扫货已把 {selectedCount} 件材料加入交易区（品级≥{GetMaterialRareLevelName(minRareLv)}，等级≥{GetMaterialItemLevelName(minItemLv)}{affixSummary}）；请检查后手动成交。",
                    warning: false);
            }
        }
        finally
        {
            _materialAutoBuyBusy = false;
            UpdateMaterialAutoBuyUiState();
        }
    }

    private static void TryAddFilteredMaterialsToTradeCart(
        TradeUIController tradeUi,
        int minRareLv,
        int minItemLv,
        out int foundMaterialCount,
        out int selectedCount)
    {
        foundMaterialCount = 0;
        selectedCount = 0;
        if (tradeUi == null || tradeUi.tradeUIType != TradeUIType.Shop)
        {
            return;
        }

        minRareLv = ClampMaterialFilterLevel(minRareLv);
        minItemLv = ClampMaterialFilterLevel(minItemLv);

        foreach (var icon in EnumerateTradeIcons(tradeUi.rightList))
        {
            var item = icon.itemData;
            if (item == null || item.type != ItemType.Material)
            {
                continue;
            }

            foundMaterialCount++;
            if (!IsMaterialMatchingSweepFilters(item, minRareLv, minItemLv))
            {
                continue;
            }

            try
            {
                tradeUi.TradeIconClicked(icon.gameObject);
                selectedCount++;
            }
            catch (Exception ex)
            {
                LoggerInstance.LogWarning(
                    $"[MaterialSweep] Could not add {DescribeItemSummary(item)} to the trade cart: {ex.Message}");
            }
        }

        if (selectedCount > 0)
        {
            RefreshTradeUi(tradeUi);
        }

        LoggerInstance.LogInfo(
            $"[MaterialSweep] Completed: minRareLv={minRareLv}, minItemLv={minItemLv}, " +
            $"affixEnabled={_materialAffixFilterEnabled.Value}, affixMode={_materialAffixFilterCombineMode.Value}, affixRules={_materialAffixFilterAppliedRules.Count}, " +
            $"materials={foundMaterialCount}, added={selectedCount}. No transaction was confirmed automatically.");
    }

    private static bool IsMaterialMatchingSweepFilters(ItemData? item, int minRareLv, int minItemLv)
    {
        return item != null &&
            item.type == ItemType.Material &&
            item.rareLv >= ClampMaterialFilterLevel(minRareLv) &&
            item.itemLv >= ClampMaterialFilterLevel(minItemLv) &&
            IsMaterialMatchingAffixFilter(item);
    }

    private static bool IsMaterialMatchingAffixFilter(ItemData item)
    {
        if (!_materialAffixFilterEnabled.Value || _materialAffixFilterAppliedRules.Count == 0)
        {
            return true;
        }

        var affixLines = GetMaterialAffixLines(item);
        if (affixLines.Count == 0)
        {
            return false;
        }

        bool MatchesRule(MaterialAffixFilterRule rule)
        {
            return affixLines.Any(line => rule.Kind == MaterialAffixMatchKind.Exact
                ? string.Equals(line, rule.Text, StringComparison.OrdinalIgnoreCase)
                : line.IndexOf(rule.Text, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        return _materialAffixFilterCombineMode.Value == MaterialAffixCombineMode.All
            ? _materialAffixFilterAppliedRules.All(MatchesRule)
            : _materialAffixFilterAppliedRules.Any(MatchesRule);
    }

    private static List<string> GetMaterialAffixLines(ItemData item)
    {
        var lines = new List<string>();
        try
        {
            var affixText = item.materialData?.extraAddData?.GetDescribe(
                useColor: false,
                newLine: true,
                digits: 2,
                merge: false);
            if (string.IsNullOrWhiteSpace(affixText))
            {
                return lines;
            }

            foreach (var line in affixText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var normalized = line.Trim();
                if (normalized.Length > 0 &&
                    !lines.Any(existing => string.Equals(existing, normalized, StringComparison.OrdinalIgnoreCase)))
                {
                    lines.Add(normalized);
                }
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning(
                $"[MaterialSweep] Could not read affixes for {DescribeItemSummary(item)}: {ex.Message}");
        }

        return lines;
    }

    private static void PublishMaterialSweepStatus(string message, bool warning)
    {
        PushPlayerLog(message);
        SetExternalOverlayStatusMessage(message);
        if (warning)
        {
            LoggerInstance.LogWarning($"[MaterialSweep] {message}");
        }
        else
        {
            LoggerInstance.LogInfo($"[MaterialSweep] {message}");
        }
    }
}
