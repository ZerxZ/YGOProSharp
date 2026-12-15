namespace WindBot.Game.AI.Decks;

internal partial class Rank8Executor
{
    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        if (min == 1 && max == 1)
        {
            if (hint == HintMsg.Faceup && Duel.GetCurrentChainCard() is { Controller: 0 } source
                && source.IsCode(CardId.Number38HopeHarbingerDragonTitanicGalaxy) && cards.Contains(source))
                return new List<ClientCard> { source };

            if (hint == HintMsg.SpSummon && Duel.GetCurrentSolvingChainInfo() is { ActivatePlayer: 0 } chain
                && chain.IsActivateCode(CardId.TheZombieVampire) && ZombieVampireTarget(cards) is { } target)
                return new List<ClientCard> { target };
        }
        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    private ClientCard ZombieVampireTarget(IList<ClientCard> cards) =>
        cards.Where(c => c.Controller == 1 && c.Level >= 4).MaxBy(c => c.Attack)
        ?? cards.Where(c => c.Controller == 0 && c.IsCode(HorusMonsterIds) && _horusSpecialSummonedThisTurn.Contains(c.Id))
            .MaxBy(c => c.Attack)
        ?? cards.MaxBy(c => c.Attack);
}
