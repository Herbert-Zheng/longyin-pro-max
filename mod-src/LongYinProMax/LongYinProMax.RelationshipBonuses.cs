public sealed partial class LongYinProMaxPlugin
{
    private static void TryObservePlayerMoneyChange()
    {
        var player = TryGetPlayerHero();
        var heroId = TryGetHeroId(player);
        var currentMoney = TryGetHeroMoney(player);
        if (player == null || !heroId.HasValue || !currentMoney.HasValue)
        {
            _lastObservedPlayerMoney = null;
            _lastObservedPlayerMoneyHeroId = int.MinValue;
            return;
        }

        if (_lastObservedPlayerMoneyHeroId != heroId.Value || !_lastObservedPlayerMoney.HasValue)
        {
            _lastObservedPlayerMoneyHeroId = heroId.Value;
            _lastObservedPlayerMoney = currentMoney.Value;
            return;
        }

        var delta = currentMoney.Value - _lastObservedPlayerMoney.Value;
        _lastObservedPlayerMoney = currentMoney.Value;
        if (_applyingLuckyMoneyBonus || delta == 0)
        {
            return;
        }

        var hitChancePercent = ClampPercent(_luckyMoneyHitChancePercent.Value);
        if (hitChancePercent <= 0)
        {
            return;
        }

        var roll = Random.Next(1, 101);
        if (roll > hitChancePercent)
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo($"Lucky money miss: roll {roll} > {hitChancePercent} for observed delta {delta}.");
            }
            return;
        }

        var changedAmount = Math.Abs(delta);
        var rebatePercent = Random.Next(LuckyMoneyMinPercent, LuckyMoneyMaxPercent + 1);
        var rebateAmount = Mathf.Clamp(Mathf.RoundToInt(changedAmount * (rebatePercent / 100f)), 1, changedAmount);
        if (rebateAmount <= 0)
        {
            return;
        }

        try
        {
            _applyingLuckyMoneyBonus = true;
            player.ChangeMoney(rebateAmount, false);
            _lastObservedPlayerMoney = TryGetHeroMoney(player) ?? currentMoney.Value + rebateAmount;
        }
        finally
        {
            _applyingLuckyMoneyBonus = false;
        }

        var isSpend = delta < 0;
        PushPlayerLog(isSpend
            ? $"感谢你长期光顾，现金回扣 {rebateAmount}"
            : $"你这个东西比想象的好，多给你 {rebateAmount}");
        LoggerInstance.LogInfo(
            $"Lucky money bonus applied without patching ChangeMoney: kind={(isSpend ? "spend" : "income")}, base={changedAmount}, bonus={rebateAmount}, percent={rebatePercent}, chance={hitChancePercent}, roll={roll}.");
    }

    private static void ChangeFamePrefix(HeroData __instance, object? __0, out FameChangeState __state)
    {
        __state = new FameChangeState();
        if (!_relationshipFeaturesEnabled.Value || !_teamFameShareEnabled.Value ||
            Mathf.Clamp(_teamFameSharePercent.Value, 0f, 100f) <= 0f)
        {
            return;
        }

        var requestedDelta = TryConvertToFloat(__0) ?? 0f;
        __state = new FameChangeState
        {
            IsEligible = !_applyingTeamFameShare && requestedDelta > 0f && IsPlayerHero(__instance),
            RequestedDelta = requestedDelta,
            FameBefore = TryReadFame(__instance)
        };
    }

    private static void ChangeFamePostfix(HeroData __instance, object? __0, FameChangeState __state)
    {
        if (!_relationshipFeaturesEnabled.Value || !_teamFameShareEnabled.Value || !__state.IsEligible)
        {
            return;
        }

        var actualGain = ResolvePositiveFloatGain(__state.RequestedDelta, __state.FameBefore, TryReadFame(__instance));
        if (actualGain <= 0.001f)
        {
            return;
        }

        TryApplyTeamFameShare(__instance, actualGain);
    }

    private static void ChangeFavorPrefix(HeroData __instance, ref float num, out RelationshipBonusState __state)
    {
        __state = new RelationshipBonusState();
        if (!_relationshipFeaturesEnabled.Value || !_relationshipBonusHooksReady ||
            _applyingTeamAutoFavor || num <= 0f || IsPlayerHero(__instance))
        {
            return;
        }

        var hitChancePercent = ClampPercent(_extraRelationshipGainChancePercent.Value);
        if (hitChancePercent <= 0)
        {
            return;
        }

        var roll = Random.Next(1, 101);
        if (roll > hitChancePercent)
        {
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo($"Relationship bonus miss: roll {roll} > {hitChancePercent} for favor gain {SafeFormatValue(num)}.");
            }

            return;
        }

        var originalGain = num;
        num *= 2f;

        var messageTemplate = RelationshipBonusMessages[Random.Next(RelationshipBonusMessages.Length)];
        var message = string.Format(messageTemplate, SafeFormatValue(originalGain));
        __state = new RelationshipBonusState
        {
            IsApplied = true,
            OriginalGain = originalGain,
            AppliedGain = num,
            ChancePercent = hitChancePercent,
            Roll = roll,
            Message = message
        };
    }

    private static void ChangeFavorPostfix(HeroData __instance, RelationshipBonusState? __state)
    {
        if (!_relationshipFeaturesEnabled.Value || __state == null || !__state.IsApplied)
        {
            return;
        }

        QueueDeferredRelationshipBonusLog(__state.Message);
        LoggerInstance.LogInfo(
            $"Relationship bonus applied: hero={TryGetHeroName(__instance)}, gain {SafeFormatValue(__state.OriginalGain)} -> {SafeFormatValue(__state.AppliedGain)}, chance={__state.ChancePercent}, roll={__state.Roll}.");
    }

    private static void QueueDeferredRelationshipBonusLog(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        if (DeferredRelationshipBonusLogs.Count >= MaxDeferredRelationshipBonusLogs)
        {
            DeferredRelationshipBonusLogs.Dequeue();
            LoggerInstance.LogWarning("Deferred relationship bonus message queue was full; discarded the oldest notification.");
        }

        DeferredRelationshipBonusLogs.Enqueue(new DeferredPlayerLogEntry
        {
            EarliestFrame = Time.frameCount + 1,
            Message = message
        });
    }

    private static void FlushDeferredRelationshipBonusLogs()
    {
        if (DeferredRelationshipBonusLogs.Count <= 0)
        {
            return;
        }

        var entry = DeferredRelationshipBonusLogs.Peek();
        if (entry.EarliestFrame > Time.frameCount)
        {
            return;
        }

        DeferredRelationshipBonusLogs.Dequeue();
        try
        {
            PushPlayerLog(entry.Message);
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to publish deferred relationship bonus message: {ex.Message}");
        }
    }

    private static void ResetDeferredRelationshipBonusLogs(string source)
    {
        if (DeferredRelationshipBonusLogs.Count <= 0)
        {
            return;
        }

        var discardedCount = DeferredRelationshipBonusLogs.Count;
        DeferredRelationshipBonusLogs.Clear();
        LoggerInstance.LogInfo($"Discarded {discardedCount} deferred relationship bonus message(s) from {source}.");
    }
}
