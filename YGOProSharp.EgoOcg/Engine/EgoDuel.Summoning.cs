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
        EgoEffect? se = reasonEffect ?? Chains.ReasonEffect;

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

        if (card.HasActiveEffect(EgoEffectCode.CannotSpecialSummon))
            return false;

        bool hasReviveLimit = card.ReviveLimitEnabled || card.HasActiveEffect(EgoEffectCode.ReviveLimit);
        bool isProperProc = IsProperProcedureSummon(card, sumType, sumEffect);

        // 忽略召唤条件可以从手牌或卡组登场，但不能代替解除苏生限制。
        if (!noLimit && hasReviveLimit && !card.IsStatus(EgoCardStatus.ProcComplete) && !isProperProc)
        {
            if (card.Location is CardLocation.Grave or CardLocation.Removed or CardLocation.SpellZone ||
                (card.Location == CardLocation.Extra && card.IsFaceUp) ||
                (!noCheck && card.Location is CardLocation.Hand or CardLocation.Deck) ||
                (card.Location == CardLocation.Extra && card.IsExtraDeckMonster))
                return false;
        }

        // 自身的规则特召已检查过手续条件。接触融合常用无值的 SPSUMMON_CONDITION 阻止其他效果特召。
        bool ownProcedure = sumEffect?.Code == EgoEffectCode.SpSummonProc && ReferenceEquals(sumEffect.Handler, card);
        if (!noCheck && !ownProcedure)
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
        EgoEffect? effectiveReason = sumEffect ?? Chains.ReasonEffect;

        if (!CanCardBeSpecialSummoned(card, effectiveReason, normalizedSumType, actualSummonPlayer, targetPlayer, position, noCheck, noLimit))
            return false;

        return PlaceSpecialSummon(card, targetPlayer, position, normalizedSumType, actualSummonPlayer, zone, forcedSlot, effectiveReason, false);
    }

    private bool PlaceSpecialSummon(EgoCard card, int targetPlayer, CardPosition position,
        EgoSummonType normalizedSumType, int actualSummonPlayer, uint zone, int? forcedSlot,
        EgoEffect? effectiveReason, bool ruleSummon)
    {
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

        return CommitSpecialPlacement(card, targetPlayer, position, normalizedSumType, actualSummonPlayer, slot,
            effectiveReason, ruleSummon);
    }

    // 常规特召及同调均在提交素材前确定合法格位，提交阶段不再重新选格。
    private bool CommitSpecialPlacement(EgoCard card, int targetPlayer, CardPosition position,
        EgoSummonType normalizedSumType, int actualSummonPlayer, int slot, EgoEffect? effectiveReason, bool ruleSummon)
    {
        CardLocation srcLoc = card.Location;
        Zones.MoveCard(card, targetPlayer, CardLocation.MonsterZone, slot, position, EgoReason.SpSummon);
        card.TurnId = TurnCount;
        card.SummonType = normalizedSumType;
        card.SummonLocation = srcLoc;
        card.SummonPlayer = actualSummonPlayer;
        card.ReasonEffect = effectiveReason;
        card.ReasonPlayer = actualSummonPlayer;
        card.Status &= ~(EgoCardStatus.EffectEnabled | EgoCardStatus.SummonDisabled);
        if (ruleSummon)
        {
            Array.Clear(_hintTiming);
            MarkPhaseActivity();
            if ((Flags & EgoDuelFlags.SpSummonOnceOldNegate) != 0)
                MarkSpSummonOnceUsed(actualSummonPlayer, card.SpSummonOnceCode);
            BeginSummonWindow(card, SummonStage.Announce);
            return true;
        }
        card.Status |= EgoCardStatus.SpSummonStep;

        bool completesProc = IsProperProcedureSummon(card, normalizedSumType, effectiveReason) ||
                             (!card.ReviveLimitEnabled && !card.HasActiveEffect(EgoEffectCode.ReviveLimit) && !card.IsExtraDeckMonster && !card.IsType(CardType.Ritual) && !card.IsType(CardType.SpSummon));
        if (completesProc)
            card.Status |= EgoCardStatus.ProcComplete;

        if (!_stepSummoningBuffer.Contains(card))
            _stepSummoningBuffer.Add(card);

        MarkSpSummonOnceUsed(actualSummonPlayer, card.SpSummonOnceCode);
        EmitEvent(new EgoSummonAnnouncedEvent(card, GameMessage.SpSummoning));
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
        EgoEffect? effectiveReason = sumEffect ?? Chains.ReasonEffect;

        if (!CanCardBeSpecialSummoned(card, effectiveReason, normalizedSumType, actualSummonPlayer, targetPlayer, allowedPositions, noCheck, noLimit))
            return false;

        var choice = await ChooseSpecialPlacement(card, actualSummonPlayer, targetPlayer, allowedPositions, zone, ct);
        return choice is { } place && SpecialSummonStep(card, targetPlayer, place.Position, normalizedSumType,
            actualSummonPlayer, zone, place.Slot, noCheck, noLimit, effectiveReason);
    }

    // MoveToField 先确定格位，再询问表示形式。只有一个合法选项时不发询问。
    private async ValueTask<(CardPosition Position, int? Slot)?> ChooseSpecialPlacement(EgoCard card,
        int player, int targetPlayer, CardPosition allowedPositions, uint zone, CancellationToken ct)
    {
        if (card.IsType(CardType.Link))
            allowedPositions = CardPosition.FaceUpAttack;
        if (!Interactions.HasActiveCoroutine)
            return (allowedPositions, null);

        int? slot = null;
        if (ShouldPromptZoneSelection)
        {
            uint disabled = BuildMonsterPlaceDisabledMask(player, targetPlayer, card, player, zone);
            if ((~disabled & ~GetStructuralInvalidPlaceMask()) == 0U)
                return null;
            uint hint = (allowedPositions & CardPosition.FaceUp) != 0 ? card.Data.Code : 0U;
            var answer = await SelectPlaceAsync(player, 1, disabled, false, hint, ct);
            if (answer.Canceled || answer.Zones.Count == 0)
                return null;
            slot = answer.Zones[0].Sequence;
        }
        CardPosition position = await SelectPositionAsync(player, card,
            allowedPositions == 0 ? CardPosition.FaceUp : allowedPositions, ct);
        return (position, slot);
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

        List<EgoCard> completed = [];
        foreach (EgoCard pending in _stepSummoningBuffer)
        {
            pending.Status &= ~EgoCardStatus.SpSummonStep;
            if (pending.Location == CardLocation.MonsterZone && !pending.IsStatus(EgoCardStatus.SummonDisabled))
                completed.Add(pending);
        }
        _stepSummoningBuffer.Clear();
        if (completed.Count == 0)
            return 0;

        List<EgoCard> usedMaterials = [];
        int primaryPlayer = completed[0].SummonPlayer;
        if ((uint)primaryPlayer <= 1U)
            Players[primaryPlayer].SpecialSummonsUsedThisTurn++;
        MarkPhaseActivity();

        for (int i = 0; i < completed.Count; i++)
        {
            EgoCard c = completed[i];
            c.Status |= EgoCardStatus.SpSummonTurn;
            if (c.IsFaceUp)
                c.Status |= EgoCardStatus.EffectEnabled;
            RecordCardActivity(c.SummonPlayer, (int)EgoActivityType.Summon, c);
            RecordCardActivity(c.SummonPlayer, (int)EgoActivityType.SpSummon, c);
            for (int m = 0; m < c.SummonMaterials.Count; m++)
            {
                if (!usedMaterials.Contains(c.SummonMaterials[m]))
                    usedMaterials.Add(c.SummonMaterials[m]);
            }
        }

        // 同时特召只发一条完成消息，逐张宣言保留在 SpecialSummonStep。
        EmitEvent(new EgoCardSummonedEvent(completed[0], GameMessage.SpSummoning) { AlreadyAnnounced = true });
        EgoGroup summonedGroup = new(completed);
        LastOperatedGroup = summonedGroup;

        EventBus.BeginActionStep();
        EventBus.EnterCompoundAction();
        try
        {
            if (usedMaterials.Count > 0)
            {
                EgoGroup matGrp = new(usedMaterials);
                EgoReason matReason = EgoReason.Material | EgoReason.SpSummon | MaterialReason(completed[0].SummonType);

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

    private static EgoReason MaterialReason(EgoSummonType type) => (EgoSummonType)((uint)type & 0xFF000000U) switch
    {
        EgoSummonType.Synchro => EgoReason.Synchro,
        EgoSummonType.Xyz => EgoReason.Xyz,
        EgoSummonType.Link => EgoReason.Link,
        EgoSummonType.Fusion => EgoReason.Fusion,
        EgoSummonType.Ritual => EgoReason.Ritual,
        _ => EgoReason.SpSummon
    };

    public bool SpecialSummonRule(int player, EgoCard card, EgoSummonType sumType = EgoSummonType.Special)
    {
        if (card is null || (uint)player > 1U)
            return false;
        if (IsSynchroProcedure(card, (uint)sumType))
            return TrySynchroSummon(player, card, null, null, 0, 0, execute: true);
        List<EgoEffect> procs = FindUsableSpSummonProcs(player, card, sumType);
        if (procs.Count == 0)
            return false;
        uint generation = card.RelationGeneration;
        return RunOrReserveAction(() =>
        {
            if (card.RelationGeneration == generation && procs[0].IsActive)
                ExecuteSpecialSummonProc(card, fallback: null, forcedProc: procs[0], player);
        });
    }

    // ==================== 规则特殊召唤手续（EFFECT_SPSUMMON_PROC & 灵摆召唤） ====================

    internal List<EgoEffect> FindUsableSpSummonProcs(int player, EgoCard card,
        EgoSummonType requiredType = EgoSummonType.None, object?[]? synchroArguments = null)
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
                    TriggerPlayer = player,
                    SummonArguments = synchroArguments
                };
                if (!eff.Condition(ctx))
                    continue;
            }
            else if (synchroArguments is null)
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

    private void ExecuteSpecialSummonProc(EgoCard card, EgoPendingPrompt? fallback, EgoEffect? forcedProc = null,
        int? player = null, object?[]? synchroArguments = null)
    {
        int summoner = player ?? TurnPlayer;
        if (forcedProc is null && card.Location == CardLocation.SpellZone && card.IsInPendulumZone)
        {
            if (PlanGroupSummon(summoner, EgoSummonType.Pendulum, false, null) is { } plan &&
                plan.Entry == card)
                ExecuteGroupSummon(plan, fallback);
            else
                RejectAndRetry(fallback);
            return;
        }

        List<EgoEffect> procs = forcedProc is not null ? [forcedProc] : FindUsableSpSummonProcs(summoner, card);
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
            int destPlayer = proc.IsHasProperty(EgoEffectFlag.SpSumParam) && proc.TargetRangeOpp == 1 ? (1 - summoner) : summoner;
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
                        int optIdx = await SelectOptionAsync(summoner, descs, null, ct);
                        proc = procs[Math.Clamp(optIdx, 0, procs.Count - 1)];
                    }

                    (int destPlayer, CardPosition allowedPos, EgoSummonType sumType) = ResolveProcSpec(proc);
                    EgoEffectContext ctx = new()
                    {
                        Duel = this,
                        Effect = proc,
                        Handler = card,
                        TriggerPlayer = summoner,
                        SummonArguments = synchroArguments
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

                    Chains.RecordEffectUsage(summoner, proc);
                    if (IsEnded)
                        return;
                    if (!CanCardBeSpecialSummoned(card, proc, sumType, summoner, destPlayer, allowedPos, false, false))
                    {
                        passed = false;
                        return;
                    }
                    EgoCardStatus before = card.Status;
                    EgoReason reason = card.Reason;
                    card.Status &= ~EgoCardStatus.EffectEnabled;
                    card.Reason = EgoReason.SpSummon;
                    var choice = await ChooseSpecialPlacement(card, summoner, destPlayer, allowedPos, 0xFFU, ct);
                    if (choice is not { } place || !PlaceSpecialSummon(card, destPlayer, place.Position, sumType,
                        summoner, 0xFFU, place.Slot, proc, true))
                    {
                        card.Status = before;
                        card.Reason = reason;
                        passed = false;
                    }
                },
                onCompleted: () =>
                {
                    if (!passed && !IsEnded)
                        PromptIdleCommands();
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
            TriggerPlayer = summoner,
            SummonArguments = synchroArguments
        };

        if (syncProc.Target is not null && !syncProc.Target(syncCtx))
        {
            PromptIdleCommands();
            return;
        }
        syncProc.Operation?.Invoke(syncCtx);
        Chains.RecordEffectUsage(summoner, syncProc);
        if (!IsEnded)
        {
            CardPosition defaultSyncPos = (syncPos & CardPosition.FaceUpAttack) != 0 ? CardPosition.FaceUpAttack : syncPos;
            if (CanCardBeSpecialSummoned(card, syncProc, syncSumType, summoner, syncDest, defaultSyncPos, false, false))
                PlaceSpecialSummon(card, syncDest, defaultSyncPos, syncSumType, summoner, 0xFFU, null, syncProc, true);
        }
    }

    // ==================== 通常召唤、上级召唤、怪兽盖放与反转召唤 ====================

    public EgoGroup GetTributeGroup(EgoCard target)
    {
        if (target is null || (uint)target.Controller > 1U)
            return new EgoGroup();
        return new EgoGroup(TributeCandidates(target, null, target.Controller));
    }

    private static int GetMonsterTributeWeight(EgoCard monster) =>
        monster.HasActiveEffect(EgoEffectCode.TripleTribute) ? 3 :
        monster.HasActiveEffect(EgoEffectCode.DoubleTribute) ? 2 : 1;

    // mg 只限制可选范围，不能把手牌或不可解放的怪兽变成祭品。
    private List<EgoCard> TributeCandidates(EgoCard target, EgoGroup? mg, int destination)
    {
        IEnumerable<EgoCard> monsters = Players[target.Controller].EnumerateMonsters();
        if (destination != target.Controller)
            monsters = monsters.Concat(Players[destination].EnumerateMonsters());
        return [.. monsters.Where(m => (mg is null || mg.Contains(m)) &&
            !m.HasActiveEffect(EgoEffectCode.UnreleasableSum) && !m.HasActiveEffect(EgoEffectCode.CannotRelease))];
    }

    private bool CanPayTributes(int destination, uint zone, int min, int max, IReadOnlyList<EgoCard> candidates)
    {
        if (min < 0 || max < min || (uint)destination > 1U)
            return false;

        // 每张候选的权重至少为 1，达到 min 最多需 min 张。已有空格时只需检查总权重。
        if (candidates.Sum(GetMonsterTributeWeight) < min)
            return false;
        if (GetMZoneCountWithMask(destination, zone: zone).Count > 0)
            return true;
        // 满场时至少有一张候选要能实际腾出指定格。禁用格不能靠解放恢复。
        return max > 0 && GetMZoneCountWithMask(destination, new EgoGroup(candidates), zone: zone).Count > 0;
    }

    public bool CheckTribute(EgoCard target, int min, int max, EgoGroup? mg = null, int toPlayer = -1, uint zone = 0x1F)
    {
        if (target is null || (uint)target.Controller > 1U)
            return false;
        int dest = toPlayer == -1 ? target.Controller : toPlayer;
        return (uint)dest <= 1U && CanPayTributes(dest, zone, min, max, TributeCandidates(target, mg, dest));
    }

    internal EgoTributePrompt? PlanTributeSelection(int player, EgoCard target, int min, int max,
        EgoGroup? mg, int toPlayer, uint zone, bool cancelable)
    {
        int destination = toPlayer == -1 ? player : toPlayer;
        if ((uint)player > 1U || (uint)destination > 1U || target is null || target.Duel != this || max <= 0)
            return null;
        var candidates = TributeCandidates(target, mg, destination);
        if (candidates.Count == 0 || !CanPayTributes(destination, zone, min, max, candidates))
            return null;
        return new(player, target, false, min, candidates)
        {
            MaximumCount = max, Destination = destination, Zone = zone, Cancelable = cancelable
        };
    }

    // 非交互调用也必须返回一组完整可用的祭品。先腾出格位，再补足权重。
    internal EgoGroup SelectTributesImmediately(EgoTributePrompt prompt)
    {
        EgoGroup selected = new();
        int power = 0;
        if (GetMZoneCountWithMask(prompt.Destination, zone: prompt.Zone).Count == 0)
        {
            var required = prompt.Candidates.FirstOrDefault(c =>
                GetMZoneCountWithMask(prompt.Destination, c, zone: prompt.Zone).Count > 0);
            if (required is null)
                return selected;
            selected.AddCard(required);
            power = GetMonsterTributeWeight(required);
        }
        foreach (var card in prompt.Candidates)
        {
            if (power >= prompt.RequiredCount || selected.Count >= prompt.MaximumCount)
                break;
            if (selected.Contains(card))
                continue;
            selected.AddCard(card);
            power += GetMonsterTributeWeight(card);
        }
        return power >= prompt.RequiredCount ? selected : new EgoGroup();
    }

    public void IncreaseSummonedCount(EgoCard? card = null)
    {
        int p = Chains.ActiveContextLink?.TriggerPlayer ?? TurnPlayer;
        if ((uint)p <= 1U)
            Players[p].NormalSummonsUsedThisTurn++;
        _ = card;
    }

    public bool CheckSummonedCount(EgoCard? card = null) =>
        HasSummonCount(Chains.ActiveContextLink?.TriggerPlayer ?? TurnPlayer, card, false, out _);

    private bool HasSummonCount(int player, EgoCard? card, bool isSet, out bool extra)
    {
        extra = false;
        if ((uint)player > 1U)
            return false;
        int limit = Ruleset.AllowsUnlimitedNormalSummons ? int.MaxValue : 1;
        foreach (EgoEffect eff in EnumeratePlayerEffects(player, EgoEffectCode.SetSummonCountLimit))
            limit = Math.Max(limit, eff.EvaluateIntValue(card));
        if (Players[player].NormalSummonsUsedThisTurn < limit)
            return true;
        extra = !Players[player].ExtraNormalSummonUsed &&
            card?.HasActiveEffect(isSet ? EgoEffectCode.ExtraSetCount : EgoEffectCode.ExtraSummonCount) == true;
        return extra;
    }

    private readonly record struct NormalSummonPlan(
        int Player, EgoCard Card, bool IsSet, bool IgnoreCount, bool Extra, uint Zone,
        EgoTributePrompt? Tribute, EgoEffectContext? Procedure);

    internal bool CanNormalSummonOrSet(int player, EgoCard card, bool isSet,
        bool ignoreCount = false, EgoEffect? procedure = null, int minTribute = 0, uint zone = 0x1F) =>
        PlanNormalSummon(player, card, isSet, ignoreCount, procedure, minTribute, zone) is not null;

    // 空闲菜单、Card.IsSummonable 和 Duel.Summon 都在当前场面上计算同一份可行手续。
    private NormalSummonPlan? PlanNormalSummon(int player, EgoCard card, bool isSet,
        bool ignoreCount, EgoEffect? procedure, int minTribute, uint zone)
    {
        zone &= 0x1F;
        if (IsEnded || (uint)player > 1U || zone == 0 || minTribute < 0 ||
            card is null || card.Controller != player || card.Location != CardLocation.Hand ||
            !Players[player].Hand.Contains(card) || !card.IsMonster || card.IsExtraDeckMonster ||
            card.IsType(CardType.Ritual) || card.IsType(CardType.SpSummon) || card.ReviveLimitEnabled ||
            card.IsStatus(EgoCardStatus.Forbidden) || card.HasActiveEffect(EgoEffectCode.UnsummonableCard))
            return null;

        var forbidden = isSet ? EgoEffectCode.CannotMSet : EgoEffectCode.CannotSummon;
        bool extra = false;
        if (card.HasActiveEffect(forbidden) || IsPlayerAffectedByEffect(player, forbidden) ||
            (!ignoreCount && !HasSummonCount(player, card, isSet, out extra)))
            return null;

        var limitCode = isSet ? EgoEffectCode.LimitSetProc : EgoEffectCode.LimitSummonProc;
        var procCode = isSet ? EgoEffectCode.SetProc : EgoEffectCode.SummonProc;
        bool mandatory = card.Effects.Any(e => e.IsActive && e.Code == limitCode);
        if (!mandatory && procedure is null)
        {
            var (min, max) = Ruleset.GetTributeRange(card, isSet);
            min = Math.Max(min, minTribute);
            if (min == 0 && GetMZoneCountWithMask(player, zone: zone).Count > 0)
                return new(player, card, isSet, ignoreCount, extra, zone, null, null);
            if (max > 0 && min <= max &&
                PlanTributeSelection(player, card, Math.Max(1, min), max, null, player, zone, false) is { } tribute)
                return new(player, card, isSet, ignoreCount, extra, zone, tribute, null);
        }

        // 指定手续或强制手续不成立时，不可退回普通召唤。
        foreach (var proc in card.Effects)
        {
            if (!proc.IsActive || proc.Code != (mandatory ? limitCode : procCode) ||
                (procedure is not null && proc != procedure) ||
                (proc.Range != 0 && !proc.IsInRange(card)) || !Chains.CanUseEffectCountLimit(player, proc))
                continue;
            // 手续可以解放场上怪兽，但不能使用不存在或已禁用的格位。
            if (GetMZoneCountWithMask(player, zone: zone).Count == 0 &&
                ((proc.Operation is null && proc.AsyncOperation is null) ||
                 GetMZoneCountWithMask(player, new EgoGroup(Players[player].EnumerateMonsters()), zone: zone).Count == 0))
                continue;
            EgoEffectContext ctx = new()
            {
                Duel = this, Effect = proc, Handler = card, TriggerPlayer = player,
                // 原生通召手续依次接收最少祭品数、可用格位、可解放区域与额外通召效果。
                SummonArguments = [(long)minTribute, (long)zone, 0xFF00FFL, null]
            };
            if (proc.Condition is null || proc.Condition(ctx))
                return new(player, card, isSet, ignoreCount, extra, zone, null, ctx);
        }
        return null;
    }

    public bool MSet(int player, EgoCard card, bool ignoreCount = true, EgoEffect? e = null, int minTribute = 0, uint zone = 0x1F) =>
        RequestNormalSummonOrSet(player, card, true, ignoreCount, e, minTribute, zone);

    internal bool RequestNormalSummonOrSet(int player, EgoCard card, bool isSet,
        bool ignoreCount, EgoEffect? procedure, int minTribute, uint zone)
    {
        if (PlanNormalSummon(player, card, isSet, ignoreCount, procedure, minTribute, zone) is not { } initial)
            return false;
        uint generation = card.RelationGeneration;
        bool deferred = MustReserveAction;
        bool accepted = true;
        bool queued = RunOrReserveAction(() =>
        {
            // 连锁内只登记请求。结算时卡片可能已离开手牌，祭品、次数及可用格位也可能已经改变。
            if (generation != card.RelationGeneration)
                return;
            var plan = deferred ? PlanNormalSummon(player, card, isSet, ignoreCount, procedure, minTribute, zone) : initial;
            accepted = plan is { } current && ExecuteNormalSummon(current, fallback: null);
        });
        return queued && accepted;
    }

    private void BeginNormalSummonOrSet(EgoCard card, bool isSet, EgoPendingPrompt fallback)
    {
        if (PlanNormalSummon(TurnPlayer, card, isSet, false, null, 0, 0x1F) is { } plan)
            ExecuteNormalSummon(plan, fallback);
        else
            RejectAndRetry(fallback);
    }

    private bool ExecuteNormalSummon(NormalSummonPlan plan, EgoPendingPrompt? fallback)
    {
        SummonCancelable = fallback is not null;
        EgoPendingPrompt? suspended = Interactions.StartAndPump(async ct =>
        {
            var card = plan.Card;
            int player = plan.Player;
            EgoSummonType summonType = EgoSummonType.Normal;
            if (plan.Procedure is { } ctx)
            {
                var proc = ctx.Effect;
                if ((proc.AsyncTarget is not null && !await proc.AsyncTarget(ctx, ct)) ||
                    (proc.Target is not null && !proc.Target(ctx)))
                {
                    if (fallback is not null && !IsEnded)
                        RejectAndRetry(fallback);
                    return;
                }
                if (proc.AsyncOperation is not null)
                    await proc.AsyncOperation(ctx, ct);
                else
                    proc.Operation?.Invoke(ctx);
                if (IsEnded || card.Location != CardLocation.Hand || card.Controller != player)
                    return;
                summonType |= (EgoSummonType)(proc.EvaluateIntValue(card) & 0x0FFFFFFF);
            }
            else if (plan.Tribute is { } tribute)
            {
                var prompt = tribute with { IsSet = plan.IsSet, Cancelable = SummonCancelable };
                if (await Interactions.SuspendAsync(prompt, ct) is not EgoCardsSelectedAnswer { Canceled: false } answer)
                    return;

                card.SetSummonMaterials(answer.Cards);
                Release(new EgoGroup(answer.Cards), EgoReason.Summon | EgoReason.Material);
                summonType = EgoSummonType.Advance;
            }
            else
                card.SummonMaterials.Clear();

            if (IsEnded || card.Location != CardLocation.Hand || card.Controller != player)
                return;

            // 选格时仍在手牌。若交互中断，恢复原来的效果状态。
            bool wasEnabled = card.IsStatus(EgoCardStatus.EffectEnabled);
            card.Status &= ~EgoCardStatus.EffectEnabled;
            try
            {
                var pos = plan.IsSet ? CardPosition.FaceDownDefence : CardPosition.FaceUpAttack;
                if (!plan.IsSet && (Ruleset.AllowsNormalSummonFaceupDefense ||
                    card.HasActiveEffect(EgoEffectCode.NormalSummonFaceupDefense) ||
                    IsPlayerAffectedByEffect(player, EgoEffectCode.NormalSummonFaceupDefense)))
                    pos = await SelectPositionAsync(player, card, CardPosition.FaceUpAttack | CardPosition.FaceUpDefence, ct);

                uint disabled = BuildMonsterPlaceDisabledMask(player, player, card, player, plan.Zone);
                if (~disabled == 0U)
                    return;
                int slot = System.Numerics.BitOperations.TrailingZeroCount(~disabled);
                if (ShouldPromptZoneSelection)
                {
                    var place = await SelectPlaceAsync(player, 1, disabled, false, card.Data.Code, ct);
                    if (place.Canceled || place.Zones.Count == 0)
                        return;
                    slot = place.Zones[0].Sequence;
                }
                if (!IsEnded)
                    FinalizeNormalSummonOrSet(plan, pos, slot, summonType);
            }
            finally
            {
                if (wasEnabled && card.Location == CardLocation.Hand)
                    card.Status |= EgoCardStatus.EffectEnabled;
            }
        });
        if (suspended is not null)
            IssuePrompt(suspended);
        return suspended is not null || _summonCard == plan.Card;
    }

    private void HandleTributePromptResponse(EgoTributePrompt prompt)
    {
        if (_responseInt == -1 && prompt.Cancelable)
        {
            ResumeCoroutine(new EgoCardsSelectedAnswer([], Canceled: true));
            return;
        }

        // 祭品权重不等于选择的张数。先验证整个选择能腾出合法格位，再允许协程移动任何卡片。
        if (!EgoResponseDecoder.TrySelectCards(_responseBytes, _responseInt, prompt.Candidates,
                prompt.RequiredCount == 0 ? 0 : 1, prompt.MaximumCount, out var selected, Options.Profile != EgoApiProfile.Classic) ||
            selected.Any(c => c.Location != CardLocation.MonsterZone || c.HasActiveEffect(EgoEffectCode.UnreleasableSum) ||
                c.HasActiveEffect(EgoEffectCode.CannotRelease)) ||
            selected.Sum(GetMonsterTributeWeight) < prompt.RequiredCount ||
            GetMZoneCountWithMask(prompt.Destination, new EgoGroup(selected), zone: prompt.Zone).Count == 0)
        {
            RejectAndRetry(prompt);
            return;
        }
        ResumeCoroutine(new EgoCardsSelectedAnswer(selected));
    }

    private void FinalizeNormalSummonOrSet(NormalSummonPlan plan, CardPosition pos, int slot, EgoSummonType summonType)
    {
        EgoCard card = plan.Card;
        int player = plan.Player;
        if (card.Location != CardLocation.Hand || card.Controller != player ||
            (BuildMonsterPlaceDisabledMask(player, player, card, player, plan.Zone) & (1U << slot)) != 0)
            return;

        // MSG_MOVE 使用移动前的原因，随后 MSG_SUMMONING 才改为 REASON_SUMMON。
        Array.Clear(_hintTiming);
        Zones.MoveCard(card, player, CardLocation.MonsterZone, slot, pos, card.Reason);
        if (!plan.IgnoreCount)
        {
            if (plan.Extra)
                Players[player].ExtraNormalSummonUsed = true;
            else
                Players[player].NormalSummonsUsedThisTurn++;
        }
        if (plan.Procedure is { } ctx)
            Chains.RecordEffectUsage(player, ctx.Effect);
        MarkPhaseActivity();
        card.TurnId = TurnCount;
        card.SummonLocation = CardLocation.Hand;
        card.SummonPlayer = player;
        card.SummonType = summonType;

        // 祭品离场与召唤成功属于不同事件步，选发「时」效果可能错过时点。
        EventBus.BeginActionStep();
        BeginSummonWindow(card, plan.IsSet ? SummonStage.Set : SummonStage.Announce);
    }

    private enum SummonStage { None, Set, SpellSet, Announce, BeforeSuccess, Confirm, AfterSuccess, Response, Finish }
    private SummonStage _summonStage;
    private EgoCard? _summonCard;
    private uint _summonGeneration;

    private void BeginSummonWindow(EgoCard card, SummonStage stage)
    {
        _summonCard = card;
        _summonGeneration = card.RelationGeneration;
        _summonStage = stage;
    }

    // 召唤宣言、无效窗口和成功事件分步处理。连锁期间卡片可能已被移走。
    private void AdvanceSummon()
    {
        if (_summonStage == SummonStage.Response)
        {
            _summonStage = SummonStage.Finish;
            if (!EventBus.TryProcessPendingTriggers(EgoChainContinuation.AfterSummon))
                OfferPhaseResponse(TurnPlayer, EgoChainContinuation.AfterSummon);
            return;
        }
        if (_summonStage == SummonStage.Finish || _summonCard is not { } card ||
            card.Location != (_summonStage == SummonStage.SpellSet ? CardLocation.SpellZone : CardLocation.MonsterZone) ||
            card.RelationGeneration != _summonGeneration)
        {
            if (_summonCard is not null)
                _summonCard.Status &= ~EgoCardStatus.Summoning;
            _summonStage = SummonStage.None;
            _summonCard = null;
            Array.Clear(_hintTiming);
            return;
        }

        bool flip = card.SummonType == EgoSummonType.Flip;
        bool special = (card.SummonType & EgoSummonType.Special) != 0;
        int player = card.SummonPlayer;
        GameMessage announcement = special ? GameMessage.SpSummoning : flip ? GameMessage.FlipSummoning : GameMessage.Summoning;
        switch (_summonStage)
        {
            case SummonStage.SpellSet:
                card.Status |= EgoCardStatus.SetTurn;
                EmitEvent(new EgoCardSetEvent(card));
                EventBus.BeginActionStep();
                EventBus.Raise(EgoEffectCode.EventSSet, TurnPlayer, card, EgoReason.None);
                _summonStage = SummonStage.Response;
                break;
            case SummonStage.Set:
                card.Status |= EgoCardStatus.SummonTurn;
                Players[player].MonsterSetActivity++;
                RecordCardActivity(player, (int)EgoActivityType.NormalSummon, card);
                EmitEvent(new EgoCardSetEvent(card));
                EventBus.Raise(EgoEffectCode.EventMSet, player, card, EgoReason.None);
                _summonStage = SummonStage.Response;
                break;
            case SummonStage.Announce:
                if (!flip && !special)
                {
                    card.Reason = EgoReason.Summon;
                    card.ReasonEffect = null;
                    card.ReasonPlayer = player;
                }
                card.Status &= ~EgoCardStatus.SummonDisabled;
                _summonStage = SummonStage.BeforeSuccess;
                EmitEvent(new EgoSummonAnnouncedEvent(card, announcement));
                if (!flip && card.SummonMaterials.Count > 0)
                    EventBus.RaiseGroup(EgoEffectCode.EventBePreMaterial, player, new EgoGroup(card.SummonMaterials),
                        special ? MaterialReason(card.SummonType) : EgoReason.Summon, card.ReasonEffect);
                break;
            case SummonStage.BeforeSuccess:
                _summonStage = SummonStage.Confirm;
                var protection = special ? EgoEffectCode.CannotDisableSpSummon :
                    flip ? EgoEffectCode.CannotDisableFlipSummon : EgoEffectCode.CannotDisableSummon;
                if (card.HasActiveEffect(protection) || CurrentChain.Count != 0)
                    break;
                card.Status |= EgoCardStatus.Summoning;
                var summonEvent = special ? EgoEffectCode.EventSpSummon : flip ? EgoEffectCode.EventFlipSummon : EgoEffectCode.EventSummon;
                EventBus.Raise(summonEvent, player, card, EgoReason.None, card.ReasonEffect);
                if (!EventBus.TryProcessPendingTriggers(EgoChainContinuation.NormalSummoning) && PromptEmptyChains)
                    OfferPhaseResponse(TurnPlayer, EgoChainContinuation.NormalSummoning);
                break;
            case SummonStage.Confirm:
                card.Status &= ~EgoCardStatus.Summoning;
                if (card.IsStatus(EgoCardStatus.SummonDisabled))
                {
                    _summonStage = SummonStage.Finish;
                    SendToGrave(card, EgoReason.Rule);
                    break;
                }
                card.Status |= special ? EgoCardStatus.SpSummonTurn | EgoCardStatus.ProcComplete
                    : flip ? EgoCardStatus.FlipSummonTurn : EgoCardStatus.SummonTurn;
                if (card.IsFaceUp)
                    card.Status |= EgoCardStatus.EffectEnabled;
                _summonStage = SummonStage.AfterSuccess;
                EmitEvent(new EgoCardSummonedEvent(card, announcement) { AlreadyAnnounced = true });
                break;
            case SummonStage.AfterSuccess:
                _summonStage = SummonStage.Response;
                LastOperatedGroup = new EgoGroup([card]);
                EventBus.EnterCompoundAction();
                try
                {
                    if (special)
                    {
                        Players[player].SpecialSummonsUsedThisTurn++;
                        MarkSpSummonOnceUsed(player, card.SpSummonOnceCode);
                        RecordCardActivity(player, (int)EgoActivityType.Summon, card);
                        RecordCardActivity(player, (int)EgoActivityType.SpSummon, card);
                        if (card.SummonMaterials.Count > 0)
                        {
                            EgoReason material = MaterialReason(card.SummonType);
                            foreach (var used in card.SummonMaterials)
                                used.Reason |= material | EgoReason.Material;
                            EventBus.RaiseGroup(EgoEffectCode.EventBeMaterial, player, new EgoGroup(card.SummonMaterials),
                                material, card.ReasonEffect);
                        }
                        EventBus.Raise(EgoEffectCode.EventSpSummonSuccess, player, card, EgoReason.None, card.ReasonEffect);
                    }
                    else if (flip)
                    {
                        Players[TurnPlayer].FlipSummonsUsedThisTurn++;
                        RecordCardActivity(TurnPlayer, (int)EgoActivityType.FlipSummon, card);
                        EventBus.Raise(EgoEffectCode.EventFlip, TurnPlayer, card, EgoReason.None);
                        EventBus.Raise(EgoEffectCode.EventFlipSummonSuccess, TurnPlayer, card, EgoReason.None);
                        EventBus.Raise(EgoEffectCode.EventChangePos, TurnPlayer, card, EgoReason.None);
                        _hintTiming[TurnPlayer] = EgoTiming.FlipSummon;
                    }
                    else
                    {
                        Players[player].NormalSummonActivity++;
                        RecordCardActivity(player, (int)EgoActivityType.Summon, card);
                        RecordCardActivity(player, (int)EgoActivityType.NormalSummon, card);
                        if (card.SummonMaterials.Count > 0)
                            EventBus.RaiseGroup(EgoEffectCode.EventBeMaterial, player, new EgoGroup(card.SummonMaterials), EgoReason.Summon | EgoReason.Material);
                        EventBus.Raise(EgoEffectCode.EventSummonSuccess, player, card, EgoReason.None);
                    }
                }
                finally
                {
                    EventBus.ExitCompoundAction();
                }
                break;
        }
    }

    private void ExecuteReposition(EgoCard card)
    {
        CardPosition prev = card.Position;
        card.PreviousPosition = prev;
        card.PositionChangedThisTurn = true;
        MarkPhaseActivity();
        Array.Clear(_hintTiming);
        EventBus.BeginActionStep();
        if (card.IsFaceDown)
        {
            card.Position = CardPosition.FaceUpAttack;
            card.SummonType = EgoSummonType.Flip;
            card.SummonPlayer = TurnPlayer;
            BeginSummonWindow(card, SummonStage.Announce);
        }
        else
        {
            card.Position = card.IsAttackPosition ? CardPosition.FaceUpDefence : CardPosition.FaceUpAttack;
            EmitEvent(new EgoPositionChangedEvent(card, prev, card.Position));
            EventBus.Raise(EgoEffectCode.EventChangePos, TurnPlayer, card, EgoReason.Rule);
            _summonStage = SummonStage.Response;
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
            bool wasEnabled = card.IsStatus(EgoCardStatus.EffectEnabled);
            card.Status &= ~EgoCardStatus.EffectEnabled;
            EgoPendingPrompt? suspended = Interactions.StartAndPump(
                async ct =>
                {
                    // 经典直接交互保留可取消的盖放，现代原生宿主要求选一个格位。
                    byte count = Options.Profile == EgoApiProfile.Classic ? (byte)0 : (byte)1;
                    EgoPlaceSelectedAnswer placeAns = await SelectPlaceAsync(TurnPlayer, count, disabledMask, isDisableField: false, card.Data.Code, ct);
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
                    else if (wasEnabled)
                        card.Status |= EgoCardStatus.EffectEnabled;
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

        card.Status &= ~EgoCardStatus.EffectEnabled;
        Zones.MoveCard(card, TurnPlayer, CardLocation.SpellZone, slot, CardPosition.FaceDown, card.Reason, reasonPlayer: 2);
        MarkPhaseActivity();
        card.TurnId = TurnCount;
        BeginSummonWindow(card, SummonStage.SpellSet);
    }
}
