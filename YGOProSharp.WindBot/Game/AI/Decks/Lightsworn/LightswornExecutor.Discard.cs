namespace WindBot.Game.AI.Decks;

public partial class LightswornExecutor
{
    private int GetDiscardPriority(ClientCard card)
    {
        if (card.IsCode(CardId.MetalfoesFusion))
            return 0;
        if (card.IsCode(CardId.PerformageTrickClown) && !_clownUsed && Bot.LifePoints > 1000)
            return 1;
        if (card.IsCode(CardId.Minerva))
            return 2;
        if (card.IsCode(CardId.Wulf))
            return 3;
        if (card.IsCode(CardId.Felis))
            return 4;
        if (card.IsCode(CardId.PerformageTrickClown))
            return 5;
        if (card.IsCode(CardId.ThousandBlades))
            return 6;
        if (card.IsCode(CardId.GalaxyCyclone))
            return Enemy.GetSpells().Any(other => other.IsFacedown()) ? 14 : 7;
        if (card.IsCode(CardId.Ryko))
            return 8;
        if (card.IsCode(CardId.Garoth))
            return 9;
        if (card.IsCode(CardId.Lyla))
            return 10;
        if (card.IsCode(CardId.JudgmentDragon))
            return Bot.Hand.Count(c => c.IsCode(CardId.JudgmentDragon)) > 1 ? 11 : 18;
        if (card.IsCode(CardId.Lumina))
            return Bot.Hand.Count(c => c.IsCode(CardId.Lumina)) > 1 ? 12 : 16;
        if (card.IsCode(CardId.Raiden))
            return Bot.Hand.Count(c => c.IsCode(CardId.Raiden)) > 1 ? 13 : 17;
        if (card.IsCode(CardId.Honest))
            return 19;
        return 15;
    }

    private List<ClientCard> GetDiscardPriority(bool lightswornOnly)
    {
        return Bot.Hand
            .Where(card => card != null && !card.Equals(Card) && (!lightswornOnly || IsLightsworn(card)))
            .OrderBy(GetDiscardPriority)
            .ThenBy(card => card.Attack)
            .ToList();
    }
}
