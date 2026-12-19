namespace WindBot.Game.AI.Decks;

internal partial class KashtiraExecutor
{
    private bool KashtiraFenrirSummon()
    {
        if (Bot.HasInHandOrInSpellZone(CardId.KashtiraBirth) && Bot.HasInHandOrInSpellZone(CardId.KashtiraPapiyas)) { summon_KashtiraFenrir = true; return true; }
        return false;
    }

    private bool KashtiraRiseheartSummon()
    {
        isSummoned = true;
        return !activate_KashtiraRiseheart_2;
    }

    private bool DefaultSummon()
    {
        if (Bot.HasInSpellZone(CardId.KashtiraBirth, true, true) && Bot.GetMonstersInMainZone().Count < 5)
        {
            isSummoned = true;
            if (Card.Id == CardId.KashtiraUnicorn) summon_KashtiraUnicorn = true;
            else if (Card.Id == CardId.KashtiraFenrir) summon_KashtiraFenrir = true;
            return true;
        }
        return false;
    }

    private bool KashtiraFenrirEffect()
    {
        if (Card.IsDisabled()) return false;
        if (ActivateDescription == Util.GetStringId(CardId.KashtiraFenrir, 1))
        {
            IList<int> cardsId = new List<int>();
            if ((!Bot.HasInHandOrInSpellZone(CardId.KashtiraBirth) || isSummoned)
                && !Bot.HasInHand(CardId.KashtiraRiseheart) && (!activate_KashtiraRiseheart_2 && (!activate_KashtiraRiseheart_1 || !isSummoned)) && Bot.HasInDeck(CardId.KashtiraRiseheart))
                cardsId.Add(CardId.KashtiraRiseheart);
            if (Bot.HasInHandOrInSpellZone(CardId.KashtiraBirth) && !isSummoned && !Bot.HasInHand(CardId.KashtiraUnicorn) && !activate_KashtiraUnicorn_1 && Bot.HasInDeck(CardId.KashtiraUnicorn))
                cardsId.Add(CardId.KashtiraUnicorn);
            if (!Bot.HasInHand(CardId.KashtiraTearlaments) && !activate_KashtiraTearlaments_1 && Bot.HasInDeck(CardId.KashtiraTearlaments))
                cardsId.Add(CardId.KashtiraTearlaments);
            if (!Bot.HasInHand(CardId.KashtiraScareclaw) && !activate_KashtiraScareclaw_1 && Bot.HasInDeck(CardId.KashtiraScareclaw))
                cardsId.Add(CardId.KashtiraScareclaw);
            cardsId.Add(CardId.KashtiraUnicorn);
            cardsId.Add(CardId.KashtiraRiseheart);
            activate_KashtiraFenrir_1 = true;
            AI.SelectCard(cardsId);
            return true;
        }
        else
        {
            if (Duel.LastChainPlayer == 0 && Util.GetLastChainCard() != null &&
            Util.GetLastChainCard().Id == CardId.PrimePlanetParaisos) return false;
            List<ClientCard> cards = GetEnemyOnFields().Where(card => card != null && card.IsFaceup()).ToList();
            if (cards.Count > 0)
            {
                cards.Sort(CardContainer.CompareCardAttack);
                cards.Reverse();
                AI.SelectCard(cards);
            }
            return true;
        }
    }

    private bool KashtiraUnicornEffect()
    {
        if (Card.IsDisabled()) return false;
        if (ActivateDescription == Util.GetStringId(CardId.KashtiraUnicorn, 1))
        {
            if ((!Bot.HasInHand(CardId.KashtiraPapiyas) && !active_KashtiraPapiyas_1)
                || (Bot.HasInHandOrInSpellZone(CardId.KashtiraBirth) && !Bot.HasInHand(CardId.KashtiraPapiyas)))
                AI.SelectCard(CardId.KashtiraPapiyas, CardId.KashtiraBirth);
            else
                AI.SelectCard(CardId.KashtiraBirth, CardId.KashtiraPapiyas);
            activate_KashtiraUnicorn_1 = true;
            return true;
        }
        else
        {
            return true;
        }
    }
}
