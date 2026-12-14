using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace WindBot.Game;

/// <summary>仅在启用战术的 1v1 询问中构造快照，旧执行器的卡片引用不会交给战术。</summary>
internal sealed class SkillDecisions(WindBotPlayer player, Duel duel)
{
    internal MainPhaseAction Select(MainPhase main)
    {
        var menu = new Menu<MainPhaseAction>();
        Add(main.SummonableCards, BotActionKind.Summon, MainPhaseAction.MainAction.Summon);
        Add(main.SpecialSummonableCards, BotActionKind.SpecialSummon, MainPhaseAction.MainAction.SpSummon);
        Add(main.ReposableCards, BotActionKind.Reposition, MainPhaseAction.MainAction.Repos);
        Add(main.MonsterSetableCards, BotActionKind.SetMonster, MainPhaseAction.MainAction.SetMonster);
        Add(main.SpellSetableCards, BotActionKind.SetSpell, MainPhaseAction.MainAction.SetSpell);
        for (int i = 0; i < main.ActivableCards.Count; i++)
            menu.Add(Describe(main.ActivableCards[i], BotActionKind.Activate, main.ActivableDescs[i]),
                new(MainPhaseAction.MainAction.Activate, main.ActivationIndex(i)));
        if (main.CanBattlePhase)
            menu.Add(new(BotActionKind.BattlePhase), new(MainPhaseAction.MainAction.ToBattlePhase));
        if (main.CanEndPhase)
            menu.Add(new(BotActionKind.EndPhase), new(MainPhaseAction.MainAction.ToEndPhase));
        return menu.Choose(player, Observe());

        void Add(IList<ClientCard> cards, BotActionKind kind, MainPhaseAction.MainAction command)
        {
            foreach (var card in cards)
                menu.Add(Describe(card, kind), new(command, card.ActionIndex));
        }
    }

    internal BattlePhaseAction Select(BattlePhase battle)
    {
        var menu = new Menu<BattlePhaseAction>();
        for (int i = 0; i < battle.ActivableCards.Count; i++)
        {
            int index = i < battle.ActivableIndexes.Count ? battle.ActivableIndexes[i] : i;
            menu.Add(Describe(battle.ActivableCards[i], BotActionKind.Activate, battle.ActivableDescs[i]),
                new(BattlePhaseAction.BattleAction.Activate, index));
        }
        foreach (var card in battle.AttackableCards)
            menu.Add(Describe(card, BotActionKind.Attack), new(BattlePhaseAction.BattleAction.Attack, card.ActionIndex));
        if (battle.CanMainPhaseTwo)
            menu.Add(new(BotActionKind.MainPhaseTwo), new(BattlePhaseAction.BattleAction.ToMainPhaseTwo));
        if (battle.CanEndPhase)
            menu.Add(new(BotActionKind.EndPhase), new(BattlePhaseAction.BattleAction.ToEndPhase));
        return menu.Choose(player, Observe());
    }

    private BotObservation Observe()
    {
        var self = duel.Fields[0];
        var opponent = duel.Fields[1];
        return new(duel.Turn, duel.Phase, self.LifePoints, opponent.LifePoints,
            [.. self.Hand.Where(c => c is { Id: > 0 }).Select(c => c.Id)], opponent.Hand.Count,
            Monsters(self), Monsters(opponent));
    }

    private static ImmutableArray<BotMonster> Monsters(ClientField field) =>
        [.. field.MonsterZone.Where(card => card != null).Select(card => card.IsFaceup()
            ? new BotMonster(card.Id, card.Attack, card.Defense, (CardPosition)card.Position)
            : new BotMonster(null, null, null, (CardPosition)card.Position))];

    private static BotAction Describe(ClientCard card, BotActionKind kind, int? description = null)
    {
        bool visible = card.Location != CardLocation.Deck &&
            (card.Controller == 0 || (card.IsFaceup() && card.Location is CardLocation.MonsterZone or CardLocation.SpellZone));
        if (!visible)
            return new(kind);
        int? attack = card.Location == CardLocation.MonsterZone ? card.Attack : card.Data?.Attack;
        return new(kind, card.Id, attack, description, kind == BotActionKind.Attack && card.CanDirectAttack);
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

        internal T Choose(WindBotPlayer player, BotObservation board)
        {
            try
            {
                var decision = player.Decide(board, _actions.ToArray());
                return decision.HasValue ? _responses[decision.Value.ActionIndex] : null;
            }
            catch (Exception ex)
            {
                Logger.WriteErrorLine($"战术评分失败，回退卡组执行器。{ex.GetType().Name}");
                return null;
            }
        }
    }
}
