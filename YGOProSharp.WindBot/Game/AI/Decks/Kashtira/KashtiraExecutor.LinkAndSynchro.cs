namespace WindBot.Game.AI.Decks;

internal partial class KashtiraExecutor
{
    private bool MekkKnightCrusadiaAvramaxEffect() =>
        ResolveAvramaxRemoval();

    private bool CupidPitchSummon()
    {
        if (!Bot.HasInMonstersZone(CardId.Token_2) && !Bot.HasInMonstersZone(CardId.MechaPhantom)) return false;
        IList<int> cardsId = new List<int>() { CardId.MechaPhantom, CardId.Token_2 };
        IList<ClientCard> cards = CardsIdToClientCards(cardsId, Bot.GetMonsters(), false);
        if (cards?.Count <= 0) return false;
        AI.SelectMaterials(cards);
        return true;

    }

    private bool BorreloadSavageDragonSummon()
    {
        if (!Bot.HasInMonstersZone(CardId.Token_2) && !Bot.HasInMonstersZone(CardId.CupidPitch)) return false;
        IList<int> cardsId = new List<int>() { CardId.CupidPitch, CardId.Token_2 };
        IList<ClientCard> cards = CardsIdToClientCards(cardsId, Bot.GetMonsters(), false);
        if (cards?.Count <= 0) return false;
        AI.SelectMaterials(cards);
        link_mode = false;
        return true;
    }

    private bool BorreloadSavageDragonEffect()
    {
        if (ActivateDescription == -1)
        {
            AI.SelectCard(new[] { CardId.MekkKnightCrusadiaAvramax, CardId.MechaPhantomBeastAuroradon, CardId.IP, CardId.QliphortGenius });
            return true;
        }
        return true;

    }

    private bool IPSummon()
    {
        if (!Bot.HasInMonstersZone(CardId.Token) && !Bot.HasInMonstersZone(CardId.Token_2)) return false;
        if (!Bot.HasInExtra(CardId.MechaPhantomBeastAuroradon) || !(Bot.HasInExtra(CardId.MekkKnightCrusadiaAvramax) && (Bot.HasInExtra(CardId.QliphortGenius) || Bot.HasInMonstersZone(CardId.QliphortGenius, false, false, true)))) return false;
        List<ClientCard> cards = Bot.GetMonsters().Where(card => card != null && !card.HasType(CardType.Link) && card.IsFaceup() && card.HasType(CardType.Monster) && !card.HasType(CardType.Xyz)).ToList();
        if (cards?.Count < 2 && !link_mode) return false;
        IList<int> cardsId = new List<int> { CardId.GalaxyTomahawk, CardId.Token };
        IList<ClientCard> pre_cards = CardsIdToClientCards(cardsId, cards, false);
        if (pre_cards?.Count >= 2) { AI.SelectMaterials(pre_cards); return true; }
        cards.Sort(CardContainer.CompareCardAttack);
        AI.SelectMaterials(cards);
        return true;
    }

    private bool IPEffect()
    {
        if (!Bot.HasInExtra(CardId.MekkKnightCrusadiaAvramax) && !(Bot.HasInMonstersZone(CardId.QliphortGenius, false, false, true) ||
            Bot.HasInMonstersZone(CardId.MechaPhantomBeastAuroradon, false, false, true))) return false;
        IList<int> cardsId = new List<int> { CardId.MechaPhantomBeastAuroradon, CardId.IP, CardId.QliphortGenius };
        IList<ClientCard> pre_m = CardsIdToClientCards(cardsId, Bot.GetFaceupMonsters());
        if (pre_m?.Count <= 0) return false;
        List<ClientCard> materials = Util.GetLinkMaterials(pre_m, 4, 2, 4)
            .FirstOrDefault(list => list.Contains(Card));
        if (materials == null) return false;
        AI.SelectCard(CardId.MekkKnightCrusadiaAvramax);
        AI.SelectMaterials(materials);
        return true;

    }

    private bool QliphortGeniusSummon()
    {
        List<ClientCard> cards = Bot.GetMonsters().Where(card => card != null && card.Id == CardId.Token).ToList();
        if (cards.Count <= 2) return false;
        AI.SelectMaterials(cards);
        return true;
    }

    private bool MekkKnightCrusadiaAvramaxSummon()
    {
        IList<int> cardsId = new List<int>() { CardId.MechaPhantomBeastAuroradon, CardId.IP, CardId.QliphortGenius };
        List<ClientCard> cards = CardsIdToClientCards(cardsId, Bot.GetFaceupMonsters()).ToList();
        if (cards.Count <= 0) return false;
        List<ClientCard> materials = Util.GetLinkMaterials(cards, 4, 2, 4).FirstOrDefault();
        if (materials == null) return false;
        AI.SelectMaterials(materials);
        return true;
    }

    private bool MechaPhantomBeastAuroradonSummon()
    {
        if (!Bot.HasInMonstersZone(CardId.QliphortGenius, false, false, true) && !Bot.HasInMonstersZone(CardId.Token, false, false, true)) return false;
        List<ClientCard> m = new List<ClientCard>();
        List<ClientCard> m1 = Bot.GetFaceupMonsters().Where(card => card.Id == CardId.QliphortGenius).ToList();
        List<ClientCard> m2 = Bot.GetFaceupMonsters().Where(card => card.Id == CardId.Token).ToList();
        if (m1.Count > 0) m.AddRange(m1);
        if (m2.Count > 0) m.AddRange(m2);
        List<ClientCard> materials = Util.GetLinkMaterials(m, 3, 2, 3).FirstOrDefault();
        if (materials == null) return false;
        AI.SelectMaterials(materials);
        return true;
    }
}
