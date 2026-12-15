namespace WindBot.Game.AI.Decks;

internal partial class ZefraExecutor
{
    private bool XyzModeCheck(bool flag1 = false)
    {
        return !link_summoned && !(!Bot.HasInExtra(CardId.Raidraptor_ArsenalFalcon) & flag1) && Bot.HasInDeck(CardId.Blackwing_ZephyrostheElite) && Bot.HasInExtra(CardId.Raidraptor_ForceStrix) && Bot.HasInExtra(CardId.Raidraptor_WiseStrix)
            && Bot.HasInExtra(CardId.TruKingofAllCalamities) && (Bot.HasInDeck(CardId.Raider_Wing) || Bot.HasInHand(CardId.Raider_Wing))
            && (Bot.HasInDeck(CardId.Raidraptor_SingingLanius) || Bot.HasInHand(CardId.Raidraptor_SingingLanius))
            && (Bot.HasInDeck(CardId.Rank_Up_MagicSoulShaveForce) || Bot.HasInHand(CardId.Rank_Up_MagicSoulShaveForce));
    }

    private bool Raidraptor_ForceStrixEffect()
    {
        AI.SelectCard(CardId.Raider_Wing);
        AI.SelectNextCard(CardId.Raidraptor_SingingLanius);
        return BeforeResult(ExecutorType.Activate);
    }

    private bool Raidraptor_ForceStrixSummon()
    {
        return xyz_mode && BeforeResult(ExecutorType.Summon);
    }

    private bool Blackwing_ZephyrostheEliteEffect_2()
    {
        if (!xyz_mode && Bot.GetMonstersInMainZone().Count > 4) return false;
        List<ClientCard> cards = FilterCards(GetZoneCards(Bot, CardLocation.Onfield, true), card =>
        {
            return !IsNoLinkCards(card) && !card.IsExtraCard() && !(card.Location == CardLocation.SpellZone
            && MatchesCode(card, CardId.SaryujaSkullDread, CardId.MechaPhantomBeastAuroradon, CardId.HeavymetalfoesElectrumite, CardId.CrystronHalqifibrax, CardId.Raidraptor_WiseStrix,
            CardId.Linkuriboh));
        });
        if (cards.Count <= 0 || (cards.Count < 2 && CountCards(cards, it => it.Level == 4) == cards.Count))
        {
            Blackwing_ZephyrostheElite_activate = true;
            return false;
        }
        cards.Sort((cardA, cardB) =>
        {
            if (cardA.Location != CardLocation.MonsterZone && cardB.Location == CardLocation.MonsterZone) return -1;
            if (cardA.Location == CardLocation.MonsterZone && cardB.Location != CardLocation.MonsterZone) return 1;
            if (cardA.Location == CardLocation.SpellZone && cardB.Location == CardLocation.SpellZone)
            {
                if (cardA.IsCode(CardId.OracleofZefra) && !cardB.IsCode(CardId.OracleofZefra)) return -1;
                if (!cardA.IsCode(CardId.OracleofZefra) && cardB.IsCode(CardId.OracleofZefra)) return 1;
                return 0;
            }
            if (xyz_mode)
            {
                if (cardA.Level == 4 && cardB.Level != 4) return 1;
                if (cardA.Level != 4 && cardB.Level == 4) return -1;
                return CardContainer.CompareCardAttack(cardA, cardB);
            }
            else
            {
                return CardContainer.CompareCardAttack(cardA, cardB);
            }
        });
        Blackwing_ZephyrostheElite_activate = false;
        AI.SelectCard(cards);
        return BeforeResult(ExecutorType.Activate);
    }

    private bool Blackwing_ZephyrostheEliteEffect()
    {
        if (!xyz_mode) return false;
        return Blackwing_ZephyrostheEliteEffect_2();
    }

    private bool Raidraptor_WiseStrixSummon()
    {
        if (!xyz_mode) return false;
        AI.SelectMaterials(CardId.Raidraptor_ArsenalFalcon, CardId.Blackwing_ZephyrostheElite);
        return BeforeResult(ExecutorType.Summon);
    }

    private bool Raidraptor_WiseStrixEffect()
    {
        if (ActivateDescription == -1)
        {
            int count = 0;
            if (Bot.HasInDeck(CardId.Raidraptor_SingingLanius)) ++count;
            if (Bot.HasInDeck(CardId.Blackwing_ZephyrostheElite)) ++count;
            if (Bot.HasInDeck(CardId.Raider_Wing)) ++count;
            if (count <= 1) return false;
            AI.SelectCard(CardId.Raider_Wing);
            return BeforeResult(ExecutorType.Activate);
        }
        return BeforeResult(ExecutorType.Activate);
    }

    private bool Raidraptor_ArsenalFalconEffect()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            AI.SelectCard(CardId.SupremeKingGateZero);
            AI.SelectNextCard(new int[] { CardId.Blackwing_ZephyrostheElite, CardId.Raider_Wing, CardId.Raidraptor_SingingLanius });
            return BeforeResult(ExecutorType.Activate);
        }
        return false;
    }

    private bool Raidraptor_ArsenalFalconSummon()
    {
        if (!XyzModeCheck(true)) return false;
        var materials_lists = Util.GetXyzMaterials(Bot.GetFaceupMonsters(), 7, 2, false,
             card => { return !card.IsCode(CardId.F_A_DawnDragster) && !card.IsCode(CardId.TheMightyMasterofMagic); });
        if (materials_lists.Count <= 0) return false;
        AI.SelectMaterials(materials_lists[0]);
        xyz_mode = true;
        return BeforeResult(ExecutorType.Summon);
    }

    private bool TruKingofAllCalamitiesEffect()
    {
        if (Duel.Player == 1)
        {
            AI.SelectAttributes(new CardAttribute[] { CardAttribute.Divine });
            return BeforeResult(ExecutorType.Activate);
        }
        return false;
    }
}
