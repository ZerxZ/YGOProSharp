namespace WindBot.Game.AI.Decks;

internal partial class KashtiraExecutor
{
    private bool KashtiraBigBangEffect()
    {
        if (Card.Location == CardLocation.Removed)
        {
            AI.SelectCard(CardId.KashtiraShangriIra);
            AI.SelectNextCard(CardId.KashtiraUnicorn, CardId.KashtiraFenrir, CardId.KashtiraTearlaments, CardId.KashtiraScareclaw);
            return true;
        }
        else if (Card.Location == CardLocation.SpellZone)
        {
            if (Enemy.GetMonsterCount() <= 0) return false;
            if (Bot.GetMonsterCount() <= 1) return true;
            return Bot.GetMonsterCount() < Enemy.GetMonsterCount();
        }
        return false;
    }

    private bool SpellActivate()
    {
        return Card.Location == CardLocation.Hand || (Card.IsFacedown() && (Card.Location == CardLocation.SpellZone || Card.Location == CardLocation.FieldZone));
    }

    private bool PrimePlanetParaisosEffect()
    {
        if (SpellActivate()) { planetActivated = true; return true; }
        if (planetActivated || pendingPlanetSearch) return false;
        List<ClientCard> cards = GetEnemyOnFields().Where(card => card != null && !card.IsShouldNotBeTarget()).ToList();
        if (cards == null || cards.Count <= 0) return false;
        return true;
    }

    private void DefaultAddCardId(List<int> cardsid)
    {
        if (!Bot.HasInHand(CardId.KashtiraUnicorn) && !activate_KashtiraUnicorn_1) cardsid.Add(CardId.KashtiraUnicorn);
        if (!Bot.HasInHand(CardId.KashtiraFenrir) && !activate_KashtiraFenrir_1) cardsid.Add(CardId.KashtiraFenrir);
        if (!Bot.HasInHand(CardId.KashtiraRiseheart) && !activate_KashtiraRiseheart_2) cardsid.Add(CardId.KashtiraRiseheart);
        if (!Bot.HasInHand(CardId.KashtiraTearlaments) && !activate_KashtiraTearlaments_1) cardsid.Add(CardId.KashtiraTearlaments);
        if (!Bot.HasInHand(CardId.KashtiraScareclaw) && !activate_KashtiraScareclaw_1) cardsid.Add(CardId.KashtiraScareclaw);
    }

    private bool KashtiraPapiyasEffect_2()
    {
        if (Card.Location == CardLocation.Removed)
        {
            List<int> cardsid = new List<int>();
            DefaultAddCardId(cardsid);
            if (!Bot.HasInExtra(CardId.KashtiraAriseHeart)) cardsid.Add(CardId.KashtiraAriseHeart);
            if (!Bot.HasInExtra(CardId.KashtiraShangriIra)) cardsid.Add(CardId.KashtiraShangriIra);
            cardsid.AddRange(new List<int>() { CardId.KashtiraBigBang, CardId.KashtiraUnicorn, CardId.KashtiraFenrir, CardId.KashtiraRiseheart, CardId.KashtiraScareclaw, CardId.KashtiraTearlaments });
            AI.SelectCard(cardsid);
            active_KashtiraPapiyas_2 = true;
            return true;
        }
        else
        {
            AI.SelectCard(CardId.KashtiraFenrir);
            List<int> cardsid = new List<int>();
            DefaultAddCardId(cardsid);
            cardsid.AddRange(new List<int>() { CardId.KashtiraUnicorn, CardId.KashtiraFenrir, CardId.KashtiraRiseheart, CardId.KashtiraScareclaw, CardId.KashtiraTearlaments });
            AI.SelectNextCard(cardsid);
            if (Card.Location == CardLocation.Hand)
            {
                AI.SelectPlace(SelectSTPlace(Card, true));
            }
            active_KashtiraPapiyas_1 = true;
            onlyXyzSummon = true;
            return true;
        }
    }

    private bool KashtiraPapiyasEffect()
    {
        if (link_mode) return false;
        return KashtiraPapiyasEffect_2();
    }

    private bool TerraformingEffect()
    {
        if (Card.Location == CardLocation.Hand)
        {
            AI.SelectPlace(SelectSTPlace(Card, true));
        }
        return true;
    }

    private bool PotofProsperityEffect()
    {
        if (Bot.ExtraDeck.Count <= 3) return false;
        List<int> cardsId = new List<int>();
        if (!Bot.HasInHandOrInSpellZone(CardId.PrimePlanetParaisos) && !activate_PrimePlanetParaisos)
            cardsId.Add(CardId.PrimePlanetParaisos);
        if (!Bot.HasInHandOrInSpellZone(CardId.PrimePlanetParaisos) && !activate_PrimePlanetParaisos && Bot.HasInDeck(CardId.PrimePlanetParaisos))
            cardsId.Add(CardId.Terraforming);
        if (!Bot.HasInHand(CardId.KashtiraUnicorn) && !activate_KashtiraUnicorn_1)
            cardsId.Add(CardId.KashtiraUnicorn);
        if (!Bot.HasInHand(CardId.KashtiraFenrir) && !activate_KashtiraFenrir_1)
            cardsId.Add(CardId.KashtiraFenrir);
        if (!Bot.HasInHand(CardId.KashtiraPapiyas) && !active_KashtiraPapiyas_1)
            cardsId.Add(CardId.KashtiraPapiyas);
        if (!Bot.HasInHand(CardId.KashtiraRiseheart) && !activate_KashtiraRiseheart_2)
            cardsId.Add(CardId.KashtiraRiseheart);
        if (!Bot.HasInHandOrInSpellZone(CardId.KashtiraBirth))
            cardsId.Add(CardId.KashtiraBirth);
        if (!Bot.HasInHand(CardId.KashtiraScareclaw) && !activate_KashtiraScareclaw_1)
            cardsId.Add(CardId.KashtiraScareclaw);
        if (!Bot.HasInHand(CardId.KashtiraTearlaments) && !activate_KashtiraTearlaments_1)
            cardsId.Add(CardId.KashtiraTearlaments);
        if (Bot.HasInExtra(CardId.ThunderDragonColossus) && Bot.Banished.Count(card => card != null && card.IsFaceup() && card.HasType(CardType.Monster)) > 0)
            cardsId.Add(CardId.NemesesCorridor);
        if (!Bot.HasInHand(CardId.G))
            cardsId.Add(CardId.G);
        if (!Bot.HasInHand(CardId.AshBlossom))
            cardsId.Add(CardId.AshBlossom);
        cardsId.AddRange(new List<int>() { CardId.CrossoutDesignator, CardId.CalledbytheGrave, CardId.Nibiru, CardId.InfiniteImpermanence });
        if (Card.Location == CardLocation.Hand)
        {
            AI.SelectPlace(SelectSTPlace(Card, true));
        }
        AI.SelectCard(cardsId);
        return true;
    }

    private bool KashtiraBirthEffect()
    {
        if ((Card.Location == CardLocation.Hand || (Card.Location == CardLocation.SpellZone && Card.IsFacedown()))
            && !Bot.HasInSpellZone(CardId.KashtiraBirth, true, true))
        {
            if (Card.Location == CardLocation.Hand)
            {
                AI.SelectPlace(SelectSTPlace(Card, true));
            }
            return true;
        }
        return false;
    }

    private bool KashtiraBirthEffect_2()
    {
        if (link_mode) return false;
        return KashtiraBirthEffect_3();
    }

    private bool KashtiraBirthEffect_3()
    {
        if (Card.Location == CardLocation.Hand || (Card.Location == CardLocation.SpellZone && Card.IsFacedown())) return false;
        List<int> cardsid = new List<int>();
        if (!activate_KashtiraUnicorn_1 && !active_KashtiraPapiyas_1 && (Bot.HasInHand(CardId.KashtiraPapiyas) || Bot.HasInDeck(CardId.KashtiraPapiyas))) cardsid.Add(CardId.KashtiraPapiyas);
        if (!activate_KashtiraFenrir_1) cardsid.Add(CardId.KashtiraFenrir);
        if (!activate_KashtiraUnicorn_1) cardsid.Add(CardId.KashtiraUnicorn);
        if (!activate_KashtiraRiseheart_2) cardsid.Add(CardId.KashtiraRiseheart);
        cardsid.Add(CardId.KashtiraFenrir);
        cardsid.Add(CardId.KashtiraUnicorn);
        cardsid.Add(CardId.KashtiraTearlaments);
        cardsid.Add(CardId.KashtiraScareclaw);
        cardsid.Add(CardId.KashtiraRiseheart);
        AI.SelectCard(cardsid);
        return true;
    }
}
