namespace WindBot.Game.AI.Decks;

public partial class BlueEyesMaxDragonExecutor
{
    // 只在本次询问中统计手牌。两次不同询问之间可能已经检索或弃牌。
    private int InHand(int id) => Bot.Hand.Count(c => c.IsCode(id));

    private int PreferredRitualSpell()
    {
        if (RitualArtCanUse() && Bot.HasInDeck(CardId.AdvancedRitualArt)) return CardId.AdvancedRitualArt;
        if (ChaosFormMaterial() != null && Bot.HasInDeck(CardId.ChaosForm)) return CardId.ChaosForm;
        return 0;
    }

    private ClientCard ChaosFormMaterial() =>
        Bot.Graveyard.LastOrDefault(c => c.IsCode(CardId.BlueEyesAlternativeWhiteDragon, CardId.BlueEyesWhiteDragon))
        ?? Bot.Hand.LastOrDefault(c => c.IsCode(CardId.BlueEyesWhiteDragon));
    bool Talismandra_used = false;
    bool Candoll_used = false;

    public override void OnNewTurn()
    {
        Talismandra_used = false;
        Candoll_used = false;
        base.OnNewTurn();
    }

    private bool RitualArtCanUse()
    {
        return Bot.HasInDeck(CardId.BlueEyesWhiteDragon);
    }

    private bool DeviritualCheck()
    {
        if (!Card.IsCode(CardId.DeviritualTalismandra, CardId.DevirrtualCandoll)) return false;
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (Card.IsCode(CardId.DeviritualTalismandra)) AI.SelectCard(CardId.BlueEyesChaosMaxDragon);
            else AI.SelectCard(RitualArtCanUse() ? CardId.AdvancedRitualArt : CardId.ChaosForm);
            return true;
        }
        if (Card.Location != CardLocation.Hand) return false;
        if (Card.IsCode(CardId.DeviritualTalismandra))
        {
            if (Talismandra_used || (InHand(CardId.AdvancedRitualArt) + InHand(CardId.ChaosForm) >= 2
                && Bot.HasInHand(CardId.DevirrtualCandoll))) return false;
            Talismandra_used = true;
            return true;
        }

        if (Candoll_used || (InHand(CardId.BlueEyesChaosMaxDragon) >= 2
            && Bot.HasInHand(CardId.DeviritualTalismandra))) return false;
        if (Bot.HasInHand(CardId.AdvancedRitualArt) && RitualArtCanUse()) AI.SelectCard(CardId.AdvancedRitualArt);
        else if (Bot.HasInHand(CardId.ChaosForm)) AI.SelectCard(CardId.ChaosForm);
        else if (Bot.HasInHand(CardId.AdvancedRitualArt)) AI.SelectCard(CardId.AdvancedRitualArt);
        else return false;
        Candoll_used = true;
        return true;
    }

    private bool ChaosFormeff()
    {
        var material = ChaosFormMaterial();
        if (material == null) return false;
        AI.SelectCard(CardId.BlueEyesChaosMaxDragon);
        AI.SelectNextCard(material);
        return true;
    }
}
