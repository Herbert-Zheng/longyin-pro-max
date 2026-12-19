public sealed partial class LongYinProMaxPlugin
{
    private static void AddSkillBookExpPrefix(HeroData __instance, ref float num)
    {
        if (_applyingDailySkillInsightExp)
        {
            return;
        }

        var multiplier = Mathf.Max(1, _bookExpMultiplier.Value);
        if (multiplier <= 1 || num <= 0f)
        {
            return;
        }

        var player = TryGetPlayerHero();
        if (player == null || __instance != player)
        {
            return;
        }

        num *= multiplier;
    }

    private static void RealStartStudySkillPrefix()
    {
        BeginStudyTaskScaling("RealStartStudySkill");
    }

    private static void ReadBookTaskStartPrefix()
    {
        ArmReadBookCountdownOverride("RealStartReadBook");
    }

    private static bool BookWriterSureButtonPrefix(
        MethodBase __originalMethod,
        object[] __args,
        out BookWriterSureButtonState __state)
    {
        var writerUI = SafeGetBookWriterUI();
        var writerList = writerUI?.targetBookWriterList;
        var count = TryGetCollectionCount(writerList);
        var activeWriter = writerUI != null && writerList != null && count > 0
            ? ResolveActiveBookWriterData(writerUI, writerList, count)
            : null;
        __state = new BookWriterSureButtonState
        {
            Writer = activeWriter,
            Plan = FindContinuousBookCombinePlan(activeWriter),
            WasWorking = activeWriter?.workStarted ?? false
        };

        ArmBookWriterTaskScaling("BookWriterUIController.SureButtonClicked");
        if (!_continuousBookCombineStarting && !__state.WasWorking)
        {
            CaptureContinuousBookCombinePlan();
        }

        if (_traceMode.Value)
        {
            var resultItem = TryGetBookWriterResultItem(activeWriter);
            var sourceHero = TryResolveBookWriterHero(activeWriter);
            LoggerInstance.LogInfo(
                $"[BookWriterTrace] SureButtonClicked activeWriter={SafeFormatValue(activeWriter != null)} writer={TryGetHeroName(sourceHero)} result={DescribeItemSummary(resultItem)} totalDays={SafeFormatValue(activeWriter?.GetTotalTimeCost())}");
        }

        return true;
    }

    private static void BookWriterSureButtonPostfix(BookWriterSureButtonState __state)
    {
        if (__state.Writer != null &&
            __state.WasWorking &&
            __state.Plan != null &&
            !__state.Writer.workStarted)
        {
            StopContinuousBookCombinePlan(
                __state.Plan,
                "player cancelled native task",
                "【持续合成】：已取消并重置当前编纂槽。");
            return;
        }

        RefreshContinuousBookCombineLabel();
    }

    private static Text? FindBookWriterTitleText(GameObject root)
    {
        if (root == null)
        {
            return null;
        }

        Text? inactiveMatch = null;
        var texts = root.GetComponentsInChildren<Text>(true);
        for (var index = 0; index < texts.Length; index++)
        {
            var candidate = texts[index];
            if (candidate == null)
            {
                continue;
            }

            var normalized = new string((candidate.text ?? string.Empty)
                .Where(character => !char.IsWhiteSpace(character))
                .ToArray());
            if (!normalized.Contains("编纂秘籍", StringComparison.Ordinal))
            {
                continue;
            }

            if (candidate.gameObject.activeInHierarchy)
            {
                return candidate;
            }

            inactiveMatch ??= candidate;
        }

        return inactiveMatch;
    }

    private static void TryUpdateContinuousBookCombineUi()
    {
        var writerUI = SafeGetBookWriterUI();
        if (writerUI?.bookWriterUI == null || !writerUI.bookWriterUI.activeInHierarchy)
        {
            if (_continuousBookCombineButtonRoot != null)
            {
                _continuousBookCombineButtonRoot.SetActive(false);
            }
            return;
        }

        var writerList = writerUI.targetBookWriterList;
        var count = TryGetCollectionCount(writerList);
        var activeIndex = ResolveActiveBookWriterIndex(writerUI, writerList, count);
        var activeWriter = activeIndex >= 0 ? TryGetIndexedValue(writerList, activeIndex) as BookWriterData : null;
        if (activeWriter == null || activeWriter.bookWriterType != BookWriterType.Combine)
        {
            if (_continuousBookCombineButtonRoot != null)
            {
                _continuousBookCombineButtonRoot.SetActive(false);
            }
            return;
        }

        var titleText = FindBookWriterTitleText(writerUI.bookWriterUI);
        var titleRect = titleText?.GetComponent<RectTransform>();
        var hostRect = writerUI.bookWriterUI.GetComponent<RectTransform>();
        if (titleText == null || titleRect == null || hostRect == null)
        {
            if (_continuousBookCombineButtonRoot != null)
            {
                _continuousBookCombineButtonRoot.SetActive(false);
            }
            return;
        }

        var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(hostRect, titleRect);
        var titleScale = Mathf.Abs(titleRect.lossyScale.y / hostRect.lossyScale.y);
        var renderedTitleHeight = Mathf.Max(bounds.size.y, titleText.preferredHeight * titleScale);
        var buttonPosition = new Vector2(bounds.center.x, bounds.min.y - renderedTitleHeight - 8f);
        var buttonSize = new Vector2(150f, 36f);

        if (_continuousBookCombineButtonRoot == null ||
            _continuousBookCombineButton == null ||
            _continuousBookCombineButtonLabel == null ||
            _continuousBookCombineButtonRoot.transform.parent != hostRect)
        {
            DestroyContinuousBookCombineButton();
            if (!TryCreateSafeStyledButton(
                     ContinuousBookCombineButtonName,
                     hostRect,
                     null,
                     titleText,
                     new Vector2(0.5f, 0.5f),
                     new Vector2(0.5f, 0.5f),
                     new Vector2(0.5f, 1f),
                     buttonPosition,
                     new Vector2(150f, 36f),
                     "☐ 持续合成",
                     out _continuousBookCombineButtonRoot,
                    out _continuousBookCombineButton,
                    out _continuousBookCombineButtonLabel))
            {
                return;
            }

            LoggerInstance.LogInfo(
                "[BookWriter] Compact continuous combine option created below the 编纂秘籍 title.");
        }
        else
        {
            var buttonRect = _continuousBookCombineButtonRoot.GetComponent<RectTransform>();
            if (buttonRect != null)
            {
                buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
                buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
                buttonRect.pivot = new Vector2(0.5f, 1f);
                buttonRect.anchoredPosition = buttonPosition;
                buttonRect.sizeDelta = buttonSize;
            }
        }

        _continuousBookCombineButtonRoot.SetActive(true);
        RefreshContinuousBookCombineLabel();
    }

    private static void DestroyContinuousBookCombineButton()
    {
        if (_continuousBookCombineButtonRoot != null)
        {
            UnityEngine.Object.Destroy(_continuousBookCombineButtonRoot);
        }

        _continuousBookCombineButtonRoot = null;
        _continuousBookCombineButton = null;
        _continuousBookCombineButtonLabel = null;
    }

    private static void RefreshContinuousBookCombineLabel()
    {
        if (_continuousBookCombineButtonLabel != null)
        {
            var hasActivePlan = false;
            if (_continuousBookCombineEnabled.Value)
            {
                try
                {
                    var writerUI = SafeGetBookWriterUI();
                    var writerList = writerUI?.targetBookWriterList;
                    var count = TryGetCollectionCount(writerList);
                    var activeWriter = writerUI == null || writerList == null || count <= 0
                        ? null
                        : ResolveActiveBookWriterData(writerUI, writerList, count);
                    hasActivePlan = FindContinuousBookCombinePlan(activeWriter) != null;
                }
                catch
                {
                }
            }

            _continuousBookCombineButtonLabel.text = !_continuousBookCombineEnabled.Value
                ? "☐ 持续合成"
                : hasActivePlan
                    ? "☑ 持续合成"
                    : "☑ 持续待选";
        }
    }

    private static void ToggleContinuousBookCombine()
    {
        _continuousBookCombineEnabled.Value = !_continuousBookCombineEnabled.Value;
        RefreshContinuousBookCombineLabel();

        var writerUI = SafeGetBookWriterUI();
        var writerList = writerUI?.targetBookWriterList;
        var count = TryGetCollectionCount(writerList);
        var activeIndex = writerUI == null ? -1 : ResolveActiveBookWriterIndex(writerUI, writerList, count);
        var activeWriter = activeIndex >= 0 ? TryGetIndexedValue(writerList, activeIndex) as BookWriterData : null;
        if (_continuousBookCombineEnabled.Value)
        {
            CaptureContinuousBookCombinePlan();
            PushPlayerLog("【持续合成】：已开启；仅在后续费用不高于本次正常费用时继续。");
        }
        else
        {
            RemoveContinuousBookCombinePlan(activeWriter, "toggle-off");
            PushPlayerLog("【持续合成】：已关闭。");
        }
    }

    private static void CaptureContinuousBookCombinePlan()
    {
        var writerUI = SafeGetBookWriterUI();
        var writerList = writerUI?.targetBookWriterList;
        var targetForce = writerUI?.targetForce;
        var count = TryGetCollectionCount(writerList);
        var writerIndex = writerUI == null ? -1 : ResolveActiveBookWriterIndex(writerUI, writerList, count);
        var writer = writerIndex >= 0 ? TryGetIndexedValue(writerList, writerIndex) as BookWriterData : null;
        if (writer == null || writerList == null || targetForce == null)
        {
            return;
        }

        if (!_continuousBookCombineEnabled.Value || writer.bookWriterType != BookWriterType.Combine)
        {
            RemoveContinuousBookCombinePlan(writer, "non-combine-start");
            return;
        }

        var targetSkillId = writer.targetSkillData?.skillID ?? writer.targetBookData?.bookData?.skillID ?? 0;
        if (targetSkillId <= 0 || writer.targetBookData == null || writer.combineBookData == null)
        {
            return;
        }

        var baselineMoneyCost = Math.Max(0, writer.GetMoneyCost());
        var existing = FindContinuousBookCombinePlan(writer);
        if (existing == null)
        {
            ContinuousBookCombinePlans.Add(new ContinuousBookCombinePlan
            {
                Writer = writer,
                TargetForce = targetForce,
                WriterList = writerList,
                WriterIndex = writerIndex,
                WriterHeroId = writer.bookWriterHeroID,
                TargetSkillId = targetSkillId,
                BaselineMoneyCost = baselineMoneyCost
            });
        }
        else
        {
            existing.WriterHeroId = writer.bookWriterHeroID;
            existing.TargetSkillId = targetSkillId;
            existing.BaselineMoneyCost = baselineMoneyCost;
            existing.Pending = false;
        }

        LoggerInstance.LogInfo(
            $"[BookWriter] Continuous combine armed: writer={writerIndex}, skill={targetSkillId}, normalCost={baselineMoneyCost}.");
        RefreshContinuousBookCombineLabel();
    }

    private static ContinuousBookCombinePlan? FindContinuousBookCombinePlan(BookWriterData? writer)
    {
        if (writer == null)
        {
            return null;
        }

        for (var index = 0; index < ContinuousBookCombinePlans.Count; index++)
        {
            var plan = ContinuousBookCombinePlans[index];
            if (ReferenceEquals(plan.Writer, writer))
            {
                return plan;
            }
        }

        return null;
    }

    private static void RemoveContinuousBookCombinePlan(BookWriterData? writer, string reason)
    {
        for (var index = ContinuousBookCombinePlans.Count - 1; index >= 0; index--)
        {
            var plan = ContinuousBookCombinePlans[index];
            if (writer != null && !ReferenceEquals(plan.Writer, writer))
            {
                continue;
            }

            ContinuousBookCombinePlans.RemoveAt(index);
            LoggerInstance.LogInfo(
                $"[BookWriter] Continuous combine stopped: writer={plan.WriterIndex}, skill={plan.TargetSkillId}, reason={reason}.");
        }
    }

    private static void StopContinuousBookCombinePlan(
        ContinuousBookCombinePlan plan,
        string reason,
        string? playerMessage,
        bool resetWriter = true)
    {
        plan.Pending = false;
        if (resetWriter)
        {
            ResetContinuousBookCombineWriter(plan);
        }

        RemoveContinuousBookCombinePlan(plan.Writer, reason);
        RefreshContinuousBookCombineLabel();

        try
        {
            var writerUI = SafeGetBookWriterUI();
            if (writerUI?.bookWriterUI != null && writerUI.bookWriterUI.activeInHierarchy)
            {
                writerUI.RefreshUI();
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning(
                $"[BookWriter] Continuous combine stopped but the visible editor could not be refreshed: {DescribeCompatibilityException(ex)}");
        }

        if (!string.IsNullOrWhiteSpace(playerMessage))
        {
            PushPlayerLog(playerMessage);
        }
    }

    private static void QueueContinuousBookCombineAfterCompletion(BookWriterData? writerData, ForceData? targetForce, BookWriterCompletionState? state)
    {
        if (!_continuousBookCombineEnabled.Value || writerData == null || targetForce == null || state == null || !state.WasWorking)
        {
            return;
        }

        if (state.WorkPercentBefore >= 0.999f)
        {
            return;
        }

        var workCompleted = !writerData.workStarted || writerData.workPercent >= 0.999f;
        if (!workCompleted)
        {
            return;
        }

        var plan = FindContinuousBookCombinePlan(writerData);
        if (plan == null)
        {
            return;
        }

        if (state.TargetSkillId > 0)
        {
            plan.TargetSkillId = state.TargetSkillId;
        }
        plan.Pending = true;
    }

    private static bool TryRestoreContinuousBookCombineWriter(ContinuousBookCombinePlan plan)
    {
        try
        {
            var writerList = plan.TargetForce.bookWriterList;
            var count = TryGetCollectionCount(writerList);
            if (writerList == null || plan.WriterIndex < 0 || plan.WriterIndex >= count)
            {
                return false;
            }

            var writer = TryGetIndexedValue(writerList, plan.WriterIndex) as BookWriterData;
            var writerHero = plan.TargetForce.GetOwnHero(plan.WriterHeroId);
            if (writer == null || writerHero == null)
            {
                return false;
            }

            writer.Reset();
            writer.bookWriterHeroID = plan.WriterHeroId;
            writer.bookWriterType = BookWriterType.Combine;
            writer.targetSkillData = null!;
            writer.workPercent = 0f;
            writer.workStarted = false;
            plan.Writer = writer;
            plan.WriterList = writerList;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void TryRunPendingContinuousBookCombines()
    {
        if (_continuousBookCombineStarting || ContinuousBookCombinePlans.Count == 0)
        {
            return;
        }

        for (var planIndex = ContinuousBookCombinePlans.Count - 1; planIndex >= 0; planIndex--)
        {
            var plan = ContinuousBookCombinePlans[planIndex];
            if (!plan.Pending)
            {
                continue;
            }

            plan.Pending = false;
            if (!_continuousBookCombineEnabled.Value)
            {
                StopContinuousBookCombinePlan(plan, "feature disabled", null);
                continue;
            }

            if (!TryRestoreContinuousBookCombineWriter(plan))
            {
                StopContinuousBookCombinePlan(
                    plan,
                    "writer slot or disciple could not be restored",
                    "【持续合成】：无法恢复原编纂槽，已停止并重置。");
                continue;
            }

            if (!TrySelectNextContinuousBookCombinePair(plan, out var nextMoneyCost))
            {
                StopContinuousBookCombinePlan(
                    plan,
                    "all matching books combined or no valid pair remains",
                    "【持续合成】：同类秘籍不足，持续合成已停止并重置。");
                continue;
            }

            if (nextMoneyCost > plan.BaselineMoneyCost)
            {
                StopContinuousBookCombinePlan(
                    plan,
                    $"next cost {nextMoneyCost} exceeds normal cost {plan.BaselineMoneyCost}",
                    $"【持续合成】：下一次费用 {nextMoneyCost} 高于本次正常费用 {plan.BaselineMoneyCost}，已停止并重置。");
                continue;
            }

            if (!plan.Writer.HaveMoney() || !plan.Writer.CanStartWork())
            {
                StopContinuousBookCombinePlan(
                    plan,
                    "native money or work requirement failed",
                    "【持续合成】：资金或编纂条件不足，已停止并重置。");
                continue;
            }

            var writerUI = SafeGetBookWriterUI();
            if (writerUI == null)
            {
                plan.Pending = true;
                continue;
            }

            var previousList = writerUI.targetBookWriterList;
            var previousForce = writerUI.targetForce;
            var previousActiveId = writerUI.activeID;
            var selectedTargetBook = plan.Writer.targetBookData;
            var selectedCombineBook = plan.Writer.combineBookData;
            _continuousBookCombineStarting = true;
            try
            {
                writerUI.targetBookWriterList = plan.WriterList;
                writerUI.targetForce = plan.TargetForce;
                writerUI.activeID = plan.WriterIndex;
                writerUI.RefreshUI();
                var sureButtonObject = TryFindBookWriterSureButtonObject(writerUI, plan.WriterIndex);
                if (sureButtonObject == null)
                {
                    throw new InvalidOperationException($"Could not resolve the native start button for writer {plan.WriterIndex}.");
                }

                writerUI.SureButtonClicked(sureButtonObject);
            }
            catch (Exception ex)
            {
                StopContinuousBookCombinePlan(
                    plan,
                    $"native confirmation failed: {DescribeCompatibilityException(ex)}",
                    "【持续合成】：原版确认失败，已停止并重置。");
                LoggerInstance.LogWarning($"[BookWriter] Continuous combine confirmation failed safely: {DescribeCompatibilityException(ex)}");
                continue;
            }
            finally
            {
                writerUI.targetBookWriterList = previousList;
                writerUI.targetForce = previousForce;
                writerUI.activeID = previousActiveId;
                _continuousBookCombineStarting = false;
            }

            if (!plan.Writer.workStarted)
            {
                StopContinuousBookCombinePlan(
                    plan,
                    "native confirmation did not start work",
                    "【持续合成】：原版未能开始合成，已停止并重置。");
                continue;
            }

            var targetStillAvailable = IsContinuousBookCombineInputAvailable(plan, selectedTargetBook);
            var combineStillAvailable = IsContinuousBookCombineInputAvailable(plan, selectedCombineBook);
            if (targetStillAvailable || combineStillAvailable)
            {
                StopContinuousBookCombinePlan(
                    plan,
                    $"native transaction retained selected inputs: target={targetStillAvailable}, combine={combineStillAvailable}",
                    "【持续合成】：检测到原版未正确扣除秘籍，已停止后续自动合成。",
                    resetWriter: false);
                LoggerInstance.LogWarning(
                    $"[BookWriter] Native combine transaction started but retained selected input books; automatic continuation was stopped without cancelling the active native task.");
                continue;
            }

            PushPlayerLog($"【持续合成】：已自动开始下一次合成，费用 {nextMoneyCost}。");
        }
    }

    private static GameObject? TryFindBookWriterSureButtonObject(BookWriterUIController writerUI, int writerIndex)
    {
        Transform? writerRoot;
        try
        {
            writerRoot = writerUI.GetWriterRoot(writerIndex);
        }
        catch
        {
            return null;
        }

        if (writerRoot == null)
        {
            return null;
        }

        Button[]? buttons;
        try
        {
            buttons = writerRoot.gameObject.GetComponentsInChildren<Button>(includeInactive: true);
        }
        catch
        {
            return null;
        }

        GameObject? fallback = null;
        foreach (var button in buttons)
        {
            if (button?.gameObject == null)
            {
                continue;
            }

            if (int.TryParse(button.gameObject.name, out var parsedIndex) && parsedIndex == writerIndex)
            {
                return button.gameObject;
            }

            Text? label;
            try
            {
                label = TryFindBookWriterButtonText(button.transform);
            }
            catch
            {
                continue;
            }

            var normalized = new string((label?.text ?? string.Empty)
                .Where(character => !char.IsWhiteSpace(character))
                .ToArray());
            if (!normalized.Contains("开始", StringComparison.Ordinal))
            {
                continue;
            }

            fallback ??= button.gameObject;
        }

        return fallback;
    }

    private static Text? TryFindBookWriterButtonText(Transform root)
    {
        if (root == null)
        {
            return null;
        }

        var direct = root.gameObject.GetComponent<Text>();
        if (direct != null)
        {
            return direct;
        }

        for (var index = 0; index < root.childCount; index++)
        {
            var nested = TryFindBookWriterButtonText(root.GetChild(index));
            if (nested != null)
            {
                return nested;
            }
        }

        return null;
    }

    private static bool TrySelectNextContinuousBookCombinePair(ContinuousBookCombinePlan plan, out int nextMoneyCost)
    {
        nextMoneyCost = 0;
        if (plan.TargetSkillId <= 0)
        {
            return false;
        }

        var candidates = new List<ItemData>();
        CollectContinuousBookCombineCandidates(plan.TargetForce.bookStorage, plan.TargetSkillId, candidates);
        CollectContinuousBookCombineCandidates(plan.TargetForce.forceStorage, plan.TargetSkillId, candidates);

        var writerHero = plan.TargetForce.GetOwnHero(plan.WriterHeroId);
        CollectContinuousBookCombineCandidates(writerHero?.itemListData, plan.TargetSkillId, candidates);
        CollectContinuousBookCombineCandidates(writerHero?.selfStorage, plan.TargetSkillId, candidates);

        var player = TryGetPlayerHero();
        CollectContinuousBookCombineCandidates(player?.itemListData, plan.TargetSkillId, candidates);
        CollectContinuousBookCombineCandidates(player?.selfStorage, plan.TargetSkillId, candidates);

        try
        {
            var playerForce = player?.GetForce(false);
            CollectContinuousBookCombineCandidates(playerForce?.bookStorage, plan.TargetSkillId, candidates);
            CollectContinuousBookCombineCandidates(playerForce?.forceStorage, plan.TargetSkillId, candidates);
        }
        catch
        {
        }

        if (candidates.Count < 2)
        {
            return false;
        }

        candidates.Sort((left, right) =>
        {
            var rare = left.rareLv.CompareTo(right.rareLv);
            if (rare != 0)
            {
                return rare;
            }
            var itemLevel = left.itemLv.CompareTo(right.itemLv);
            return itemLevel != 0 ? itemLevel : left.value.CompareTo(right.value);
        });

        var writer = plan.Writer;
        var originalType = writer.bookWriterType;
        var originalHeroId = writer.bookWriterHeroID;
        var originalTarget = writer.targetBookData;
        var originalCombine = writer.combineBookData;
        var originalSkill = writer.targetSkillData;
        for (var leftIndex = 0; leftIndex < candidates.Count; leftIndex++)
        {
            for (var rightIndex = leftIndex + 1; rightIndex < candidates.Count; rightIndex++)
            {
                if (SameContinuousBookCombineItem(candidates[leftIndex], candidates[rightIndex]))
                {
                    continue;
                }

                writer.bookWriterType = BookWriterType.Combine;
                writer.bookWriterHeroID = plan.WriterHeroId;
                writer.targetBookData = candidates[leftIndex];
                writer.combineBookData = candidates[rightIndex];
                writer.targetSkillData = originalSkill;
                writer.workPercent = 0f;
                writer.workStarted = false;
                if (!writer.BookSelectFinished() || !writer.CanStartWork())
                {
                    continue;
                }

                nextMoneyCost = Math.Max(0, writer.GetMoneyCost());
                return true;
            }
        }

        writer.bookWriterType = originalType;
        writer.bookWriterHeroID = originalHeroId;
        writer.targetBookData = originalTarget;
        writer.combineBookData = originalCombine;
        writer.targetSkillData = originalSkill;
        return false;
    }

    private static void CollectContinuousBookCombineCandidates(
        ItemListData? source,
        int targetSkillId,
        List<ItemData> candidates)
    {
        if (source == null || targetSkillId <= 0)
        {
            return;
        }

        var allItems = source.allItem;
        if (allItems != null)
        {
            for (var index = 0; index < allItems.Count; index++)
            {
                AddContinuousBookCombineCandidate(allItems[index], targetSkillId, candidates);
            }
        }

        var itemTypeLists = source.itemTypeList;
        if (itemTypeLists == null)
        {
            return;
        }

        for (var typeIndex = 0; typeIndex < itemTypeLists.Count; typeIndex++)
        {
            var typeItems = itemTypeLists[typeIndex];
            if (typeItems == null)
            {
                continue;
            }

            for (var itemIndex = 0; itemIndex < typeItems.Count; itemIndex++)
            {
                AddContinuousBookCombineCandidate(typeItems[itemIndex], targetSkillId, candidates);
            }
        }
    }

    private static void AddContinuousBookCombineCandidate(
        ItemData? item,
        int targetSkillId,
        List<ItemData> candidates)
    {
        if (item == null ||
            item.type != ItemType.Book ||
            item.bookData?.skillID != targetSkillId ||
            candidates.Any(existing => SameContinuousBookCombineItem(existing, item)))
        {
            return;
        }

        candidates.Add(item);
    }

    private static bool SameContinuousBookCombineItem(ItemData? left, ItemData? right)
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
            return leftPointer != IntPtr.Zero && leftPointer == rightPointer;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsContinuousBookCombineInputAvailable(
        ContinuousBookCombinePlan plan,
        ItemData? inputBook)
    {
        if (inputBook == null)
        {
            return false;
        }

        if (ContinuousBookCombineItemListContains(plan.TargetForce.bookStorage, inputBook) ||
            ContinuousBookCombineItemListContains(plan.TargetForce.forceStorage, inputBook))
        {
            return true;
        }

        var writerHero = plan.TargetForce.GetOwnHero(plan.WriterHeroId);
        if (ContinuousBookCombineItemListContains(writerHero?.itemListData, inputBook) ||
            ContinuousBookCombineItemListContains(writerHero?.selfStorage, inputBook))
        {
            return true;
        }

        var player = TryGetPlayerHero();
        if (ContinuousBookCombineItemListContains(player?.itemListData, inputBook) ||
            ContinuousBookCombineItemListContains(player?.selfStorage, inputBook))
        {
            return true;
        }

        try
        {
            var playerForce = player?.GetForce(false);
            return ContinuousBookCombineItemListContains(playerForce?.bookStorage, inputBook) ||
                ContinuousBookCombineItemListContains(playerForce?.forceStorage, inputBook);
        }
        catch
        {
            return false;
        }
    }

    private static bool ContinuousBookCombineItemListContains(ItemListData? source, ItemData inputBook)
    {
        if (source == null || inputBook == null)
        {
            return false;
        }

        var allItems = source.allItem;
        if (allItems != null)
        {
            for (var index = 0; index < allItems.Count; index++)
            {
                if (SameContinuousBookCombineItem(allItems[index], inputBook))
                {
                    return true;
                }
            }
        }

        var itemTypeLists = source.itemTypeList;
        if (itemTypeLists == null)
        {
            return false;
        }

        for (var typeIndex = 0; typeIndex < itemTypeLists.Count; typeIndex++)
        {
            var typeItems = itemTypeLists[typeIndex];
            if (typeItems == null)
            {
                continue;
            }

            for (var itemIndex = 0; itemIndex < typeItems.Count; itemIndex++)
            {
                if (SameContinuousBookCombineItem(typeItems[itemIndex], inputBook))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void ResetContinuousBookCombineWriter(ContinuousBookCombinePlan plan)
    {
        try
        {
            plan.Writer.Reset();
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning(
                $"[BookWriter] Native writer reset failed while stopping continuous combine: {DescribeCompatibilityException(ex)}");
        }

        try
        {
            plan.Writer.bookWriterHeroID = -1;
            plan.Writer.targetBookData = null!;
            plan.Writer.combineBookData = null!;
            plan.Writer.targetSkillData = null!;
            plan.Writer.workPercent = 0f;
            plan.Writer.workStarted = false;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning(
                $"[BookWriter] Writer fallback cleanup failed while stopping continuous combine: {DescribeCompatibilityException(ex)}");
        }
    }

    private static int ResolveActiveBookWriterIndex(BookWriterUIController writerUI, object? writerList, int count)
    {
        if (writerUI == null || writerList == null || count <= 0)
        {
            return -1;
        }

        var activeIndex = writerUI.activeID;
        if (activeIndex >= 0 && activeIndex < count)
        {
            return activeIndex;
        }

        for (var index = 0; index < count; index++)
        {
            if (TryGetIndexedValue(writerList, index) is BookWriterData writer && writer.workStarted)
            {
                return index;
            }
        }

        return count > 0 ? 0 : -1;
    }

    private static void BookWriterTotalTimeCostPostfix(BookWriterData __instance, ref int __result)
    {
        if (__instance == null)
        {
            return;
        }

        if (TryApplyBookWriterStatScaling(__instance, __result, "GetTotalTimeCost", out var sourceHero, out var inte, out var agl, out var wil, out var x, out var y, out var scaledDays))
        {
            __result = scaledDays;
        }
    }

    private static void BookWriterEachDayWorkPercentPostfix(BookWriterData __instance, ref float __result)
    {
        if (__instance == null)
        {
            return;
        }

        var baseDays = __result <= 0.01f
            ? 1
            : Math.Max(1, Mathf.CeilToInt(100f / __result));

        if (TryApplyBookWriterStatScaling(__instance, baseDays, "GetEachDayWorkPercent", out var sourceHero, out var inte, out var agl, out var wil, out var x, out var y, out var scaledDays))
        {
            __result = Mathf.Max(1f, 100f / scaledDays);
        }
    }

    private static void ManageBookWriterPrefix(BookWriterData? targetBookWriter, ForceData? targetForce, out BookWriterCompletionState __state)
    {
        var sourceHero = TryResolveBookWriterHero(targetBookWriter);
        var resultItem = TryGetBookWriterResultItem(targetBookWriter);
        __state = new BookWriterCompletionState
        {
            WasWorking = targetBookWriter != null && targetBookWriter.workStarted,
            WorkPercentBefore = targetBookWriter?.workPercent ?? 0f,
            WriterType = targetBookWriter?.bookWriterType ?? default,
            ResultItemBefore = resultItem,
            WriterHeroBefore = sourceHero,
            ResultRareLv = resultItem?.rareLv ?? 0,
            TargetSkillId = targetBookWriter?.targetSkillData?.skillID ??
                targetBookWriter?.targetBookData?.bookData?.skillID ?? 0,
            TargetBookDataBefore = targetBookWriter?.targetBookData,
            CombineBookDataBefore = targetBookWriter?.combineBookData
        };

        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo(
                $"[BookWriterTrace] ManageBookWriter enter force={TryGetForceName(targetForce)} writer={TryGetHeroName(sourceHero)} startedBefore={SafeFormatValue(__state.WasWorking)} progressBefore={SafeFormatValue(__state.WorkPercentBefore)} result={DescribeItemSummary(resultItem)}");
        }
    }

    private static void ManageBookWriterPostfix(BookWriterData? targetBookWriter, ForceData? targetForce, BookWriterCompletionState __state)
    {
        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo(
                $"[BookWriterTrace] ManageBookWriter exit force={TryGetForceName(targetForce)} writer={TryGetHeroName(TryResolveBookWriterHero(targetBookWriter))} startedAfter={SafeFormatValue(targetBookWriter?.workStarted)} progressAfter={SafeFormatValue(targetBookWriter?.workPercent)} result={DescribeItemSummary(TryGetBookWriterResultItem(targetBookWriter))}");
        }

        TryGrantBookWriterBonusCopies(targetBookWriter, targetForce, __state);
        QueueContinuousBookCombineAfterCompletion(targetBookWriter, targetForce, __state);
    }

    private static void ArmBookWriterTaskScaling(string source)
    {
        var writerUI = SafeGetBookWriterUI();
        if (writerUI == null)
        {
            ClearBookWriterTaskScaling($"{source}:no-ui");
            return;
        }

        var writerList = writerUI.targetBookWriterList;
        var count = TryGetCollectionCount(writerList);
        if (writerList == null || count <= 0)
        {
            ClearBookWriterTaskScaling($"{source}:no-list");
            return;
        }

        var activeWriter = ResolveActiveBookWriterData(writerUI, writerList, count);
        if (activeWriter == null)
        {
            ClearBookWriterTaskScaling($"{source}:no-active");
            return;
        }

        try
        {
            _bookWriterTaskTargetDays = Math.Max(1, activeWriter.GetTotalTimeCost());
            _bookWriterTaskData = activeWriter;
            _bookWriterTaskStartDate = TryGetWorldDateSnapshot();
            _bookWriterTaskScalingActive = true;
            _bookWriterCountdownOverrideArmed = true;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to arm book writer scaling from {source}: {ex.Message}");
            ClearBookWriterTaskScaling($"{source}:arm-failed");
        }
    }

    private static BookWriterUIController? SafeGetBookWriterUI()
    {
        try
        {
            return BookWriterUIController.Instance;
        }
        catch
        {
            return null;
        }
    }

    private static bool TryApplyBookWriterStatScaling(BookWriterData? writerData, int baseDays, string source, out HeroData? sourceHero, out float inte, out float agl, out float wil, out float x, out float y, out int scaledDays)
    {
        sourceHero = null;
        inte = 0f;
        agl = 0f;
        wil = 0f;
        x = 0f;
        y = 100f;
        scaledDays = Math.Max(1, baseDays);

        if (writerData == null)
        {
            return false;
        }

        sourceHero = TryResolveBookWriterHero(writerData);

        if (sourceHero == null)
        {
            return false;
        }

        inte = TryReadHeroAttribute(sourceHero, BaseAttriType.Inte) ?? 0f;
        agl = TryReadHeroAttribute(sourceHero, BaseAttriType.Agl) ?? 0f;
        wil = TryReadHeroAttribute(sourceHero, BaseAttriType.Wil) ?? 0f;
        x = (inte * 0.5f) + ((agl + wil) * 0.25f);
        y = Math.Max(1f, 100f - x);
        scaledDays = Math.Max(1, Mathf.RoundToInt(baseDays * (y / 100f)));

        return true;
    }

    private static HeroData? TryResolveBookWriterHero(BookWriterData? writerData)
    {
        if (writerData == null)
        {
            return null;
        }

        try
        {
            var hero = writerData.GetBookWriterHero();
            if (hero != null)
            {
                return hero;
            }
        }
        catch
        {
        }

        var heroIdValue = SafeProperty(writerData, "bookWriterHeroID") ?? SafeField(writerData, "bookWriterHeroID");
        var heroId = TryConvertToInt(heroIdValue);
        if (!heroId.HasValue || heroId.Value < 0)
        {
            return null;
        }

        try
        {
            return GameController.Instance?.worldData?.GetHero(heroId.Value);
        }
        catch
        {
            return null;
        }
    }

    private static void TryGrantBookWriterBonusCopies(BookWriterData? writerData, ForceData? targetForce, BookWriterCompletionState? state)
    {
        if (writerData == null || state == null || _grantingBookWriterBonusItems || state.WriterType == BookWriterType.Combine)
        {
            return;
        }

        if (!state.WasWorking || state.WorkPercentBefore >= 0.999f)
        {
            return;
        }

        var workCompleted = !writerData.workStarted || writerData.workPercent >= 0.999f;
        if (!workCompleted)
        {
            return;
        }

        var sourceHero = state.WriterHeroBefore ?? TryResolveBookWriterHero(writerData);
        var resultItem = state.ResultItemBefore ?? TryGetBookWriterResultItem(writerData);
        if (resultItem == null)
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo(
                    $"[BookWriterTrace] Bonus grant skipped because result item was null in postfix for force={TryGetForceName(targetForce)} writer={TryGetHeroName(sourceHero)}");
            }
            return;
        }

        var player = TryGetPlayerHero();
        if (player == null)
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo(
                    $"[BookWriterTrace] Bonus grant skipped because player hero was unavailable for force={TryGetForceName(targetForce)} writer={TryGetHeroName(sourceHero)}");
            }
            return;
        }

        var extraCopies = RollBookWriterExtraCopies(sourceHero);
        if (extraCopies <= 0)
        {
            return;
        }

        var grantedCount = 0;
        _grantingBookWriterBonusItems = true;

        try
        {
            for (var i = 0; i < extraCopies; i++)
            {
                var bonusItem = TryCreateBookWriterBonusItem(resultItem, state);
                if (bonusItem == null)
                {
                    if (_traceMode.Value)
                    {
                        LoggerInstance.LogInfo($"[BookWriterTrace] Bonus clone failed for result={DescribeItemSummary(resultItem)}");
                    }
                    continue;
                }

                player.GetItem(bonusItem, true, true, 0, false);
                grantedCount++;
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to grant extra bookwriter copies: {ex.Message}");
        }
        finally
        {
            _grantingBookWriterBonusItems = false;
        }

        if (grantedCount <= 0)
        {
            return;
        }

        var writerName = TryGetHeroName(sourceHero);
        var itemName = TryGetItemDisplayName(resultItem);
        PushPlayerLog($"【文思泉涌】：{writerName} 默写【{itemName}】时额外完成 {grantedCount} 本。");

        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo(
                $"[BookWriterTrace] Bonus grant applied force={TryGetForceName(targetForce)} writer={writerName} item={DescribeItemSummary(resultItem)} extra={grantedCount} target=player-inventory");
        }
    }

    private static int RollBookWriterExtraCopies(HeroData? writerHero)
    {
        if (writerHero == null)
        {
            return 0;
        }

        var inte = Math.Max(0f, TryReadHeroAttribute(writerHero, BaseAttriType.Inte) ?? 0f);
        var agl = Math.Max(0f, TryReadHeroAttribute(writerHero, BaseAttriType.Agl) ?? 0f);
        var maxExtraCopies = Mathf.FloorToInt((inte + agl) / 40f);
        if (maxExtraCopies <= 0)
        {
            return 0;
        }

        var rolled = UnityEngine.Random.Range(0, maxExtraCopies + 1);
        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo(
                $"[BookWriterTrace] Bonus roll writer={TryGetHeroName(writerHero)} inte={inte:0.##} agl={agl:0.##} maxExtra={maxExtraCopies} rolled={rolled}");
        }

        return rolled;
    }

    private static void BookStorageAddBookPostfix(ForceData __instance, ItemData book, bool showInfo)
    {
        if (!_traceMode.Value)
        {
            return;
        }

        LoggerInstance.LogInfo(
            $"[BookWriterTrace] BookStorageAddBook force={TryGetForceName(__instance)} showInfo={showInfo} item={DescribeItemSummary(book)}");
    }

    private static ItemData? TryCreateBookWriterBonusItem(ItemData resultItem, BookWriterCompletionState state)
    {
        var rareLv = Math.Max(0, resultItem?.rareLv ?? state.ResultRareLv);
        var skillId = state.TargetSkillId;

        if (skillId > 0)
        {
            try
            {
                var rebuilt = new ItemData(ItemType.Book).SetBookData(skillId, rareLv);
                if (rebuilt != null)
                {
                    try
                    {
                        rebuilt.RecountRareLv();
                    }
                    catch
                    {
                    }

                    try
                    {
                        rebuilt.CountValueAndWeight();
                    }
                    catch
                    {
                    }

                    return rebuilt;
                }
            }
            catch (Exception ex)
            {
                if (_traceMode.Value)
                {
                    LoggerInstance.LogInfo(
                        $"[BookWriterTrace] Bonus rebuild via SetBookData failed skillId={skillId} rare={rareLv}: {ex.Message}");
                }
            }
        }

        var cloned = TryCloneItem(resultItem);
        if (cloned != null)
        {
            return cloned;
        }

        var targetBookClone = TryCloneItem(state.TargetBookDataBefore);
        if (targetBookClone != null)
        {
            return targetBookClone;
        }

        var combineBookClone = TryCloneItem(state.CombineBookDataBefore);
        if (combineBookClone != null)
        {
            return combineBookClone;
        }

        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo(
                $"[BookWriterTrace] Bonus template rebuild failed result={DescribeItemSummary(resultItem)} targetBook={DescribeItemSummary(state.TargetBookDataBefore)} combineBook={DescribeItemSummary(state.CombineBookDataBefore)} skillId={state.TargetSkillId} rare={state.ResultRareLv}");
        }

        return null;
    }

    private static ItemData? TryGetBookWriterResultItem(BookWriterData? writerData)
    {
        if (writerData == null)
        {
            return null;
        }

        try
        {
            var item = writerData.GetWorkResult();
            if (item != null)
            {
                return item;
            }
        }
        catch
        {
        }

        try
        {
            if (writerData.targetBookData != null)
            {
                return writerData.targetBookData;
            }
        }
        catch
        {
        }

        try
        {
            if (writerData.combineBookData != null)
            {
                return writerData.combineBookData;
            }
        }
        catch
        {
        }

        return null;
    }

    private static string TryGetForceName(ForceData? force)
    {
        if (force == null)
        {
            return "unknown";
        }

        try
        {
            // Build 26635983 added the optional replacedForce parameter (default true).
            // A direct call would bind the DLL to only one version of the game.
            var current = typeof(ForceData).GetMethod("GetForceName", new[] { typeof(bool) });
            var name = (current != null
                ? current.Invoke(force, new object[] { true })
                : typeof(ForceData).GetMethod("GetForceName", Type.EmptyTypes)?.Invoke(force, null)) as string;
            if (!string.IsNullOrWhiteSpace(name))
            {
                return name;
            }
        }
        catch
        {
        }

        var value = SafeProperty(force, "forceName") ?? SafeField(force, "forceName") ?? SafeProperty(force, "ForceName") ?? SafeField(force, "ForceName");
        return string.IsNullOrWhiteSpace(value?.ToString()) ? $"force-{SafeFormatValue(SafeProperty(force, "forceID") ?? SafeField(force, "forceID"))}" : value.ToString()!;
    }

    private static void TryUpdateBookWriterScaling(string source)
    {
        BookWriterUIController? writerUI;
        try
        {
            writerUI = BookWriterUIController.Instance;
        }
        catch
        {
            return;
        }

        if (writerUI == null)
        {
            return;
        }

        var writerList = writerUI.targetBookWriterList;
        if (writerList == null)
        {
            return;
        }

        var count = TryGetCollectionCount(writerList);
        if (count <= 0)
        {
            return;
        }

        var activeWriter = ResolveActiveBookWriterData(writerUI, writerList, count);
        if (activeWriter == null)
        {
            return;
        }

        if (!_bookWriterTaskScalingActive)
        {
            return;
        }

        if (!_bookWriterCountdownOverrideArmed || !ReferenceEquals(activeWriter, _bookWriterTaskData))
        {
            _bookWriterTaskData = activeWriter;
            _bookWriterCountdownOverrideArmed = true;
            _bookWriterTaskStartDate = _bookWriterTaskStartDate ?? TryGetWorldDateSnapshot();
        }

        var started = activeWriter.workStarted;
        var progress = activeWriter.workPercent;
        if (!started)
        {
            return;
        }

        var currentDate = TryGetWorldDateSnapshot();
        var startDate = _bookWriterTaskStartDate;
        if (startDate == null || currentDate == null)
        {
            return;
        }

        var elapsedDays = GetElapsedDayCount(startDate, currentDate);
        if (elapsedDays < _bookWriterTaskTargetDays)
        {
            return;
        }

        activeWriter.workPercent = 1f;

        ClearBookWriterTaskScaling($"{source}:completed");
    }

    private static void ClearBookWriterTaskScaling(string source)
    {
        if (!_bookWriterTaskScalingActive && !_bookWriterCountdownOverrideArmed && _bookWriterTaskData == null)
        {
            return;
        }

        _bookWriterTaskScalingActive = false;
        _bookWriterCountdownOverrideArmed = false;
        _bookWriterTaskStartDate = null;
        _bookWriterTaskTargetDays = 0;
        _bookWriterTaskData = null;
    }

    private static BookWriterData? ResolveActiveBookWriterData(BookWriterUIController writerUI, object writerList, int count)
    {
        var activeId = SafeProperty(writerUI, "activeID") ?? SafeField(writerUI, "activeID");
        var activeIndex = TryConvertToInt(activeId) ?? -1;

        if (activeIndex >= 0 && activeIndex < count)
        {
            return TryGetIndexedValue(writerList, activeIndex) as BookWriterData;
        }

        for (var i = 0; i < count; i++)
        {
            if (TryGetIndexedValue(writerList, i) is BookWriterData writerData && writerData.workStarted)
            {
                return writerData;
            }
        }

        for (var i = 0; i < count; i++)
        {
            if (TryGetIndexedValue(writerList, i) is BookWriterData writerData)
            {
                return writerData;
            }
        }

        return null;
    }
}
