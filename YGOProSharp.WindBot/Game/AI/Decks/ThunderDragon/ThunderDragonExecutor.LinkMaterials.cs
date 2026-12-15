namespace WindBot.Game.AI.Decks;

internal partial class ThunderDragonExecutor
{
    private int GetLinkMark(int cardId)
    {
        if (cardId == CardId.Linkuriboh || cardId == CardId.StrikerDragon) return 1;
        if (cardId == CardId.PredaplantVerteAnaconda || cardId == CardId.CrossSheep || cardId == CardId.IP || cardId == CardId.UnionCarrier) return 2;
        if (cardId == CardId.KnightmareUnicorn) return 3;
        if (cardId == CardId.BowoftheGoddess || cardId == CardId.AccesscodeTalker || cardId == CardId.MekkKnightCrusadiaAvramax) return 4;
        if (cardId == CardId.UnderworldGoddessoftheClosedWorld) return 5;
        return 1;
    }

    public int CompareCardLink(ClientCard cardA, ClientCard cardB)
    {
        if (cardA.LinkCount < cardB.LinkCount)
            return -1;
        if (cardA.LinkCount == cardB.LinkCount)
            return 0;
        return 1;
    }

    private IList<ClientCard> CardsIdToClientCards(IList<int> cardsId, IList<ClientCard> cardsList, bool uniqueId = true, bool alias = true) =>
        RankMaterialsByCode(cardsId, cardsList, uniqueId, alias);

    private bool LinkCheck(bool exZone_1)
    {
        int exSq = 0;
        int linkSq_1 = 0;
        int linkSq_2 = 0;
        if (exZone_1)
        {
            exSq = 5;
            linkSq_1 = 0;
            linkSq_2 = 2;
        }
        else
        {
            exSq = 6;
            linkSq_1 = 2;
            linkSq_2 = 4;
        }
        if (Bot.MonsterZone[exSq] != null && Bot.HasInMonstersZone(CardId.ThunderDragonColossus, false, false, true))
        {
            CardRace linkRace = (CardRace)Bot.MonsterZone[exSq].Race;
            CardAttribute linkAtt = (CardAttribute)Bot.MonsterZone[exSq].Attribute;
            int linkRaceCount = Bot.GetMonsters().Count(card => card != null && card.IsFaceup() && !card.IsCode(CardId.ThunderDragonColossus) && card.HasRace(linkRace));
            int linkAttCount = Bot.GetMonsters().Count(card => card != null && card.IsFaceup() && !card.IsCode(CardId.ThunderDragonColossus) && card.HasAttribute(linkAtt));
            if (Bot.MonsterZone[exSq].Id == CardId.CrossSheep
               || Bot.MonsterZone[exSq].Id == CardId.PredaplantVerteAnaconda
                || Bot.MonsterZone[exSq].Id == CardId.IP
                || Bot.MonsterZone[exSq].Id == CardId.MekkKnightCrusadiaAvramax)
            {
                if (Bot.MonsterZone[linkSq_1] != null && Bot.MonsterZone[linkSq_1].Id == CardId.ThunderDragonColossus)
                {
                    if (Bot.MonsterZone[linkSq_2] != null)
                    {
                        CardRace race = (CardRace)Bot.MonsterZone[linkSq_2].Race;
                        CardAttribute att = (CardAttribute)Bot.MonsterZone[linkSq_2].Attribute;
                        int raceCount = Bot.GetMonsters().Count(card => card != null && card.IsFaceup() && !card.IsCode(CardId.ThunderDragonColossus) && card.HasRace(race));
                        int attCount = Bot.GetMonsters().Count(card => card != null && card.IsFaceup() && !card.IsCode(CardId.ThunderDragonColossus) && card.HasAttribute(att));
                        if (raceCount < 2 && attCount < 2 && linkRaceCount < 2 && linkAttCount < 2) return false;
                    }
                }
                else if (Bot.MonsterZone[linkSq_2] != null && Bot.MonsterZone[linkSq_2].Id == CardId.ThunderDragonColossus)
                {
                    if (Bot.MonsterZone[linkSq_1] != null)
                    {
                        CardRace race = (CardRace)Bot.MonsterZone[linkSq_1].Race;
                        CardAttribute att = (CardAttribute)Bot.MonsterZone[linkSq_1].Attribute;
                        int raceCount = Bot.GetMonsters().Count(card => card != null && card.IsFaceup() && !card.IsCode(CardId.ThunderDragonColossus) && card.HasRace(race));
                        int attCount = Bot.GetMonsters().Count(card => card != null && card.IsFaceup() && !card.IsCode(CardId.ThunderDragonColossus) && card.HasAttribute(att));
                        if (raceCount < 2 && attCount < 2 && linkRaceCount < 2 && linkAttCount < 2) return false;
                    }

                }
            }
        }
        return true;
    }
}
