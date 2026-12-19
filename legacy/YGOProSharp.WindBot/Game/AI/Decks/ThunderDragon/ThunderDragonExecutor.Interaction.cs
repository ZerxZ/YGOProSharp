namespace WindBot.Game.AI.Decks;

internal partial class ThunderDragonExecutor
{
    private bool SpellSet()
    {
        if (!Bot.HasInHand(CardId.G) && Bot.HasInHand(CardId.AllureofDarkness))
            return Bot.GetSpellCountWithoutField() < 4 && Card.Id != CardId.AllureofDarkness;
        return Card.HasType(CardType.QuickPlay) || Card.HasType(CardType.Trap) || Card.Id == CardId.ThunderDragonFusion;
    }

    private bool BrandedRegainedEffect()
    {
        if (Card.Location == CardLocation.Hand)
        {
            AI.SelectPlace(SelectSTPlace(Card, true));
        }
        AI.SelectCard(CardId.BystialDruiswurm, CardId.BystialMagnamhut, CardId.TheBystialLubellion);
        return true;
    }

    public bool Impermanence_activate() =>
        TryCounterWithImpermanence(is_should_not_negate, preferSafeColumn: false);
    public int SelectSTPlace(ClientCard card = null, bool avoid_Impermanence = false) =>
        PickOpenSpellZone(card, avoid_Impermanence);
    public bool is_should_not_negate() =>
        Util.GetLastChainCard() is { Controller: 1 } last && last.IsCode(should_not_negate);

    private bool AshBlossomEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        return Duel.CurrentChain.Count > 0 && Duel.LastChainPlayer != 0;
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
            return true;
        }
        return false;
    }

    private bool GEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        return Duel.Player != 0;
    }
}
