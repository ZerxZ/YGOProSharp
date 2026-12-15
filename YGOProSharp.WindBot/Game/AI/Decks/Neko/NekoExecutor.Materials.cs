namespace WindBot.Game.AI.Decks;

public partial class NekoExecutor
{
    private IList<ClientCard> SelectDiscard(CardSelectionPrompt prompt)
    {
        var (cards, min, _, _, _) = prompt;
        var duplicates = cards.GroupBy(i => i.Id).SelectMany(g => g.Skip(1));
        var handTraps = cards.Where(i => i.IsCode(CardId.MaxxG, CardId.Mulcharmy_Fuwalos, CardId.Infinite_Impermanence,
            CardId.AshBlossom, CardId.CalledbytheGrave, CardId.Dominus_Purge));
        var used = cards.Where(i => !Count.CheckActivate(i.Id) || !Count.CheckActivate(i.Id + 1));
        return Util.CheckSelectCount(duplicates.Concat(handTraps).Concat(used).ToList(), cards, min, min);
    }

    private IList<ClientCard> SelectMaterials(CardSelectionPrompt prompt)
    {
        var (cards, min, _, _, _) = prompt;
        var expendable = cards.Where(Duel.ChainTargets.Contains)
            .Concat(cards.Where(c => DefaultCheckWhetherCardIsNegated(c)));
        var ranked = cards.Any(c => !c.HasType(CardType.Link) && !c.HasType(CardType.Tuner))
            ? expendable.OrderBy(c => c.Level).Concat(cards.Where(IsMainDeckMaterial))
            : expendable.Concat(RankLinkOne(cards));
        return Util.CheckSelectCount(ranked.ToList(), cards, min, min);
    }

    private static bool IsMainDeckMaterial(ClientCard card) =>
        !card.HasType(CardType.Synchro) && !card.HasType(CardType.Link);

    private static IEnumerable<ClientCard> RankLinkOne(IList<ClientCard> cards) =>
        cards.Where(c => c.LinkCount == 1 && !c.HasSetcode(SetCode.Neko))
            .Concat(cards.Where(c => c.LinkCount == 1 && c.HasSetcode(SetCode.Neko)));

    private IList<ClientCard> SelectTarget(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        if (cards.Any(c => c.Controller == 1))
        {
            var opponents = cards.Where(c => c.Controller == 1).ToList();
            var available = opponents.Where(c => !Duel.ChainTargets.Contains(c)).OrderByDescending(c => c.IsFaceup()).ToList();
            return Util.CheckSelectCount(available.Count > 0 ? available : opponents, cards, min, max);
        }

        if (HasActiveNekoLink())
        {
            var levelOne = cards.Where(c => DefaultCheckWhetherCardIsNegated(c) && c.Level == 1).ToList();
            if (levelOne.Count == 0) levelOne = cards.Where(c => c.Level == 1).ToList();
            if (levelOne.Count > 0)
                return Util.CheckSelectCount(levelOne.Concat(RankLinkOne(cards)).ToList(), cards, min, min);
        }

        var fallback = cards.Where(c => DefaultCheckWhetherCardIsNegated(c)).OrderBy(c => c.Level)
            .Concat(cards.Where(IsMainDeckMaterial)).ToList();
        return fallback.Count > 0 ? Util.CheckSelectCount(fallback, cards, min, min) : null;
    }
}
