using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;

namespace WindBot.Game;

/// <summary>仅在启用战术的 1v1 询问中构造快照，旧执行器的卡片引用不会交给战术。</summary>
internal sealed class SkillDecisions
{
    private readonly Duel _duel;
    private readonly BotPerspective _view;
    private readonly StrategyEvaluator _evaluator;
    internal EffectPlanTracker EffectPlans => _evaluator.EffectPlans;
    internal SummonTracker Summons { get; }
    internal BattleTracker Battles { get; }

    internal SkillDecisions(GameClient game, Duel duel, WindBotPlayer strategy)
    {
        _duel = duel;
        Summons = new(duel);
        Battles = new(duel);
        _view = new(duel, game.CardRepository);
        _evaluator = new(strategy, game.StrategyPreview);
    }

    internal MainPhaseAction Select(MainPhase main, BotAdvisor.Offer advice)
    {
        var menu = new Menu<MainPhaseAction>(main.SummonableCards.Count + main.SpecialSummonableCards.Count
            + main.ReposableCards.Count + main.MonsterSetableCards.Count + main.SpellSetableCards.Count
            + main.ActivableCards.Count + 2);
        for (int i = 0; i < main.SummonableCards.Count; i++)
        {
            var card = main.SummonableCards[i];
            menu.Add(BotPerspective.Describe(card, BotActionKind.Summon), main.SummonAction(i), card);
        }
        for (int i = 0; i < main.SpecialSummonableCards.Count; i++)
        {
            var card = main.SpecialSummonableCards[i];
            menu.Add(BotPerspective.Describe(card, BotActionKind.SpecialSummon), main.SpecialSummonAction(i), card);
        }
        Add(main.ReposableCards, BotActionKind.Reposition, MainPhaseAction.MainAction.Repos);
        Add(main.MonsterSetableCards, BotActionKind.SetMonster, MainPhaseAction.MainAction.SetMonster);
        Add(main.SpellSetableCards, BotActionKind.SetSpell, MainPhaseAction.MainAction.SetSpell);
        for (int i = 0; i < main.ActivableCards.Count; i++)
            menu.Add(BotPerspective.Describe(main.ActivableCards[i], BotActionKind.Activate, main.ActivableDescs[i]),
                new(MainPhaseAction.MainAction.Activate, main.ActivationIndex(i)));
        if (main.CanBattlePhase)
            menu.Add(new(BotActionKind.BattlePhase), new(MainPhaseAction.MainAction.ToBattlePhase));
        if (main.CanEndPhase)
            menu.Add(new(BotActionKind.EndPhase), new(MainPhaseAction.MainAction.ToEndPhase));
        Summons.Reset();
        Battles.Reset();
        return menu.Choose(_evaluator, _view.Observe(), EffectPlans.BeginIdle(), Summons, advice: advice);

        void Add(IList<ClientCard> cards, BotActionKind kind, MainPhaseAction.MainAction command)
        {
            foreach (var card in cards)
                menu.Add(BotPerspective.Describe(card, kind), new(command, card.ActionIndex));
        }
    }

    internal BattlePhaseAction Select(BattlePhase battle, ISet<ClientCard> rejected, BotAdvisor.Offer advice)
    {
        Battles.Reset();
        var menu = new Menu<BattlePhaseAction>(battle.ActivableCards.Count + battle.AttackableCards.Count + 2);
        for (int i = 0; i < battle.ActivableCards.Count; i++)
        {
            int index = i < battle.ActivableIndexes.Count ? battle.ActivableIndexes[i] : i;
            menu.Add(BotPerspective.Describe(battle.ActivableCards[i], BotActionKind.Activate, battle.ActivableDescs[i]),
                new(BattlePhaseAction.BattleAction.Activate, index));
        }
        for (int i = 0; i < battle.AttackableCards.Count; i++)
        {
            var card = battle.AttackableCards[i];
            if (!rejected.Contains(card))
                menu.Add(BotPerspective.Describe(card, BotActionKind.Attack), new(BattlePhaseAction.BattleAction.Attack, i), card);
        }
        if (battle.CanMainPhaseTwo)
            menu.Add(new(BotActionKind.MainPhaseTwo), new(BattlePhaseAction.BattleAction.ToMainPhaseTwo));
        if (battle.CanEndPhase)
            menu.Add(new(BotActionKind.EndPhase), new(BattlePhaseAction.BattleAction.ToEndPhase));
        return menu.Choose(_evaluator, _view.Observe(), battles: Battles, advice: advice);
    }

    internal int? SelectChain(ClassicChainPrompt prompt)
    {
        bool canPass = !prompt.Effects.Any(effect => effect.Forced);
        var actions = new BotAction[prompt.Effects.Length + (canPass ? 1 : 0)];
        for (int i = 0; i < prompt.Effects.Length; i++)
            actions[i] = _view.Chain(prompt.Effects[i]);
        if (canPass)
            actions[^1] = new(BotActionKind.PassChain);

        var window = new BotChainWindow(prompt.Hint1 | prompt.Hint2, canPass, _duel.CurrentChain.Count,
            _duel.CurrentChain.Count == 0 ? null : _duel.LastChainPlayer == 1);
        int? index = _evaluator.Decide(_view.Observe(chain: window), actions,
            trigger: Summons.TakeForChain(actions))?.ActionIndex;
        return index == prompt.Effects.Length ? -1 : index;
    }

    internal bool? SelectTrigger(ClientCard card, int code, int description)
    {
        if (Summons.TakeForSource(card.Controller, code, card.Location, card.Sequence) is not { } trigger)
            return null;
        var action = BotPerspective.Describe(card, BotActionKind.Chain, description);
        if (!trigger.Plan.MatchesSource(action, trigger.Slot, true))
            return null;
        var window = new BotChainWindow(0, true, _duel.CurrentChain.Count,
            _duel.CurrentChain.Count == 0 ? null : _duel.LastChainPlayer == 1) { IsEffectQuestion = true };
        var decision = _evaluator.Decide(_view.Observe(chain: window), [action, new(BotActionKind.PassChain)],
            trigger: trigger);
        return decision?.ActionIndex switch { 0 => true, 1 => false, _ => null };
    }

    internal void BindAutomatic(int side, int code, CardLocation location, int slot, int description)
    {
        if (Summons.TakeForSource(side, code, location, slot) is { } trigger
            && description == trigger.Plan.Trigger.Description)
            _evaluator.BindAutomatic(_view.Observe(), trigger);
    }

    internal bool? SelectYesNo(int description)
    {
        if (EffectPlans.PendingQuestion is not { } intent)
            return null;
        bool? answer = _evaluator.DecideOptional(_view.Observe(), intent, description);
        EffectPlans.Answer(answer);
        return answer;
    }

    internal void SkipSelection()
    {
        Summons.StopSelecting();
        EffectPlans.SkipSelection();
    }

    internal ImmutableArray<int>? SelectSum(ClassicSumPrompt prompt, int hint)
    {
        var plan = Summons.Materials;
        SkipSelection();
        if (plan == null || plan.Hint != hint || !prompt.Exact)
            return null;
        return plan.PickSum(prompt.Target, prompt.Min, prompt.Max,
            [.. prompt.Mandatory.Select(Project)], [.. prompt.Cards.Select(Project)]);

        BotSumMaterial Project(ClassicSumCard entry)
        {
            var action = _view.SelectCard(new(entry.Code, entry.Controller, entry.Location, entry.Sequence, 0));
            var values = entry.Values;
            return new(action, values.Value1, values.Value2);
        }
    }

    internal ImmutableArray<int>? SelectCards(ClassicCardPrompt prompt, int hint, bool stepwise)
    {
        var context = new BotCardSelection(hint, prompt.Min, prompt.Max, prompt.Cancelable,
            stepwise, prompt.Finishable, prompt.Selected.Length);
        // 牌堆检索只展示询问明示的候选。按卡号排序，响应时再恢复原包索引。
        var actions = prompt.Cards.Select(_view.SelectCard).ToArray();
        var board = _view.Observe(selection: context);
        if ((EffectPlans.Materials ?? Summons.Materials) is { } plan)
        {
            // 有些脚本每轮只问一张。下轮仍须重新核对提示、已选组和合法候选。
            var picks = plan.Pick(context, actions, [.. prompt.Selected.Select(_view.SelectCard)]);
            if (picks is not { IsEmpty: false })
                SkipSelection();
            if (picks.HasValue)
                return picks;
        }
        else if (EffectPlans.Pick(board, actions) is { } planned)
            return planned;
        int[] order = Enumerable.Range(0, actions.Length)
            .OrderBy(i => actions[i].Location == CardLocation.Deck ? actions[i].CardCode ?? 0 : 0).ToArray();
        var decision = _evaluator.DecideCards(board, order.Select(i => actions[i]).ToArray());
        if (decision is not { } indices || indices.Length > 63)
            return null;
        return [.. indices.Select(i => order[i])];
    }

    // 两个阶段至多各有两个阶段切换选项。只把实际可选的部分传给决策器。
    private sealed class Menu<T>(int capacity) where T : class
    {
        private readonly BotAction[] _actions = new BotAction[capacity];
        private readonly (T Response, ClientCard Source)[] _responses = new (T, ClientCard)[capacity];
        private int _count;

        internal void Add(BotAction action, T response, ClientCard source = null)
        {
            _actions[_count] = action;
            _responses[_count++] = (response, source);
        }

        internal T Choose(StrategyEvaluator evaluator, BotObservation board, BotContinuation continuation = null,
            SummonTracker summons = null, BattleTracker battles = null, BotAdvisor.Offer advice = null)
        {
            var actions = _actions.AsSpan(0, _count);
            if ((evaluator.Decide(board, actions, continuation) ?? advice?.Decide(board, actions)) is not { } decision)
                return null;
            var (response, source) = _responses[decision.ActionIndex];
            if (decision.Summon != null)
                summons?.Propose(decision.Summon, source);
            if (decision.Attack is { } intent)
                battles?.Propose(source, intent);
            return response;
        }
    }
}
