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
        List<(CardExecutor Rule, int Index)> postponed = null;
        foreach (var rule in executor.Executors)
        {
            if (rule.Type == ExecutorType.GoToEndPhase && main.CanEndPhase && WithoutCard(executor, rule))
                return (new(MainAction.ToEndPhase), null);
            if (rule.Type == ExecutorType.GoToBattlePhase && main.CanBattlePhase && WithoutCard(executor, rule))
                return (new(MainAction.ToBattlePhase), null);

            MainAction? action = rule.Type switch
            {
                ExecutorType.Activate => MainAction.Activate,
                ExecutorType.Summon or ExecutorType.SummonOrSet => MainAction.Summon,
                ExecutorType.SpSummon => MainAction.SpSummon,
                ExecutorType.MonsterSet => MainAction.SetMonster,
                ExecutorType.SpellSet => MainAction.SetSpell,
                ExecutorType.Repos => MainAction.Repos,
                _ => null
            };
            if (action == null)
                continue;

            var candidates = main.Candidates(action.Value);
            for (int i = 0; i < candidates.Count; i++)
            {
                var card = candidates[i];
                if (executor.AI.IsTag && executor.AI.TagSummons.Declined(action.Value, card))
                    continue;
                int desc = rule.Type == ExecutorType.Activate ? main.ActivableDescs[i] : -1;
                // 同一菜单有单边清场时，先尝试不会破坏己方卡的规则。暂缓的回调不产生预选。
                if (rule.Type == ExecutorType.Activate && !executor.AI.IsTag
                    && (rule.CardId == -1 || card?.IsOriginalCode(rule.CardId) == true)
                    && RemovalPolicy.HasOneSidedAlternative(executor.Duel, card, main.ActivableCards))
                {
                    (postponed ??= []).Add((rule, i));
                    continue;
                }
                if (!Matches(executor, rule, card, desc))
                    continue;

                if (rule.Type == ExecutorType.SummonOrSet)
                {
                    int set = main.MonsterSetableCards.IndexOf(card);
                    if (set >= 0 && executor.OnSelectMonsterSummonOrSet(card))
                        return (main.Command(MainAction.SetMonster, set), card);
                }
                return (main.Command(action.Value, i), card);
            }
        }
        if (postponed != null)
            foreach (var (rule, index) in postponed)
            {
                var card = main.ActivableCards[index];
                if (Matches(executor, rule, card, main.ActivableDescs[index]))
                    return (main.Command(MainAction.Activate, index), card);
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
            return (battle.Activation(i), battle.ActivableCards[i]);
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
        return Evaluate(executor, rule);
    }

    // 预检查和规则可能同时登记、消费预选。未命中或异常时，下一条规则应看到原来的队列。
    // 仅评估可用性时，即使命中也不保留预选。卡组内部字段与任意脚本副作用不由此处管理。
    internal static bool Evaluate(Executor executor, CardExecutor rule, ClientCard activation = null, bool preview = false)
    {
        var before = executor.AI.Selections;
        bool accepted = false;
        try
        {
            accepted = (activation == null || executor.OnPreActivate(activation))
                && (rule.Func?.Invoke() ?? true);
            // 规则刚指定了队友的卡作为全部素材时，在不可取消的选材前退回，连同其预选一起撤销。
            if (accepted && executor.AI.IsTag && executor.AI.Selections.CommitsTeammateMaterials(before)
                && rule.Type is ExecutorType.SpSummon or ExecutorType.Summon or ExecutorType.SummonOrSet
                    or ExecutorType.MonsterSet or ExecutorType.Activate)
                accepted = false;
            return accepted;
        }
        finally
        {
            if (!accepted || preview)
                executor.AI.Selections = before;
        }
    }

    private bool Matches(Executor executor, CardExecutor rule, ClientCard card, int desc, int timing = -1)
    {
        // 预检查可能会登记后续选择，只允许匹配的规则触发回调。
        if (card == null || (rule.CardId != -1 && !card.IsOriginalCode(rule.CardId)))
            return false;

        if (executor.AI.AvoidAction(rule.Type, card, desc))
            return false;

        bool activate = rule.Type == ExecutorType.Activate && card.Id != 0;
        int count = 0;
        if (activate && _activations.TryGetValue(card.Id, out count) && count >= 9)
            return false;

        executor.SetCard(rule.Type, card, desc, timing);
        if (!Evaluate(executor, rule, activate ? card : null))
            return false;

        // 同一回合共用原执行器的循环保护，无效状态下最多连续尝试三次。
        if (activate)
        {
            _activations[card.Id] = count + (card.IsDisabled() ? 3 : 1);
            executor.AI.PendingEffectCode = card.Id;
        }
        return true;
    }
}
