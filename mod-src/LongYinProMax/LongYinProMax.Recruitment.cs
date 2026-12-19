public sealed partial class LongYinProMaxPlugin
{
    private static void FinishRecruitHeroPrefix(string __0)
    {
        _yellowCraneFinishRecruitFrame = -1;
        if (!_yellowCraneCandidateRefreshEnabled.Value ||
            string.IsNullOrWhiteSpace(__0) ||
            !TryParseRecruitFinishContext(__0, out var recruitType, out var recruitLevel))
        {
            return;
        }

        _yellowCraneFinishRecruitFrame = Time.frameCount;
        _yellowCraneFinishRecruitType = recruitType;
        _yellowCraneFinishRecruitLevel = recruitLevel;
    }

    private static bool TryParseRecruitFinishContext(
        string param,
        out RecruitUIType recruitType,
        out float recruitLevel)
    {
        recruitType = RecruitUIType.Normal;
        recruitLevel = 0f;
        var separator = param.IndexOf('-');
        if (separator <= 0 || separator >= param.Length - 1)
        {
            return false;
        }

        var typeText = param.Substring(0, separator).Trim();
        var levelText = param.Substring(separator + 1).Trim();
        return Enum.TryParse(typeText, ignoreCase: true, out recruitType) &&
            float.TryParse(levelText, out recruitLevel);
    }

    private static void RecruitUIControllerShowRecruitUIPostfix(
        RecruitUIController __instance,
        RecruitUIType __0,
        int __1,
        float __2)
    {
        if (__instance == null ||
            !_yellowCraneCandidateRefreshEnabled.Value ||
            !_yellowCraneCandidateRefreshHooksReady)
        {
            return;
        }

        var isOriginalYellowCraneOpen =
            _yellowCraneFinishRecruitFrame == Time.frameCount &&
            _yellowCraneFinishRecruitType == __0;
        if (!_yellowCraneCandidateRefreshReopening && !isOriginalYellowCraneOpen)
        {
            return;
        }

        _yellowCraneFinishRecruitFrame = -1;
        _yellowCraneCandidateRefreshController = __instance;
        _yellowCraneCandidateRefreshType = __0;
        _yellowCraneCandidateRefreshHeroCount = Math.Max(1, __1);
        _yellowCraneCandidateRefreshLevel = __2;
        _yellowCraneCandidateGenerationStartFrame = Time.frameCount;
        _yellowCraneCandidateRefreshSessionActive = true;
        _yellowCraneCandidateRefreshReady = false;
        _yellowCraneCandidateRefreshBusy = true;
        _yellowCraneCandidateRefreshCreationFailed = false;
        SetOverlayObjectActive(_yellowCraneCandidateRefreshButtonRoot, false);

        LoggerInstance.LogInfo(
            $"[YellowCraneTower] Candidate session opened: type={__0}, count={__1}, level={__2:0.###}, " +
            $"source={(isOriginalYellowCraneOpen ? "FinishRecruitHero" : "refresh reopen")}.");
    }

    private static void RecruitUIControllerHideRecruitUIPostfix(RecruitUIController __instance)
    {
        if (_yellowCraneCandidateRefreshReopening)
        {
            return;
        }

        ResetYellowCraneCandidateRefreshState("RecruitUIController.HideRecruitUI");
    }

    private static void UpdateYellowCraneCandidateRefreshAssist()
    {
        if (!_yellowCraneCandidateRefreshEnabled.Value ||
            !_yellowCraneCandidateRefreshHooksReady ||
            !_yellowCraneCandidateRefreshSessionActive)
        {
            SetOverlayObjectActive(_yellowCraneCandidateRefreshButtonRoot, false);
            return;
        }

        var controller = _yellowCraneCandidateRefreshController;
        var panel = controller?.recruitUIPanel;
        if (controller == null || panel == null || !panel.activeInHierarchy)
        {
            ResetYellowCraneCandidateRefreshState("recruit panel closed or controller unavailable");
            return;
        }

        var candidateCount = GetYellowCraneCandidateHeroes(controller, activeOnly: true).Count;
        if (_yellowCraneCandidateRefreshBusy)
        {
            if (Time.frameCount <= _yellowCraneCandidateGenerationStartFrame ||
                candidateCount != _yellowCraneCandidateRefreshHeroCount)
            {
                SetOverlayObjectActive(_yellowCraneCandidateRefreshButtonRoot, false);
                return;
            }

            _yellowCraneCandidateRefreshBusy = false;
            _yellowCraneCandidateRefreshReady = true;
            LoggerInstance.LogInfo(
                $"[YellowCraneTower] Candidate generation ready: {candidateCount}/{_yellowCraneCandidateRefreshHeroCount}.");
        }

        if (_yellowCraneCandidateRefreshReady &&
            !_yellowCraneCandidateRefreshBusy &&
            Input.GetKeyDown(_yellowCraneCandidateRefreshHotkey.Value))
        {
            TryRefreshYellowCraneCandidates();
            return;
        }

        EnsureYellowCraneCandidateRefreshButton(controller);
        if (_yellowCraneCandidateRefreshButtonRoot != null)
        {
            SetOverlayObjectActive(_yellowCraneCandidateRefreshButtonRoot, _yellowCraneCandidateRefreshReady);
        }
    }

    private static void EnsureYellowCraneCandidateRefreshButton(RecruitUIController controller)
    {
        if (!_yellowCraneCandidateRefreshReady ||
            _yellowCraneCandidateRefreshCreationFailed ||
            !TryResolveYellowCraneCandidateRefreshButtonLayout(
                controller,
                out var expectedParent,
                out var template,
                out var buttonPosition) ||
            expectedParent == null ||
            template == null)
        {
            return;
        }

        if (_yellowCraneCandidateRefreshButtonRoot != null &&
            _yellowCraneCandidateRefreshButton != null &&
            _yellowCraneCandidateRefreshButtonLabel != null &&
            _yellowCraneCandidateRefreshButtonHost == expectedParent &&
            _yellowCraneCandidateRefreshButtonRoot.transform.parent == expectedParent)
        {
            _yellowCraneCandidateRefreshButton.interactable = !_yellowCraneCandidateRefreshBusy;
            _yellowCraneCandidateRefreshButtonLabel.text = _yellowCraneCandidateRefreshBusy ? "刷新中…" : "刷新候选人";
            return;
        }

        DestroyYellowCraneCandidateRefreshButton();
        if (!TryCreateButtonTemplateButton(
                YellowCraneCandidateRefreshButtonName,
                expectedParent,
                template,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                buttonPosition,
                new Vector2(170f, 42f),
                "刷新候选人",
                out _yellowCraneCandidateRefreshButtonRoot,
                out _yellowCraneCandidateRefreshButton,
                out _yellowCraneCandidateRefreshButtonLabel) ||
            _yellowCraneCandidateRefreshButtonRoot == null ||
            _yellowCraneCandidateRefreshButton == null ||
            _yellowCraneCandidateRefreshButtonLabel == null)
        {
            _yellowCraneCandidateRefreshCreationFailed = true;
            DestroyYellowCraneCandidateRefreshButton();
            LoggerInstance.LogWarning("[YellowCraneTower] Could not create the candidate refresh button.");
            return;
        }

        _yellowCraneCandidateRefreshButtonHost = expectedParent;
        ConfigureMaterialControlButtonLabel(_yellowCraneCandidateRefreshButtonLabel, 18);
        _yellowCraneCandidateRefreshButton.interactable = !_yellowCraneCandidateRefreshBusy;
        LoggerInstance.LogInfo("[YellowCraneTower] Candidate refresh button created between the candidate list and confirmation row.");
    }

    private static bool TryResolveYellowCraneCandidateRefreshButtonLayout(
        RecruitUIController controller,
        out Transform? expectedParent,
        out Button? template,
        out Vector2 buttonAnchoredPosition)
    {
        expectedParent = null;
        template = null;
        buttonAnchoredPosition = default;

        try
        {
            var sureButtonObject = controller.sureButton;
            template = sureButtonObject?.GetComponent<Button>() ??
                sureButtonObject?.GetComponentInChildren<Button>(includeInactive: true) ??
                (controller.recruitUIPanel == null ? null : FindUiButtonTemplate(controller.recruitUIPanel));
            var templateRect = template?.GetComponent<RectTransform>();
            var parentRect = templateRect?.parent?.GetComponent<RectTransform>();
            if (sureButtonObject == null || template == null || templateRect == null || parentRect == null)
            {
                return false;
            }

            expectedParent = parentRect.transform;
            var fallbackPosition = templateRect.anchoredPosition + new Vector2(0f, 58f);
            var toggleGroupRect = controller.recruitUIPanel?.transform.Find("ToggleGroup")?.GetComponent<RectTransform>();
            var cancelRect = controller.cancelButton?.GetComponent<RectTransform>();
            var canvas = parentRect.GetComponentInParent<Canvas>();
            var camera = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : canvas.worldCamera;
            if (toggleGroupRect == null ||
                !toggleGroupRect.gameObject.activeInHierarchy ||
                !TryGetAuctionPreviewScreenRect(toggleGroupRect, camera, out var candidateBounds) ||
                !TryGetAuctionPreviewScreenRect(templateRect, camera, out var sureBounds))
            {
                buttonAnchoredPosition = fallbackPosition;
                return true;
            }

            var controlsTop = sureBounds.yMax;
            if (cancelRect != null && TryGetAuctionPreviewScreenRect(cancelRect, camera, out var cancelBounds))
            {
                controlsTop = Math.Max(controlsTop, cancelBounds.yMax);
            }

            var targetY = candidateBounds.yMin > controlsTop + 8f
                ? (candidateBounds.yMin + controlsTop) * 0.5f
                : controlsTop + 30f;
            var targetScreenPoint = new Vector2(candidateBounds.center.x, targetY);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    parentRect,
                    targetScreenPoint,
                    camera,
                    out var targetLocalPoint))
            {
                buttonAnchoredPosition = fallbackPosition;
                return true;
            }

            var anchorReferenceLocalPoint = new Vector2(
                (0.5f - parentRect.pivot.x) * parentRect.rect.width,
                (0.5f - parentRect.pivot.y) * parentRect.rect.height);
            buttonAnchoredPosition = targetLocalPoint - anchorReferenceLocalPoint;
            return true;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning(
                $"[YellowCraneTower] Candidate refresh layout lookup failed: {DescribeCompatibilityException(ex)}");
            return false;
        }
    }

    private static bool TryRefreshYellowCraneCandidates()
    {
        var controller = _yellowCraneCandidateRefreshController;
        if (!_yellowCraneCandidateRefreshHooksReady ||
            !_yellowCraneCandidateRefreshEnabled.Value ||
            !_yellowCraneCandidateRefreshSessionActive ||
            !_yellowCraneCandidateRefreshReady ||
            _yellowCraneCandidateRefreshBusy ||
            controller == null ||
            controller.recruitUIPanel == null ||
            !controller.recruitUIPanel.activeInHierarchy)
        {
            return false;
        }

        var worldData = GameController.Instance?.worldData;
        if (worldData == null)
        {
            PushPlayerLog("候选人刷新失败：当前存档尚未就绪");
            return false;
        }

        var oldCandidates = GetYellowCraneCandidateHeroes(controller, activeOnly: false);
        var recruitType = _yellowCraneCandidateRefreshType;
        var heroCount = _yellowCraneCandidateRefreshHeroCount;
        var recruitLevel = _yellowCraneCandidateRefreshLevel;
        _yellowCraneCandidateRefreshBusy = true;
        _yellowCraneCandidateRefreshReady = false;
        SetOverlayObjectActive(_yellowCraneCandidateRefreshButtonRoot, false);
        _yellowCraneCandidateRefreshReopening = true;

        try
        {
            DeactivateYellowCraneCandidateIcons(controller);
            foreach (var hero in oldCandidates)
            {
                if (hero != null && hero.isTempHero)
                {
                    worldData.RemoveTempHero(hero);
                }
            }

            controller.HideRecruitUI();
            controller.ShowRecruitUI(recruitType, heroCount, recruitLevel);
            if (controller.recruitUIPanel == null || !controller.recruitUIPanel.activeInHierarchy)
            {
                throw new InvalidOperationException("the candidate panel did not reopen");
            }

            PushPlayerLog("黄鹤楼候选人已刷新");
            LoggerInstance.LogInfo(
                $"[YellowCraneTower] Refreshed candidates: removedTemp={oldCandidates.Count}, " +
                $"type={recruitType}, count={heroCount}, level={recruitLevel:0.###}.");
            return true;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning(
                $"[YellowCraneTower] Candidate refresh failed: {DescribeCompatibilityException(ex)}");
            try
            {
                controller.HideRecruitUI();
                controller.ShowRecruitUI(recruitType, heroCount, recruitLevel);
                PushPlayerLog("候选人刷新异常，已重新生成候选列表");
                LoggerInstance.LogInfo("[YellowCraneTower] Candidate panel recovered with the original session arguments.");
            }
            catch (Exception recoveryEx)
            {
                PushPlayerLog("候选人刷新失败，请关闭窗口后重试");
                LoggerInstance.LogWarning(
                    $"[YellowCraneTower] Candidate panel recovery failed: {DescribeCompatibilityException(recoveryEx)}");
                ResetYellowCraneCandidateRefreshState("refresh and recovery failed");
            }
            return false;
        }
        finally
        {
            _yellowCraneCandidateRefreshReopening = false;
        }
    }

    private static List<HeroData> GetYellowCraneCandidateHeroes(
        RecruitUIController controller,
        bool activeOnly)
    {
        var heroes = new List<HeroData>();
        try
        {
            var toggleGroup = controller.recruitUIPanel?.transform.Find("ToggleGroup");
            if (toggleGroup == null)
            {
                return heroes;
            }

            foreach (var icon in toggleGroup.gameObject.GetComponentsInChildren<HeroIconController>(includeInactive: true))
            {
                if (icon == null || icon.gameObject == null)
                {
                    continue;
                }

                var hero = icon.heroData;
                if (hero == null || (activeOnly && !icon.gameObject.activeInHierarchy))
                {
                    continue;
                }

                if (!heroes.Any(candidate => ReferenceEquals(candidate, hero)))
                {
                    heroes.Add(hero);
                }
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning(
                $"[YellowCraneTower] Candidate lookup failed: {DescribeCompatibilityException(ex)}");
        }

        return heroes;
    }

    private static void DeactivateYellowCraneCandidateIcons(RecruitUIController controller)
    {
        try
        {
            var toggleGroup = controller.recruitUIPanel?.transform.Find("ToggleGroup");
            if (toggleGroup == null)
            {
                return;
            }

            foreach (var icon in toggleGroup.gameObject.GetComponentsInChildren<HeroIconController>(includeInactive: true))
            {
                if (icon?.gameObject != null)
                {
                    icon.gameObject.SetActive(false);
                }
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning(
                $"[YellowCraneTower] Could not hide discarded candidate icons before rebuild: {DescribeCompatibilityException(ex)}");
        }
    }

    private static void ResetYellowCraneCandidateRefreshState(string source)
    {
        _yellowCraneFinishRecruitFrame = -1;
        _yellowCraneCandidateRefreshController = null;
        _yellowCraneCandidateRefreshSessionActive = false;
        _yellowCraneCandidateRefreshReady = false;
        _yellowCraneCandidateRefreshBusy = false;
        _yellowCraneCandidateRefreshReopening = false;
        _yellowCraneCandidateRefreshCreationFailed = false;
        _yellowCraneCandidateRefreshHeroCount = 0;
        _yellowCraneCandidateRefreshLevel = 0f;
        _yellowCraneCandidateGenerationStartFrame = -1;
        DestroyYellowCraneCandidateRefreshButton();

        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo($"[YellowCraneTower] Candidate refresh state reset from {source}.");
        }
    }

    private static void DestroyYellowCraneCandidateRefreshButton()
    {
        if (_yellowCraneCandidateRefreshButtonRoot != null)
        {
            try
            {
                _yellowCraneCandidateRefreshButtonRoot.SetActive(false);
                UnityEngine.Object.Destroy(_yellowCraneCandidateRefreshButtonRoot);
            }
            catch (Exception ex)
            {
                LoggerInstance.LogWarning(
                    $"[YellowCraneTower] Could not destroy stale candidate refresh button: {ex.Message}");
            }
        }

        _yellowCraneCandidateRefreshButtonRoot = null;
        _yellowCraneCandidateRefreshButton = null;
        _yellowCraneCandidateRefreshButtonLabel = null;
        _yellowCraneCandidateRefreshButtonHost = null;
    }
}
