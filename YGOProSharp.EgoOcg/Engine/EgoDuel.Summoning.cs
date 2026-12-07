using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

public sealed partial class EgoDuel
{
    // ==================== 通常/上级/反转/特殊/灵摆召唤与分步结算 ====================

    public bool CanPlayerSpecialSummon(
        int sumPlayer,
        EgoCard? card = null,
        EgoSummonType sumType = EgoSummonType.Special,
        CardPosition sumPos = CardPosition.FaceUp,
        int targetPlayer = -1,
        EgoEffect? reasonEffect = null)
    {
        if ((uint)sumPlayer > 1U)
            return false;

        int destPlayer = targetPlayer is 0 or 1 ? targetPlayer : sumPlayer;
        EgoEffect? se = reasonEffect ?? Chains.ActiveContextLink?.Effect;

        if (card is not null && HasUsedSpSummonOnce(sumPlayer, card.SpSummonOnceCode))
            return false;

        foreach (EgoEffect lockEff in EnumeratePlayerEffects(sumPlayer, EgoEffectCode.CannotSpecialSummon))
        {
            if (card is null)
            {
                if (!LuaBridge.HasScriptCallback(lockEff.RawTarget) && lockEff.TargetFilter is null)
                    return false;
                continue;
            }

            if (LuaBridge.HasScriptCallback(lockEff.RawTarget))
            {
                // 对齐 ygopro-core field.cpp:is_player_can_spsummon：完整传递 7 参数 (e, c, sump, sumtype, sumpos, targetp, se)
                if (LuaBridge.EvaluateScriptPredicate(
                    lockEff.RawTarget!,
                    [lockEff, card, (long)sumPlayer, (long)(uint)sumType, (long)(int)sumPos, (long)destPlayer, se]))
                {
                    return false;
                }
            }
            else if (lockEff.TargetFilter is not null)
            {
                if (lockEff.TargetFilter(lockEff, card))
                    return false;
            }
            else
            {
                return false;
            }
        }

        return true;
    }

    public bool CanCardBeSpecialSummoned(
        EgoCard card,
        EgoEffect? sumEffect,
        EgoSummonType sumType,
        int sumPlayer,
        int targetPlayer,
        CardPosition pos,
        bool noCheck,
        bool noLimit)
    {
        if (card is null || !card.IsMonster || (uint)sumPlayer > 1U || (uint)targetPlayer > 1U)
            return false;

        if (!CanPlayerSpecialSummon(sumPlayer, card, sumType, pos, targetPlayer, sumEffect))
            return false;

        if (!noCheck && card.HasActiveEffect(EgoEffectCode.CannotSpecialSummon))
            return false;

        bool hasReviveLimit = card.ReviveLimitEnabled || card.HasActiveEffect(EgoEffectCode.ReviveLimit);
        bool isProperProc = IsProperProcedureSummon(card, sumType, sumEffect);

        // 苏生限制（EnableReviveLimit）：未正规出场过的额外/仪式/特殊召唤怪兽不可从墓地/除外（以及非正规途径）特殊召唤
        if (!noLimit && hasReviveLimit && !card.IsStatus(EgoCardStatus.ProcComplete) && !isProperProc)
        {
            if (card.Location is CardLocation.Grave or CardLocation.Removed ||
                (card.Location == CardLocation.Extra && card.IsFaceUp) ||
                card.IsExtraDeckMonster ||
                card.IsType(CardType.Ritual) ||
                card.IsType(CardType.SpSummon))
            {
                return false;
            }
        }

        // EFFECT_SPSUMMON_CONDITION（如“只能以融合召唤特殊召唤” / aux.FALSE）
        if (!noCheck)
        {
            foreach (EgoEffect condEff in card.EnumerateAppliedEffects(exactCode: EgoEffectCode.SpSummonCondition))
            {
                bool allowed;
                if (LuaBridge.HasScriptCallback(condEff.RawValue))
                {
                    allowed = LuaBridge.EvaluateScriptPredicate(
                        condEff.RawValue!,
                        [condEff, sumEffect, (long)sumPlayer, (long)(uint)sumType, (long)(int)pos, (long)targetPlayer]);
                }
                else
                {
                    allowed = condEff.EvaluateIntValue(card) != 0;
                }
                if (!allowed)
                    return false;
            }
        }

        return true;
    }

    internal static bool IsProperProcedureSummon(EgoCard card, EgoSummonType sumType, EgoEffect? reasonEffect)
    {
        if (reasonEffect?.Code is EgoEffectCode.SpSummonProc or EgoEffectCode.SpSummonProcG)
            return true;
        if (((uint)sumType & 1U) != 0) // SUMMON_VALUE_SELF = 1
            return true;
        if (card.IsType(CardType.Fusion) && (sumType & EgoSummonType.Fusion) == EgoSummonType.Fusion)
            return true;
        if (card.IsType(CardType.Synchro) && (sumType & EgoSummonType.Synchro) == EgoSummonType.Synchro)
            return true;
        if (card.IsType(CardType.Xyz) && (sumType & EgoSummonType.Xyz) == EgoSummonType.Xyz)
            return true;
        if (card.IsType(CardType.Link) && (sumType & EgoSummonType.Link) == EgoSummonType.Link)
            return true;
        if (card.IsType(CardType.Ritual) && (sumType & EgoSummonType.Ritual) == EgoSummonType.Ritual)
            return true;
        return false;
    }

    public bool SpecialSummonStep(
        EgoCard card,
        int targetPlayer,
        CardPosition position,
        EgoSummonType summonType = EgoSummonType.Special,
        int? sumPlayer = null,
        uint zone = 0xFFU,
        int? forcedSlot = null,
        bool noCheck = false,
        bool noLimit = false,
        EgoEffect? sumEffect = null)
    {
        if (card is null || (uint)targetPlayer > 1U)
            return false;

        int actualSummonPlayer = sumPlayer is 0 or 1 ? sumPlayer.Value : targetPlayer;
        EgoSummonType normalizedSumType = summonType == EgoSummonType.None ? EgoSummonType.Special : (summonType | EgoSummonType.Special);
        EgoEffect? effectiveReason = sumEffect ?? Chains.ActiveContextLink?.Effect;

        if (!CanCardBeSpecialSummoned(card, effectiveReason, normalizedSumType, actualSummonPlayer, targetPlayer, position, noCheck, noLimit))
            return false;

        int slot;
        if (forcedSlot is { } explicitSlot && explicitSlot >= 0)
        {
            uint disabledMask = BuildMonsterPlaceDisabledMask(actualSummonPlayer, targetPlayer, card, actualSummonPlayer, zone);
            int bitIdx = explicitSlot + (actualSummonPlayer == targetPlayer ? 0 : 16);
            slot = ((uint)bitIdx < 32U && (disabledMask & (1U << bitIdx)) == 0U)
                ? explicitSlot
                : Zones.FindFirstFreeMonsterZoneForSummon(targetPlayer, card, actualSummonPlayer, zone);
        }
        else
        {
            slot = Zones.FindFirstFreeMonsterZoneForSummon(targetPlayer, card, actualSummonPlayer, zone);
        }

        if (slot < 0)
            return false;

        CardLocation srcLoc = card.Location;
        Zones.MoveCard(card, targetPlayer, CardLocation.MonsterZone, slot, position, EgoReason.SpSummon);
        card.TurnId = TurnCount;
        card.SummonType = normalizedSumType;
        card.SummonLocation = srcLoc;
        card.SummonPlayer = actualSummonPlayer;
        card.ReasonEffect = effectiveReason;
        card.ReasonPlayer = actualSummonPlayer;
        card.Status |= EgoCardStatus.SpSummonStep | EgoCardStatus.Summoning | EgoCardStatus.SpSummonTurn;

        bool completesProc = IsProperProcedureSummon(card, normalizedSumType, effectiveReason) ||
                             (!card.ReviveLimitEnabled && !card.HasActiveEffect(EgoEffectCode.ReviveLimit) && !card.IsExtraDeckMonster && !card.IsType(CardType.Ritual) && !card.IsType(CardType.SpSummon));
        if (completesProc)
            card.Status |= EgoCardStatus.ProcComplete;

        if (!_stepSummoningBuffer.Contains(card))
            _stepSummoningBuffer.Add(card);

        MarkSpSummonOnceUsed(actualSummonPlayer, card.SpSummonOnceCode);
        EmitEvent(new EgoCardSummonedEvent(card, GameMessage.SpSummoning));
        return true;
    }

    public async ValueTask<bool> SpecialSummonStepAsync(
        EgoCard card,
        int targetPlayer,
        CardPosition allowedPositions,
        EgoSummonType summonType = EgoSummonType.Special,
        int? sumPlayer = null,
        uint zone = 0xFFU,
        bool noCheck = false,
        bool noLimit = false,
        CancellationToken ct = default,
        EgoEffect? sumEffect = null)
    {
        if (card is null || (uint)targetPlayer > 1U)
            return false;

        int actualSummonPlayer = sumPlayer is 0 or 1 ? sumPlayer.Value : targetPlayer;
        EgoSummonType normalizedSumType = summonType == EgoSummonType.None ? EgoSummonType.Special : (summonType | EgoSummonType.Special);
        EgoEffect? effectiveReason = sumEffect ?? Chains.ActiveContextLink?.Effect;

        if (!CanCardBeSpecialSummoned(card, effectiveReason, normalizedSumType, actualSummonPlayer, targetPlayer, allowedPositions, noCheck, noLimit))
            return false;

        if (!Interactions.HasActiveCoroutine)
            return SpecialSummonStep(card, targetPlayer, allowedPositions, normalizedSumType, actualSummonPlayer, zone, null, noCheck, noLimit, effectiveReason);

        CardPosition chosenPos = card.IsType(CardType.Link)
            ? CardPosition.FaceUpAttack
            : await SelectPositionAsync(actualSummonPlayer, card, allowedPositions == 0 ? CardPosition.FaceUp : allowedPositions, ct);

        int? chosenSlot = null;
        if (ShouldPromptZoneSelection)
        {
            uint disabledMask = BuildMonsterPlaceDisabledMask(actualSummonPlayer, targetPlayer, card, actualSummonPlayer, zone);
            if ((~disabledMask & ~GetStructuralInvalidPlaceMask()) == 0U)
                return false;

            int selPlayer = (uint)actualSummonPlayer <= 1U ? actualSummonPlayer : targetPlayer;
            uint hintCode = (chosenPos & CardPosition.FaceUp) != 0 ? card.Data.Code : 0U;
            EgoPlaceSelectedAnswer placeAns = await SelectPlaceAsync(selPlayer, 1, disabledMask, isDisableField: false, hintCode, ct);
            if (placeAns.Canceled || placeAns.Zones.Count == 0)
                return false;
            chosenSlot = placeAns.Zones[0].Sequence;
        }

        return SpecialSummonStep(card, targetPlayer, chosenPos, normalizedSumType, actualSummonPlayer, zone, chosenSlot, noCheck, noLimit, effectiveReason);
    }

    /// <summary>
    /// 完成分步特殊召唤结算（对应 <c>Duel.SpecialSummonComplete</c>）：
    /// 将所有缓冲在 <c>_stepSummoningBuffer</c> 中的怪兽统一置为效果生效，更新 <see cref="LastOperatedGroup"/>，
    /// 并合并派发**一次**包含全部同时出场怪兽的 <c>EVENT_SPSUMMON_SUCCESS</c>。
    /// </summary>
    public int SpecialSummonComplete()
    {
        if (_stepSummoningBuffer.Count == 0)
            return 0;

        List<EgoCard> completed = [.. _stepSummoningBuffer];
        _stepSummoningBuffer.Clear();

        List<EgoCard> usedMaterials = [];
        int primaryPlayer = completed[0].SummonPlayer;
        if ((uint)primaryPlayer <= 1U)
            Players[primaryPlayer].SpecialSummonsUsedThisTurn++;
        MarkPhaseActivity();

        for (int i = 0; i < completed.Count; i++)
        {
            EgoCard c = completed[i];
            c.Status &= ~(EgoCardStatus.SpSummonStep | EgoCardStatus.Summoning);
            c.Status |= EgoCardStatus.EffectEnabled;
            RecordCardActivity(c.SummonPlayer, (int)EgoActivityType.Summon, c);
            RecordCardActivity(c.SummonPlayer, (int)EgoActivityType.SpSummon, c);
            for (int m = 0; m < c.SummonMaterials.Count; m++)
            {
                if (!usedMaterials.Contains(c.SummonMaterials[m]))
                    usedMaterials.Add(c.SummonMaterials[m]);
            }
        }

        EgoGroup summonedGroup = new(completed);
        LastOperatedGroup = summonedGroup;

        EventBus.BeginActionStep();
        EventBus.EnterCompoundAction();
        try
        {
            if (usedMaterials.Count > 0)
            {
                EgoGroup matGrp = new(usedMaterials);
                EgoReason matReason = EgoReason.Material | EgoReason.SpSummon;
                if ((completed[0].SummonType & EgoSummonType.Fusion) == EgoSummonType.Fusion) matReason |= EgoReason.Fusion;
                else if ((completed[0].SummonType & EgoSummonType.Synchro) == EgoSummonType.Synchro) matReason |= EgoReason.Synchro;
                else if ((completed[0].SummonType & EgoSummonType.Xyz) == EgoSummonType.Xyz) matReason |= EgoReason.Xyz;
                else if ((completed[0].SummonType & EgoSummonType.Link) == EgoSummonType.Link) matReason |= EgoReason.Link;
                else if ((completed[0].SummonType & EgoSummonType.Ritual) == EgoSummonType.Ritual) matReason |= EgoReason.Ritual;

                for (int i = 0; i < usedMaterials.Count; i++)
                    usedMaterials[i].Reason |= matReason;
                EventBus.RaiseGroup(EgoEffectCode.EventBeMaterial, primaryPlayer, matGrp, matReason);
            }

            EventBus.RaiseGroup(EgoEffectCode.EventSpSummonSuccess, completed[0].Controller, summonedGroup, EgoReason.SpSummon);
        }
        finally
        {
            EventBus.ExitCompoundAction();
        }

        AdjustSelfDestroy();
        return completed.Count;
    }

    public bool SpecialSummon(
        EgoCard card,
        int targetPlayer,
        CardPosition position,
        EgoSummonType summonType = EgoSummonType.Special,
        int? sumPlayer = null,
        uint zone = 0xFFU,
        int? forcedSlot = null,
        bool noCheck = false,
        bool noLimit = false,
        EgoEffect? sumEffect = null)
    {
        if (!SpecialSummonStep(card, targetPlayer, position, summonType, sumPlayer, zone, forcedSlot, noCheck, noLimit, sumEffect))
            return false;
        return SpecialSummonComplete() > 0;
    }

    public async ValueTask<bool> SpecialSummonAsync(
        EgoCard card,
        int targetPlayer,
        CardPosition allowedPositions,
        EgoSummonType summonType = EgoSummonType.Special,
        int? sumPlayer = null,
        uint zone = 0xFFU,
        CancellationToken ct = default,
        bool noCheck = false,
        bool noLimit = false,
        EgoEffect? sumEffect = null)
    {
        if (!await SpecialSummonStepAsync(card, targetPlayer, allowedPositions, summonType, sumPlayer, zone, noCheck, noLimit, ct, sumEffect))
            return false;
        return SpecialSummonComplete() > 0;
    }

    public async ValueTask<int> SpecialSummonGroupAsync(
        EgoGroup group,
        int targetPlayer,
        CardPosition allowedPositions,
        EgoSummonType summonType,
        int sumPlayer,
        uint zone,
        bool noCheck,
        bool noLimit,
        CancellationToken ct = default,
        EgoEffect? sumEffect = null)
    {
        if (group is null || group.Count == 0)
            return 0;

        foreach (EgoCard c in group.ToList())
            _ = await SpecialSummonStepAsync(c, targetPlayer, allowedPositions, summonType, sumPlayer, zone, noCheck, noLimit, ct, sumEffect);

        return SpecialSummonComplete();
    }

    public bool SpecialSummonRule(int player, EgoCard card, EgoSummonType sumType = EgoSummonType.Special)
    {
        if (card is null || (uint)player > 1U)
            return false;
        List<EgoEffect> procs = FindUsableSpSummonProcs(player, card, sumType);
        if (procs.Count > 0)
        {
            ExecuteSpecialSummonProc(card, fallback: null, forcedProc: procs[0]);
            return true;
        }
        return SpecialSummon(card, player, CardPosition.FaceUpAttack, sumType == EgoSummonType.None ? EgoSummonType.Special : sumType, player);
    }

    // ==================== 规则特殊召唤手续（EFFECT_SPSUMMON_PROC & 灵摆召唤） ====================

    internal List<EgoEffect> FindUsableSpSummonProcs(int player, EgoCard card, EgoSummonType requiredType = EgoSummonType.None)
    {
        List<EgoEffect> usable = [];
        if (card is null || (uint)player > 1U)
            return usable;
        if (HasUsedSpSummonOnce(player, card.SpSummonOnceCode))
            return usable;

        for (int i = 0; i < card.Effects.Count; i++)
        {
            EgoEffect eff = card.Effects[i];
            if (!eff.IsActive || eff.Code != EgoEffectCode.SpSummonProc)
                continue;
            if (!eff.IsInRange(card.Location))
                continue;
            if (!Chains.CanUseEffectCountLimit(player, eff))
                continue;

            int destPlayer = eff.IsHasProperty(EgoEffectFlag.SpSumParam) && eff.TargetRangeOpp == 1 ? (1 - player) : player;
            CardPosition allowedPos = eff.IsHasProperty(EgoEffectFlag.SpSumParam) && eff.TargetRangeSelf != 0
                ? (CardPosition)eff.TargetRangeSelf
                : CardPosition.FaceUpAttack;
            EgoSummonType procSumType = (EgoSummonType)eff.EvaluateIntValue(card) | EgoSummonType.Special;
            if (requiredType != EgoSummonType.None && (procSumType & requiredType) != requiredType)
                continue;

            if (!CanPlayerSpecialSummon(player, card, procSumType, allowedPos, destPlayer, eff))
                continue;
            if (card.HasActiveEffect(EgoEffectCode.CannotSpecialSummon))
                continue;

            if (eff.Condition is not null)
            {
                EgoEffectContext ctx = new()
                {
                    Duel = this,
                    Effect = eff,
                    Handler = card,
                    TriggerPlayer = player
                };
                if (!eff.Condition(ctx))
                    continue;
            }
            else
            {
                int availZones = card.Location == CardLocation.Extra
                    ? Zones.CountFreeExtraDeckZones(destPlayer, card)
                    : Zones.CountFreeMonsterZones(destPlayer);
                if (availZones <= 0)
                    continue;
            }
            usable.Add(eff);
        }
        return usable;
    }

    private bool TryGetPendulumScaleEntry(int player, out EgoCard? leftScaleCard)
    {
        leftScaleCard = null;
        if ((Flags & EgoDuelFlags.PZone) == 0 || _pendulumSummonedThisTurn || (uint)player > 1U)
            return false;

        (int pLeft, int pRight) = Zones.GetPendulumZoneSlots();
        EgoPlayerField pf = Players[player];
        EgoCard? left = (uint)pLeft < (uint)pf.SpellZones.Length ? pf.SpellZones[pLeft] : null;
        EgoCard? right = (uint)pRight < (uint)pf.SpellZones.Length ? pf.SpellZones[pRight] : null;
        if (left is not { IsInPendulumZone: true, IsFaceUp: true } || right is not { IsInPendulumZone: true, IsFaceUp: true })
            return false;

        List<EgoCard> candidates = CollectPendulumSummonCandidates(player, left, right);
        if (candidates.Count == 0)
            return false;

        leftScaleCard = left;
        return true;
    }

    private List<EgoCard> CollectPendulumSummonCandidates(int player, EgoCard leftScale, EgoCard rightScale)
    {
        List<EgoCard> result = [];
        uint s1 = leftScale.GetLeftScale();
        uint s2 = rightScale.GetRightScale();
        uint minScale = Math.Min(s1, s2);
        uint maxScale = Math.Max(s1, s2);
        if (maxScale <= minScale + 1)
            return result;

        EgoPlayerField pf = Players[player];
        int freeMain = Zones.CountFreeMonsterZones(player);
        int freeEx = Zones.CountFreeExtraDeckZones(player);

        foreach (EgoCard c in pf.Hand)
        {
            if (!c.IsMonster || freeMain <= 0)
                continue;
            uint lv = c.GetLevel();
            if (lv > minScale && lv < maxScale &&
                CanCardBeSpecialSummoned(c, leftScale.Effects.FirstOrDefault(), EgoSummonType.Pendulum, player, player, CardPosition.FaceUp, noCheck: false, noLimit: false))
            {
                result.Add(c);
            }
        }

        foreach (EgoCard c in pf.Extra)
        {
            if (!c.IsMonster || !c.IsFaceUp || !c.IsType(CardType.Pendulum) || freeEx <= 0)
                continue;
            uint lv = c.GetLevel();
            if (lv > minScale && lv < maxScale &&
                CanCardBeSpecialSummoned(c, leftScale.Effects.FirstOrDefault(), EgoSummonType.Pendulum, player, player, CardPosition.FaceUp, noCheck: false, noLimit: false))
            {
                result.Add(c);
            }
        }
        return result;
    }

    private void ExecutePendulumSummon(int player, EgoCard scaleEntry, EgoPendingPrompt? fallback)
    {
        (int pLeft, int pRight) = Zones.GetPendulumZoneSlots();
        EgoPlayerField pf = Players[player];
        EgoCard? left = (uint)pLeft < (uint)pf.SpellZones.Length ? pf.SpellZones[pLeft] : null;
        EgoCard? right = (uint)pRight < (uint)pf.SpellZones.Length ? pf.SpellZones[pRight] : null;
        if (left is null || right is null)
        {
            RejectAndRetry(fallback);
            return;
        }

        List<EgoCard> candidates = CollectPendulumSummonCandidates(player, left, right);
        int maxCount = Math.Min(candidates.Count, Math.Max(1, Zones.CountFreeMonsterZones(player) + ((Flags & EgoDuelFlags.EmZone) != 0 ? 1 : 0)));
        if (candidates.Count == 0 || maxCount <= 0)
        {
            RejectAndRetry(fallback);
            return;
        }

        _ = scaleEntry;
        bool succeeded = false;
        EgoPendingPrompt? suspended = Interactions.StartAndPump(
            async ct =>
            {
                IReadOnlyList<EgoCard> chosen = await SelectCardsAsync(player, candidates, 1, maxCount, cancelable: true, "pendulum_summon", ct);
                if (chosen.Count == 0)
                    return;

                int exChosen = chosen.Count(static c => c.Location == CardLocation.Extra);
                if (exChosen > Math.Max(1, Zones.CountFreeExtraDeckZones(player)))
                    return;

                _pendulumSummonedThisTurn = true;
                int summoned = await SpecialSummonGroupAsync(new EgoGroup(chosen), player, CardPosition.FaceUp, EgoSummonType.Pendulum, player, 0xFFU, noCheck: false, noLimit: false, ct);
                succeeded = summoned > 0;
            },
            onCompleted: () =>
            {
                if (!succeeded && !IsEnded && fallback is not null)
                    RejectAndRetry(fallback);
                else if (succeeded && !IsEnded)
                    EventBus.TryProcessPendingTriggers(EgoChainContinuation.IdleMainPhase);
            });

        if (suspended is not null)
            IssuePrompt(suspended);
    }

    private void ExecuteSpecialSummonProc(EgoCard card, EgoPendingPrompt? fallback, EgoEffect? forcedProc = null)
    {
        if (forcedProc is null && card.Location == CardLocation.SpellZone && card.IsInPendulumZone)
        {
            ExecutePendulumSummon(TurnPlayer, card, fallback);
            return;
        }

        List<EgoEffect> procs = forcedProc is not null ? [forcedProc] : FindUsableSpSummonProcs(TurnPlayer, card);
        if (procs.Count == 0)
        {
            // 严禁在无合法 SpSummonProc 时回退白送特殊召唤！
            RejectAndRetry(fallback);
            return;
        }

        bool needsCoroutine = procs.Count > 1 ||
                              procs.Any(static p => p.AsyncTarget is not null || p.AsyncOperation is not null || p.IsHasProperty(EgoEffectFlag.SpSumParam)) ||
                              ShouldPromptZoneSelection;

        (int DestPlayer, CardPosition AllowedPos, EgoSummonType SumType) ResolveProcSpec(EgoEffect proc)
        {
            int destPlayer = proc.IsHasProperty(EgoEffectFlag.SpSumParam) && proc.TargetRangeOpp == 1 ? (1 - TurnPlayer) : TurnPlayer;
            CardPosition allowedPos = proc.IsHasProperty(EgoEffectFlag.SpSumParam) && proc.TargetRangeSelf != 0
                ? (CardPosition)proc.TargetRangeSelf
                : CardPosition.FaceUp;
            EgoSummonType st = (EgoSummonType)proc.EvaluateIntValue(card);
            EgoSummonType sumType = st == EgoSummonType.None ? EgoSummonType.Special : (st | EgoSummonType.Special);
            return (destPlayer, allowedPos, sumType);
        }

        if (needsCoroutine)
        {
            bool passed = true;
            EgoPendingPrompt? suspended = Interactions.StartAndPump(
                async ct =>
                {
                    EgoEffect proc = procs[0];
                    if (procs.Count > 1)
                    {
                        List<string> descs = [.. procs.Select(static p => p.Description.ToString(System.Globalization.CultureInfo.InvariantCulture))];
                        int optIdx = await SelectOptionAsync(TurnPlayer, descs, null, ct);
                        proc = procs[Math.Clamp(optIdx, 0, procs.Count - 1)];
                    }

                    (int destPlayer, CardPosition allowedPos, EgoSummonType sumType) = ResolveProcSpec(proc);
                    EgoEffectContext ctx = new()
                    {
                        Duel = this,
                        Effect = proc,
                        Handler = card,
                        TriggerPlayer = TurnPlayer
                    };

                    if (proc.AsyncTarget is not null && !await proc.AsyncTarget(ctx, ct))
                    {
                        passed = false;
                        return;
                    }
                    if (proc.Target is not null && !proc.Target(ctx))
                    {
                        passed = false;
                        return;
                    }
                    if (proc.AsyncOperation is not null)
                        await proc.AsyncOperation(ctx, ct);
                    else
                        proc.Operation?.Invoke(ctx);

                    Chains.RecordEffectUsage(TurnPlayer, proc);
                    if (!IsEnded)
                    {
                        if (!await SpecialSummonAsync(card, destPlayer, allowedPos, sumType, TurnPlayer, 0xFFU, ct, noCheck: false, noLimit: false, sumEffect: proc))
                            passed = false;
                    }
                },
                onCompleted: () =>
                {
                    if (!passed && !IsEnded)
                        PromptIdleCommands();
                    else if (passed && !IsEnded)
                        EventBus.TryProcessPendingTriggers(EgoChainContinuation.IdleMainPhase);
                });

            if (suspended is not null)
                IssuePrompt(suspended);
            return;
        }

        EgoEffect syncProc = procs[0];
        (int syncDest, CardPosition syncPos, EgoSummonType syncSumType) = ResolveProcSpec(syncProc);
        EgoEffectContext syncCtx = new()
        {
            Duel = this,
            Effect = syncProc,
            Handler = card,
            TriggerPlayer = TurnPlayer
        };

        if (syncProc.Target is not null && !syncProc.Target(syncCtx))
        {
            PromptIdleCommands();
            return;
        }
        syncProc.Operation?.Invoke(syncCtx);
        Chains.RecordEffectUsage(TurnPlayer, syncProc);
        if (!IsEnded)
        {
            CardPosition defaultSyncPos = (syncPos & CardPosition.FaceUpAttack) != 0 ? CardPosition.FaceUpAttack : syncPos;
            if (SpecialSummon(card, syncDest, defaultSyncPos, syncSumType, TurnPlayer, 0xFFU, null, noCheck: false, noLimit: false, sumEffect: syncProc))
                EventBus.TryProcessPendingTriggers(EgoChainContinuation.IdleMainPhase);
        }
    }

    // ==================== 通常召唤、上级召唤、怪兽盖放与反转召唤 ====================

    public EgoGroup GetTributeGroup(EgoCard target)
    {
        if (target is null || (uint)target.Controller > 1U)
            return new EgoGroup();
        return GetMatchingGroup(target.Controller, CardLocation.MonsterZone, 0,
            static m => !m.HasActiveEffect(EgoEffectCode.UnreleasableSum) && !m.HasActiveEffect(EgoEffectCode.CannotRelease));
    }

    private static int GetMonsterTributeWeight(EgoCard monster) =>
        monster.HasActiveEffect(EgoEffectCode.TripleTribute) ? 3 :
        monster.HasActiveEffect(EgoEffectCode.DoubleTribute) ? 2 : 1;

    public bool CheckTribute(EgoCard target, int min, int max, EgoGroup? mg = null, int toPlayer = -1, uint zone = 0x1F)
    {
        _ = (toPlayer, zone, max);
        if (target is null)
            return false;
        int needed = Math.Max(0, min);
        if (needed == 0)
            return true;
        EgoGroup pool = mg ?? GetTributeGroup(target);
        int power = 0;
        foreach (EgoCard m in pool)
        {
            if (m.HasActiveEffect(EgoEffectCode.UnreleasableSum) || m.HasActiveEffect(EgoEffectCode.CannotRelease))
                continue;
            power += GetMonsterTributeWeight(m);
            if (power >= needed)
                return true;
        }
        return false;
    }

    public void IncreaseSummonedCount(EgoCard? card = null)
    {
        int p = Chains.ActiveContextLink?.TriggerPlayer ?? TurnPlayer;
        if ((uint)p <= 1U)
            Players[p].NormalSummonsUsedThisTurn++;
        _ = card;
    }

    public bool CheckSummonedCount(EgoCard? card = null)
    {
        int p = Chains.ActiveContextLink?.TriggerPlayer ?? TurnPlayer;
        if ((uint)p > 1U)
            return false;
        if (card is not null && card.HasActiveEffect(EgoEffectCode.ExtraSummonCount))
            return true;
        int limit = Ruleset.AllowsUnlimitedNormalSummons ? int.MaxValue : 1;
        foreach (EgoEffect eff in EnumeratePlayerEffects(p, EgoEffectCode.SetSummonCountLimit))
            limit = Math.Max(limit, eff.EvaluateIntValue(card));
        return Players[p].NormalSummonsUsedThisTurn < limit;
    }

    internal List<EgoEffect> FindUsableNormalSummonProcs(int player, EgoCard card, bool isSet)
    {
        List<EgoEffect> procs = [];
        EgoEffectCode limitCode = isSet ? EgoEffectCode.LimitSetProc : EgoEffectCode.LimitSummonProc;
        EgoEffectCode optCode = isSet ? EgoEffectCode.SetProc : EgoEffectCode.SummonProc;
        bool hasLimitProc = card.Effects.Any(e => e.IsActive && e.Code == limitCode);

        for (int i = 0; i < card.Effects.Count; i++)
        {
            EgoEffect eff = card.Effects[i];
            if (!eff.IsActive)
                continue;
            if (hasLimitProc ? eff.Code != limitCode : eff.Code != optCode)
                continue;
            if (eff.Condition is not null)
            {
                EgoEffectContext ctx = new()
                {
                    Duel = this,
                    Effect = eff,
                    Handler = card,
                    TriggerPlayer = player
                };
                if (!eff.Condition(ctx))
                    continue;
            }
            procs.Add(eff);
        }
        return procs;
    }

    internal bool CanNormalSummonMonster(int player, EgoCard card, int freeMonsterZone, int currentMonsterCount)
    {
        if (!card.IsMonster || card.IsExtraDeckMonster || card.IsType(CardType.Ritual) || card.IsType(CardType.SpSummon) || card.ReviveLimitEnabled)
            return false;
        if (card.HasActiveEffect(EgoEffectCode.UnsummonableCard) ||
            card.HasActiveEffect(EgoEffectCode.CannotSummon) ||
            IsPlayerAffectedByEffect(player, EgoEffectCode.CannotSummon))
            return false;

        if (card.Effects.Any(static e => e.IsActive && e.Code == EgoEffectCode.LimitSummonProc))
            return FindUsableNormalSummonProcs(player, card, isSet: false).Count > 0;

        if (FindUsableNormalSummonProcs(player, card, isSet: false).Count > 0)
            return true;

        int tributes = Ruleset.GetRequiredTributes(card);
        if (tributes == 0)
            return freeMonsterZone >= 0;
        return currentMonsterCount > 0 && CheckTribute(card, tributes, tributes);
    }

    internal bool CanMonsterSet(int player, EgoCard card, int freeMonsterZone, int currentMonsterCount)
    {
        if (!card.IsMonster || card.IsExtraDeckMonster || card.IsType(CardType.Ritual) || card.IsType(CardType.SpSummon) || card.ReviveLimitEnabled)
            return false;
        if (card.HasActiveEffect(EgoEffectCode.CannotMSet) || IsPlayerAffectedByEffect(player, EgoEffectCode.CannotMSet))
            return false;

        if (card.Effects.Any(static e => e.IsActive && e.Code == EgoEffectCode.LimitSetProc))
            return FindUsableNormalSummonProcs(player, card, isSet: true).Count > 0;

        if (FindUsableNormalSummonProcs(player, card, isSet: true).Count > 0)
            return true;

        int tributes = Ruleset.GetRequiredTributes(card);
        if (tributes == 0)
            return freeMonsterZone >= 0;
        return currentMonsterCount > 0 && CheckTribute(card, tributes, tributes);
    }

    public bool MSet(int player, EgoCard card, bool ignoreCount = true, EgoEffect? e = null, int minTribute = 0, uint zone = 0x1F)
    {
        _ = (e, minTribute, zone);
        if (card is null || (uint)player > 1U)
            return false;
        int slot = Zones.FindFirstFreeMonsterZone(player);
        if (slot < 0)
            return false;
        CardLocation srcLoc = card.Location;
        Zones.MoveCard(card, player, CardLocation.MonsterZone, slot, CardPosition.FaceDownDefence, EgoReason.Summon);
        if (!ignoreCount)
            Players[player].NormalSummonsUsedThisTurn++;
        card.TurnId = TurnCount;
        card.SummonLocation = srcLoc;
        card.SummonPlayer = player;
        card.Status |= EgoCardStatus.SummonTurn | EgoCardStatus.CannotChangeForm;
        MarkPhaseActivity();
        EmitEvent(new EgoCardSetEvent(card));
        EventBus.BeginActionStep();
        EventBus.Raise(EgoEffectCode.EventMSet, player, card, EgoReason.Summon);
        return true;
    }

    private void BeginNormalSummonOrSet(EgoCard card, bool isSet, EgoPendingPrompt fallback)
    {
        List<EgoEffect> customProcs = FindUsableNormalSummonProcs(TurnPlayer, card, isSet);
        bool hasMandatoryProc = card.Effects.Any(e => e.IsActive && e.Code == (isSet ? EgoEffectCode.LimitSetProc : EgoEffectCode.LimitSummonProc));
        int standardTributes = Ruleset.GetRequiredTributes(card);
        bool canStandard = !hasMandatoryProc && (standardTributes == 0 ? Zones.FindFirstFreeMonsterZone(TurnPlayer) >= 0 : CheckTribute(card, standardTributes, standardTributes));

        if (customProcs.Count > 0 && !canStandard)
        {
            ExecuteNormalSummonProc(card, isSet, customProcs[0], fallback);
            return;
        }

        if (standardTributes == 0)
        {
            CompleteNormalSummonOrSet(card, isSet, isAdvance: false);
            return;
        }

        List<EgoCard> candidates = [.. Players[TurnPlayer].EnumerateMonsters()
            .Where(static m => !m.HasActiveEffect(EgoEffectCode.UnreleasableSum) && !m.HasActiveEffect(EgoEffectCode.CannotRelease))];

        // 若场上存在可充当 2/3 祭品的怪兽且总怪兽数少于标准祭品数，计算最小所需张数
        int minMonsterCards = standardTributes;
        if (candidates.Any(static m => GetMonsterTributeWeight(m) >= 2))
            minMonsterCards = 1;

        if (!CheckTribute(card, standardTributes, standardTributes))
        {
            RejectAndRetry(fallback);
            return;
        }

        IssuePrompt(new EgoTributePrompt(TurnPlayer, card, isSet, Math.Min(standardTributes, Math.Max(minMonsterCards, Math.Min(candidates.Count, standardTributes))), candidates));
    }

    private void ExecuteNormalSummonProc(EgoCard card, bool isSet, EgoEffect proc, EgoPendingPrompt fallback)
    {
        EgoEffectContext ctx = new()
        {
            Duel = this,
            Effect = proc,
            Handler = card,
            TriggerPlayer = TurnPlayer
        };

        if (proc.AsyncTarget is not null || proc.AsyncOperation is not null)
        {
            bool passed = true;
            EgoPendingPrompt? suspended = Interactions.StartAndPump(
                async ct =>
                {
                    if (proc.AsyncTarget is not null && !await proc.AsyncTarget(ctx, ct))
                    {
                        passed = false;
                        return;
                    }
                    if (proc.Target is not null && !proc.Target(ctx))
                    {
                        passed = false;
                        return;
                    }
                    if (proc.AsyncOperation is not null)
                        await proc.AsyncOperation(ctx, ct);
                    else
                        proc.Operation?.Invoke(ctx);
                },
                onCompleted: () =>
                {
                    if (!passed || IsEnded)
                    {
                        if (!IsEnded) RejectAndRetry(fallback);
                        return;
                    }
                    EgoSummonType procVal = (EgoSummonType)proc.EvaluateIntValue(card);
                    CompleteNormalSummonOrSet(card, isSet, isAdvance: (procVal & EgoSummonType.Advance) == EgoSummonType.Advance, explicitSummonType: procVal);
                });

            if (suspended is not null)
                IssuePrompt(suspended);
            return;
        }

        if (proc.Target is not null && !proc.Target(ctx))
        {
            RejectAndRetry(fallback);
            return;
        }
        proc.Operation?.Invoke(ctx);
        EgoSummonType val = (EgoSummonType)proc.EvaluateIntValue(card);
        CompleteNormalSummonOrSet(card, isSet, isAdvance: (val & EgoSummonType.Advance) == EgoSummonType.Advance, explicitSummonType: val);
    }

    private void HandleTributePromptResponse(EgoTributePrompt prompt)
    {
        if (_responseInt == -1)
            return;

        int minPick = prompt.Candidates.Any(m => GetMonsterTributeWeight(m) >= prompt.RequiredCount) ? 1 : prompt.RequiredCount;
        if (!EgoResponseDecoder.TrySelectCards(_responseBytes, _responseInt, prompt.Candidates, minPick, prompt.RequiredCount, out List<EgoCard> selected))
        {
            RejectAndRetry(prompt);
            return;
        }

        int totalWeight = selected.Sum(GetMonsterTributeWeight);
        if (totalWeight < Ruleset.GetRequiredTributes(prompt.TargetCard))
        {
            RejectAndRetry(prompt);
            return;
        }

        prompt.TargetCard.SummonMaterials.Clear();
        prompt.TargetCard.SummonMaterials.AddRange(selected);

        Release(new EgoGroup(selected), EgoReason.Summon | EgoReason.Material);
        CompleteNormalSummonOrSet(prompt.TargetCard, prompt.IsSet, isAdvance: true);
    }

    private bool CanNormalSummonFaceUpDefense(EgoCard card) =>
        Ruleset.AllowsNormalSummonFaceupDefense ||
        card.HasActiveEffect(EgoEffectCode.NormalSummonFaceupDefense) ||
        IsPlayerAffectedByEffect(TurnPlayer, EgoEffectCode.NormalSummonFaceupDefense);

    private void CompleteNormalSummonOrSet(EgoCard card, bool isSet, bool isAdvance, EgoSummonType explicitSummonType = EgoSummonType.None)
    {
        bool askPos = !isSet && CanNormalSummonFaceUpDefense(card);
        if (askPos || ShouldPromptZoneSelection)
        {
            CardPosition chosenPos = isSet ? CardPosition.FaceDownDefence : CardPosition.FaceUpAttack;
            int? chosenSlot = null;
            bool aborted = false;

            EgoPendingPrompt? suspended = Interactions.StartAndPump(
                async ct =>
                {
                    if (askPos)
                        chosenPos = await SelectPositionAsync(TurnPlayer, card, CardPosition.FaceUpAttack | CardPosition.FaceUpDefence, ct);

                    if (ShouldPromptZoneSelection)
                    {
                        uint disabledMask = BuildMonsterPlaceDisabledMask(TurnPlayer, TurnPlayer, card, TurnPlayer);
                        EgoPlaceSelectedAnswer placeAns = await SelectPlaceAsync(TurnPlayer, 1, disabledMask, isDisableField: false, card.Data.Code, ct);
                        if (placeAns.Canceled || placeAns.Zones.Count == 0)
                        {
                            aborted = true;
                            return;
                        }
                        chosenSlot = placeAns.Zones[0].Sequence;
                    }
                },
                onCompleted: () =>
                {
                    if (!IsEnded && !aborted)
                        FinalizeNormalSummonOrSet(card, isSet, isAdvance, chosenPos, chosenSlot, explicitSummonType);
                });

            if (suspended is not null)
                IssuePrompt(suspended);
            return;
        }

        FinalizeNormalSummonOrSet(card, isSet, isAdvance, isSet ? CardPosition.FaceDownDefence : CardPosition.FaceUpAttack, null, explicitSummonType);
    }

    private void FinalizeNormalSummonOrSet(
        EgoCard card,
        bool isSet,
        bool isAdvance,
        CardPosition pos,
        int? forcedSlot = null,
        EgoSummonType explicitSummonType = EgoSummonType.None)
    {
        int slot = forcedSlot is { } explicitSlot && explicitSlot >= 0 && Zones.GetCardAt(TurnPlayer, CardLocation.MonsterZone, explicitSlot) is null
            ? explicitSlot
            : Zones.FindFirstFreeMonsterZone(TurnPlayer);
        if (slot < 0)
            return;

        CardLocation srcLoc = card.Location;
        Zones.MoveCard(card, TurnPlayer, CardLocation.MonsterZone, slot, pos, EgoReason.Summon);
        Players[TurnPlayer].NormalSummonsUsedThisTurn++;
        MarkPhaseActivity();
        card.TurnId = TurnCount;
        card.SummonLocation = srcLoc;
        card.SummonPlayer = TurnPlayer;

        // 注意：此处 BeginActionStep 推进步戳，确保上级召唤解放的选发「时（When）」怪兽（如黑小丑彼得）按 OCG 规则错过时点！
        EventBus.BeginActionStep();

        if (isSet)
        {
            card.Status |= EgoCardStatus.SummonTurn | EgoCardStatus.CannotChangeForm;
            EmitEvent(new EgoCardSetEvent(card));
            EventBus.Raise(EgoEffectCode.EventMSet, TurnPlayer, card, EgoReason.Summon);
            EventBus.TryProcessPendingTriggers(EgoChainContinuation.IdleMainPhase);
        }
        else
        {
            card.SummonType = explicitSummonType != EgoSummonType.None
                ? (explicitSummonType | EgoSummonType.Normal)
                : (isAdvance ? (EgoSummonType.Normal | EgoSummonType.Advance) : EgoSummonType.Normal);
            card.Status |= EgoCardStatus.SummonTurn | EgoCardStatus.CannotChangeForm | EgoCardStatus.EffectEnabled;
            RecordCardActivity(TurnPlayer, (int)EgoActivityType.Summon, card);
            RecordCardActivity(TurnPlayer, (int)EgoActivityType.NormalSummon, card);
            LastOperatedGroup = new EgoGroup([card]);
            EmitEvent(new EgoCardSummonedEvent(card, GameMessage.Summoning));

            EventBus.EnterCompoundAction();
            try
            {
                if (card.SummonMaterials.Count > 0)
                    EventBus.RaiseGroup(EgoEffectCode.EventBeMaterial, TurnPlayer, new EgoGroup(card.SummonMaterials), EgoReason.Summon | EgoReason.Material);
                EventBus.Raise(EgoEffectCode.EventSummonSuccess, TurnPlayer, card, EgoReason.Summon);
            }
            finally
            {
                EventBus.ExitCompoundAction();
            }

            EventBus.TryProcessPendingTriggers(EgoChainContinuation.IdleMainPhase);
        }
    }

    private void ExecuteReposition(EgoCard card)
    {
        CardPosition prev = card.Position;
        card.PositionChangedThisTurn = true;
        MarkPhaseActivity();

        if (card.IsFaceDown)
        {
            card.Position = CardPosition.FaceUpAttack;
            card.SummonType = EgoSummonType.Flip;
            card.SummonPlayer = TurnPlayer;
            card.Status |= EgoCardStatus.FlipSummonTurn | EgoCardStatus.EffectEnabled;
            if ((uint)TurnPlayer <= 1U)
                Players[TurnPlayer].FlipSummonsUsedThisTurn++;
            RecordCardActivity(TurnPlayer, (int)EgoActivityType.Summon, card);
            RecordCardActivity(TurnPlayer, (int)EgoActivityType.FlipSummon, card);
            LastOperatedGroup = new EgoGroup([card]);
            EmitEvent(new EgoCardSummonedEvent(card, GameMessage.FlipSummoning));
            EventBus.BeginActionStep();
            EventBus.EnterCompoundAction();
            try
            {
                EventBus.Raise(EgoEffectCode.EventFlip, TurnPlayer, card, EgoReason.Flip);
                EventBus.Raise(EgoEffectCode.EventFlipSummonSuccess, TurnPlayer, card, EgoReason.Flip);
            }
            finally
            {
                EventBus.ExitCompoundAction();
            }
            EventBus.TryProcessPendingTriggers(EgoChainContinuation.IdleMainPhase);
        }
        else
        {
            card.Position = card.IsAttackPosition ? CardPosition.FaceUpDefence : CardPosition.FaceUpAttack;
            EmitEvent(new EgoPositionChangedEvent(card, prev, card.Position));
            EventBus.BeginActionStep();
            EventBus.Raise(EgoEffectCode.EventChangePos, TurnPlayer, card, EgoReason.Rule);
            EventBus.TryProcessPendingTriggers(EgoChainContinuation.IdleMainPhase);
        }
    }

    private void ExecuteSpellTrapSet(EgoCard card)
    {
        bool isField = card.IsType(CardType.Field);
        if (!isField && ShouldPromptZoneSelection && !Interactions.HasActiveCoroutine)
        {
            uint disabledMask = BuildSpellPlaceDisabledMask(TurnPlayer, TurnPlayer, isFieldSpell: false, isPendulumZone: false);
            if ((~disabledMask & ~GetStructuralInvalidPlaceMask()) == 0U)
                return;

            int? chosenSlot = null;
            bool canceled = false;
            EgoPendingPrompt? suspended = Interactions.StartAndPump(
                async ct =>
                {
                    EgoPlaceSelectedAnswer placeAns = await SelectPlaceAsync(TurnPlayer, 0, disabledMask, isDisableField: false, card.Data.Code, ct);
                    if (placeAns.Canceled || placeAns.Zones.Count == 0)
                    {
                        canceled = true;
                        return;
                    }
                    chosenSlot = placeAns.Zones[0].Sequence;
                },
                onCompleted: () =>
                {
                    if (!IsEnded && !canceled && chosenSlot is { } s)
                        FinalizeSpellTrapSet(card, isField: false, s);
                });

            if (suspended is not null)
                IssuePrompt(suspended);
            return;
        }

        int slot = Zones.FindFirstFreeSpellZone(TurnPlayer, isField);
        if (slot < 0)
            return;

        FinalizeSpellTrapSet(card, isField, slot);
    }

    private void FinalizeSpellTrapSet(EgoCard card, bool isField, int slot)
    {
        if (isField && Players[TurnPlayer].SpellZones[slot] is { } existingField)
            SendToGrave(existingField, EgoReason.Rule);

        Zones.MoveCard(card, TurnPlayer, CardLocation.SpellZone, slot, CardPosition.FaceDown, EgoReason.Rule);
        MarkPhaseActivity();
        card.TurnId = TurnCount;
        card.Status |= EgoCardStatus.SetTurn;
        EmitEvent(new EgoCardSetEvent(card));
        EventBus.BeginActionStep();
        EventBus.Raise(EgoEffectCode.EventSSet, TurnPlayer, card, EgoReason.Rule);
    }
}
