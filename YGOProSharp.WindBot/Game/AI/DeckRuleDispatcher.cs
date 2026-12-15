using System.Collections.Generic;
using static WindBot.Game.MainPhaseAction;
using static WindBot.Game.BattlePhaseAction;

namespace WindBot.Game.AI;

/// <summary>按注册顺序匹配卡组规则。同一规则内沿用询问顺序，选中后再映射回协议下标。</summary>
internal sealed class DeckRuleDispatcher
{
    private readonly Dictionary<int, int> _activations = new();

    public void ResetTurn() => _activations.Clear();

    public bool Surrender(Executor executor)
    {
        foreach (var rule in executor.Executors)
            if (rule.Type == ExecutorType.Surrender && WithoutCard(executor, rule))
                return true;
        return false;
    }

    public (MainPhaseAction Command, ClientCard Card)? Main(Executor executor, MainPhase main)
    {
        foreach (var rule in executor.Executors)
        {
            if (rule.Type == ExecutorType.GoToEndPhase && main.CanEndPhase && WithoutCard(executor, rule))
                return (new(MainAction.ToEndPhase), null);
            if (rule.Type == ExecutorType.GoToBattlePhase && main.CanBattlePhase && WithoutCard(executor, rule))
                return (new(MainAction.ToBattlePhase), null);

            var candidates = rule.Type switch
            {
                ExecutorType.Activate => main.ActivableCards,
                ExecutorType.Summon or ExecutorType.SummonOrSet => main.SummonableCards,
                ExecutorType.SpSummon => main.SpecialSummonableCards,
                ExecutorType.MonsterSet => main.MonsterSetableCards,
                ExecutorType.SpellSet => main.SpellSetableCards,
                ExecutorType.Repos => main.ReposableCards,
                _ => null
            };
            if (candidates == null)
                continue;

            for (int i = 0; i < candidates.Count; i++)
            {
                var card = candidates[i];
                int desc = rule.Type == ExecutorType.Activate ? main.ActivableDescs[i] : -1;
                if (!Matches(executor, rule, card, desc))
                    continue;

                MainPhaseAction action = rule.Type switch
                {
                    ExecutorType.Activate => new(MainAction.Activate, main.ActivationIndex(i)),
                    ExecutorType.SpSummon => main.SpecialSummonAction(i),
                    ExecutorType.MonsterSet => new(MainAction.SetMonster, card.ActionIndex),
                    ExecutorType.SpellSet => new(MainAction.SetSpell, card.ActionIndex),
                    ExecutorType.Repos => new(MainAction.Repos, card.ActionIndex),
                    ExecutorType.SummonOrSet when main.MonsterSetableCards.Contains(card)
                        && executor.OnSelectMonsterSummonOrSet(card) => new(MainAction.SetMonster, card.ActionIndex),
                    _ => main.SummonAction(i)
                };
                return (action, card);
            }
        }
        return null;
    }

    public (BattlePhaseAction Command, ClientCard Card)? Battle(Executor executor, BattlePhase battle)
    {
        foreach (var rule in executor.Executors)
        {
            if (rule.Type == ExecutorType.GoToMainPhase2 && battle.CanMainPhaseTwo && WithoutCard(executor, rule))
                return (new(BattleAction.ToMainPhaseTwo), null);
            if (rule.Type == ExecutorType.GoToEndPhase && battle.CanEndPhase && WithoutCard(executor, rule))
                return (new(BattleAction.ToEndPhase), null);
            if (rule.Type != ExecutorType.Activate)
                continue;
            int i = Activation(executor, rule, battle.ActivableCards, battle.ActivableDescs, -1);
            if (i < 0)
                continue;
            var card = battle.ActivableCards[i];
            int index = i < battle.ActivableIndexes.Count ? battle.ActivableIndexes[i] : card.ActionIndex[0];
            return (new(BattleAction.Activate, index), card);
        }
        return null;
    }

    public int Chain(Executor executor, IList<ClientCard> cards, IList<int> descriptions, int timing)
    {
        foreach (var rule in executor.Executors)
        {
            if (rule.Type != ExecutorType.Activate)
                continue;
            int i = Activation(executor, rule, cards, descriptions, timing);
            if (i >= 0)
                return i;
        }
        return -1;
    }

    private int Activation(Executor executor, CardExecutor rule, IList<ClientCard> cards, IList<int> descriptions, int timing)
    {
        for (int i = 0; i < cards.Count; i++)
            if (Matches(executor, rule, cards[i], descriptions[i], timing))
                return i;
        return -1;
    }

    public bool Effect(Executor executor, ClientCard card, int desc)
    {
        foreach (var rule in executor.Executors)
            if (rule.Type == ExecutorType.Activate && Matches(executor, rule, card, desc))
                return true;
        return false;
    }

    private static bool WithoutCard(Executor executor, CardExecutor rule)
    {
        executor.SetCard(rule.Type, null, -1);
        return rule.Func?.Invoke() ?? true;
    }

    private bool Matches(Executor executor, CardExecutor rule, ClientCard card, int desc, int timing = -1)
    {
        // 预检查可能会登记后续选择，只允许匹配的规则触发回调。
        if (card == null || (rule.CardId != -1 && !card.IsOriginalCode(rule.CardId)))
            return false;

        bool activate = rule.Type == ExecutorType.Activate && card.Id != 0;
        int count = 0;
        if (activate && _activations.TryGetValue(card.Id, out count) && count >= 9)
            return false;

        executor.SetCard(rule.Type, card, desc, timing);
        if (activate && !executor.OnPreActivate(card))
            return false;
        if (rule.Func?.Invoke() == false)
            return false;

        // 同一回合共用原执行器的循环保护，无效状态下最多连续尝试三次。
        if (activate)
            _activations[card.Id] = count + (card.IsDisabled() ? 3 : 1);
        return true;
    }
}
