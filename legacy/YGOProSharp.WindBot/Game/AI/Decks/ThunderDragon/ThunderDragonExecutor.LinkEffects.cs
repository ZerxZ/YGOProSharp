namespace WindBot.Game.AI.Decks;

internal partial class ThunderDragonExecutor
{
    private int GetAttIndex(CardAttribute att)
    {
        switch (att)
        {
            case CardAttribute.Earth: return 0;
            case CardAttribute.Water: return 1;
            case CardAttribute.Fire: return 2;
            case CardAttribute.Wind: return 3;
            case CardAttribute.Light: return 4;
            case CardAttribute.Dark: return 5;
            case CardAttribute.Divine: return 6;
            default: return -1;
        }
    }

    private bool MekkKnightCrusadiaAvramaxEffect() =>
        ResolveAvramaxRemoval();

    private IList<CardAttribute> GetAttUsed()
    {
        IList<CardAttribute> attributes = new List<CardAttribute>();
        for (int i = 0; i < selectAtt.Count; ++i)
            if (selectAtt[i]) attributes.Add((CardAttribute)(Math.Pow(2, i)));
        if (attributes.Count > 0) return attributes;
        return null;
    }

    private bool IPEffect()
    {
        if (Duel.LastChainPlayer == 0) return false;
        if (!Bot.HasInExtra(CardId.KnightmareUnicorn) && !Bot.HasInExtra(CardId.MekkKnightCrusadiaAvramax)) return false;
        int[] materials = new[] {
            CardId.PredaplantVerteAnaconda,
            CardId.UnionCarrier,
            CardId.CrossSheep
        };
        if (Bot.HasInExtra(CardId.MekkKnightCrusadiaAvramax))
        {
            List<ClientCard> pre_m = CardsIdToClientCards(materials, Bot.GetMonsters().Where(card => card != null && card.IsFaceup()).ToList()).ToList();
            pre_m.Insert(0, Card);
            List<ClientCard> selectedMaterials = Util.GetLinkMaterials(pre_m, 4, 2, 4)
                .FirstOrDefault(list => list.Contains(Card));
            if (selectedMaterials == null) return false;
            AI.SelectCard(CardId.MekkKnightCrusadiaAvramax);
            AI.SelectMaterials(selectedMaterials);
            return true;
        }
        else if (Bot.HasInExtra(CardId.KnightmareUnicorn))
        {
            if (Bot.Hand.Count <= 0) return false;
            List<ClientCard> pre_cards = Enemy.GetMonsters();
            pre_cards.AddRange(Enemy.GetSpells());
            if (pre_cards.Count(card => card != null && !card.IsShouldNotBeTarget()) <= 0) return false;
            List<ClientCard> materials_2 = new List<ClientCard>();
            foreach (var card in Bot.GetMonsters())
            {
                if (card == null) continue;
                if (card.Id == CardId.UnionCarrier && summon_UnionCarrier) continue;
                if ((GetLinkMark(card.Id) < 3 || (card.Id == CardId.BowoftheGoddess && card.Attack <= 800))
                    && card.Id != CardId.ThunderDragonTitan
                    && card.Id != CardId.ThunderDragonColossus && card.IsFaceup() && materials_2.Count(_card => _card != null && _card.Id == card.Id) <= 0)
                    materials_2.Add(card);
            }
            materials_2 = materials_2
                .OrderBy(card => card.HasType(CardType.Link) && card.LinkCount == 2 ? 0 : (card.HasType(CardType.Link) ? 2 : 1))
                .ThenBy(card => card.Attack)
                .ToList();
            if (materials_2.Count <= 0) return false;
            List<ClientCard> selectedMaterials = Util.GetLinkMaterials(materials_2, 3, 2, 3)
                .FirstOrDefault(list => list.Contains(Card)
                    && list.Select(card => card.Id).Distinct().Count() == list.Count);
            if (selectedMaterials != null)
            {
                AI.SelectCard(CardId.KnightmareUnicorn);
                AI.SelectMaterials(selectedMaterials);
                return true;
            }
        }
        return false;
    }

    private bool AccesscodeTalkerEffect()
    {
        if (ActivateDescription == Util.GetStringId(CardId.AccesscodeTalker, 1))
        {
            if (Card.IsDisabled()) return false;
            var used = GetAttUsed();
            if (!Bot.Graveyard.Any(c => c != null && c.HasType(CardType.Link)
                && (used == null || !used.Contains((CardAttribute)c.Attribute)))) return false;
            ResetFlag();
            pendingSelections.Add(Select.AccesscodeTalker);
            return true;
        }

        var cards = Bot.GetGraveyardMonsters();
        cards.Sort(CompareCardLink);
        cards.Reverse();
        AI.SelectCard(cards);
        return true;
    }

    private bool PredaplantVerteAnacondaEffect()
    {
        if (ActivateDescription == Util.GetStringId(CardId.PredaplantVerteAnaconda, 1))
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            if (Bot.LifePoints <= 2000) return false;
            if (!Bot.HasInDeck(CardId.ThunderDragonFusion)) return false;
            if (Bot.GetMonstersInMainZone().Count > 4 && Bot.GetMonstersInMainZone().Count(card => card != null && !card.IsExtraCard() && card.HasSetcode(0x11c) && card.HasType(CardType.Monster) && card.IsFaceup()) <= 0) return false;
            List<ClientCard> g_card = Bot.Graveyard.ToList();
            List<ClientCard> b_card = Bot.Banished.ToList();
            g_card.AddRange(b_card);
            int count = 0;
            int Lcount = 0;
            foreach (var card in g_card)
            {
                if (card == null) continue;
                if (card.HasType(CardType.Monster) && card.HasSetcode(0x11c))
                    ++count;
                if (card.IsCode(CardId.NormalThunderDragon))
                    ++Lcount;
            }
            if (Bot.HasInExtra(CardId.ThunderDragonColossus) && Lcount > 0 && g_card.Count(card => card != null && card.HasRace(CardRace.Thunder)) > 1)
            {
                AI.SelectCard(CardId.ThunderDragonFusion);
                AI.SelectNextCard(CardId.ThunderDragonColossus, CardId.ThunderDragonTitan);
                No_SpSummon = true;
                return true;
            }
            else if (count >= 3 && Bot.HasInExtra(CardId.ThunderDragonTitan))
            {
                AI.SelectCard(CardId.ThunderDragonFusion);
                AI.SelectNextCard(CardId.ThunderDragonTitan, CardId.ThunderDragonColossus);
                No_SpSummon = true;
                return true;
            }
            return false;
        }
        return false;
    }

    private bool CrossSheepEffect()
    {
        if (Bot.HasInExtra(CardId.UnionCarrier)
            && (Bot.HasInGraveyard(CardId.AloofLupine) || Bot.HasInGraveyard(CardId.G)))
            AI.SelectCard(CardId.AloofLupine, CardId.G);
        else if (HasInZoneNoActivate(CardId.ThunderDragonmatrix, CardLocation.Grave))
            AI.SelectCard(CardId.ThunderDragonmatrix);
        else if (Bot.HasInExtra(CardId.Linkuriboh))
            AI.SelectCard(CardId.ThunderDragonmatrix, CardId.DragonBusterDestructionSword);
        else AI.SelectCard(CardId.BatterymanSolar, CardId.AshBlossom, CardId.G);
        return true;
    }

    private bool KnightmareUnicornEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        List<ClientCard> cards = new List<ClientCard>();
        cards.AddRange(Enemy.SpellZone);
        cards.AddRange(Enemy.MonsterZone);
        cards = cards.Where(card => card != null && !card.IsShouldNotBeTarget()).ToList();
        if (cards.Count <= 0) return false;
        List<int> disCardId = new List<int>();
        IList<int> repeatId = GetZoneRepeatCardsId(0, Bot.Hand);
        if (!repeatId.Contains(-1)) disCardId.AddRange(repeatId);
        foreach (var card in Bot.Hand)
            if (card != null && card.HasSetcode(0x11c) && card.HasType(CardType.Monster))
                disCardId.Add(card.Id);
        AI.SelectCard(disCardId);
        cards.Sort(CardContainer.CompareCardAttack);
        cards.Reverse();
        AI.SelectNextCard(cards);
        return true;
    }
}
