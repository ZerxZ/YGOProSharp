using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Formats;

namespace YGOProSharp.EgoOcg.Engine;

public sealed partial class EgoDuel
{
    // ==================== 卡片移动、LP、替代破坏、超量叠放与区域位掩码 ====================

    public int Draw(int player, int count, EgoReason reason)
    {
        if (IsEnded || count <= 0)
            return 0;
        if (reason != EgoReason.Rule && IsPlayerAffectedByEffect(player, EgoEffectCode.CannotDraw))
            return 0;

        EgoPlayerField field = GetPlayerField(player);
        if (_hooks is not null)
        {
            count = _hooks.Draw(new EgoAmountRequest(player, count, reason,
                Chains.ActiveContextLink?.TriggerPlayer ?? player, Chains.ReasonEffect, false));
            if (IsEnded || count <= 0)
            {
                LastOperatedGroup = new EgoGroup();
                return 0;
            }
        }
        List<EgoCard> drawn = new(Math.Min(count, field.MainDeck.Count));
        bool exhausted = false;
        for (int i = 0; i < count; i++)
        {
            if (field.MainDeck.Count == 0)
            {
                exhausted = true;
                break;
            }

            EgoCard top = field.MainDeck[^1];
            field.MainDeck.RemoveAt(field.MainDeck.Count - 1);
            top.InvalidateEffectRelations();
            top.PreviousController = top.Controller;
            top.PreviousLocation = top.Location;
            top.PreviousSequence = top.Sequence;
            top.PreviousPosition = top.Position;

            top.Controller = player;
            top.Location = CardLocation.Hand;
            top.Sequence = field.Hand.Count;
            top.Position = top.HasActiveEffect(EgoEffectCode.Public) ? CardPosition.FaceUp : CardPosition.FaceDown;
            top.Reason = reason | EgoReason.Draw;
            top.ReasonEffect = Chains.ReasonEffect;
            top.ReasonPlayer = Chains.ActiveContextLink?.TriggerPlayer ?? player;
            field.Hand.Add(top);
            drawn.Add(top);
        }

        field.ReindexList(CardLocation.Deck);
        LastOperatedGroup = new EgoGroup(drawn);
        if (drawn.Count > 0)
        {
            RecordTiming(EgoEffectCode.EventDraw, player);
            EmitEvent(new EgoCardsDrawnEvent(player, drawn));
            if (reason != EgoReason.Rule || TurnCount > 0)
            {
                var group = LastOperatedGroup;
                EventBus.BeginActionStep();
                EventBus.RaiseGroup(EgoEffectCode.EventDraw, player, group, reason | EgoReason.Draw, eventValue: drawn.Count);
                EventBus.RaiseGroup(EgoEffectCode.EventToHand, player, group, reason | EgoReason.Draw, eventValue: drawn.Count);
            }
        }
        if (exhausted && !IsEnded && !IsPlayerAffectedByEffect(player, EgoEffectCode.CannotLoseDeck) && !TryPerformRelayAdvance(player))
            DeclareWin(1 - player, EgoWinReason.DeckOut);
        return drawn.Count;
    }

    private readonly record struct LpStep(int Player, int Amount, EgoReason Reason, bool Recover,
        EgoEffect? ReasonEffect, int ReasonPlayer);

    private readonly List<LpStep> _pendingLpChanges = [];
    private bool _resolvingLpBatch;

    public int Damage(int player, int amount, EgoReason reason, bool isStep = false, int reasonPlayer = -1) =>
        PrepareLpChange(player, amount, reason, false, isStep, reasonPlayer);

    public int Recover(int player, int amount, EgoReason reason, bool isStep = false, int reasonPlayer = -1) =>
        PrepareLpChange(player, amount, reason, true, isStep, reasonPlayer);

    internal int InflictBattleDamage(int player, int amount) =>
        PrepareLpChange(player, amount, EgoReason.Battle, false, false, -1, fromBattleStep: true);

    private int PrepareLpChange(int player, int amount, EgoReason reason, bool recover, bool isStep, int reasonPlayer,
        bool fromBattleStep = false)
    {
        if (IsEnded || amount <= 0 || (uint)player > 1U)
            return 0;
        if (reasonPlayer is < 0 or > 2)
            reasonPlayer = Chains.ActiveContextLink?.TriggerPlayer ?? TurnPlayer;

        // 两种反转可同时存在，同一改写只能参与一次。
        if (!recover && (reason & EgoReason.RDamage) == 0 && IsPlayerAffectedByEffect(player, EgoEffectCode.ReverseDamage))
            return Recover(player, amount, (reason & EgoReason.RRecover) | EgoReason.RDamage | EgoReason.Effect, isStep, reasonPlayer);
        if (recover && (reason & EgoReason.RRecover) == 0 && IsPlayerAffectedByEffect(player, EgoEffectCode.ReverseRecover))
            return Damage(player, amount, (reason & EgoReason.RDamage) | EgoReason.RRecover | EgoReason.Effect, isStep, reasonPlayer);
        if (!recover && (reason & EgoReason.Effect) != 0)
        {
            if (IsPlayerAffectedByEffect(player, EgoEffectCode.ReflectDamage))
                player = 1 - player;
            foreach (EgoEffect mod in EnumeratePlayerEffects(player, EgoEffectCode.ChangeDamage))
                amount = Math.Max(0, mod.EvaluateIntValue());
            if (amount <= 0)
                return 0;
        }

        if (_hooks is not null)
        {
            amount = _hooks.ChangeLp(new EgoAmountRequest(player, amount, reason, reasonPlayer, Chains.ReasonEffect, isStep), recover);
            // EVENT_DAMAGE 的永续效果已经可以查询战伤，须在发事件之前同步最终值。
            // 普通脚本自行传入 REASON_BATTLE 时不能改写当前战斗的伤害槽。
            if (fromBattleStep)
                Battle.ChangeBattleDamage(player, amount, check: false);
            if (IsEnded || amount <= 0)
                return 0;
        }
        LpStep step = new(player, amount, reason, recover, Chains.ReasonEffect, reasonPlayer);
        if (isStep)
            _pendingLpChanges.Add(step);
        else
        {
            EventBus.BeginActionStep();
            ApplyLpChange(step);
            if (!_resolvingLpBatch)
                CheckLpWin();
        }
        return amount;
    }

    private void ApplyLpChange(LpStep change)
    {
        EgoPlayerField field = Players[change.Player];
        field.LifePoints = change.Recover
            ? (int)Math.Min(int.MaxValue, (long)field.LifePoints + change.Amount)
            : Math.Max(0, field.LifePoints - change.Amount);
        EmitEvent(new EgoLifePointsChangedEvent(change.Player, change.Amount, field.LifePoints,
            change.Recover ? EgoLpChangeKind.Recover : EgoLpChangeKind.Damage, change.Reason));
        EventBus.Raise(change.Recover ? EgoEffectCode.EventRecover : EgoEffectCode.EventDamage,
            change.Player, null, change.Reason, change.ReasonEffect, change.ReasonPlayer, change.Amount);
    }

    /// <summary>先完成本批所有数值与事件，再统一判断胜负，防止同时归零时首个效果提前结束决斗。</summary>
    public void CompleteDamageAndRecovery()
    {
        ThrowIfDisposed();
        if (IsEnded || _resolvingLpBatch || _pendingLpChanges.Count == 0)
            return;
        var batch = _pendingLpChanges.ToArray();
        _pendingLpChanges.Clear();
        _resolvingLpBatch = true;
        EventBus.EnterCompoundAction();
        try
        {
            foreach (var change in batch)
            {
                if (IsEnded) break;
                ApplyLpChange(change);
            }
        }
        finally
        {
            EventBus.ExitCompoundAction();
            _resolvingLpBatch = false;
        }
        CheckLpWin();
    }

    public bool PayLpCost(int player, int cost)
    {
        EgoPlayerField field = GetPlayerField(player);
        if (cost <= 0)
            return true;
        if (field.LifePoints < cost)
            return false;

        field.LifePoints -= cost;
        EmitEvent(new EgoLifePointsChangedEvent(player, cost, field.LifePoints, EgoLpChangeKind.PayCost));
        EventBus.BeginActionStep();
        EventBus.Raise(EgoEffectCode.EventPayLpCost, player, null, EgoReason.Cost, eventValue: cost);
        CheckLpWin();
        return true;
    }

    public void SetLp(int player, int newLp)
    {
        EgoPlayerField field = GetPlayerField(player);
        field.LifePoints = Math.Max(0, newLp);
        EmitEvent(new EgoLifePointsChangedEvent(player, field.LifePoints, field.LifePoints, EgoLpChangeKind.Set));
        CheckLpWin();
    }

    /// <summary>
    /// 检查并尝试适用单卡/场地级 <c>EFFECT_DESTROY_REPLACE</c>（如丁吉尔苏、转生炎兽日光狼/圣域墓地代破、同盟怪兽代破）。
    /// 返回 <c>true</c> 表示破坏已被替代免除。
    /// </summary>
    internal async ValueTask<bool> TryApplyDestroyReplaceAsync(EgoCard target, EgoReason reason, CancellationToken ct)
    {
        if (target is null || (reason & EgoReason.Rule) != 0)
            return false;

        EgoEffect? reasonEff = Chains.ReasonEffect;
        int reasonPlayer = Chains.ActiveContextLink?.TriggerPlayer ?? TurnPlayer;

        async ValueTask<bool> TryExecuteReplace(EgoEffect repEff, int repPlayer)
        {
            if (!repEff.IsActive || repEff.Code != EgoEffectCode.DestroyReplace || repEff.IsEvaluatingConditionOrTarget)
                return false;
            if (!Chains.CanUseEffectCountLimit(repPlayer, repEff))
                return false;

            EgoEffectContext ctx = new()
            {
                Duel = this,
                Effect = repEff,
                Handler = repEff.Handler,
                TriggerPlayer = repPlayer,
                EventGroup = new EgoGroup([target]),
                EventPlayer = target.Controller,
                ReasonEffect = reasonEff,
                Reason = reason | EgoReason.Destroy,
                ReasonPlayer = reasonPlayer
            };

            repEff.IsEvaluatingConditionOrTarget = true;
            try
            {
                if (repEff.Condition is not null && !repEff.Condition(ctx))
                    return false;

                if ((repEff.Type & EgoEffectType.Field) != 0)
                {
                    if (LuaBridge.HasScriptCallback(repEff.RawValue))
                    {
                        if (!LuaBridge.EvaluateScriptPredicate(repEff.RawValue!, [repEff, target]))
                            return false;
                    }
                    else if (repEff.ValueFunc is not null && repEff.ValueFunc(repEff, target) == 0)
                    {
                        return false;
                    }
                }

                // 先做 chk=0 检查。代破可能先问是否使用，再询问要弃的卡，不能阻塞当前决斗线程。
                if (repEff.TargetCheck is not null && !repEff.TargetCheck(ctx))
                    return false;
                bool accepted = repEff.Target is { } targetFn
                    ? targetFn(ctx)
                    : repEff.AsyncTarget is { } choose && await choose(ctx, ct);
                if (!accepted)
                    return false;

                Chains.RecordEffectUsage(repPlayer, repEff);
                if (repEff.Operation is not null)
                    repEff.Operation(ctx);
                else if (repEff.AsyncOperation is { } operation)
                    await operation(ctx, ct);
                return true;
            }
            finally
            {
                repEff.IsEvaluatingConditionOrTarget = false;
            }
        }

        // 1. 自身 Single EFFECT_DESTROY_REPLACE
        for (int i = 0; i < target.Effects.Count; i++)
        {
            EgoEffect eff = target.Effects[i];
            if ((eff.Type & EgoEffectType.Single) != 0 && eff.IsInRange(target) && await TryExecuteReplace(eff, target.Controller))
                return true;
        }

        // 2. 装备在该怪兽上的同盟/装备代破（EFFECT_DESTROY_SUBSTITUTE / EFFECT_DESTROY_REPLACE）
        for (int i = 0; i < target.EquipCards.Count; i++)
        {
            EgoCard eq = target.EquipCards[i];
            if (!eq.IsFaceUp || eq.IsDisabled)
                continue;
            for (int j = 0; j < eq.Effects.Count; j++)
            {
                EgoEffect eff = eq.Effects[j];
                if ((eff.Type & EgoEffectType.Equip) != 0 && await TryExecuteReplace(eff, eq.Controller))
                    return true;
            }
        }

        // 3. 全局与双方场上/墓地的 Field EFFECT_DESTROY_REPLACE
        int[] pOrder = [TurnPlayer, 1 - TurnPlayer];
        foreach (int p in pOrder)
        {
            for (int i = 0; i < _fieldEffects.Count; i++)
            {
                EgoEffect eff = _fieldEffects[i];
                if (eff.FieldPlayer == p && (eff.Type & EgoEffectType.Field) != 0 && await TryExecuteReplace(eff, p))
                    return true;
            }
            foreach (EgoCard card in Players[p].EnumerateActivatableZones())
            {
                if (card.IsOnField && (card.IsFaceDown || card.IsDisabled))
                    continue;
                for (int i = 0; i < card.Effects.Count; i++)
                {
                    EgoEffect eff = card.Effects[i];
                    if ((eff.Type & EgoEffectType.Field) != 0 && eff.IsInRange(card) && await TryExecuteReplace(eff, p))
                        return true;
                }
            }
        }

        return false;
    }

    private bool IsImmuneToEffectMove(EgoCard card, EgoReason reason) =>
        (reason & (EgoReason.Effect | EgoReason.Rule | EgoReason.Cost)) == EgoReason.Effect
        && card.IsImmuneToEffect(Chains.ReasonEffect);

    public int Destroy(EgoCard card, EgoReason reason, CardLocation dest = CardLocation.Grave) =>
        Interactions.RunImmediate(() => DestroyAsync(card, reason, dest, CancellationToken.None));

    internal ValueTask<int> DestroyAsync(EgoCard card, EgoReason reason, CardLocation dest, CancellationToken ct)
    {
        if (card is null || IsImmuneToEffectMove(card, reason))
        {
            LastOperatedGroup = new EgoGroup();
            return ValueTask.FromResult(0);
        }
        return DestroyAffectedCardAsync(card, reason, dest, ct);
    }

    private async ValueTask<int> DestroyAffectedCardAsync(EgoCard card, EgoReason reason, CardLocation dest, CancellationToken ct)
    {
        if ((reason & EgoReason.Effect) != 0)
        {
            if (card.HasActiveEffect(EgoEffectCode.IndestructibleEffect) ||
                card.HasActiveEffect(EgoEffectCode.Indestructable) ||
                card.TryConsumeIndestructableCount(reason))
                return 0;
        }
        if (await TryApplyDestroyReplaceAsync(card, reason, ct))
        {
            LastOperatedGroup = new EgoGroup();
            return 0;
        }

        EventBus.EnterCompoundAction();
        try
        {
            int moved = dest switch
            {
                CardLocation.Removed => Remove(card, CardPosition.FaceUp, reason | EgoReason.Destroy),
                CardLocation.Hand => SendToHand(card, reason | EgoReason.Destroy),
                CardLocation.Deck => SendToDeck(card, null, 2, reason | EgoReason.Destroy),
                _ => SendToGrave(card, reason | EgoReason.Destroy)
            };
            if (moved > 0)
            {
                LastOperatedGroup = new EgoGroup([card]);
                EventBus.Raise(EgoEffectCode.EventDestroyed, card.Owner, card, reason | EgoReason.Destroy);
            }
            return moved;
        }
        finally
        {
            EventBus.ExitCompoundAction();
        }
    }

    public int Destroy(EgoGroup group, EgoReason reason, CardLocation dest = CardLocation.Grave) =>
        Interactions.RunImmediate(() => DestroyAsync(group, reason, dest, CancellationToken.None));

    internal async ValueTask<int> DestroyAsync(EgoGroup group, EgoReason reason, CardLocation dest, CancellationToken ct)
    {
        using var moveBatch = BeginMoveBatch();
        List<EgoCard> operated = [];
        EventBus.EnterCompoundAction();
        try
        {
            // 同时破坏时先确定受影响的卡。提供免疫的卡先离场，不能改变同组其余卡的结果。
            var affected = group.Where(card => !IsImmuneToEffectMove(card, reason)).ToList();
            foreach (EgoCard card in affected)
            {
                if (await DestroyAffectedCardAsync(card, reason, dest, ct) > 0)
                    operated.Add(card);
            }
        }
        finally
        {
            EventBus.ExitCompoundAction();
        }
        LastOperatedGroup = new EgoGroup(operated);
        return operated.Count;
    }

    public int Release(EgoCard card, EgoReason reason)
    {
        if (card is null)
            return 0;
        EventBus.EnterCompoundAction();
        try
        {
            int moved = SendToGrave(card, reason | EgoReason.Release);
            if (moved > 0)
            {
                LastOperatedGroup = new EgoGroup([card]);
                EventBus.Raise(EgoEffectCode.EventRelease, card.Owner, card, reason | EgoReason.Release);
            }
            return moved;
        }
        finally
        {
            EventBus.ExitCompoundAction();
        }
    }

    public int Release(EgoGroup group, EgoReason reason)
    {
        using var moveBatch = BeginMoveBatch();
        List<EgoCard> operated = [];
        EventBus.EnterCompoundAction();
        try
        {
            foreach (EgoCard card in group.ToList())
            {
                if (Release(card, reason) > 0)
                    operated.Add(card);
            }
        }
        finally
        {
            EventBus.ExitCompoundAction();
        }
        LastOperatedGroup = new EgoGroup(operated);
        return operated.Count;
    }

    private int DispatchRedirectedMove(EgoCard card, CardLocation redirected, EgoReason reason) => redirected switch
    {
        CardLocation.Removed => Remove(card, CardPosition.FaceUp, reason | EgoReason.Redirect),
        CardLocation.Hand => SendToHand(card, reason | EgoReason.Redirect),
        CardLocation.Deck => SendToDeck(card, null, 2, reason | EgoReason.Redirect),
        CardLocation.Extra => SendToExtraP(card, null, reason | EgoReason.Redirect),
        CardLocation.Grave => SendToGrave(card, reason | EgoReason.Redirect),
        _ => 0
    };

    public int SendToGrave(EgoCard card, EgoReason reason) => SendToGrave(card, reason, null);

    internal int SendToGrave(EgoCard card, EgoReason reason, int? reasonPlayer)
    {
        if (card is null || card.Location == CardLocation.Grave)
            return 0;

        if (card.IsType(CardType.Token))
        {
            LastOperatedGroup = new EgoGroup([card]);
            return Zones.EvaporateToken(card, reason);
        }

        CardLocation redirected = card.GetDestinationRedirect(CardLocation.Grave, reason);
        if (redirected != 0 && redirected != CardLocation.Grave)
            return DispatchRedirectedMove(card, redirected, reason);

        bool wasOnField = card.IsOnField;
        EventBus.EnterCompoundAction();
        try
        {
            // 官方灵摆规则：从场上送去墓地的灵摆卡改为表侧表示加入额外卡组（若大宇宙等生效已提前在上方被重定向至除外区）
            if (wasOnField && (card.Data.Type & (uint)CardType.Pendulum) != 0 && (reason & EgoReason.DisSummon) == 0)
            {
                CardLocation extraRedirect = card.GetDestinationRedirect(CardLocation.Extra, reason);
                if (extraRedirect != 0 && extraRedirect != CardLocation.Extra)
                    return DispatchRedirectedMove(card, extraRedirect, reason);

                Zones.MoveCard(card, card.Owner, CardLocation.Extra, Players[card.Owner].Extra.Count, CardPosition.FaceUp, reason);
                LastOperatedGroup = new EgoGroup([card]);
                EventBus.Raise(EgoEffectCode.EventLeaveField, card.Owner, card, reason);
                EventBus.Raise(EgoEffectCode.EventToDeck, card.Owner, card, reason);
                return 1;
            }

            Zones.MoveCard(card, card.Owner, CardLocation.Grave, Players[card.Owner].Grave.Count, CardPosition.FaceUp, reason, reasonPlayer: reasonPlayer);
            LastOperatedGroup = new EgoGroup([card]);
            if (wasOnField)
                EventBus.Raise(EgoEffectCode.EventLeaveField, card.Owner, card, reason);
            EventBus.Raise(EgoEffectCode.EventToGrave, card.Owner, card, reason);
            if ((reason & EgoReason.Discard) != 0)
                EventBus.Raise(EgoEffectCode.EventDiscard, card.Owner, card, reason);
            return 1;
        }
        finally
        {
            EventBus.ExitCompoundAction();
        }
    }

    public int SendToHand(EgoCard card, EgoReason reason, int? targetPlayer = null)
    {
        if (card is null)
            return 0;

        if (card.IsType(CardType.Token))
        {
            LastOperatedGroup = new EgoGroup([card]);
            return Zones.EvaporateToken(card, reason);
        }

        CardLocation redirected = card.GetDestinationRedirect(CardLocation.Hand, reason);
        if (redirected != 0 && redirected != CardLocation.Hand)
            return DispatchRedirectedMove(card, redirected, reason);

        int destPlayer = targetPlayer is >= 0 and <= 1 ? targetPlayer.Value : card.Owner;
        bool wasOnField = card.IsOnField;

        EventBus.EnterCompoundAction();
        try
        {
            if (card.IsExtraDeckMonster)
            {
                Zones.MoveCard(card, card.Owner, CardLocation.Extra, Players[card.Owner].Extra.Count, CardPosition.FaceDownDefence, reason);
                LastOperatedGroup = new EgoGroup([card]);
                if (wasOnField)
                    EventBus.Raise(EgoEffectCode.EventLeaveField, card.Owner, card, reason);
                EventBus.Raise(EgoEffectCode.EventToDeck, card.Owner, card, reason);
                return 1;
            }

            Zones.MoveCard(card, destPlayer, CardLocation.Hand, Players[destPlayer].Hand.Count, CardPosition.FaceDown, reason);
            LastOperatedGroup = new EgoGroup([card]);
            if (wasOnField)
                EventBus.Raise(EgoEffectCode.EventLeaveField, card.Owner, card, reason);
            EventBus.Raise(EgoEffectCode.EventToHand, destPlayer, card, reason);
            return 1;
        }
        finally
        {
            EventBus.ExitCompoundAction();
        }
    }

    public int SendToDeck(EgoCard card, int? targetPlayer, int seq, EgoReason reason)
    {
        if (card is null)
            return 0;

        if (card.IsType(CardType.Token))
        {
            LastOperatedGroup = new EgoGroup([card]);
            return Zones.EvaporateToken(card, reason);
        }

        CardLocation redirected = card.GetDestinationRedirect(CardLocation.Deck, reason);
        if (redirected != 0 && redirected != CardLocation.Deck)
            return DispatchRedirectedMove(card, redirected, reason);

        int destPlayer = targetPlayer is >= 0 and <= 1 ? targetPlayer.Value : card.Owner;
        bool wasOnField = card.IsOnField;

        EventBus.EnterCompoundAction();
        try
        {
            if (card.IsExtraDeckMonster)
            {
                Zones.MoveCard(card, destPlayer, CardLocation.Extra, Players[destPlayer].Extra.Count, CardPosition.FaceDownDefence, reason);
                LastOperatedGroup = new EgoGroup([card]);
                if (wasOnField)
                    EventBus.Raise(EgoEffectCode.EventLeaveField, card.Owner, card, reason);
                EventBus.Raise(EgoEffectCode.EventToDeck, destPlayer, card, reason);
                return 1;
            }

            bool toBottom = seq == 1 || (seq == 2 && Options.Profile == EgoApiProfile.Classic &&
                (ClassicOptions & EgoClassicStartFlags.ReturnDeckTop) == 0);
            Zones.MoveCard(card, destPlayer, CardLocation.Deck, Players[destPlayer].MainDeck.Count, CardPosition.FaceDownDefence, reason, toDeckBottom: toBottom);
            if (seq == 2)
                ShuffleDeck(destPlayer);

            LastOperatedGroup = new EgoGroup([card]);
            if (wasOnField)
                EventBus.Raise(EgoEffectCode.EventLeaveField, card.Owner, card, reason);
            EventBus.Raise(EgoEffectCode.EventToDeck, destPlayer, card, reason);
            return 1;
        }
        finally
        {
            EventBus.ExitCompoundAction();
        }
    }

    public int Remove(EgoCard card, CardPosition position, EgoReason reason)
    {
        if (card is null || card.Location == CardLocation.Removed)
            return 0;
        if (IsImmuneToEffectMove(card, reason))
        {
            LastOperatedGroup = new EgoGroup();
            return 0;
        }

        if (card.IsType(CardType.Token))
        {
            LastOperatedGroup = new EgoGroup([card]);
            return Zones.EvaporateToken(card, reason);
        }

        CardLocation redirected = card.GetDestinationRedirect(CardLocation.Removed, reason);
        if (redirected != 0 && redirected != CardLocation.Removed)
            return DispatchRedirectedMove(card, redirected, reason);

        bool wasOnField = card.IsOnField;
        EventBus.EnterCompoundAction();
        try
        {
            Zones.MoveCard(card, card.Owner, CardLocation.Removed, Players[card.Owner].Removed.Count, position, reason);
            LastOperatedGroup = new EgoGroup([card]);
            if (wasOnField)
                EventBus.Raise(EgoEffectCode.EventLeaveField, card.Owner, card, reason);
            EventBus.Raise(EgoEffectCode.EventRemove, card.Owner, card, reason);
            return 1;
        }
        finally
        {
            EventBus.ExitCompoundAction();
        }
    }

    public int SendToExtraP(EgoCard card, int? targetPlayer, EgoReason reason)
    {
        if (card is null)
            return 0;

        if (card.IsType(CardType.Token))
        {
            LastOperatedGroup = new EgoGroup([card]);
            return Zones.EvaporateToken(card, reason);
        }

        CardLocation redirected = card.GetDestinationRedirect(CardLocation.Extra, reason);
        if (redirected != 0 && redirected != CardLocation.Extra)
            return DispatchRedirectedMove(card, redirected, reason);

        int destPlayer = targetPlayer is >= 0 and <= 1 ? targetPlayer.Value : card.Owner;
        bool wasOnField = card.IsOnField;
        EventBus.EnterCompoundAction();
        try
        {
            Zones.MoveCard(card, destPlayer, CardLocation.Extra, Players[destPlayer].Extra.Count, CardPosition.FaceUp, reason);
            LastOperatedGroup = new EgoGroup([card]);
            if (wasOnField)
                EventBus.Raise(EgoEffectCode.EventLeaveField, card.Owner, card, reason);
            EventBus.Raise(EgoEffectCode.EventToDeck, destPlayer, card, reason);
            return 1;
        }
        finally
        {
            EventBus.ExitCompoundAction();
        }
    }

    public int DiscardDeck(int player, int count, EgoReason reason)
    {
        if (count <= 0)
            return 0;
        using var moveBatch = BeginMoveBatch();
        EgoPlayerField field = GetPlayerField(player);
        List<EgoCard> moved = [];
        EventBus.EnterCompoundAction();
        try
        {
            for (int i = 0; i < count && field.MainDeck.Count > 0; i++)
            {
                EgoCard top = field.MainDeck[^1];
                if (SendToGrave(top, reason) > 0)
                    moved.Add(top);
            }
        }
        finally
        {
            EventBus.ExitCompoundAction();
        }
        LastOperatedGroup = new EgoGroup(moved);
        return moved.Count;
    }

    public int ChangePosition(EgoCard card, CardPosition newPos, bool noFlipEffect = false)
    {
        if (card is null || !card.IsOnField)
            return 0;

        CardPosition normalized = EgoZoneManager.NormalizePositionForLocation(card, card.Location, newPos);
        if (card.Position == normalized)
            return 0;

        CardPosition prev = card.Position;
        bool wasFaceDown = card.IsFaceDown;
        bool wasFaceUp = card.IsFaceUp;
        card.Position = normalized;
        if (card.IsFaceDown)
        {
            card.RemoveResetEffects(EgoResetFlags.TurnSet);
            if (wasFaceUp)
                card.InvalidateEffectRelations();
        }

        EmitEvent(new EgoPositionChangedEvent(card, prev, normalized));
        EventBus.EnterCompoundAction();
        try
        {
            EventBus.Raise(EgoEffectCode.EventChangePos, card.Controller, card, EgoReason.Effect);
            if (wasFaceDown && card.IsFaceUp && !noFlipEffect)
                EventBus.Raise(EgoEffectCode.EventFlip, card.Controller, card, EgoReason.Flip);
        }
        finally
        {
            EventBus.ExitCompoundAction();
        }

        LastOperatedGroup = new EgoGroup([card]);
        return 1;
    }

    public bool Equip(int player, EgoCard equipCard, EgoCard targetMonster, bool up = true)
    {
        if (equipCard is null || targetMonster is null || targetMonster.Location != CardLocation.MonsterZone)
            return false;

        if (equipCard.Location != CardLocation.SpellZone)
        {
            int slot = Zones.FindFirstFreeSpellZone(player, isFieldSpell: false);
            if (slot < 0)
                return false;
            Zones.MoveCard(equipCard, player, CardLocation.SpellZone, slot, up ? CardPosition.FaceUp : CardPosition.FaceDown, EgoReason.Effect);
        }

        if (equipCard.EquipTarget is { } oldTarget)
            oldTarget.EquipCards.Remove(equipCard);

        equipCard.EquipTarget = targetMonster;
        if (!targetMonster.EquipCards.Contains(equipCard))
            targetMonster.EquipCards.Add(equipCard);

        EmitEvent(new EgoEquipEvent(equipCard, targetMonster));
        EventBus.BeginActionStep();
        EventBus.Raise(EgoEffectCode.EventEquip, player, equipCard, EgoReason.Effect);
        return true;
    }

    public bool MoveToField(
        EgoCard card,
        int movePlayer,
        int targetPlayer,
        CardLocation dest,
        CardPosition pos,
        bool enabled = true,
        uint zone = 0xFFU,
        int? forcedSlot = null)
    {
        if (card is null)
            return false;

        bool isPendulumZone = dest == CardLocation.PendulumZone;
        CardLocation physicalLoc = dest is CardLocation.FieldZone or CardLocation.PendulumZone ? CardLocation.SpellZone : dest;
        int slot;
        if (forcedSlot is { } explicitSlot && explicitSlot >= 0)
            slot = explicitSlot;
        else if (physicalLoc == CardLocation.MonsterZone)
            slot = Zones.FindFirstFreeMonsterZoneForSummon(targetPlayer, card, movePlayer, zone);
        else if (isPendulumZone)
            slot = Zones.FindFirstFreePendulumZone(targetPlayer);
        else if (physicalLoc == CardLocation.SpellZone)
            slot = Zones.FindFirstFreeSpellZone(targetPlayer, dest == CardLocation.FieldZone || card.IsType(CardType.Field));
        else
            return false;

        if (slot < 0)
            return false;

        if (!isPendulumZone && physicalLoc == CardLocation.SpellZone && (dest == CardLocation.FieldZone || card.IsType(CardType.Field)))
        {
            if (Players[targetPlayer].SpellZones[slot] is { } existingField)
                SendToGrave(existingField, EgoReason.Rule);
            if (Ruleset.HasOneFaceupField && (pos & CardPosition.FaceUp) != 0 &&
                Players[1 - targetPlayer].SpellZones[slot] is { IsFaceUp: true } oppField)
                SendToGrave(oppField, EgoReason.Rule);
        }

        Zones.MoveCard(card, targetPlayer, isPendulumZone ? CardLocation.PendulumZone : physicalLoc, slot, pos, EgoReason.Effect);
        if (enabled)
            card.Status |= EgoCardStatus.EffectEnabled;
        _ = movePlayer;
        return true;
    }

    public async ValueTask<bool> MoveToFieldAsync(
        EgoCard card,
        int movePlayer,
        int targetPlayer,
        CardLocation dest,
        CardPosition pos,
        bool enabled = true,
        uint zone = 0xFFU,
        CancellationToken ct = default)
    {
        if (card is null || (uint)targetPlayer > 1U)
            return false;
        if (!ShouldPromptZoneSelection || !Interactions.HasActiveCoroutine)
            return MoveToField(card, movePlayer, targetPlayer, dest, pos, enabled, zone);

        int selPlayer = (uint)movePlayer <= 1U ? movePlayer : targetPlayer;
        bool isPendulum = dest == CardLocation.PendulumZone;
        bool isField = dest == CardLocation.FieldZone || (!isPendulum && card.IsType(CardType.Field));
        uint disabledMask = dest == CardLocation.MonsterZone
            ? BuildMonsterPlaceDisabledMask(selPlayer, targetPlayer, card, selPlayer, zone)
            : BuildSpellPlaceDisabledMask(selPlayer, targetPlayer, isField, isPendulum, zone);

        if ((~disabledMask & ~GetStructuralInvalidPlaceMask()) == 0U)
            return false;

        EgoPlaceSelectedAnswer ans = await SelectPlaceAsync(selPlayer, 1, disabledMask, isDisableField: false, card.Data.Code, ct);
        if (ans.Canceled || ans.Zones.Count == 0)
            return false;

        return MoveToField(card, movePlayer, targetPlayer, dest, pos, enabled, zone, forcedSlot: ans.Zones[0].Sequence);
    }

    public int GetControl(IEnumerable<EgoCard> targets, int targetPlayer, EgoResetFlags resetPhase = EgoResetFlags.None, int resetCount = 1, uint zone = 0xFFU)
    {
        _ = zone;
        if ((uint)targetPlayer > 1U)
            return 0;

        EgoCard? reasonOwner = Chains.ActiveContextLink?.Handler;
        List<EgoCard> moved = [];
        EventBus.EnterCompoundAction();
        try
        {
            foreach (EgoCard c in targets.ToList())
            {
                if (c is null || c.Location != CardLocation.MonsterZone || c.Controller == targetPlayer || c.HasActiveEffect(EgoEffectCode.CannotChangeControl))
                    continue;
                int slot = Zones.FindFirstFreeMonsterZone(targetPlayer);
                if (slot < 0)
                    continue;

                Zones.MoveCard(c, targetPlayer, CardLocation.MonsterZone, slot, c.Position, EgoReason.Effect);

                // 注册 EFFECT_SET_CONTROL，阶段重置到期后由 AdjustFieldControl 自动归还原主（心变 / 精神操作 / 三战之才）
                EgoEffect ctrlEff = CreateEffect(reasonOwner ?? c);
                ctrlEff.Type = EgoEffectType.Single;
                ctrlEff.Code = EgoEffectCode.SetControl;
                ctrlEff.Property = EgoEffectFlag.CannotDisable;
                ctrlEff.IntValue = targetPlayer;
                EgoResetFlags baseReset = EgoResetFlags.Event | (EgoResetFlags.Standard & ~EgoResetFlags.Control);
                if (resetPhase != EgoResetFlags.None)
                    ctrlEff.SetOfficialReset(baseReset | EgoResetFlags.Phase | resetPhase, Math.Max(1, resetCount));
                else
                    ctrlEff.Reset = baseReset;
                c.RegisterEffect(ctrlEff);

                moved.Add(c);
                EventBus.Raise(EgoEffectCode.EventControlChanged, targetPlayer, c, EgoReason.Effect);
            }
        }
        finally
        {
            EventBus.ExitCompoundAction();
        }

        LastOperatedGroup = new EgoGroup(moved);
        return moved.Count;
    }

    public bool SwapControl(EgoGroup g1, EgoGroup g2, EgoResetFlags resetPhase = 0, int resetCount = 0)
    {
        if (g1 is null || g2 is null || g1.Count == 0 || g2.Count == 0)
            return false;
        List<EgoCard> list1 = [.. g1];
        List<EgoCard> list2 = [.. g2];
        int p1 = list1[0].Controller;
        int p2 = list2[0].Controller;
        if (p1 == p2 || (uint)p1 > 1U || (uint)p2 > 1U)
            return false;
        if (list1.Any(static c => c.HasActiveEffect(EgoEffectCode.CannotChangeControl)) ||
            list2.Any(static c => c.HasActiveEffect(EgoEffectCode.CannotChangeControl)))
            return false;

        foreach (EgoCard c in list1)
            Zones.RemoveCardFromCurrentLocation(c);
        foreach (EgoCard c in list2)
            Zones.RemoveCardFromCurrentLocation(c);

        EgoCard? reasonOwner = Chains.ActiveContextLink?.Handler;
        void RegisterTemporaryControl(EgoCard card, int newController)
        {
            EgoEffect ctrlEff = CreateEffect(reasonOwner ?? card);
            ctrlEff.Type = EgoEffectType.Single;
            ctrlEff.Code = EgoEffectCode.SetControl;
            ctrlEff.Property = EgoEffectFlag.CannotDisable;
            ctrlEff.IntValue = newController;
            EgoResetFlags baseReset = EgoResetFlags.Event | (EgoResetFlags.Standard & ~EgoResetFlags.Control);
            if (resetPhase != EgoResetFlags.None)
                ctrlEff.SetOfficialReset(baseReset | EgoResetFlags.Phase | resetPhase, Math.Max(1, resetCount));
            else
                ctrlEff.Reset = baseReset;
            card.RegisterEffect(ctrlEff);
        }

        List<EgoCard> moved = [];
        foreach (EgoCard c in list1)
        {
            int slot = Zones.FindFirstFreeMonsterZone(p2);
            if (slot >= 0)
            {
                Zones.PlaceCardInternal(c, p2, CardLocation.MonsterZone, slot, c.Position);
                c.InvalidateEffectRelations();
                RegisterTemporaryControl(c, p2);
                moved.Add(c);
            }
        }
        foreach (EgoCard c in list2)
        {
            int slot = Zones.FindFirstFreeMonsterZone(p1);
            if (slot >= 0)
            {
                Zones.PlaceCardInternal(c, p1, CardLocation.MonsterZone, slot, c.Position);
                c.InvalidateEffectRelations();
                RegisterTemporaryControl(c, p1);
                moved.Add(c);
            }
        }
        LastOperatedGroup = new EgoGroup(moved);
        EventBus.EnterCompoundAction();
        try
        {
            foreach (EgoCard c in moved)
                EventBus.Raise(EgoEffectCode.EventControlChanged, c.Controller, c, EgoReason.Effect);
        }
        finally
        {
            EventBus.ExitCompoundAction();
        }
        return moved.Count > 0;
    }

    public void Overlay(EgoCard xyzMonster, IEnumerable<EgoCard> materials)
    {
        if (xyzMonster is null)
            return;

        using var moveBatch = BeginMoveBatch();
        List<EgoCard> detachedEquips = [];
        foreach (EgoCard mat in materials.ToList())
        {
            if (mat is null || ReferenceEquals(mat, xyzMonster) || ReferenceEquals(mat.OverlayTarget, xyzMonster))
                continue;

            // 衍生物不可成为超量素材：直接蒸发
            if (mat.IsType(CardType.Token))
            {
                Zones.EvaporateToken(mat, EgoReason.Xyz | EgoReason.Material);
                continue;
            }

            // 对齐 ygopro-core operations.cpp:2772：叠放超量怪兽（如天霆号阿宙斯/电光皇）时，先将其下方原有超量素材一并转移给新超量怪兽
            if (mat.XyzMaterials.Count > 0)
            {
                List<EgoCard> subMats = [.. mat.XyzMaterials];
                mat.XyzMaterials.Clear();
                for (int s = 0; s < subMats.Count; s++)
                {
                    EgoCard sub = subMats[s];
                    uint subPrevLoc = sub.GetInfoLocation();
                    sub.OverlayTarget = xyzMonster;
                    sub.Controller = xyzMonster.Controller;
                    sub.Location = CardLocation.Overlay;
                    sub.Position = CardPosition.FaceUp;
                    sub.Sequence = xyzMonster.XyzMaterials.Count;
                    xyzMonster.XyzMaterials.Add(sub);
                    EmitEvent(new EgoCardMovedEvent(sub, subPrevLoc, sub.GetInfoLocation(), EgoReason.Xyz | EgoReason.Material));
                }
            }

            uint prevInfoLoc = mat.GetInfoLocation();
            CardLocation oldLocation = mat.Location;
            int oldController = mat.Controller;
            int oldSequence = mat.Sequence;
            CardPosition oldPosition = mat.Position;
            bool oldInPZone = mat.IsInPendulumZone;
            bool wasOnField = mat.IsOnField;

            if (wasOnField)
            {
                mat.PreviousCodeOnField = mat.GetCode();
                mat.PreviousCode2OnField = mat.GetAnotherCode();
                mat.PreviousSetCodesOnField = mat.GetEffectiveSetCodes();
                mat.PreviousTypeOnField = mat.GetTypeFlags();
                mat.PreviousCardTypeOnField = mat.GetCardType();
                mat.PreviousLevelOnField = mat.GetLevel();
                mat.PreviousRankOnField = mat.GetRank();
                mat.PreviousAttributeOnField = mat.GetAttribute();
                mat.PreviousRaceOnField = mat.GetRace();
                mat.PreviousAttackOnField = mat.GetAttack();
                mat.PreviousDefenseOnField = mat.GetDefense();
                mat.PreviousOverlayCountOnField = 0;

                mat.Counters.Clear();
                mat.AddedMonsterAttributeType = 0;
                mat.Status &= ~(EgoCardStatus.Disabled | EgoCardStatus.SetTurn | EgoCardStatus.SummonTurn |
                                EgoCardStatus.FlipSummonTurn | EgoCardStatus.SpSummonTurn | EgoCardStatus.CannotChangeForm |
                                EgoCardStatus.AttackCanceled | EgoCardStatus.BattleDestroyed);
                mat.AttackedCount = 0;
                mat.PositionChangedThisTurn = false;
                mat.AnnouncedAttackThisTurn = false;
                mat.DirectAttackedThisTurn = false;
                mat.AttackedCards.Clear();
                mat.BattledCards.Clear();

                if (mat.EquipTarget is { } equippedMon)
                {
                    mat.PreviousEquipTarget = equippedMon;
                    equippedMon.EquipCards.Remove(mat);
                    mat.EquipTarget = null;
                }
                if (mat.EquipCards.Count > 0)
                {
                    for (int i = 0; i < mat.EquipCards.Count; i++)
                    {
                        EgoCard eq = mat.EquipCards[i];
                        eq.PreviousEquipTarget = mat;
                        eq.EquipTarget = null;
                        detachedEquips.Add(eq);
                    }
                    mat.EquipCards.Clear();
                }
                mat.ClearAllCardTargets();
            }

            mat.RemoveResetEffects(EgoResetFlags.LeaveField | EgoResetFlags.Overlay);
            Zones.RemoveCardFromCurrentLocation(mat);
            mat.InvalidateEffectRelations();

            mat.PreviousController = oldController;
            mat.PreviousLocation = oldLocation;
            mat.PreviousSequence = oldSequence;
            mat.PreviousPosition = oldPosition;
            mat.PreviousInPendulumZone = oldInPZone;
            mat.IsInPendulumZone = false;
            mat.Destination = CardLocation.Overlay;
            mat.Reason = EgoReason.Xyz | EgoReason.Material;
            mat.Controller = xyzMonster.Controller;
            mat.Location = CardLocation.Overlay;
            mat.Position = CardPosition.FaceUp;
            mat.OverlayTarget = xyzMonster;
            mat.Sequence = xyzMonster.XyzMaterials.Count;
            xyzMonster.XyzMaterials.Add(mat);

            EmitEvent(new EgoCardMovedEvent(mat, prevInfoLoc, mat.GetInfoLocation(), mat.Reason));

            if (oldLocation == CardLocation.Grave)
                EventBus.Raise(EgoEffectCode.EventLeaveGrave, oldController, mat, mat.Reason);
            else if (oldLocation is CardLocation.Deck or CardLocation.Extra)
                EventBus.Raise(EgoEffectCode.EventLeaveDeck, oldController, mat, mat.Reason);
        }

        if (detachedEquips.Count > 0 && (Flags & EgoDuelFlags.EquipNotSentIfMissingTarget) == 0)
        {
            for (int i = 0; i < detachedEquips.Count; i++)
            {
                if (detachedEquips[i].IsOnField)
                    Destroy(detachedEquips[i], EgoReason.Rule | EgoReason.LostTarget);
            }
        }
    }

    public bool MoveSequence(EgoCard card, int seq)
    {
        if ((uint)card.Controller > 1U)
            return false;
        EgoPlayerField pf = Players[card.Controller];
        if (card.Location == CardLocation.MonsterZone && (uint)seq < (uint)pf.MonsterZones.Length && pf.MonsterZones[seq] is null)
        {
            Zones.MoveCard(card, card.Controller, CardLocation.MonsterZone, seq, card.Position, EgoReason.Effect);
            EventBus.Raise(EgoEffectCode.EventMove, card.Controller, card, EgoReason.Effect);
            return true;
        }
        if (card.Location == CardLocation.SpellZone && (uint)seq < (uint)pf.SpellZones.Length && pf.SpellZones[seq] is null)
        {
            Zones.MoveCard(card, card.Controller, CardLocation.SpellZone, seq, card.Position, EgoReason.Effect);
            EventBus.Raise(EgoEffectCode.EventMove, card.Controller, card, EgoReason.Effect);
            return true;
        }
        if (card.Location == CardLocation.Deck)
        {
            int idx = pf.MainDeck.IndexOf(card);
            if (idx < 0) return false;
            pf.MainDeck.RemoveAt(idx);
            if (seq == 0)
                pf.MainDeck.Add(card);
            else
                pf.MainDeck.Insert(0, card);
            for (int i = 0; i < pf.MainDeck.Count; i++)
                pf.MainDeck[i].Sequence = i;
            return true;
        }
        return false;
    }

    public bool ReturnToField(EgoCard card, CardPosition pos = CardPosition.FaceUpAttack, uint zone = 0xFF)
    {
        _ = zone;
        int destPlayer = (uint)card.PreviousController <= 1U ? card.PreviousController : card.Owner;
        CardLocation destLoc = card.PreviousLocation is CardLocation.MonsterZone or CardLocation.SpellZone
            ? card.PreviousLocation
            : (card.IsMonster ? CardLocation.MonsterZone : CardLocation.SpellZone);
        if (destLoc == CardLocation.MonsterZone)
        {
            int slot = Zones.FindFirstFreeMonsterZone(destPlayer);
            if (slot < 0) return false;
            Zones.MoveCard(card, destPlayer, CardLocation.MonsterZone, slot, pos == 0 ? CardPosition.FaceUpAttack : pos, EgoReason.Rule | EgoReason.Return);
            return true;
        }
        int sSlot = Zones.FindFirstFreeSpellZone(destPlayer, card.IsType(CardType.Field));
        if (sSlot < 0) return false;
        Zones.MoveCard(card, destPlayer, CardLocation.SpellZone, sSlot, pos == 0 ? CardPosition.FaceUp : pos, EgoReason.Rule | EgoReason.Return);
        return true;
    }

    public int NegateSummon(IEnumerable<EgoCard> cards)
    {
        // 无效先标记，连锁中的破坏、除外等操作仍可处理该怪兽。窗口结束后再按规则送墓。
        if (_summonStage != SummonStage.Confirm || _summonCard is not { } card ||
            !card.IsStatus(EgoCardStatus.Summoning) || !cards.Contains(card))
            return 0;
        card.Status &= ~(EgoCardStatus.Summoning | EgoCardStatus.ProcComplete);
        card.Status |= EgoCardStatus.SummonDisabled;
        EgoEffectCode code = (card.SummonType & EgoSummonType.Special) != 0
            ? EgoEffectCode.EventSpSummonNegated : card.SummonType == EgoSummonType.Flip
                ? EgoEffectCode.EventFlipSummonNegated : EgoEffectCode.EventSummonNegated;
        EventBus.Raise(code, card.SummonPlayer, card, EgoReason.Effect);
        return 1;
    }

    public bool CanRemoveCounter(int player, CardLocation selfLoc, CardLocation oppLoc, ushort counterType, int count)
    {
        if (count <= 0)
            return true;
        int total = 0;
        foreach (EgoCard c in GetMatchingGroup(player, selfLoc, oppLoc))
        {
            total += c.GetCounter(counterType);
            if (total >= count)
                return true;
        }
        return false;
    }

    public bool RemoveCounter(int player, CardLocation selfLoc, CardLocation oppLoc, ushort counterType, int count)
    {
        if (!CanRemoveCounter(player, selfLoc, oppLoc, counterType, count))
            return false;
        int remaining = count;
        foreach (EgoCard c in GetMatchingGroup(player, selfLoc, oppLoc))
        {
            if (remaining <= 0)
                break;
            int has = c.GetCounter(counterType);
            if (has <= 0)
                continue;
            int take = Math.Min(has, remaining);
            if (c.RemoveCounter(counterType, (ushort)take))
                remaining -= take;
        }
        return remaining <= 0;
    }

    public void ShuffleDeck(int player)
    {
        EgoPlayerField field = GetPlayerField(player);
        if (!Ruleset.IsPseudoShuffle)
        {
            Rng.Shuffle(field.MainDeck);
            field.ReindexList(CardLocation.Deck);
        }
        EmitEvent(new EgoDeckShuffledEvent(player));
    }

    public void ShuffleHand(int player)
    {
        EgoPlayerField field = GetPlayerField(player);
        if (field.Hand.Count < 2 || field.Hand.All(static c => c.IsPublic))
            return;
        Rng.Shuffle(field.Hand);
        field.ReindexList(CardLocation.Hand);
        EmitEvent(new EgoHandShuffledEvent(player, [.. field.Hand]));
    }

    public void ShuffleExtra(int player)
    {
        EgoPlayerField field = GetPlayerField(player);
        if (!Ruleset.IsPseudoShuffle)
        {
            // 表侧额外卡（如灵摆怪兽）保持原位，仅洗里侧部分。
            var hidden = field.Extra.Where(static c => !c.IsFaceUp).ToList();
            Rng.Shuffle(hidden);
            int next = 0;
            for (int i = 0; i < field.Extra.Count; i++)
                if (!field.Extra[i].IsFaceUp)
                    field.Extra[i] = hidden[next++];
            field.ReindexList(CardLocation.Extra);
        }
        EmitEvent(new EgoExtraShuffledEvent(player, [.. field.Extra]));
    }

    public void Hint(byte hintType, int player, ulong data) =>
        EmitEvent(new EgoHintEvent(hintType, player, data));

    public void ConfirmCards(int player, IReadOnlyList<EgoCard> cards, bool skipPanel = false)
    {
        if (cards.Count > 0)
            EmitEvent(new EgoConfirmCardsEvent(player, cards, skipPanel));
    }

    public byte[] TossCoin(int player, int count)
    {
        int n = Math.Clamp(count, 1, 256);
        byte[] results = new byte[n];
        for (int i = 0; i < n; i++)
            results[i] = (byte)Rng.NextRange(0, 1);
        _lastCoinResults = results;
        EmitEvent(new EgoTossCoinEvent(player, results, IsDice: false));
        return results;
    }

    public byte[] TossDice(int player, int count)
    {
        int n = Math.Clamp(count, 1, 5);
        byte[] results = new byte[n];
        Array.Clear(_lastDiceResults);
        for (int i = 0; i < n; i++)
        {
            results[i] = (byte)Rng.NextRange(1, 6);
            _lastDiceResults[i] = results[i];
        }
        EmitEvent(new EgoTossCoinEvent(player, results, IsDice: true));
        return results;
    }

    public ReadOnlySpan<byte> GetLastCoinResults() => _lastCoinResults;
    public ReadOnlySpan<byte> GetLastDiceResults() => _lastDiceResults;

    public void SetCoinResults(ReadOnlySpan<int> values)
    {
        byte[] updated = new byte[Math.Clamp(values.Length, 0, 256)];
        for (int i = 0; i < updated.Length; i++)
            updated[i] = values[i] == 1 ? (byte)1 : (byte)0;
        _lastCoinResults = updated;
    }

    public void SetDiceResults(ReadOnlySpan<int> values)
    {
        Array.Clear(_lastDiceResults);
        int n = Math.Min(values.Length, _lastDiceResults.Length);
        for (int i = 0; i < n; i++)
            _lastDiceResults[i] = (byte)(values[i] is >= 1 and <= 255 ? values[i] : 1);
    }

    public void DisableSelfDestroyCheck(bool disable = true) => _selfDestroyDisabled = disable;
    public void RevealSelectDeckSequence(bool reveal = true) => _revealSelectDeckSequence = reveal;
    public bool IsRevealSelectDeckSequenceEnabled => _revealSelectDeckSequence;

    public void ActivateEffectNow(EgoEffect effect)
    {
        if (effect is null || !effect.IsActive)
            return;
        int tp = effect.IsFieldGlobal ? effect.FieldPlayer : effect.Handler.Controller;
        RunOrReserveAction(() =>
        {
            if (effect.IsActive)
                Chains.BeginActivateEffect(effect, tp, EgoChainContinuation.IdleMainPhase, fallbackPrompt: null);
        });
    }

    public void ShuffleSetCard(EgoGroup group)
    {
        if (group is null || group.Count <= 1)
            return;
        List<EgoCard> cards = [.. group];
        int controller = cards[0].Controller;
        CardLocation loc = cards[0].Location;
        if ((uint)controller > 1U || (loc != CardLocation.MonsterZone && loc != CardLocation.SpellZone))
            return;
        if (cards.Any(c => c.Controller != controller || c.Location != loc || !c.IsFaceDown || c.Sequence > 4))
            return;

        int[] slots = [.. cards.Select(static c => c.Sequence)];
        Rng.Shuffle(cards);
        EgoPlayerField pf = Players[controller];
        EgoCard?[] zones = loc == CardLocation.MonsterZone ? pf.MonsterZones : pf.SpellZones;
        for (int i = 0; i < slots.Length; i++)
        {
            zones[slots[i]] = cards[i];
            cards[i].Sequence = slots[i];
        }
    }

    public void SwapDeckAndGrave(int player)
    {
        if ((uint)player > 1U)
            return;
        EgoPlayerField pf = Players[player];
        List<EgoCard> oldDeck = [.. pf.MainDeck];
        List<EgoCard> oldGrave = [.. pf.Grave];
        pf.MainDeck.Clear();
        pf.Grave.Clear();

        foreach (EgoCard c in oldGrave)
        {
            c.InvalidateEffectRelations();
            c.PreviousLocation = CardLocation.Grave;
            c.Location = CardLocation.Deck;
            c.Position = CardPosition.FaceDownDefence;
            c.Sequence = pf.MainDeck.Count;
            pf.MainDeck.Add(c);
        }
        foreach (EgoCard c in oldDeck)
        {
            c.InvalidateEffectRelations();
            c.PreviousLocation = CardLocation.Deck;
            c.Location = CardLocation.Grave;
            c.Position = CardPosition.FaceUp;
            c.Sequence = pf.Grave.Count;
            pf.Grave.Add(c);
        }
        ShuffleDeck(player);
    }

    public EgoGroup GetExtraTopGroup(int player, int count)
    {
        EgoGroup res = new();
        if ((uint)player > 1U || count <= 0)
            return res;
        EgoPlayerField pf = Players[player];
        List<EgoCard> faceDownExtra = [.. pf.Extra.Where(static c => c.IsFaceDown)];
        for (int i = faceDownExtra.Count - 1; i >= 0 && res.Count < count; i--)
            res.AddCard(faceDownExtra[i]);
        return res;
    }

    public void ConfirmExtratop(int player, int count)
    {
        EgoGroup top = GetExtraTopGroup(player, count);
        if (top.Count > 0)
            ConfirmCards(player, [.. top]);
    }

    public (uint Code, int Player) GetEnvironment()
    {
        for (int p = 0; p < 2; p++)
        {
            EgoCard? fz = Players[p].SpellZones[Ruleset.FieldSpellSlot];
            if (fz is { IsFaceUp: true, IsDisabled: false })
                return (fz.GetCode(), fz.Controller);
        }
        for (int p = 0; p < 2; p++)
        {
            foreach (EgoCard c in Players[p].EnumerateMonsters().Concat(Players[p].EnumerateSpells()))
            {
                if (!c.IsFaceUp || c.IsDisabled)
                    continue;
                for (int i = 0; i < c.Effects.Count; i++)
                {
                    EgoEffect eff = c.Effects[i];
                    if (eff.IsActive && eff.Code == EgoEffectCode.ChangeEnvironment && eff.IsInRange(c))
                        return (unchecked((uint)eff.EvaluateIntValue(c)), c.Controller);
                }
            }
        }
        for (int i = _fieldEffects.Count - 1; i >= 0; i--)
        {
            EgoEffect eff = _fieldEffects[i];
            if (eff.IsActive && eff.Code == EgoEffectCode.ChangeEnvironment)
                return (unchecked((uint)eff.EvaluateIntValue(eff.Handler)), eff.FieldPlayer);
        }
        return (0U, 2);
    }

    public EgoGroup GetDeckbottomGroup(int player, int count)
    {
        EgoGroup res = new();
        if ((uint)player > 1U || count <= 0)
            return res;
        List<EgoCard> main = Players[player].MainDeck;
        int n = Math.Min(count, main.Count);
        for (int i = 0; i < n; i++)
            res.AddCard(main[i]);
        return res;
    }

    public void RemoveCardsFromDuel(IEnumerable<EgoCard> cards)
    {
        foreach (EgoCard c in cards.ToList())
        {
            Zones.RemoveCardFromCurrentLocation(c);
            c.InvalidateEffectRelations();
            c.Location = 0;
            c.Sequence = 0;
        }
    }

    public bool IsEnvironment(uint code, int player = 2, CardLocation loc = CardLocation.Onfield)
    {
        for (int p = 0; p < 2; p++)
        {
            if (player is 0 or 1 && p != player)
                continue;
            EgoPlayerField pf = Players[p];
            if ((loc & (CardLocation.FieldZone | CardLocation.SpellZone)) != 0)
            {
                EgoCard? fz = pf.SpellZones[Ruleset.FieldSpellSlot];
                if (fz is { IsFaceUp: true, IsDisabled: false } && fz.IsCode(code))
                    return true;
            }
            foreach (EgoCard c in GetMatchingGroup(p, loc, 0))
            {
                if (!c.IsFaceUp && (c.Location is CardLocation.MonsterZone or CardLocation.SpellZone))
                    continue;
                if (c.IsCode(code))
                    return true;
                foreach (EgoEffect eff in c.EnumerateAppliedEffects(exactCode: EgoEffectCode.ChangeEnvironment))
                {
                    if (unchecked((uint)eff.EvaluateIntValue(c)) == code)
                        return true;
                }
            }
        }
        return false;
    }

    public EgoGroup GetOverlayGroup(int player, CardLocation selfLoc, CardLocation oppLoc)
    {
        EgoGroup res = new();
        foreach (EgoCard c in GetMatchingGroup(player, selfLoc, oppLoc))
        {
            for (int i = 0; i < c.XyzMaterials.Count; i++)
                res.AddCard(c.XyzMaterials[i]);
        }
        return res;
    }

    public int RemoveOverlayCards(int player, CardLocation selfLoc, CardLocation oppLoc, int min, int max, EgoReason reason)
    {
        EgoGroup mats = GetOverlayGroup(player, selfLoc, oppLoc);
        if (mats.Count < Math.Max(1, min))
            return 0;
        int take = Math.Clamp(min, 0, Math.Min(mats.Count, Math.Max(min, max)));
        using var moveBatch = BeginMoveBatch();
        int removed = 0;
        EventBus.EnterCompoundAction();
        try
        {
            for (int i = 0; i < take; i++)
                removed += SendToGrave(mats[i], reason);
        }
        finally
        {
            EventBus.ExitCompoundAction();
        }
        return removed;
    }

    // ==================== 区域可用数与位掩码计算 ====================

    internal uint GetStructuralInvalidPlaceMask() =>
        0x00800080U | ((Flags & EgoDuelFlags.SeparatePZone) != 0 ? 0U : 0xC000C000U);

    internal uint BuildMonsterPlaceDisabledMask(
        int selectingPlayer,
        int targetPlayer,
        EgoCard card,
        int sumPlayer,
        uint allowedZoneMask = 0xFFU)
    {
        uint selectableLocal;
        if (card.Location == CardLocation.Extra)
        {
            (_, uint unusableEx) = GetLocationCountFromExWithMask(targetPlayer, sumPlayer, null, card, allowedZoneMask);
            selectableLocal = ~unusableEx & 0x7FU;
        }
        else
        {
            (_, uint unusableMain) = GetMZoneCountWithMask(targetPlayer, null, sumPlayer, 1U, allowedZoneMask);
            selectableLocal = ~unusableMain & 0x1FU;
        }

        uint selectable32 = selectableLocal << (selectingPlayer == targetPlayer ? 0 : 16);
        return ~selectable32 | GetStructuralInvalidPlaceMask();
    }

    internal uint BuildSpellPlaceDisabledMask(
        int selectingPlayer,
        int targetPlayer,
        bool isFieldSpell,
        bool isPendulumZone,
        uint allowedZoneMask = 0xFFU)
    {
        uint selectableLocal = 0U;
        if (isFieldSpell)
        {
            selectableLocal = 1U << Ruleset.FieldSpellSlot;
        }
        else if (isPendulumZone)
        {
            (int pLeft, int pRight) = Zones.GetPendulumZoneSlots();
            EgoPlayerField pf = Players[targetPlayer];
            uint disabledS = (GetDisabledPlayerZoneMask(targetPlayer) >> 8) & 0xFFU;
            if ((uint)pLeft < (uint)pf.SpellZones.Length && pf.SpellZones[pLeft] is null &&
                (disabledS & (1U << pLeft)) == 0U && (allowedZoneMask & 0x1U) != 0U)
                selectableLocal |= 1U << pLeft;
            if ((uint)pRight < (uint)pf.SpellZones.Length && pf.SpellZones[pRight] is null &&
                (disabledS & (1U << pRight)) == 0U && (allowedZoneMask & 0x2U) != 0U)
                selectableLocal |= 1U << pRight;
        }
        else
        {
            (_, uint unusableS) = GetSZoneCount(targetPlayer, null, selectingPlayer, 1U, allowedZoneMask);
            selectableLocal = ~unusableS & 0x1FU;
        }

        uint selectable32 = selectableLocal << (8 + (selectingPlayer == targetPlayer ? 0 : 16));
        return ~selectable32 | GetStructuralInvalidPlaceMask();
    }

    internal uint GetDisabledPlayerZoneMask(int player)
    {
        uint disabled = 0U;
        for (int i = 0; i < _fieldEffects.Count; i++)
        {
            EgoEffect eff = _fieldEffects[i];
            if (!eff.IsActive || eff.Code != EgoEffectCode.DisableField)
                continue;
            uint raw = unchecked((uint)eff.EvaluateIntValue(eff.Handler));
            disabled |= eff.FieldPlayer == player ? (raw & 0xFFFFU) : (raw >> 16);
        }
        for (int p = 0; p < 2; p++)
        {
            foreach (EgoCard src in Players[p].EnumerateMonsters().Concat(Players[p].EnumerateSpells()))
            {
                if (!src.IsFaceUp || src.IsDisabled)
                    continue;
                for (int j = 0; j < src.Effects.Count; j++)
                {
                    EgoEffect eff = src.Effects[j];
                    if (!eff.IsActive || eff.Code != EgoEffectCode.DisableField || !eff.IsInRange(src))
                        continue;
                    uint raw = unchecked((uint)eff.EvaluateIntValue(src));
                    disabled |= src.Controller == player ? (raw & 0xFFFFU) : (raw >> 16);
                }
            }
        }
        return disabled;
    }

    private static HashSet<EgoCard>? BuildIgnoredSet(object? ignored) => ignored switch
    {
        EgoCard c => new HashSet<EgoCard>(ReferenceEqualityComparer.Instance) { c },
        EgoGroup g => new HashSet<EgoCard>(g, ReferenceEqualityComparer.Instance),
        _ => null
    };

    public (int Count, uint UnusableZoneMask) GetSZoneCount(int player, object? ignored = null, int usePlayer = -1, uint reason = 1U, uint zone = 0xFFU)
    {
        _ = (usePlayer, reason);
        if ((uint)player > 1U)
            return (0, 0x1FU);
        HashSet<EgoCard>? skip = BuildIgnoredSet(ignored);
        EgoPlayerField pf = Players[player];
        uint disabled = (GetDisabledPlayerZoneMask(player) >> 8) & 0x1FU;
        uint unusable = disabled | (~zone & 0x1FU);
        ReadOnlySpan<int> mainSlots = Ruleset.MainSpellSlots.AsSpan();
        for (int i = 0; i < 5; i++)
        {
            if (mainSlots.IndexOf(i) < 0)
            {
                unusable |= 1U << i;
                continue;
            }
            EgoCard? occ = pf.SpellZones[i];
            if (occ is not null && (skip is null || !skip.Contains(occ)))
                unusable |= 1U << i;
        }
        unusable &= 0x1FU;
        int count = 5 - System.Numerics.BitOperations.PopCount(unusable);
        return (count, unusable);
    }

    public (int Count, uint UnusableZoneMask) GetMZoneCountWithMask(int player, object? ignored = null, int usePlayer = -1, uint reason = 1U, uint zone = 0xFFU)
    {
        _ = (usePlayer, reason);
        if ((uint)player > 1U)
            return (0, 0x7FU);
        HashSet<EgoCard>? skip = BuildIgnoredSet(ignored);
        EgoPlayerField pf = Players[player];
        uint disabled = GetDisabledPlayerZoneMask(player) & 0x1FU;
        uint unusable = disabled | (~zone & 0x1FU);
        ReadOnlySpan<int> mainSlots = Ruleset.MainMonsterSlots.AsSpan();
        for (int i = 0; i < 5; i++)
        {
            if (mainSlots.IndexOf(i) < 0)
            {
                unusable |= 1U << i;
                continue;
            }
            EgoCard? occ = pf.MonsterZones[i];
            if (occ is not null && (skip is null || !skip.Contains(occ)))
                unusable |= 1U << i;
        }
        unusable &= 0x1FU;
        int count = 5 - System.Numerics.BitOperations.PopCount(unusable);
        return (count, unusable | 0x60U);
    }

    public (int Count, uint UnusableZoneMask) GetLocationCountWithMask(int player, CardLocation location, int usePlayer = -1, uint reason = 1U, uint zone = 0xFFU)
    {
        if ((uint)player > 1U)
            return (0, 0x7FU);
        return location switch
        {
            CardLocation.MonsterZone => GetMZoneCountWithMask(player, null, usePlayer, reason, zone),
            CardLocation.SpellZone => GetSZoneCount(player, null, usePlayer, reason, zone),
            CardLocation.FieldZone => Players[player].SpellZones[Ruleset.FieldSpellSlot] is null ? (1, 0U) : (0, 1U),
            _ => (0, 0U)
        };
    }

    public (int Count, uint UnusableZoneMask) GetLocationCountFromExWithMask(
        int player,
        int sumPlayer = -1,
        object? ignored = null,
        object? summonerCardOrType = null,
        uint zone = 0xFFU)
    {
        if ((uint)player > 1U)
            return (0, 0x7FU);
        if ((Flags & EgoDuelFlags.EmZone) == 0)
            return GetMZoneCountWithMask(player, ignored, sumPlayer, 1U, zone);

        HashSet<EgoCard>? skip = BuildIgnoredSet(ignored);
        EgoPlayerField self = Players[player];
        EgoPlayerField opp = Players[1 - player];
        bool fsxToMmz = (Flags & EgoDuelFlags.FsxMmZone) != 0;

        bool IsFree(EgoPlayerField f, int slot) =>
            f.MonsterZones[slot] is null || (skip is not null && skip.Contains(f.MonsterZones[slot]!));

        bool requiresEmzOrLink = summonerCardOrType switch
        {
            EgoCard sc => !fsxToMmz || sc.IsType(CardType.Link) || (sc.IsType(CardType.Pendulum) && sc.IsFaceUp),
            uint typeFlags => !fsxToMmz || (typeFlags & (uint)CardType.Link) != 0 || (typeFlags & (uint)CardType.Pendulum) != 0,
            _ => !fsxToMmz
        };

        uint disabled = GetDisabledPlayerZoneMask(player) & 0x7FU;
        uint flag = disabled | (~zone & 0x7FU);
        uint linkedMask = requiresEmzOrLink ? Zones.GetAllLinkedMainMonsterZoneMask(player, skip) : 0x1FU;
        ReadOnlySpan<int> mainSlots = Ruleset.MainMonsterSlots.AsSpan();
        for (int i = 0; i < 5; i++)
        {
            if (mainSlots.IndexOf(i) < 0 || !IsFree(self, i) || (linkedMask & (1U << i)) == 0)
                flag |= 1U << i;
        }

        bool selfOwns5 = !IsFree(self, 5);
        bool selfOwns6 = !IsFree(self, 6);
        if (selfOwns5 || selfOwns6)
        {
            flag |= (1U << 5) | (1U << 6);
        }
        else
        {
            if (!(IsFree(self, 5) && IsFree(opp, 6)))
                flag |= 1U << 5;
            if (!(IsFree(self, 6) && IsFree(opp, 5)))
                flag |= 1U << 6;
        }

        flag &= 0x7FU;
        int count = 5 - System.Numerics.BitOperations.PopCount(flag & 0x1FU);
        if ((~flag & 0x60U) != 0)
            count++;
        return (count, flag);
    }

    // ==================== 效果复制与残局重载 ====================

    public uint CopyCardEffects(EgoCard dst, uint sourceCode, EgoResetFlags reset, int resetCount = 1, bool replaceExisting = false)
    {
        if (dst is null || sourceCode == 0)
            return 0U;
        uint copyId = _nextCopyId++;
        if (replaceExisting)
        {
            for (int i = dst.Effects.Count - 1; i >= 0; i--)
            {
                if (!dst.Effects[i].IsHasProperty(EgoEffectFlag.Uncopyable))
                {
                    dst.Effects[i].IsActive = false;
                    dst.Effects.RemoveAt(i);
                }
            }
            dst.Status |= EgoCardStatus.EffectReplaced;
        }

        EgoCardData data = _cardReader(sourceCode)?.Clone() ?? EgoCardData.CreateFallback(sourceCode);
        EgoCard temp = new(0, data, dst.Owner, EgoCardKey.FromLegacyCode(sourceCode), duel: this)
        {
            Controller = dst.Controller,
            Location = dst.Location,
            Position = dst.Position
        };
        InitializeCardScript(temp);

        int count = Math.Max(1, resetCount);
        for (int i = 0; i < temp.Effects.Count; i++)
        {
            EgoEffect srcEff = temp.Effects[i];
            if (srcEff.IsHasProperty(EgoEffectFlag.Uncopyable))
                continue;
            EgoEffect cloned = srcEff.Clone(_nextEffectId++);
            cloned.Owner = dst;
            cloned.Handler = dst;
            cloned.CopyId = copyId;
            cloned.Property = (cloned.Property & ~EgoEffectFlag.Initial) | EgoEffectFlag.Copy;
            cloned.Reset = reset;
            cloned.ResetCount = count;
            dst.RegisterEffect(cloned);
        }
        return copyId;
    }

    public void MajesticCopy(EgoCard dst, EgoCard src)
    {
        if (dst is null || src is null)
            return;
        for (int i = 0; i < src.Effects.Count; i++)
        {
            EgoEffect srcEff = src.Effects[i];
            if (!srcEff.IsActivatableType || (srcEff.Type & (EgoEffectType.Activate | EgoEffectType.XMaterial)) != 0)
                continue;
            EgoEffect cloned = srcEff.Clone(_nextEffectId++);
            cloned.Owner = dst;
            cloned.Handler = dst;
            cloned.Property &= ~EgoEffectFlag.Initial;
            cloned.Reset = EgoResetFlags.Event | EgoResetFlags.Standard | EgoResetFlags.PhaseEnd | EgoResetFlags.SelfTurn | EgoResetFlags.OppoTurn;
            cloned.ResetCount = 1;
            if ((cloned.Type & EgoEffectType.TriggerForced) != 0)
            {
                cloned.Type = (cloned.Type & ~EgoEffectType.TriggerForced) | EgoEffectType.TriggerOptional;
                cloned.Property |= EgoEffectFlag.Delay;
            }
            if ((cloned.Type & EgoEffectType.QuickForced) != 0)
                cloned.Type = (cloned.Type & ~EgoEffectType.QuickForced) | EgoEffectType.QuickOptional;
            dst.RegisterEffect(cloned);
        }
    }

    public void ReloadFieldBegin(ulong rawFlags, int rule = 0, bool build = false)
    {
        if (!Options.AllowDebugApi)
            throw new InvalidOperationException("Debug.ReloadFieldBegin is disabled unless EgoDuelOptions.AllowDebugApi is enabled.");

        EgoDuelFlags finalFlags;
        int finalRule;
        if (rawFlags > uint.MaxValue || (rawFlags & (ulong)(EgoDuelFlags.PZone | EgoDuelFlags.EmZone | EgoDuelFlags.ThreeColumnsField)) != 0)
        {
            finalFlags = (EgoDuelFlags)rawFlags;
            int effectiveRule = rule > 0 ? rule : 3;
            if (!build)
            {
                finalFlags |= effectiveRule switch
                {
                    1 => EgoDuelFlags.ModeMr1,
                    2 => EgoDuelFlags.ModeMr2,
                    3 => EgoDuelFlags.ModeMr3,
                    4 => EgoDuelFlags.ModeMr4,
                    5 => EgoDuelFlags.ModeMr5,
                    _ => EgoDuelFlags.None
                };
            }
            finalRule = rule > 0 ? rule : ((finalFlags & EgoDuelFlags.FsxMmZone) != 0 ? 5 : ((finalFlags & EgoDuelFlags.EmZone) != 0 ? 4 : 3));
        }
        else
        {
            (EgoDuelFlags converted, int parsedRule) = EgoDuelOptions.ConvertClassicOptions(unchecked((uint)rawFlags));
            finalRule = rule > 0 ? rule : parsedRule;
            finalFlags = Ruleset.Flags | converted;
        }

        Ruleset = EgoDuelRuleset.From(finalFlags, finalRule);
        _allCards.Clear();
        _fieldEffects.Clear();
        _assumedCards.Clear();
        _stepSummoningBuffer.Clear();
        _pendingLpChanges.Clear();
        Array.Clear(_hintTiming);
        ClassicQueryCache.Clear();
        Chains.Clear();
        Battle.ClearPendingAttack();
        EventBus.Clear();
        for (int p = 0; p < 2; p++)
        {
            EgoPlayerField pf = Players[p];
            pf.MainDeck.Clear();
            pf.Hand.Clear();
            pf.Grave.Clear();
            pf.Removed.Clear();
            pf.Extra.Clear();
            Array.Clear(pf.MonsterZones);
            Array.Clear(pf.SpellZones);
            pf.ClearTurnCounters();
            pf.EffectUsageThisDuel.Clear();
            pf.EffectUsageThisChain.Clear();
            pf.PlayerFlagEffects.Clear();
        }
    }

    public void ReloadFieldEnd()
    {
        if (!Options.AllowDebugApi)
            throw new InvalidOperationException("Debug.ReloadFieldEnd is disabled unless EgoDuelOptions.AllowDebugApi is enabled.");
        if (Messages.Profile != EgoApiProfile.Classic)
        {
            Messages.WriteReloadField(this);
            return;
        }
        byte[] buf = new byte[512];
        int len = QueryFieldInfo(buf);
        if (len > 1)
            Messages.WriteMessage(GameMessage.ReloadField, w => w.WriteBytes(buf.AsSpan(1, len - 1)));
    }
}
