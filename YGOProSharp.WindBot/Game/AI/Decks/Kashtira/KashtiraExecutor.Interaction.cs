namespace WindBot.Game.AI.Decks;

internal partial class KashtiraExecutor
{
    public bool Impermanence_activate() =>
        TryCounterWithImpermanence(is_should_not_negate, preferSafeColumn: false);
    public int SelectSTPlace(ClientCard card = null, bool avoid_Impermanence = false) =>
        PickOpenSpellZone(card, avoid_Impermanence);
    public bool is_should_not_negate() =>
        Util.GetLastChainCard() is { Controller: 1 } last && last.IsCode(should_not_negate);

    private bool CrossoutDesignatorCheck(ClientCard LastChainCard, int id)
    {
        if (LastChainCard.IsCode(id) && Bot.HasInDeck(id))
        {
            AI.SelectAnnounceID(id);
            return true;
        }
        return false;
    }

    private bool CrossoutDesignatorEffect()
    {
        ClientCard LastChainCard = Util.GetLastChainCard();
        if (LastChainCard == null || Duel.LastChainPlayer != 1) return false;
        if (CrossoutDesignatorCheck(LastChainCard, CardId.Nibiru)
            || CrossoutDesignatorCheck(LastChainCard, CardId.AshBlossom)
            || CrossoutDesignatorCheck(LastChainCard, CardId.G)
            || CrossoutDesignatorCheck(LastChainCard, CardId.NemesesCorridor)
            || CrossoutDesignatorCheck(LastChainCard, CardId.InfiniteImpermanence)
            || CrossoutDesignatorCheck(LastChainCard, CardId.CalledbytheGrave)
            || CrossoutDesignatorCheck(LastChainCard, CardId.Terraforming)
            || CrossoutDesignatorCheck(LastChainCard, CardId.PotofProsperity)
            || CrossoutDesignatorCheck(LastChainCard, CardId.KashtiraPapiyas)
            || CrossoutDesignatorCheck(LastChainCard, CardId.KashtiraUnicorn)
            || CrossoutDesignatorCheck(LastChainCard, CardId.KashtiraFenrir)
            || CrossoutDesignatorCheck(LastChainCard, CardId.KashtiraBirth))
        {
            if (Card.Location == CardLocation.Hand)
            {
                AI.SelectPlace(SelectSTPlace(Card, true));
            }
            return true;
        }
        return false;
    }

    private bool SpellSet()
    {
        return Card.HasType(CardType.QuickPlay) || Card.HasType(CardType.Trap);
    }

    private bool NibiruEffect()
    {
        if (Bot.HasInMonstersZone(CardId.KashtiraAriseHeart, true, false, true) && Util.GetBestAttack(Bot) > Util.GetBestAttack(Enemy)) return false;
        return Bot.GetMonsterCount() <= 0 || Bot.GetMonsterCount() < Enemy.GetMonsterCount();
    }

    private bool CalledbytheGraveEffect()
    {
        ClientCard card = Util.GetLastChainCard();
        if (card == null) return false;
        int id = card.Id;
        List<ClientCard> g_cards = Enemy.GetGraveyardMonsters().Where(g_card => g_card != null && g_card.Id == id).ToList();
        if (Duel.LastChainPlayer != 0 && card != null)
        {
            if (Card.Location == CardLocation.Hand)
            {
                AI.SelectPlace(SelectSTPlace(Card, true));
            }
            if (card.Location == CardLocation.Grave && card.HasType(CardType.Monster))
            {
                AI.SelectCard(card);
            }
            else if (g_cards.Count() > 0 && card.HasType(CardType.Monster))
            {
                AI.SelectCard(g_cards);
            }
            else return false;
            selectingCalledByTheGrave = true;
            return true;
        }
        return false;
    }

    private bool DimensionShifterEffect()
    {
        if (activate_DimensionShifter) return false;
        shifterTurns = -1;
        ++shifterTurns;
        activate_DimensionShifter = true;
        return true;
    }
}
