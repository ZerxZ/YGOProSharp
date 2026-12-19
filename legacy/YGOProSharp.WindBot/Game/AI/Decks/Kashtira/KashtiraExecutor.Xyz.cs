namespace WindBot.Game.AI.Decks;

internal partial class KashtiraExecutor
{
    private bool DiablosistheMindHackerEffect()
    {
        AI.SelectCard(CardId.KashtiraFenrir, CardId.KashtiraUnicorn, CardId.KashtiraScareclaw, CardId.KashtiraTearlaments);
        return true;
    }

    private bool DiablosistheMindHackerSummon()
    {
        List<ClientCard> cards = Bot.GetMonsters();
        cards.Sort(CardContainer.CompareCardAttack);
        AI.SelectMaterials(cards);
        return true;
    }

    private bool XyzCheck()
    {
        if (Bot.GetMonsters().Count(card => card != null && card.IsFaceup() && card.Level == 7) >= 4 && Bot.HasInExtra(CardId.KashtiraShangriIra)) return false;
        if ((active_KashtiraPapiyas_1 || !Bot.HasInHandOrInSpellZone(CardId.KashtiraPapiyas))
            && (activate_KashtiraUnicorn_1 || !Bot.HasInHand(CardId.KashtiraUnicorn) || isSummoned || !Bot.HasInSpellZone(CardId.KashtiraBirth, true, true))
            && (activate_KashtiraFenrir_1 || !Bot.HasInHand(CardId.KashtiraFenrir) || isSummoned || !Bot.HasInSpellZone(CardId.KashtiraBirth, true, true))
            && (activate_KashtiraScareclaw_1 || !Bot.HasInHand(CardId.KashtiraScareclaw) || isSummoned || !Bot.HasInSpellZone(CardId.KashtiraBirth, true, true))
            && (activate_KashtiraTearlaments_1 || !Bot.HasInHand(CardId.KashtiraTearlaments) || isSummoned || !Bot.HasInSpellZone(CardId.KashtiraBirth, true, true))
            && (activate_KashtiraRiseheart_2 || !Bot.HasInHand(CardId.KashtiraRiseheart) || activate_KashtiraRiseheart_1 || isSummoned)) return true;
        return false;

    }

    private bool GalaxyTomahawkSummon()
    {
        if (!Bot.HasInDeck(CardId.MechaPhantom)) return false;
        if (Bot.GetMonsterCount() >= 4) return false;
        if (onlyXyzSummon || activate_DimensionShifter || Bot.HasInMonstersZone(CardId.KashtiraAriseHeart, true, false, true)) return false;
        if (!Bot.HasInExtra(CardId.MekkKnightCrusadiaAvramax) && !(Bot.HasInExtra(CardId.CupidPitch) || Bot.HasInExtra(CardId.BorreloadSavageDragon))) return false;
        //if (!XyzCheck()) return false;
        link_mode = true;
        return DiablosistheMindHackerSummon();
    }

    private bool DiablosistheMindHackerSummon_2()
    {
        if (Bot.HasInMonstersZone(CardId.DiablosistheMindHacker)) return false;
        return DiablosistheMindHackerSummon();
    }

    private bool KashtiraAriseHeartEffect()
    {
        if (Card.IsDisabled()) return false;
        if (ActivateDescription == Util.GetStringId(CardId.KashtiraAriseHeart, 1))
        {
            return true;
        }
        else
        {
            return SelectEnemyCard(false, true);
        }
    }

    private bool KashtiraAriseHeartSummon_2()
    {
        int xcount = 0;
        int xcount_2 = 0;
        int xcount_3 = 0;
        foreach (var card in Bot.GetMonsters())
        {
            if (card == null || card.IsFacedown()) continue;
            if (card.Level == 7) ++xcount;
            if (card.Level == 7 && card.HasSetcode(0x189)) ++xcount_2;
            if (card.Level != 7 && card.HasSetcode(0x189) && !card.HasType(CardType.Xyz)) ++xcount_3;
        }
        if (xcount >= 2 && (xcount_3 > 0 || xcount - xcount_2 > 0)) return KashtiraAriseHeartSummon();
        return false;
    }

    private bool KashtiraAriseHeartSummon()
    {
        if (Bot.HasInMonstersZone(CardId.KashtiraShangriIra, false, false, true) && !activate_KashtiraShangriIra) return false;
        if (activate_KashtiraShangriIra)
        {
            List<ClientCard> materials = Bot.GetMonsters().GetMatchingCards(card => !card.IsExtraCard() && card.IsFaceup() && Card.HasSetcode(0x189)).ToList();
            if (materials.Count() <= 0) return false;
            materials.Sort(CardContainer.CompareCardAttack);
            materials.Sort(CardContainer.CompareCardLevel);
            AI.SelectMaterials(materials);
            return true;
        }
        else
        {
            return DiablosistheMindHackerSummon();
        }
    }

    private bool KashtiraShangriIraSummon()
    {
        if (Bot.HasInMonstersZone(CardId.KashtiraShangriIra, true, false, true)) return false;
        List<ClientCard> materials = new List<ClientCard>();
        foreach (var card in Bot.GetMonsters())
        {
            if (materials.Count() >= 2) break;
            if (card != null && card.IsFaceup() && card.Level == 7)
            {
                materials.Add(card);
            }
        }
        if (materials.Count() < 2) return false;
        materials.Sort(CardContainer.CompareCardAttack);
        AI.SelectMaterials(materials);
        return true;
    }

    private bool KashtiraShangriIraEffect()
    {
        if (!Bot.HasInMonstersZone(CardId.KashtiraUnicorn, true, false, true) && Enemy.ExtraDeck.Count > 0 && Bot.HasInDeck(CardId.KashtiraUnicorn))
        {
            AI.SelectCard(CardId.KashtiraUnicorn);
        }
        else if (!Bot.HasInMonstersZone(CardId.KashtiraFenrir, true, false, true) && Bot.HasInDeck(CardId.KashtiraFenrir))
        {
            AI.SelectCard(CardId.KashtiraFenrir);
        }
        else if (!Bot.HasInMonstersZone(CardId.KashtiraScareclaw, true, false, true) && Bot.HasInDeck(CardId.KashtiraScareclaw))
        {
            AI.SelectCard(CardId.KashtiraScareclaw);
        }
        else
        {
            AI.SelectCard(CardId.KashtiraTearlaments, CardId.KashtiraUnicorn, CardId.KashtiraFenrir, CardId.KashtiraScareclaw);
        }
        activate_KashtiraShangriIra = true;
        return true;

    }
}
