using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

/// <summary>
/// 连锁与效果发动裁决器：管理效果可发动性检查、咒文速度（Spell Speed 1/2/3）、
/// 基于 <see cref="EgoInteractionGate"/> 的协程挂起式 Cost/Target/LIFO 逆序结算、发动/效果无效及结算后通常魔陷送墓。
/// </summary>
internal sealed class EgoChainResolver(EgoDuel duel)
{
    private readonly List<EgoChainLink> _currentChain = [];
    private readonly List<EgoCard> _pendingSpellTrapToGrave = [];
    private int _consecutivePasses;
    private EgoChainContinuation _continuation;

    public IReadOnlyList<EgoChainLink> CurrentChain => _currentChain;

    public void CollectActivatableEffects(int player, bool quickOnly, List<EgoEffect> output)
    {
        EgoPlayerField self = duel.Players[player];

        foreach (EgoCard card in self.EnumerateActivatableZones())
        {
            for (int i = 0; i < card.Effects.Count; i++)
            {
                EgoEffect eff = card.Effects[i];
                if (!CanActivateEffect(player, card, eff, quickOnly))
                    continue;
                output.Add(eff);
            }
        }
    }

    public void CollectChainableResponses(int player, List<EgoEffect> output)
    {
        bool previousIsCounter = _currentChain.Count > 0 && _currentChain[^1].Effect.IsCounterTrap;
        List<EgoEffect> temp = [];
        CollectActivatableEffects(player, quickOnly: true, temp);

        for (int i = 0; i < temp.Count; i++)
        {
            EgoEffect eff = temp[i];
            if (previousIsCounter && !eff.IsCounterTrap)
                continue;
            if (!eff.IsSpellSpeed2OrHigher)
                continue;
            output.Add(eff);
        }
    }

    public bool CanTriggerEffect(int player, EgoCard card, EgoEffect eff)
    {
        if (!eff.IsActive || !eff.IsTriggerType)
            return false;
        if (!eff.IsInRange(card.Location))
            return false;
        if (IsAlreadyOnCurrentChain(eff))
            return false;
        if (!CanUseEffectCountLimit(player, eff))
            return false;
        return EvaluateCondition(player, card, eff);
    }

    public void BeginActivateEffect(EgoEffect effect, int triggerPlayer, EgoChainContinuation continuation, EgoPendingPrompt? fallbackPrompt)
    {
        EgoCard handler = effect.Handler;

        if ((effect.Type & EgoEffectType.Activate) != 0 && (handler.IsSpell || handler.IsTrap))
        {
            if (handler.Location == CardLocation.Hand)
            {
                bool isField = handler.IsType(CardType.Field);
                int slot = duel.Zones.FindFirstFreeSpellZone(triggerPlayer, isField);
                if (slot < 0)
                {
                    duel.RejectAndRetry(fallbackPrompt);
                    return;
                }

                if (isField && duel.Players[triggerPlayer].SpellZones[slot] is { } existingField)
                    duel.SendToGrave(existingField, EgoReason.Rule);

                duel.Zones.MoveCard(handler, triggerPlayer, CardLocation.SpellZone, slot, CardPosition.FaceUpAttack, EgoReason.Rule);
            }
            else if (handler.Location == CardLocation.SpellZone && handler.IsFaceDown)
            {
                CardPosition prev = handler.Position;
                handler.Position = CardPosition.FaceUpAttack;
                duel.EmitEvent(new EgoPositionChangedEvent(handler, prev, handler.Position));
            }

            if (!handler.IsType(CardType.Continuous) && !handler.IsType(CardType.Field) && !handler.IsType(CardType.Equip))
                _pendingSpellTrapToGrave.Add(handler);
        }

        EgoEffectContext ctx = new()
        {
            Duel = duel,
            Effect = effect,
            Handler = handler,
            TriggerPlayer = triggerPlayer,
            ChainLinkNumber = _currentChain.Count + 1
        };

        if (effect.AsyncCost is not null || effect.AsyncTarget is not null)
        {
            bool activationPassed = true;
            EgoPendingPrompt? suspended = duel.Interactions.StartAndPump(
                async ct =>
                {
                    if (effect.AsyncCost is not null && !await effect.AsyncCost(ctx, ct))
                    {
                        activationPassed = false;
                        return;
                    }
                    if (effect.Cost is not null && !effect.Cost(ctx))
                    {
                        activationPassed = false;
                        return;
                    }
                    if (effect.AsyncTarget is not null && !await effect.AsyncTarget(ctx, ct))
                    {
                        activationPassed = false;
                        return;
                    }
                    if (effect.Target is not null && !effect.Target(ctx))
                    {
                        activationPassed = false;
                    }
                },
                onCompleted: () =>
                {
                    if (activationPassed && !duel.IsEnded)
                        CommitChainLinkAndOfferResponse(effect, handler, triggerPlayer, ctx, continuation);
                });

            if (suspended is not null)
                duel.IssuePrompt(suspended);
            return;
        }

        if (effect.Cost is not null && !effect.Cost(ctx))
            return;
        if (effect.Target is not null && !effect.Target(ctx))
            return;

        CommitChainLinkAndOfferResponse(effect, handler, triggerPlayer, ctx, continuation);
    }

    public void StartChainWindow(int firstResponder, EgoChainContinuation continuation)
    {
        _continuation = continuation;
        _consecutivePasses = 0;
        OfferChainResponse(firstResponder);
    }

    public void HandleChainResponse(EgoChainPrompt prompt, int responseInt)
    {
        if (responseInt == -1)
        {
            _consecutivePasses++;
            if (_consecutivePasses >= 2 || _currentChain.Count == 0)
            {
                ResolveCurrentChain();
                return;
            }
            OfferChainResponse(1 - prompt.Player);
            return;
        }

        if ((uint)responseInt >= (uint)prompt.Candidates.Count)
        {
            duel.RejectAndRetry(prompt);
            return;
        }

        EgoEffect chosen = prompt.Candidates[responseInt];
        BeginActivateEffect(chosen, prompt.Player, prompt.Continuation, prompt);
    }

    public bool NegateActivation(int chainNumber)
    {
        int idx = chainNumber - 1;
        if ((uint)idx >= (uint)_currentChain.Count)
            return false;
        _currentChain[idx].IsNegated = true;
        duel.EmitEvent(new EgoChainStepEvent(GameMessage.ChainNegated, chainNumber));
        return true;
    }

    public bool NegateEffect(int chainNumber)
    {
        int idx = chainNumber - 1;
        if ((uint)idx >= (uint)_currentChain.Count)
            return false;
        _currentChain[idx].IsDisabled = true;
        duel.EmitEvent(new EgoChainStepEvent(GameMessage.ChainDisabled, chainNumber));
        return true;
    }

    public void Clear()
    {
        _currentChain.Clear();
        _pendingSpellTrapToGrave.Clear();
    }

    private void CommitChainLinkAndOfferResponse(
        EgoEffect effect,
        EgoCard handler,
        int triggerPlayer,
        EgoEffectContext ctx,
        EgoChainContinuation continuation)
    {
        RecordEffectUsage(triggerPlayer, effect);

        EgoChainLink link = new()
        {
            ChainNumber = _currentChain.Count + 1,
            Effect = effect,
            Context = ctx,
            Handler = handler,
            TriggerPlayer = triggerPlayer
        };
        _currentChain.Add(link);
        duel.EmitEvent(new EgoChainLinkAddedEvent(link));

        _continuation = continuation;
        _consecutivePasses = 0;
        OfferChainResponse(1 - triggerPlayer);
    }

    private void OfferChainResponse(int player)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            List<EgoEffect> candidates = [];
            CollectChainableResponses(player, candidates);
            if (candidates.Count > 0)
            {
                duel.IssuePrompt(new EgoChainPrompt(player, candidates, _continuation));
                return;
            }

            _consecutivePasses++;
            if (_consecutivePasses >= 2)
                break;
            player = 1 - player;
        }

        ResolveCurrentChain();
    }

    private void ResolveCurrentChain()
    {
        if (_currentChain.Count == 0)
        {
            FinalizeAfterChain();
            return;
        }

        bool hasAsyncOp = _currentChain.Any(static l => l.Effect.AsyncOperation is not null);
        if (!hasAsyncOp)
        {
            for (int i = _currentChain.Count - 1; i >= 0; i--)
            {
                EgoChainLink link = _currentChain[i];
                duel.EmitEvent(new EgoChainStepEvent(GameMessage.ChainSolving, link.ChainNumber));
                if (!link.IsNegated && !link.IsDisabled && !link.Handler.IsDisabled)
                    link.Effect.Operation?.Invoke(link.Context);
                duel.EmitEvent(new EgoChainStepEvent(GameMessage.ChainSolved, link.ChainNumber));
                if (duel.IsEnded)
                {
                    Clear();
                    return;
                }
            }

            FinalizeAfterChain();
            return;
        }

        // 支持脚本协程在连锁任意一环中途挂起（如 ctx.select_card / ctx.ask_yes_no / Duel.SelectMatchingCard）
        EgoPendingPrompt? suspended = duel.Interactions.StartAndPump(
            async ct =>
            {
                for (int i = _currentChain.Count - 1; i >= 0; i--)
                {
                    EgoChainLink link = _currentChain[i];
                    duel.EmitEvent(new EgoChainStepEvent(GameMessage.ChainSolving, link.ChainNumber));

                    if (!link.IsNegated && !link.IsDisabled && !link.Handler.IsDisabled)
                    {
                        if (link.Effect.AsyncOperation is not null)
                            await link.Effect.AsyncOperation(link.Context, ct);
                        else
                            link.Effect.Operation?.Invoke(link.Context);
                    }

                    duel.EmitEvent(new EgoChainStepEvent(GameMessage.ChainSolved, link.ChainNumber));
                    if (duel.IsEnded)
                    {
                        Clear();
                        return;
                    }
                }
            },
            onCompleted: FinalizeAfterChain);

        if (suspended is not null)
            duel.IssuePrompt(suspended);
    }

    private void FinalizeAfterChain()
    {
        if (duel.IsEnded)
        {
            Clear();
            return;
        }

        if (_currentChain.Count > 0)
        {
            duel.EmitEvent(new EgoChainEndedEvent());
            _currentChain.Clear();
        }

        for (int i = 0; i < _pendingSpellTrapToGrave.Count; i++)
        {
            EgoCard st = _pendingSpellTrapToGrave[i];
            if (st.Location == CardLocation.SpellZone)
                duel.SendToGrave(st, EgoReason.Rule);
        }
        _pendingSpellTrapToGrave.Clear();

        if (_continuation == EgoChainContinuation.AttackDeclaration)
            duel.Battle.ResolvePendingBattle();

        if (!duel.IsEnded && duel.CurrentPrompt is null)
            duel.EventBus.TryProcessPendingTriggers(_continuation);
    }

    private bool CanActivateEffect(int player, EgoCard card, EgoEffect eff, bool quickOnly)
    {
        if (!eff.IsActive || !eff.IsManualActivatableType)
            return false;
        if (quickOnly && !eff.IsQuickEffect)
            return false;
        if (!eff.IsInRange(card.Location))
            return false;
        if (IsAlreadyOnCurrentChain(eff))
            return false;

        if ((eff.Type & EgoEffectType.Activate) != 0 &&
            card.Location == CardLocation.SpellZone &&
            card.IsFaceUp)
            return false;

        if (card.Location == CardLocation.SpellZone &&
            card.IsFaceDown &&
            (card.Status & EgoCardStatus.SetTurn) != 0 &&
            (card.IsTrap || card.IsType(CardType.QuickPlay)))
            return false;

        if (card.Location == CardLocation.Hand && (eff.Type & EgoEffectType.Activate) != 0)
        {
            if (card.IsTrap)
                return false;
            if (duel.Zones.FindFirstFreeSpellZone(player, card.IsType(CardType.Field)) < 0)
                return false;
        }

        if (!CanUseEffectCountLimit(player, eff))
            return false;

        return EvaluateCondition(player, card, eff);
    }

    private bool IsAlreadyOnCurrentChain(EgoEffect eff)
    {
        for (int i = 0; i < _currentChain.Count; i++)
        {
            if (ReferenceEquals(_currentChain[i].Effect, eff))
                return true;
        }
        return false;
    }

    private bool EvaluateCondition(int player, EgoCard card, EgoEffect eff)
    {
        if (eff.Condition is null)
            return true;

        EgoEffectContext condCtx = new()
        {
            Duel = duel,
            Effect = eff,
            Handler = card,
            TriggerPlayer = player,
            ChainLinkNumber = _currentChain.Count + 1
        };
        return eff.Condition(condCtx);
    }

    private bool CanUseEffectCountLimit(int player, EgoEffect effect)
    {
        if (effect.CountLimit <= 0)
            return true;
        uint key = effect.CountLimitCode != 0 ? effect.CountLimitCode : effect.EffectId;
        duel.Players[player].EffectUsageThisTurn.TryGetValue(key, out int used);
        return used < effect.CountLimit;
    }

    private void RecordEffectUsage(int player, EgoEffect effect)
    {
        if (effect.CountLimit <= 0)
            return;
        uint key = effect.CountLimitCode != 0 ? effect.CountLimitCode : effect.EffectId;
        duel.Players[player].EffectUsageThisTurn.TryGetValue(key, out int used);
        duel.Players[player].EffectUsageThisTurn[key] = used + 1;
    }
}
