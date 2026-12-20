public sealed partial class LongYinProMaxPlugin
{
    private static bool MogaoBuildingForgetPrefix(
        BuildingUIController __instance,
        MethodBase __originalMethod,
        out bool __state)
    {
        __state = false;
        if (!_mogaoDiscipleForgettingEnabled.Value || !_mogaoDiscipleForgetHooksReady)
        {
            ResetMogaoForgetState();
            return true;
        }

        var mode = GetMogaoForgetMode(__originalMethod);
        var player = TryGetPlayerHero();
        if (mode == MogaoForgetMode.None || player == null || !IsPlayerSectLeader(player))
        {
            ResetMogaoForgetState();
            return true;
        }

        if (_mogaoPickerSelectionInProgress && _mogaoPendingTargetMode == mode)
        {
            return false;
        }

        if (_mogaoContinueOriginalEntry && _mogaoActiveMode == mode && _mogaoForgetTarget != null)
        {
            __state = BeginMogaoPlayerOverride(mode);
            return true;
        }

        ResetMogaoForgetState();
        return !TryShowMogaoTargetPicker(__instance, __originalMethod.Name, player, mode);
    }

    private static void MogaoForgetScopePrefix(MethodBase __originalMethod, out bool __state)
    {
        __state = BeginMogaoPlayerOverride(GetMogaoForgetMode(__originalMethod));
    }

    private static void MogaoForgetScopePostfix(bool __state)
    {
        EndMogaoPlayerOverride(__state);
    }

    private static void MogaoForgetCostPostfix(MethodBase __originalMethod, ref int __result, bool __state)
    {
        EndMogaoPlayerOverride(__state);
        if (IsActiveMogaoDiscipleForget(GetMogaoForgetMode(__originalMethod), TryGetPlayerHero()))
        {
            __result = 0;
        }
    }

    private static void MogaoForgetFinishPostfix(bool __state)
    {
        EndMogaoPlayerOverride(__state);
        ResetMogaoForgetState();
    }

    private static Exception? MogaoForgetScopeFinalizer(Exception? __exception, bool __state)
    {
        if (__exception != null)
        {
            EndMogaoPlayerOverride(__state);
            ResetMogaoForgetState();
        }

        return __exception;
    }

    private static void MogaoPickerChoosePrefix(GameObject targetObj, out bool __state)
    {
        __state = _mogaoPendingTargetMode != MogaoForgetMode.None;
        if (__state)
        {
            _mogaoPickerSelectedHero = TryGetMogaoPickerHero(targetObj);
            _mogaoPickerSelectionInProgress = true;
        }
    }

    private static void MogaoPickerChoosePostfix(bool __state)
    {
        if (!__state)
        {
            return;
        }

        try
        {
            var mode = _mogaoPendingTargetMode;
            var selectedTarget = _mogaoPickerSelectedHero ?? TryGetMogaoSelectedHero();
            var player = TryGetPlayerHero();
            _mogaoPendingTargetMode = MogaoForgetMode.None;
            if (mode == MogaoForgetMode.None || player == null || selectedTarget == null ||
                !CanPlayerManageMogaoTarget(player, selectedTarget))
            {
                ResetMogaoForgetState();
                return;
            }

            _mogaoActiveMode = mode;
            _mogaoForgetTarget = selectedTarget;
            var directText = selectedTarget == player ? "按原版耗时办理" : "为弟子直接办理";
            PushPlayerLog($"掌门已选择 {TryGetHeroName(selectedTarget)} 遗忘{GetMogaoForgetLabel(mode)}（{directText}）");
            if (!ContinueMogaoSelectedTargetFlow(mode))
            {
                ResetMogaoForgetState();
            }
        }
        finally
        {
            _mogaoPickerSelectionInProgress = false;
        }
    }

    private static Exception? MogaoPickerChooseFinalizer(Exception? __exception, bool __state)
    {
        if (__state && __exception != null)
        {
            _mogaoPickerSelectionInProgress = false;
            ResetMogaoForgetState();
        }

        return __exception;
    }

    private static void MogaoPickerUnshowPrefix(ChooseController __instance)
    {
        if (!_mogaoPickerSelectionInProgress || _mogaoPendingTargetMode == MogaoForgetMode.None)
        {
            return;
        }

        var selectedHero = __instance.targetHero;
        if (selectedHero != null)
        {
            _mogaoPickerSelectedHero = selectedHero;
        }
    }

    private static void MogaoPickerCancelledPostfix()
    {
        if (!_mogaoPickerSelectionInProgress && _mogaoPendingTargetMode != MogaoForgetMode.None)
        {
            ResetMogaoForgetState();
        }
    }

    private static void MogaoPlayerPostfix(ref HeroData __result)
    {
        if (_mogaoPlayerOverrideDepth <= 0 || _mogaoForgetTarget == null)
        {
            return;
        }

        if (_mogaoPlayerOverrideFrame != Time.frameCount)
        {
            ResetMogaoForgetState();
            return;
        }

        var actualPlayer = __result;
        if (actualPlayer == null || !CanPlayerManageMogaoTarget(actualPlayer, _mogaoForgetTarget))
        {
            LoggerInstance.LogWarning("Mogao disciple forgetting stopped because the player is no longer the selected target's sect leader.");
            ResetMogaoForgetState();
            return;
        }

        __result = _mogaoForgetTarget;
    }

    private static bool TryShowMogaoTargetPicker(
        BuildingUIController controller,
        string callbackName,
        HeroData player,
        MogaoForgetMode mode)
    {
        try
        {
            var candidates = BuildMogaoForgetTargetList(player);
            if (candidates.Count <= 1)
            {
                ResetMogaoForgetState();
                return false;
            }

            var chooseController = ChooseController.Instance;
            if (chooseController == null || controller?.gameObject == null)
            {
                ResetMogaoForgetState();
                return false;
            }

            _mogaoForgetTarget = null;
            _mogaoActiveMode = MogaoForgetMode.None;
            _mogaoPendingTargetMode = mode;
            _mogaoPickerSelectedHero = null;
            _mogaoBuildingController = controller;
            chooseController.targetHero = null;
            chooseController.ShowChoosePanel(
                ChooseType.Hero,
                candidates,
                controller.gameObject,
                callbackName,
                string.Empty,
                ChooseFilterType.None,
                null!);
            PushPlayerLog($"掌门：请选择要遗忘{GetMogaoForgetLabel(mode)}的同门弟子（也可选择自己）");
            return true;
        }
        catch (Exception ex)
        {
            ResetMogaoForgetState();
            LoggerInstance.LogWarning($"Mogao disciple target picker failed; vanilla self-only flow retained: {DescribeCompatibilityException(ex)}");
            return false;
        }
    }

    private static bool ContinueMogaoSelectedTargetFlow(MogaoForgetMode mode)
    {
        var controller = _mogaoBuildingController ?? BuildingUIController.Instance;
        if (controller == null || mode == MogaoForgetMode.None)
        {
            return false;
        }

        try
        {
            _mogaoContinueOriginalEntry = true;
            if (mode == MogaoForgetMode.Skill)
            {
                controller.SpeRemoveSkill();
            }
            else
            {
                controller.SpeRemoveTag();
            }

            return true;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Mogao selected-target flow failed: {DescribeCompatibilityException(ex)}");
            PushPlayerLog("遗忘流程启动失败，请重新尝试");
            return false;
        }
        finally
        {
            _mogaoContinueOriginalEntry = false;
        }
    }

    private static Il2CppSystem.Collections.Generic.List<HeroData> BuildMogaoForgetTargetList(HeroData player)
    {
        var candidates = new Il2CppSystem.Collections.Generic.List<HeroData>();
        candidates.Add(player);
        var seenHeroIds = new HashSet<int>();
        var playerId = TryGetHeroId(player);
        if (playerId.HasValue)
        {
            seenHeroIds.Add(playerId.Value);
        }

        var forceHeroes = player.GetForce(false)?.GetOwnHeros();
        if (forceHeroes == null)
        {
            return candidates;
        }

        for (var index = 0; index < forceHeroes.Count; index++)
        {
            var hero = forceHeroes[index];
            if (hero == null || hero == player || hero.dead || hero.inPrison ||
                !CanPlayerManageMogaoTarget(player, hero))
            {
                continue;
            }

            var heroId = TryGetHeroId(hero);
            if (!heroId.HasValue || seenHeroIds.Add(heroId.Value))
            {
                candidates.Add(hero);
            }
        }

        return candidates;
    }

    private static HeroData? TryGetMogaoSelectedHero()
    {
        try
        {
            return ChooseController.Instance?.targetHero;
        }
        catch
        {
            return null;
        }
    }

    private static HeroData? TryGetMogaoPickerHero(GameObject targetObj)
    {
        try
        {
            var icon = targetObj?.GetComponent<HeroIconController>() ??
                targetObj?.GetComponentInParent<HeroIconController>() ??
                targetObj?.GetComponentInChildren<HeroIconController>(includeInactive: true);
            return icon?.heroData;
        }
        catch
        {
            return null;
        }
    }

    private static bool CanPlayerManageMogaoTarget(HeroData player, HeroData target)
    {
        if (player == target)
        {
            return true;
        }

        try
        {
            return IsPlayerSectLeader(player) &&
                player.belongForceID >= 0 &&
                target.belongForceID == player.belongForceID &&
                !target.dead &&
                !target.inPrison;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsPlayerSectLeader(HeroData player)
    {
        try
        {
            return player.PlayerLeadForce();
        }
        catch
        {
            return false;
        }
    }

    private static MogaoForgetMode GetMogaoForgetMode(MethodBase? method)
    {
        var methodName = method?.Name ?? string.Empty;
        if (methodName.IndexOf("RemoveSkill", StringComparison.Ordinal) >= 0)
        {
            return MogaoForgetMode.Skill;
        }

        return methodName.IndexOf("RemoveTag", StringComparison.Ordinal) >= 0
            ? MogaoForgetMode.Talent
            : MogaoForgetMode.None;
    }

    private static string GetMogaoForgetLabel(MogaoForgetMode mode)
    {
        return mode == MogaoForgetMode.Skill ? "武学" : "天赋";
    }

    private static bool IsActiveMogaoDiscipleForget(MogaoForgetMode mode, HeroData? player)
    {
        return player != null &&
            _mogaoActiveMode == mode &&
            _mogaoForgetTarget != null &&
            _mogaoForgetTarget != player &&
            CanPlayerManageMogaoTarget(player, _mogaoForgetTarget);
    }

    private static bool MogaoSkillChoosePrefix(PlotController __instance, out bool __state)
    {
        var player = TryGetPlayerHero();
        var target = _mogaoForgetTarget;
        if (_mogaoActiveMode == MogaoForgetMode.Skill && player != null && target != null &&
            CanPlayerManageMogaoTarget(player, target))
        {
            __state = false;
            try
            {
                ShowMogaoSkillForgetChooser(__instance, target);
                return false;
            }
            catch (Exception ex)
            {
                LoggerInstance.LogWarning($"Mogao expanded skill chooser failed: {DescribeCompatibilityException(ex)}");
                PushPlayerLog("非零武学列表打开失败，已恢复原版列表");
                ResetMogaoForgetState();
                return true;
            }
        }

        __state = BeginMogaoPlayerOverride(MogaoForgetMode.Skill);
        return true;
    }

    private static void ShowMogaoSkillForgetChooser(PlotController controller, HeroData target)
    {
        var chooseController = ChooseController.Instance ??
            throw new InvalidOperationException("ChooseController unavailable.");
        var parameters = new Il2CppSystem.Collections.Generic.List<Il2CppSystem.Object?>();
        parameters.Add(BoxMogaoChooseInt(target.heroID));
        parameters.Add(null);
        parameters.Add(BoxMogaoChooseInt(-1));
        parameters.Add(BoxMogaoChooseInt(-1));
        parameters.Add(BoxMogaoChooseInt(0));
        parameters.Add(BoxMogaoChooseInt(10));
        chooseController.ShowChoosePanel(
            ChooseType.HeroSkill,
            parameters,
            controller.gameObject,
            nameof(PlotController.SpeRemoveSkillChoosen),
            null,
            ChooseFilterType.None,
            null,
            null);
    }

    private static Il2CppSystem.Object BoxMogaoChooseInt(int value)
    {
        return new Il2CppSystem.Int32 { m_value = value }.BoxIl2CppObject();
    }

    private static bool MogaoSkillStartPrefix(PlotController __instance, out bool __state)
    {
        var player = TryGetPlayerHero();
        if (IsActiveMogaoDiscipleForget(MogaoForgetMode.Skill, player))
        {
            __state = false;
            TryStartMogaoDiscipleForget(__instance, MogaoForgetMode.Skill, string.Empty, player!);
            return false;
        }

        __state = BeginMogaoPlayerOverride(MogaoForgetMode.Skill);
        return true;
    }

    private static bool MogaoTagStartPrefix(PlotController __instance, string param, out bool __state)
    {
        var player = TryGetPlayerHero();
        if (IsActiveMogaoDiscipleForget(MogaoForgetMode.Talent, player))
        {
            __state = false;
            TryStartMogaoDiscipleForget(__instance, MogaoForgetMode.Talent, param, player!);
            return false;
        }

        __state = BeginMogaoPlayerOverride(MogaoForgetMode.Talent);
        return true;
    }

    private static bool TryStartMogaoDiscipleForget(
        PlotController controller,
        MogaoForgetMode mode,
        string param,
        HeroData player)
    {
        var target = _mogaoForgetTarget;
        if (target == null || target == player || !CanPlayerManageMogaoTarget(player, target))
        {
            ResetMogaoForgetState();
            PushPlayerLog("弟子遗忘操作已失效，请重新选择");
            return false;
        }

        try
        {
            var applied = mode == MogaoForgetMode.Skill
                ? ApplyMogaoDiscipleSkillForget(target, controller.plotInteractSkill)
                : ApplyMogaoDiscipleTalentForget(target, param);
            if (!applied)
            {
                PushPlayerLog($"{TryGetHeroName(target)} 没有可遗忘的{GetMogaoForgetLabel(mode)}");
                return false;
            }

            controller.HideInteractUI();
            PushPlayerLog($"{TryGetHeroName(target)} 已直接遗忘{GetMogaoForgetLabel(mode)}");
            return true;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Mogao direct disciple forgetting failed: {DescribeCompatibilityException(ex)}");
            PushPlayerLog("弟子遗忘操作失败，请重新尝试");
            return false;
        }
        finally
        {
            ResetMogaoForgetState();
        }
    }

    private static bool ApplyMogaoDiscipleTalentForget(HeroData target, string param)
    {
        if (!int.TryParse(param, out var tagId) || target.FindTag(tagId) == null)
        {
            return false;
        }

        target.RemoveTag(tagId, true);
        return target.FindTag(tagId) == null;
    }

    private static bool ApplyMogaoDiscipleSkillForget(HeroData target, KungfuSkillLvData? selectedSkill)
    {
        if (selectedSkill == null)
        {
            return false;
        }

        var skill = target.FindSkill(selectedSkill.skillID);
        if (skill == null)
        {
            return false;
        }

        var talentPointReward = GetMogaoSkillTalentPointReward(target, skill);
        var talentPointsBefore = target.heroTagPoint;
        target.LoseSkill(skill);
        if (target.FindSkill(skill.skillID) != null)
        {
            return false;
        }

        RollbackMogaoSkillLevelReward(target, talentPointReward, talentPointsBefore);
        return true;
    }

    private static void MogaoSkillFinishPrefix(string param, out MogaoSkillFinishState __state)
    {
        var target = _mogaoActiveMode == MogaoForgetMode.Skill && _mogaoForgetTarget != null
            ? _mogaoForgetTarget
            : TryGetPlayerHero();
        var scopeEntered = BeginMogaoPlayerOverride(MogaoForgetMode.Skill);
        KungfuSkillLvData? skill = null;
        var skillId = -1;
        if (target != null && int.TryParse(param, out skillId))
        {
            skill = target.FindSkill(skillId);
        }

        __state = new MogaoSkillFinishState
        {
            ScopeEntered = scopeEntered,
            Target = target,
            SkillId = skillId,
            TalentPointReward = target == null ? 0f : GetMogaoSkillTalentPointReward(target, skill),
            TalentPointsBefore = target == null ? 0f : target.heroTagPoint
        };
    }

    private static void MogaoSkillFinishPostfix(MogaoSkillFinishState __state)
    {
        EndMogaoPlayerOverride(__state.ScopeEntered);
        CompleteMogaoSkillRollback(__state);
        ResetMogaoForgetState();
    }

    private static Exception? MogaoSkillFinishFinalizer(Exception? __exception, MogaoSkillFinishState __state)
    {
        if (__exception != null)
        {
            EndMogaoPlayerOverride(__state.ScopeEntered);
            CompleteMogaoSkillRollback(__state);
            ResetMogaoForgetState();
        }

        return __exception;
    }

    private static void CompleteMogaoSkillRollback(MogaoSkillFinishState state)
    {
        if (state.RollbackApplied || state.Target == null || state.SkillId < 0 ||
            state.Target.FindSkill(state.SkillId) != null)
        {
            return;
        }

        RollbackMogaoSkillLevelReward(state.Target, state.TalentPointReward, state.TalentPointsBefore);
        state.RollbackApplied = true;
    }

    private static float GetMogaoSkillTalentPointReward(HeroData target, KungfuSkillLvData? skill)
    {
        if (skill == null)
        {
            return 0f;
        }

        try
        {
            var skillData = skill.DataBase();
            if (skillData == null)
            {
                return 0f;
            }

            var rareLv = skillData.rareLv;
            var nativeReward = skill.lv >= 10 ? Mathf.Pow(2f, rareLv) : 0f;
            var configuredReward = GetConfiguredSkillTalentGrantReward(target, skill, rareLv);
            return nativeReward + configuredReward;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning(
                $"Could not resolve completed martial-skill talent reward for {TryGetSkillName(skill)}: " +
                DescribeCompatibilityException(ex));
            return 0f;
        }
    }

    private static float GetConfiguredSkillTalentGrantReward(
        HeroData target,
        KungfuSkillLvData skill,
        int rareLv)
    {
        if (!TryGetSkillTalentGrantSettings(
                out var enabled,
                out var levelThreshold,
                out var tierPointMultiplier,
                out var playerOnly) ||
            !enabled ||
            levelThreshold <= 0 ||
            skill.lv < levelThreshold)
        {
            return 0f;
        }

        if (playerOnly)
        {
            var targetId = TryGetHeroId(target);
            var playerId = TryGetHeroId(TryGetPlayerHero());
            if (!targetId.HasValue || !playerId.HasValue || targetId.Value != playerId.Value)
            {
                return 0f;
            }
        }

        var skillTier = Math.Max(1, rareLv);
        return Mathf.Max(
            1f,
            Mathf.Round(Mathf.Max(1f, skillTier * Mathf.Max(0f, tierPointMultiplier))));
    }

    private static bool TryGetSkillTalentGrantSettings(
        out bool enabled,
        out int levelThreshold,
        out float tierPointMultiplier,
        out bool playerOnly)
    {
        enabled = false;
        levelThreshold = 0;
        tierPointMultiplier = 0f;
        playerOnly = true;

        try
        {
            var pluginType = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType("LongYinSkillTalentGrantPlugin", false))
                .FirstOrDefault(type => type != null);
            if (pluginType == null)
            {
                return false;
            }

            var enabledValue = TryConvertToBool(GetLoadedPluginConfigValue(pluginType, "_enabled"));
            var levelThresholdValue = TryConvertToInt(GetLoadedPluginConfigValue(pluginType, "_levelThreshold"));
            var tierPointMultiplierValue = TryConvertToFloat(GetLoadedPluginConfigValue(pluginType, "_tierPointMultiplier"));
            var playerOnlyValue = TryConvertToBool(GetLoadedPluginConfigValue(pluginType, "_playerOnly"));
            if (!enabledValue.HasValue || !levelThresholdValue.HasValue ||
                !tierPointMultiplierValue.HasValue || !playerOnlyValue.HasValue)
            {
                return false;
            }

            enabled = enabledValue.Value;
            levelThreshold = levelThresholdValue.Value;
            tierPointMultiplier = tierPointMultiplierValue.Value;
            playerOnly = playerOnlyValue.Value;
            return true;
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning(
                "Could not read LongYinSkillTalentGrant runtime settings: " +
                DescribeCompatibilityException(ex));
            return false;
        }
    }

    private static object? GetLoadedPluginConfigValue(Type pluginType, string fieldName)
    {
        var configEntry = pluginType
            .GetField(fieldName, BindingFlags.Static | BindingFlags.NonPublic)
            ?.GetValue(null);
        return configEntry == null
            ? null
            : configEntry.GetType()
                .GetProperty("Value", BindingFlags.Instance | BindingFlags.Public)
                ?.GetValue(configEntry);
    }

    private static void RollbackMogaoSkillLevelReward(
        HeroData target,
        float talentPointReward,
        float talentPointsBefore)
    {
        if (talentPointReward <= 0f)
        {
            return;
        }

        target.heroTagPoint = talentPointsBefore - talentPointReward;
    }

    private static bool BeginMogaoPlayerOverride(MogaoForgetMode mode)
    {
        if (!_mogaoDiscipleForgettingEnabled.Value || !_mogaoDiscipleForgetHooksReady || mode == MogaoForgetMode.None ||
            _mogaoForgetTarget == null || _mogaoActiveMode != mode)
        {
            return false;
        }

        _mogaoPlayerOverrideDepth++;
        _mogaoPlayerOverrideFrame = Time.frameCount;
        return true;
    }

    private static void EndMogaoPlayerOverride(bool scopeEntered)
    {
        if (!scopeEntered)
        {
            return;
        }

        _mogaoPlayerOverrideDepth = Math.Max(0, _mogaoPlayerOverrideDepth - 1);
        if (_mogaoPlayerOverrideDepth == 0)
        {
            _mogaoPlayerOverrideFrame = -1;
        }
    }

    private static void ResetMogaoForgetState()
    {
        _mogaoPendingTargetMode = MogaoForgetMode.None;
        _mogaoActiveMode = MogaoForgetMode.None;
        _mogaoPickerSelectedHero = null;
        _mogaoForgetTarget = null;
        _mogaoBuildingController = null;
        _mogaoPickerSelectionInProgress = false;
        _mogaoContinueOriginalEntry = false;
        _mogaoPlayerOverrideDepth = 0;
        _mogaoPlayerOverrideFrame = -1;
    }
}
