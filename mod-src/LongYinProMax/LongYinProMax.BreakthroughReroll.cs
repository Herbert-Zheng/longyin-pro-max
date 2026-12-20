public sealed partial class LongYinProMaxPlugin
{
    private static void BreakthroughSessionOpeningPrefix()
    {
        ResetBreakthroughRerollState("BreakThroughController.StartBreakThrough");
    }

    private static void BreakthroughConfirmationPrefix()
    {
        ResetBreakthroughRerollState("BreakThroughController.StartBreakThroughButtonClicked");
    }

    private static void BreakthroughPanelClosingPrefix()
    {
        ResetBreakthroughRerollState("BreakThroughController.UnshowBreakThroughPanel");
    }

    private static void BreakthroughChoiceOnClickPrefix()
    {
        ResetBreakthroughRerollState("BreakThroughChoiceController.OnClick");
    }

    private static void BreakthroughItemChoosePrefix()
    {
        ResetBreakthroughRerollState("BreakThroughController item selection");
    }

    private static void BreakthroughStartShowBreakChoicePostfix(BreakThroughController __instance)
    {
        try
        {
            if (!_breakthroughRerollEnabled.Value || !_breakthroughRerollHooksReady)
            {
                ResetBreakthroughRerollState("breakthrough choices generated while feature unavailable");
                return;
            }

            if (__instance == null ||
                __instance.breakThroughPanel == null ||
                !__instance.breakThroughPanel.activeInHierarchy ||
                __instance.breakThroughPos == null)
            {
                ResetBreakthroughRerollState("breakthrough choice generation completed outside a visible panel");
                return;
            }

            var visibleChoiceCount = CountBreakthroughChoices(__instance, requireActive: true);
            var totalChoiceCount = CountBreakthroughChoices(__instance, requireActive: false);
            if (visibleChoiceCount <= 0 || totalChoiceCount <= 0)
            {
                DisableBreakthroughReroll("StartShowBreakChoice completed without usable candidates");
                return;
            }

            if (visibleChoiceCount != totalChoiceCount)
            {
                DisableBreakthroughReroll(
                    $"candidate generation was incomplete: visible={visibleChoiceCount}, total={totalChoiceCount}");
                return;
            }

            if (_breakthroughRerollController != null && _breakthroughRerollController != __instance)
            {
                ResetBreakthroughRerollState("breakthrough controller changed");
            }

            if (_breakthroughRerollBusy &&
                _breakthroughRerollExpectedChoiceCount > 0 &&
                (visibleChoiceCount != _breakthroughRerollExpectedChoiceCount ||
                    totalChoiceCount != _breakthroughRerollExpectedChoiceCount))
            {
                DisableBreakthroughReroll(
                    $"candidate count changed during regeneration: expected={_breakthroughRerollExpectedChoiceCount}, actual={totalChoiceCount}");
                return;
            }

            _breakthroughRerollController = __instance;
            _breakthroughRerollExpectedChoiceCount = totalChoiceCount;
            _breakthroughRerollPendingFrame = -1;
            _breakthroughRerollPendingSessionToken = -1;
            _breakthroughRerollReady = true;
            _breakthroughRerollBusy = false;

            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo(
                    $"[BreakthroughReroll] Candidate set ready: visible={visibleChoiceCount}, total={totalChoiceCount}, session={_breakthroughRerollSessionToken}.");
            }
        }
        catch (Exception ex)
        {
            DisableBreakthroughReroll($"choice-ready postfix failed: {ex.Message}");
        }
    }

    private static void UpdateBreakthroughRerollAssist()
    {
        try
        {
            if (!_breakthroughRerollEnabled.Value)
            {
                ResetBreakthroughRerollState("feature disabled by configuration");
                return;
            }

            if (!_breakthroughRerollHooksReady)
            {
                SetOverlayObjectActive(_breakthroughRerollButtonRoot, false);
                return;
            }

            var controller = BreakThroughController.Instance;
            if (controller == null ||
                controller.breakThroughPanel == null ||
                !controller.breakThroughPanel.activeInHierarchy ||
                controller.breakThroughPos == null)
            {
                ResetBreakthroughRerollState("breakthrough panel closed or controller unavailable");
                return;
            }

            if (_breakthroughRerollPendingFrame >= 0)
            {
                if (controller != _breakthroughRerollController ||
                    _breakthroughRerollPendingSessionToken != _breakthroughRerollSessionToken)
                {
                    ResetBreakthroughRerollState("pending regeneration no longer belongs to the active session");
                    return;
                }

                if (Time.frameCount < _breakthroughRerollPendingFrame)
                {
                    SetOverlayObjectActive(_breakthroughRerollButtonRoot, false);
                    return;
                }

                _breakthroughRerollPendingFrame = -1;
                _breakthroughRerollPendingSessionToken = -1;
                controller.StartShowBreakChoice();
                if (_breakthroughRerollBusy || !_breakthroughRerollReady)
                {
                    DisableBreakthroughReroll("candidate generator returned without a completed ready postfix");
                }

                return;
            }

            var canShow = _breakthroughRerollEnabled.Value &&
                _breakthroughRerollHooksReady &&
                _breakthroughRerollReady &&
                !_breakthroughRerollBusy &&
                controller.breakThroughPanel.activeInHierarchy &&
                CountBreakthroughChoices(controller, requireActive: true) > 0;
            if (!canShow)
            {
                SetOverlayObjectActive(_breakthroughRerollButtonRoot, false);
                return;
            }

            _breakthroughRerollController = controller;
            if (!EnsureBreakthroughRerollButton(controller))
            {
                DisableBreakthroughReroll("a safe visual-only breakthrough button could not be created");
                return;
            }

            if (_breakthroughRerollButtonLabel != null)
            {
                _breakthroughRerollButtonLabel.text = "刷新突破词条";
            }

            if (_breakthroughRerollButton != null)
            {
                _breakthroughRerollButton.interactable = true;
            }

            SetOverlayObjectActive(_breakthroughRerollButtonRoot, true);
        }
        catch (Exception ex)
        {
            DisableBreakthroughReroll($"update loop failed: {ex.Message}");
        }
    }

    private static bool TryRerollBreakthroughChoices()
    {
        try
        {
            if (!_breakthroughRerollEnabled.Value)
            {
                return false;
            }

            if (!_breakthroughRerollHooksReady)
            {
                return false;
            }

            if (_breakthroughRerollBusy)
            {
                return false;
            }

            if (!_breakthroughRerollReady)
            {
                return false;
            }

            var controller = _breakthroughRerollController;
            if (controller == null ||
                controller != BreakThroughController.Instance ||
                controller.breakThroughPanel == null ||
                !controller.breakThroughPanel.activeInHierarchy ||
                controller.breakThroughPos == null)
            {
                ResetBreakthroughRerollState("button click did not belong to the active breakthrough panel");
                return false;
            }

            var choiceCount = CountBreakthroughChoices(controller, requireActive: false);
            if (choiceCount <= 0 || CountBreakthroughChoices(controller, requireActive: true) <= 0)
            {
                ResetBreakthroughRerollState("button click found no visible breakthrough candidates");
                return false;
            }

            _breakthroughRerollBusy = true;
            if (_breakthroughRerollButton != null)
            {
                _breakthroughRerollButton.interactable = false;
            }

            _breakthroughRerollReady = false;
            _breakthroughRerollExpectedChoiceCount = choiceCount;
            var clearedChoiceCount = ClearBreakthroughChoicesImmediately(controller);
            if (clearedChoiceCount != choiceCount)
            {
                DisableBreakthroughReroll(
                    $"candidate cleanup was incomplete: expected={choiceCount}, cleared={clearedChoiceCount}");
                return false;
            }

            SetOverlayObjectActive(_breakthroughRerollButtonRoot, false);
            _breakthroughRerollPendingSessionToken = _breakthroughRerollSessionToken;
            _breakthroughRerollPendingFrame = Time.frameCount + 1;
            LoggerInstance.LogInfo(
                $"[BreakthroughReroll] Retired {clearedChoiceCount} candidates; regeneration scheduled for frame {_breakthroughRerollPendingFrame}.");
            return true;
        }
        catch (Exception ex)
        {
            DisableBreakthroughReroll($"button action failed: {ex.Message}");
            return false;
        }
    }

    private static int ClearBreakthroughChoicesImmediately(BreakThroughController controller)
    {
        if (controller.breakThroughPos == null)
        {
            return 0;
        }

        var choices = controller.breakThroughPos.GetComponentsInChildren<BreakThroughChoiceController>(includeInactive: true);
        if (choices == null || choices.Length == 0)
        {
            return 0;
        }

        var clearedCount = 0;
        foreach (var choice in choices)
        {
            if (choice?.gameObject == null)
            {
                continue;
            }

            choice.gameObject.SetActive(false);
            choice.transform.SetParent(null, false);
            UnityEngine.Object.Destroy(choice.gameObject);
            clearedCount++;
        }

        return clearedCount;
    }

    private static int CountBreakthroughChoices(BreakThroughController controller, bool requireActive)
    {
        if (controller?.breakThroughPos == null)
        {
            return 0;
        }

        var choices = controller.breakThroughPos.GetComponentsInChildren<BreakThroughChoiceController>(includeInactive: true);
        if (choices == null)
        {
            return 0;
        }

        var count = 0;
        foreach (var choice in choices)
        {
            if (choice?.gameObject == null || (requireActive && !choice.gameObject.activeInHierarchy))
            {
                continue;
            }

            count++;
        }

        return count;
    }

    private static bool EnsureBreakthroughRerollButton(BreakThroughController controller)
    {
        if (_breakthroughRerollButtonRoot != null &&
            _breakthroughRerollButton != null &&
            _breakthroughRerollButtonLabel != null &&
            _breakthroughRerollButtonRoot.transform.parent == controller.breakThroughPanel.transform)
        {
            return true;
        }

        DestroyBreakthroughRerollButton();
        var buttonTemplate = FindUiButtonTemplate(controller.breakThroughPanel);
        var labelTemplate = FindUiTextTemplate(controller.breakThroughPanel);
        if (labelTemplate == null)
        {
            return false;
        }

        var created = TryCreateSafeStyledButton(
            BreakthroughRerollButtonName,
            controller.breakThroughPanel.transform,
            buttonTemplate,
            labelTemplate,
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, -330f),
            new Vector2(220f, 52f),
            "刷新突破词条",
            out _breakthroughRerollButtonRoot,
            out _breakthroughRerollButton,
            out _breakthroughRerollButtonLabel);
        if (created)
        {
            LoggerInstance.LogInfo(
                "[BreakthroughReroll] Safe visual-only button created on the breakthrough panel.");
        }

        return created;
    }

    private static void ResetBreakthroughRerollState(string source)
    {
        var hadActiveSession = _breakthroughRerollController != null ||
            _breakthroughRerollReady ||
            _breakthroughRerollBusy ||
            _breakthroughRerollPendingFrame >= 0 ||
            _breakthroughRerollButtonRoot != null;

        _breakthroughRerollReady = false;
        _breakthroughRerollBusy = false;
        _breakthroughRerollPendingFrame = -1;
        _breakthroughRerollPendingSessionToken = -1;
        _breakthroughRerollExpectedChoiceCount = 0;
        _breakthroughRerollController = null;
        if (hadActiveSession)
        {
            unchecked
            {
                _breakthroughRerollSessionToken++;
            }
        }

        if (_breakthroughRerollButtonRoot != null)
        {
            _breakthroughRerollButtonRoot.SetActive(false);
            UnityEngine.Object.Destroy(_breakthroughRerollButtonRoot);
        }

        _breakthroughRerollButtonRoot = null;
        _breakthroughRerollButton = null;
        _breakthroughRerollButtonLabel = null;

        if (hadActiveSession && _traceMode != null && _traceMode.Value)
        {
            LoggerInstance.LogInfo($"[BreakthroughReroll] Session reset from {source}.");
        }
    }

    private static void DestroyBreakthroughRerollButton()
    {
        if (_breakthroughRerollButtonRoot != null)
        {
            _breakthroughRerollButtonRoot.SetActive(false);
            UnityEngine.Object.Destroy(_breakthroughRerollButtonRoot);
        }

        _breakthroughRerollButtonRoot = null;
        _breakthroughRerollButton = null;
        _breakthroughRerollButtonLabel = null;
    }

    private static void DisableBreakthroughReroll(string reason)
    {
        _breakthroughRerollHooksReady = false;
        ResetBreakthroughRerollState("safe degraded mode");
        LoggerInstance.LogWarning($"[Compatibility] Breakthrough reroll DISABLED safely: {reason}.");
    }
}
