namespace WindBot.Game.AI.Decks;

internal partial class KashtiraExecutor
{
    private bool KashtiraRiseheartEffect_2()
    {
        if (Card.Location != CardLocation.Hand)
        {
            if (Bot.HasInDeck(CardId.KashtiraBigBang) && Bot.GetMonsters().GetMatchingCards(card => card != null && card.HasType(CardType.Xyz)
                    && card.HasSetcode(0x189) && card.IsFaceup() && card.Overlays.Count > 0).Count > 0)
            {
                AI.SelectCard(CardId.KashtiraBigBang);
            }
            else if (Bot.HasInHandOrInSpellZone(CardId.KashtiraBirth) && !active_KashtiraBirth)
            {
                if (!Bot.HasInGraveyardOrInBanished(CardId.KashtiraUnicorn) && !activate_KashtiraUnicorn_1
                    && Bot.HasInDeck(CardId.KashtiraUnicorn) && !active_KashtiraPapiyas_1
                     && !Bot.HasInHand(CardId.KashtiraPapiyas) && Bot.HasInDeck(CardId.KashtiraPapiyas))
                    AI.SelectCard(CardId.KashtiraUnicorn);
                else if (!Bot.HasInGraveyardOrInBanished(CardId.KashtiraFenrir) && !activate_KashtiraFenrir_1
                    && Bot.HasInDeck(CardId.KashtiraFenrir))
                    AI.SelectCard(CardId.KashtiraFenrir);
                else if (!Bot.HasInGraveyardOrInBanished(CardId.KashtiraUnicorn) && !activate_KashtiraUnicorn_1
                    && Bot.HasInDeck(CardId.KashtiraUnicorn))
                    AI.SelectCard(CardId.KashtiraFenrir);
                else if (Bot.Graveyard.Count(card => card != null && card.HasType(CardType.Monster) && card.HasSetcode(0x189) && !card.HasType(CardType.Xyz))
                + Bot.Banished.Count(card_2 => card_2 != null && card_2.HasType(CardType.Monster) && card_2.HasSetcode(0x189) && !card_2.HasType(CardType.Xyz)) <= 0)
                    AI.SelectCard(CardId.KashtiraFenrir, CardId.KashtiraUnicorn, CardId.KashtiraScareclaw, CardId.KashtiraTearlaments, CardId.KashtiraRiseheart);
                else
                    AI.SelectCard(CardId.KashtiraFenrir, CardId.KashtiraUnicorn, CardId.KashtiraScareclaw, CardId.KashtiraTearlaments, CardId.KashtiraRiseheart);
            }
            else if (Bot.HasInHand(CardId.NemesesCorridor) && !active_NemesesCorridor &&
               Bot.Banished.Count(card_2 => card_2 != null && card_2.HasType(CardType.Monster)) <= 0 && Bot.HasInExtra(CardId.ThunderDragonColossus))
            {
                AI.SelectCard(CardId.KashtiraFenrir, CardId.KashtiraUnicorn, CardId.KashtiraScareclaw, CardId.KashtiraTearlaments, CardId.KashtiraRiseheart);
            }
            else if (!active_KashtiraPapiyas_2 && Bot.HasInDeck(CardId.KashtiraPapiyas) && Bot.Banished.GetMatchingCardsCount(card => card != null && card.IsFaceup() && card.HasSetcode(0x189) && card.Id != CardId.KashtiraPapiyas) > 0)
            {
                AI.SelectCard(CardId.KashtiraPapiyas, CardId.KashtiraFenrir, CardId.KashtiraUnicorn, CardId.KashtiraScareclaw, CardId.KashtiraTearlaments, CardId.KashtiraRiseheart);
            }
            else
            {
                AI.SelectCard(CardId.KashtiraFenrir, CardId.KashtiraUnicorn, CardId.KashtiraScareclaw, CardId.KashtiraTearlaments, CardId.KashtiraRiseheart);
            }
            activate_KashtiraRiseheart_2 = true;
            return true;
        }
        return false;
    }

    private bool KashtiraRiseheartEffect()
    {
        if (Card.Location == CardLocation.Hand)
        {
            activate_KashtiraRiseheart_1 = true;
            onlyXyzSummon = true;
            return true;
        }
        return false;
    }
}
