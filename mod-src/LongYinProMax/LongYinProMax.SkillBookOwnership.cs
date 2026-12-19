public sealed partial class LongYinProMaxPlugin
{
    private static void SkillBookOwnershipUpdatePostfix(QuickDetail? __instance)
    {
        if (__instance == null ||
            !_skillBookOwnershipIndicatorEnabled.Value ||
            !_skillBookOwnershipHooksReady)
        {
            ResetSkillBookOwnershipAppliedLabel();
            return;
        }

        try
        {
            var skillDetailVisible = __instance.skillDetail != null && __instance.skillDetail.activeInHierarchy;
            var bookDetailVisible = __instance.bookDetail != null && __instance.bookDetail.activeInHierarchy;
            var descriptionVisible = __instance.describeGrid != null && __instance.describeGrid.activeInHierarchy;
            if (!skillDetailVisible && !bookDetailVisible && !descriptionVisible)
            {
                ResetSkillBookOwnershipAppliedLabel();
                return;
            }

            // On the title screen the description grid can already be active, but
            // QuickDetail.GetTargetHero requires a loaded world and player.
            if (TryGetPlayerHero() == null)
            {
                ResetSkillBookOwnershipAppliedLabel();
                return;
            }

            var skillId = ResolveVisibleSkillDetailId(__instance);
            if (skillId <= 0)
            {
                ResetSkillBookOwnershipAppliedLabel();
                return;
            }

            if (_skillBookOwnershipAppliedSkillId == skillId &&
                ((_skillBookOwnershipAppliedNguiLabel != null &&
                  _skillBookOwnershipAppliedNguiLabel.gameObject.activeInHierarchy &&
                  _skillBookOwnershipAppliedNguiLabel.text.IndexOf("功法书：", StringComparison.Ordinal) >= 0) ||
                 (_skillBookOwnershipAppliedUnityLabel != null &&
                  _skillBookOwnershipAppliedUnityLabel.gameObject.activeInHierarchy &&
                  _skillBookOwnershipAppliedUnityLabel.text.IndexOf("功法书：", StringComparison.Ordinal) >= 0)))
            {
                return;
            }

            TryApplySkillBookOwnershipToVisibleDescription(__instance, skillId);
        }
        catch (Exception ex)
        {
            ResetSkillBookOwnershipAppliedLabel();
            LogSkillBookOwnershipLookupFailure("updating the visible skill detail", ex);
        }
    }

    private static int ResolveVisibleSkillDetailId(QuickDetail quickDetail)
    {
        var hoveredObject = MouseController.hoveredObject;
        var shownObject = quickDetail.nowShowObject;
        var skillId = TryResolveSkillBookItemId(hoveredObject);
        if (skillId <= 0)
        {
            skillId = TryResolveSkillBookItemId(shownObject);
        }

        if (skillId > 0)
        {
            return skillId;
        }

        var hoveredIcon = TryFindSkillIconController(hoveredObject);
        var shownIcon = TryFindSkillIconController(shownObject);
        skillId = hoveredIcon?.skillLvData?.skillID ?? -1;
        if (skillId <= 0)
        {
            skillId = shownIcon?.skillLvData?.skillID ?? -1;
        }

        if (skillId > 0)
        {
            return skillId;
        }

        skillId = TryResolveSkillIconListId(quickDetail, hoveredIcon);
        if (skillId > 0)
        {
            return skillId;
        }

        skillId = TryResolveSkillIconListId(quickDetail, shownIcon);
        return skillId > 0 ? skillId : TryResolveSkillIdFromVisibleLabels(quickDetail);
    }

    private static int TryResolveSkillBookItemId(GameObject? target)
    {
        var itemIcon = TryFindItemIconController(target);
        var itemData = itemIcon?.itemData;
        if (itemData == null || itemData.type != ItemType.Book)
        {
            return -1;
        }

        return itemData.bookData?.skillID ?? -1;
    }

    private static ItemIconController? TryFindItemIconController(GameObject? target)
    {
        if (target == null)
        {
            return null;
        }

        ItemIconController? fallback = null;
        for (Transform? current = target.transform; current != null; current = current.parent)
        {
            var components = current.gameObject.GetComponents<ItemIconController>();
            for (var index = 0; index < components.Length; index++)
            {
                var component = components[index];
                if (component == null)
                {
                    continue;
                }

                fallback ??= component;
                if (component.itemData?.type == ItemType.Book &&
                    (component.itemData.bookData?.skillID ?? -1) > 0)
                {
                    return component;
                }
            }
        }

        var descendants = target.GetComponentsInChildren<ItemIconController>(includeInactive: true);
        for (var index = 0; index < descendants.Length; index++)
        {
            var component = descendants[index];
            if (component == null)
            {
                continue;
            }

            fallback ??= component;
            if (component.itemData?.type == ItemType.Book &&
                (component.itemData.bookData?.skillID ?? -1) > 0)
            {
                return component;
            }
        }

        return fallback;
    }

    private static SkillIconController? TryFindSkillIconController(GameObject? target)
    {
        if (target == null)
        {
            return null;
        }

        SkillIconController? fallback = null;
        for (Transform? current = target.transform; current != null; current = current.parent)
        {
            var components = current.gameObject.GetComponents<SkillIconController>();
            for (var index = 0; index < components.Length; index++)
            {
                var component = components[index];
                if (component == null)
                {
                    continue;
                }

                fallback ??= component;
                if ((component.skillLvData?.skillID ?? -1) > 0)
                {
                    return component;
                }
            }
        }

        var descendants = target.GetComponentsInChildren<SkillIconController>(includeInactive: true);
        for (var index = 0; index < descendants.Length; index++)
        {
            var component = descendants[index];
            if (component == null)
            {
                continue;
            }

            fallback ??= component;
            if ((component.skillLvData?.skillID ?? -1) > 0)
            {
                return component;
            }
        }

        return fallback;
    }

    private static int TryResolveSkillIconListId(QuickDetail quickDetail, SkillIconController? skillIcon)
    {
        if (skillIcon == null)
        {
            return -1;
        }

        HeroData? targetHero = null;
        try
        {
            targetHero = quickDetail.GetTargetHero();
        }
        catch (Exception ex)
        {
            LogSkillBookOwnershipLookupFailure("resolving the quick-detail target hero from a skill list slot", ex);
        }

        targetHero ??= TryGetPlayerHero();
        if (targetHero == null)
        {
            return -1;
        }

        var listId = skillIcon.skillListID;
        try
        {
            var skills = targetHero.kungfuSkills;
            if (skills != null && listId >= 0 && listId < skills.Count)
            {
                var indexedSkillId = skills[listId]?.skillID ?? -1;
                if (indexedSkillId > 0)
                {
                    return indexedSkillId;
                }
            }
        }
        catch (Exception ex)
        {
            LogSkillBookOwnershipLookupFailure("resolving a skill from the target hero's skill list slot", ex);
        }

        var fallback = listId > 0 ? TryFindHeroSkill(targetHero, listId) : null;
        return fallback?.skillID == listId ? listId : -1;
    }

    private static int TryResolveSkillIdFromVisibleLabels(QuickDetail quickDetail)
    {
        HeroData? targetHero = null;
        try
        {
            targetHero = quickDetail.GetTargetHero();
        }
        catch (Exception ex)
        {
            LogSkillBookOwnershipLookupFailure("resolving the quick-detail target hero for the title fallback", ex);
        }

        targetHero ??= TryGetPlayerHero();
        var skills = targetHero?.kungfuSkills;
        if (skills == null)
        {
            return -1;
        }

        var skillId = TryResolveSkillIdFromLabels(quickDetail.skillDetail, skills);
        if (skillId > 0)
        {
            return skillId;
        }

        skillId = TryResolveSkillIdFromLabels(quickDetail.describeGrid, skills);
        return skillId > 0 ? skillId : TryResolveSkillIdFromLabels(quickDetail.gameObject, skills);
    }

    private static int TryResolveSkillIdFromLabels(GameObject? searchRoot, Il2CppSystem.Collections.Generic.List<KungfuSkillLvData> skills)
    {
        if (searchRoot == null)
        {
            return -1;
        }

        var labels = searchRoot.GetComponentsInChildren<UILabel>(includeInactive: true);
        for (var labelIndex = 0; labelIndex < labels.Length; labelIndex++)
        {
            var label = labels[labelIndex];
            if (label == null || !label.gameObject.activeInHierarchy || string.IsNullOrWhiteSpace(label.text))
            {
                continue;
            }

            for (var skillIndex = 0; skillIndex < skills.Count; skillIndex++)
            {
                var skill = skills[skillIndex];
                var skillId = skill?.skillID ?? -1;
                if (skillId <= 0)
                {
                    continue;
                }

                var skillName = TryGetSkillName(skill);
                if (VisibleSkillTitleMatches(label.text, skillName))
                {
                    return skillId;
                }
            }
        }

        var unityLabels = searchRoot.GetComponentsInChildren<Text>(includeInactive: true);
        for (var labelIndex = 0; labelIndex < unityLabels.Length; labelIndex++)
        {
            var label = unityLabels[labelIndex];
            if (label == null || !label.gameObject.activeInHierarchy || string.IsNullOrWhiteSpace(label.text))
            {
                continue;
            }

            for (var skillIndex = 0; skillIndex < skills.Count; skillIndex++)
            {
                var skill = skills[skillIndex];
                var skillId = skill?.skillID ?? -1;
                if (skillId <= 0)
                {
                    continue;
                }

                var skillName = TryGetSkillName(skill);
                if (VisibleSkillTitleMatches(label.text, skillName))
                {
                    return skillId;
                }
            }
        }

        return -1;
    }

    private static bool VisibleSkillTitleMatches(string? labelText, string? skillName)
    {
        if (string.IsNullOrWhiteSpace(labelText) || string.IsNullOrWhiteSpace(skillName))
        {
            return false;
        }

        return string.Equals(
            StripVisibleTextFormatting(labelText).Trim(),
            StripVisibleTextFormatting(skillName).Trim(),
            StringComparison.Ordinal);
    }

    private static string StripVisibleTextFormatting(string text)
    {
        var result = new System.Text.StringBuilder(text.Length);
        var closingDelimiter = '\0';
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (closingDelimiter != '\0')
            {
                if (character == closingDelimiter)
                {
                    closingDelimiter = '\0';
                }

                continue;
            }

            if (character == '<')
            {
                closingDelimiter = '>';
                continue;
            }

            if (character == '[')
            {
                closingDelimiter = ']';
                continue;
            }

            result.Append(character);
        }

        return result.ToString();
    }

    private static bool TryApplySkillBookOwnershipToVisibleDescription(QuickDetail quickDetail, int skillId)
    {
        if (TryApplySkillBookOwnershipToNguiLabels(quickDetail.skillDetail, skillId) ||
            TryApplySkillBookOwnershipToNguiLabels(quickDetail.describeGrid, skillId) ||
            TryApplySkillBookOwnershipToUnityLabels(quickDetail.skillDetail, skillId) ||
            TryApplySkillBookOwnershipToUnityLabels(quickDetail.describeGrid, skillId) ||
            TryApplySkillBookOwnershipToNguiLabels(quickDetail.gameObject, skillId) ||
            TryApplySkillBookOwnershipToUnityLabels(quickDetail.gameObject, skillId))
        {
            _skillBookOwnershipAppliedSkillId = skillId;
            return true;
        }

        return false;
    }

    private static bool TryApplySkillBookOwnershipToNguiLabels(GameObject? searchRoot, int skillId)
    {
        if (searchRoot == null)
        {
            return false;
        }

        var labels = searchRoot.GetComponentsInChildren<UILabel>(includeInactive: true);
        for (var index = 0; index < labels.Length; index++)
        {
            var label = labels[index];
            if (label == null || !label.gameObject.activeInHierarchy || string.IsNullOrWhiteSpace(label.text))
            {
                continue;
            }

            if (!TryBuildSkillBookOwnershipDescription(label.text, skillId, out var updatedText))
            {
                continue;
            }

            label.supportEncoding = true;
            label.text = updatedText;
            _skillBookOwnershipAppliedNguiLabel = label;
            _skillBookOwnershipAppliedUnityLabel = null;
            return true;
        }

        return false;
    }

    private static bool TryApplySkillBookOwnershipToUnityLabels(GameObject? searchRoot, int skillId)
    {
        if (searchRoot == null)
        {
            return false;
        }

        var labels = searchRoot.GetComponentsInChildren<Text>(includeInactive: true);
        for (var index = 0; index < labels.Length; index++)
        {
            var label = labels[index];
            if (label == null || !label.gameObject.activeInHierarchy || string.IsNullOrWhiteSpace(label.text))
            {
                continue;
            }

            if (!TryBuildSkillBookOwnershipDescription(label.text, skillId, out var updatedText))
            {
                continue;
            }

            label.supportRichText = true;
            label.text = updatedText;
            _skillBookOwnershipAppliedNguiLabel = null;
            _skillBookOwnershipAppliedUnityLabel = label;
            return true;
        }

        return false;
    }

    private static bool TryBuildSkillBookOwnershipDescription(string currentText, int skillId, out string updatedText)
    {
        updatedText = currentText;
        const string Marker = "功法书：";
        var ownershipText = BuildSkillBookOwnershipLabel(skillId);
        var descriptionWithoutOwnership = RemoveSkillBookOwnershipDescription(currentText, Marker);
        var practiceStatusEnd = FindSkillPracticeStatusInsertionIndex(descriptionWithoutOwnership);
        if (practiceStatusEnd >= 0)
        {
            updatedText = descriptionWithoutOwnership.Insert(
                practiceStatusEnd,
                $"\n{Marker}{ownershipText}");
            return true;
        }

        const string ShiftPrompt = "Shift查看详情";
        var shiftPromptIndex = descriptionWithoutOwnership.IndexOf(ShiftPrompt, StringComparison.Ordinal);
        if (shiftPromptIndex >= 0)
        {
            updatedText = descriptionWithoutOwnership.Insert(
                shiftPromptIndex + ShiftPrompt.Length,
                $"　{Marker}{ownershipText}");
            return true;
        }

        const string EquipmentHeading = "装备效果";
        var headingIndex = descriptionWithoutOwnership.IndexOf(EquipmentHeading, StringComparison.Ordinal);
        if (headingIndex < 0)
        {
            return false;
        }

        var insertAt = headingIndex + EquipmentHeading.Length;
        updatedText = descriptionWithoutOwnership.Insert(insertAt, $"　{Marker}{ownershipText}");
        return true;
    }

    private static string RemoveSkillBookOwnershipDescription(string currentText, string marker)
    {
        var markerIndex = currentText.IndexOf(marker, StringComparison.Ordinal);
        if (markerIndex < 0)
        {
            return currentText;
        }

        var removeStart = markerIndex > 0 && currentText[markerIndex - 1] == '　'
            ? markerIndex - 1
            : markerIndex;
        var valueStart = markerIndex + marker.Length;
        var valueEnd = currentText.IndexOf("</color>", valueStart, StringComparison.Ordinal);
        if (valueEnd < 0)
        {
            return currentText;
        }

        valueEnd += "</color>".Length;
        return currentText.Remove(removeStart, valueEnd - removeStart);
    }

    private static int FindSkillPracticeStatusInsertionIndex(string currentText)
    {
        var statusTexts = new[] { "已修习", "未修习", "已习得", "未习得" };
        var statusIndex = -1;
        string? statusText = null;
        for (var index = 0; index < statusTexts.Length; index++)
        {
            var candidateText = statusTexts[index];
            var candidateIndex = currentText.IndexOf(candidateText, StringComparison.Ordinal);
            if (candidateIndex < 0 || (statusIndex >= 0 && candidateIndex >= statusIndex))
            {
                continue;
            }

            statusIndex = candidateIndex;
            statusText = candidateText;
        }

        if (statusIndex < 0 || statusText == null)
        {
            return -1;
        }

        var insertionIndex = statusIndex + statusText.Length;
        while (insertionIndex < currentText.Length)
        {
            if (currentText.IndexOf("[-]", insertionIndex, StringComparison.Ordinal) == insertionIndex)
            {
                insertionIndex += "[-]".Length;
                continue;
            }

            if (currentText.IndexOf("</", insertionIndex, StringComparison.Ordinal) != insertionIndex)
            {
                break;
            }

            var tagEnd = currentText.IndexOf('>', insertionIndex + 2);
            if (tagEnd < 0)
            {
                break;
            }

            insertionIndex = tagEnd + 1;
        }

        return insertionIndex;
    }

    private static void ResetSkillBookOwnershipAppliedLabel()
    {
        _skillBookOwnershipAppliedNguiLabel = null;
        _skillBookOwnershipAppliedUnityLabel = null;
        _skillBookOwnershipAppliedSkillId = -1;
    }

    private static string BuildSkillBookOwnershipLabel(int skillId)
    {
        var player = TryGetPlayerHero();
        var highestOwned = FindHighestOwnedSkillBook(player, skillId);
        if (highestOwned == null)
        {
            return "<color=#F08A6A>未拥有</color>";
        }

        var qualityName = GetSkillBookQualityName(highestOwned);
        return $"<color=#8FD17A>已拥有（最高：{qualityName}）</color>";
    }

    private static ItemData? FindHighestOwnedSkillBook(HeroData? player, int skillId)
    {
        if (player == null || skillId <= 0)
        {
            return null;
        }

        ItemData? highest = null;
        highest = FindHighestSkillBookInItemList(player.itemListData, skillId, highest);
        highest = FindHighestSkillBookInItemList(player.selfStorage, skillId, highest);

        ForceData? playerForce;
        try
        {
            playerForce = player.GetForce(false);
        }
        catch (Exception ex)
        {
            LogSkillBookOwnershipLookupFailure("resolving the player's current sect", ex);
            return highest;
        }

        if (playerForce == null)
        {
            return highest;
        }

        highest = FindHighestSkillBookInItemList(playerForce.bookStorage, skillId, highest);
        highest = FindHighestSkillBookInShowRoom(playerForce.showRoomItems, skillId, highest);

        try
        {
            var nativeMatch = playerForce.BookStorageFindSkill(skillId);
            if (nativeMatch != null && IsHigherQualitySkillBook(nativeMatch, highest))
            {
                highest = nativeMatch;
            }
        }
        catch (Exception ex)
        {
            LogSkillBookOwnershipLookupFailure("querying the current sect book storage", ex);
        }

        return highest;
    }

    private static ItemData? FindHighestSkillBookInItemList(ItemListData? itemList, int skillId, ItemData? currentHighest)
    {
        var items = itemList?.allItem;
        if (items == null || skillId <= 0)
        {
            return currentHighest;
        }

        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            if (item == null || item.type != ItemType.Book || item.bookData?.skillID != skillId)
            {
                continue;
            }

            if (IsHigherQualitySkillBook(item, currentHighest))
            {
                currentHighest = item;
            }
        }

        return currentHighest;
    }

    private static ItemData? FindHighestSkillBookInShowRoom(object? showRoomItems, int skillId, ItemData? currentHighest)
    {
        var shelfCount = TryGetCollectionCount(showRoomItems);
        if (shelfCount <= 0 || skillId <= 0)
        {
            return currentHighest;
        }

        for (var shelfIndex = 0; shelfIndex < shelfCount; shelfIndex++)
        {
            var shelf = TryGetIndexedValue(showRoomItems, shelfIndex);
            var itemCount = TryGetCollectionCount(shelf);
            for (var itemIndex = 0; itemIndex < itemCount; itemIndex++)
            {
                if (TryGetIndexedValue(shelf, itemIndex) is not ItemData item ||
                    item.type != ItemType.Book ||
                    item.bookData?.skillID != skillId)
                {
                    continue;
                }

                if (IsHigherQualitySkillBook(item, currentHighest))
                {
                    currentHighest = item;
                }
            }
        }

        return currentHighest;
    }

    private static bool IsHigherQualitySkillBook(ItemData candidate, ItemData? currentHighest)
    {
        if (currentHighest == null)
        {
            return true;
        }

        if (candidate.rareLv != currentHighest.rareLv)
        {
            return candidate.rareLv > currentHighest.rareLv;
        }

        if (candidate.itemLv != currentHighest.itemLv)
        {
            return candidate.itemLv > currentHighest.itemLv;
        }

        return candidate.value > currentHighest.value;
    }

    private static string GetSkillBookQualityName(ItemData item)
    {
        try
        {
            var qualityName = item.GetBookRareLvName();
            if (!string.IsNullOrWhiteSpace(qualityName))
            {
                return StripVisibleTextFormatting(qualityName).Trim();
            }
        }
        catch (Exception ex)
        {
            LogSkillBookOwnershipLookupFailure("formatting the highest owned book quality", ex);
        }

        return $"{Math.Max(0, item.rareLv)}品";
    }

    private static void LogSkillBookOwnershipLookupFailure(string operation, Exception ex)
    {
        if (_skillBookOwnershipLookupFailureLogged)
        {
            return;
        }

        _skillBookOwnershipLookupFailureLogged = true;
        LoggerInstance.LogWarning(
            $"[SkillDisplay] Skill book ownership lookup failed while {operation}: {DescribeCompatibilityException(ex)}");
    }
}
