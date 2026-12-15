namespace WindBot.Game.AI.Decks;

internal partial class ThunderDragonExecutor
{
    private bool ThunderDragonmatrixSet()
    {
        if (handActivated && Bot.HasInExtra(CardId.ThunderDragonColossus)
            && Bot.GetMonsters().Count(card => card != null && card.HasRace(CardRace.Thunder)
                && card.IsFaceup() && card.HasType(CardType.Effect)) <= 0)
        {
            isSummoned = true;
            return true;
        }
        return false;
    }

    private bool StrikerDragonSummon()
    {
        if ((summon_WhiteDragonWyverburster && summon_BlackDragonCollapserpent) || !Bot.HasInDeck(CardId.WhiteDragonWyverburster) || !Bot.HasInDeck(CardId.BlackDragonCollapserpent)) return false;
        return Bot.GetMonsters().Count(card => card != null && card.HasRace(CardRace.Dragon) && card.Level > 1) > 0;
    }

    private bool DefaultSummon()
    {
        if (No_SpSummon) return false;
        if (Card.Id == CardId.AshBlossom || Card.Id == CardId.G)
        {
            if (Bot.GetMonsterCount() >= 2 || handActivated) return false;
            if (HasInZoneNoActivate(CardId.ThunderDragondark, CardLocation.MonsterZone, true)
                || HasInZoneNoActivate(CardId.ThunderDragonroar, CardLocation.MonsterZone, true))
            {
                if (Bot.HasInExtra(CardId.PredaplantVerteAnaconda) || Bot.HasInExtra(CardId.IP) || Bot.HasInExtra(CardId.CrossSheep)) return true;
            }
            return false;
        }
        if (Card.Level == 1)
        {
            if (Bot.ExtraDeck.Count(card => card != null && card.LinkCount <= 2) <= 0) return false;
        }
        else
        {
            if (Bot.ExtraDeck.Count(card => card != null && card.LinkCount == 2) <= 0) return false;
        }
        if (Card.Id == CardId.ThunderDragonroar || Card.Id == CardId.ThunderDragondark || Card.Id == CardId.NormalThunderDragon)
        {
            if (!Bot.HasInExtra(CardId.ThunderDragonColossus) || !handActivated) return false;
        }
        if (Card.Level > 4)
        {
            List<ClientCard> cards = Bot.GetMonsters().Where(card => card != null && GetLinkMark(card.Id) < 3 && card.Id != CardId.ThunderDragonTitan && card.Id != CardId.ThunderDragonColossus && card.Id != CardId.IP && card.Id != CardId.UnionCarrier).ToList();
            if (cards.Count <= 0) return false;
            cards.Sort(CardContainer.CompareCardAttack);
            if (handActivated && cards[0].Attack >= Card.Attack && !Bot.HasInExtra(CardId.ThunderDragonColossus)) return false;
            AI.SelectCard(cards);
        }
        isSummoned = true;
        return true;
    }
}
