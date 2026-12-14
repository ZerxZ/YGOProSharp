using System.Collections.Immutable;
using YGOProSharp.Core;

namespace WindBot.Game;

/// <summary>仅在启用战术的 1v1 询问中构造快照，旧执行器的卡片引用不会交给战术。</summary>
internal sealed class SkillDecisions
{
    private readonly Duel _duel;
    private readonly BotPerspective _view;
    private readonly StrategyEvaluator _evaluator;
    internal SearchTracker Searches => _evaluator.Searches;

    internal SkillDecisions(GameClient game, Duel duel)
    {
        _duel = duel;
        _view = new(duel, game.CardRepository);
        _evaluator = new(game.Strategy, game.StrategyPreview);
    }

    internal MainPhaseAction Select(MainPhase main)
    {
        var menu = new Menu<MainPhaseAction>();
        Add(main.SummonableCards, BotActionKind.Summon, MainPhaseAction.MainAction.Summon);
        Add(main.SpecialSummonableCards, BotActionKind.SpecialSummon, MainPhaseAction.MainAction.SpSummon);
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
        return menu.Choose(_evaluator, _view.Observe());

        void Add(IList<ClientCard> cards, BotActionKind kind, MainPhaseAction.MainAction command)
        {
            foreach (var card in cards)
                menu.Add(BotPerspective.Describe(card, kind), new(command, card.ActionIndex));
        }
    }

    internal BattlePhaseAction Select(BattlePhase battle)
    {
        var menu = new Menu<BattlePhaseAction>();
        for (int i = 0; i < battle.ActivableCards.Count; i++)
        {
            int index = i < battle.ActivableIndexes.Count ? battle.ActivableIndexes[i] : i;
            menu.Add(BotPerspective.Describe(battle.ActivableCards[i], BotActionKind.Activate, battle.ActivableDescs[i]),
                new(BattlePhaseAction.BattleAction.Activate, index));
        }
        foreach (var card in battle.AttackableCards)
            menu.Add(BotPerspective.Describe(card, BotActionKind.Attack), new(BattlePhaseAction.BattleAction.Attack, card.ActionIndex));
        if (battle.CanMainPhaseTwo)
            menu.Add(new(BotActionKind.MainPhaseTwo), new(BattlePhaseAction.BattleAction.ToMainPhaseTwo));
        if (battle.CanEndPhase)
            menu.Add(new(BotActionKind.EndPhase), new(BattlePhaseAction.BattleAction.ToEndPhase));
        return menu.Choose(_evaluator, _view.Observe());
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
        int? index = _evaluator.Decide(_view.Observe(chain: window), actions);
        return index == prompt.Effects.Length ? -1 : index;
    }

    internal ImmutableArray<int>? SelectCards(ClassicCardPrompt prompt, int hint, bool stepwise, BotSearchIntent search)
    {
        var context = new BotCardSelection(hint, prompt.Min, prompt.Max, prompt.Cancelable,
            stepwise, prompt.Finishable, prompt.Selected.Length);
        // 牌堆检索只展示询问明示的候选。按卡号排序，响应时再恢复原包索引。
        var actions = prompt.Cards.Select(_view.SelectCard).ToArray();
        var board = _view.Observe(selection: context);
        if (search?.Pick(board, actions) is int index)
            return [index];
        int[] order = Enumerable.Range(0, actions.Length)
            .OrderBy(i => actions[i].Location == CardLocation.Deck ? actions[i].CardCode ?? 0 : 0).ToArray();
        var decision = _evaluator.DecideCards(board, order.Select(i => actions[i]).ToArray());
        if (decision is not { } indices || indices.Length > 63)
            return null;
        return [.. indices.Select(i => order[i])];
    }

    private sealed class Menu<T> where T : class
    {
        private readonly List<BotAction> _actions = new();
        private readonly List<T> _responses = new();

        internal void Add(BotAction action, T response)
        {
            _actions.Add(action);
            _responses.Add(response);
        }

        internal T Choose(StrategyEvaluator evaluator, BotObservation board) =>
            evaluator.Decide(board, _actions.ToArray()) is int index ? _responses[index] : null;
    }
}
