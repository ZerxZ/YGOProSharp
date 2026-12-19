namespace WindBot.Game.AI.Decks;

internal partial class ZoodiacExecutor
{
    private bool FireFormationTenkiEffect()
    {
        bool ratpierAvailable = Bot.HasInHandOrInSpellZone(CardId.ZoodiacBarrage) || Bot.HasInHand(CardId.Ratpier);
        AI.SelectCard(ratpierAvailable ? CardId.Whiptail : CardId.Ratpier);
        AI.SelectYesNo(true);
        return true;
    }

    private bool ZoodiacBarrageEffect()
    {
        foreach (ClientCard spell in Bot.GetSpells())
        {
            if (spell.IsCode(CardId.ZoodiacBarrage) && !Card.Equals(spell))
                return false;
        }
        AI.SelectCard(
            CardId.FireFormationTenki,
            CardId.MagicalMeltdown,
            CardId.ZoodiacBarrage
            );
        AI.SelectNextCard(
            CardId.Ratpier,
            CardId.Whiptail,
            CardId.Thoroughblade
            );
        AI.SelectPosition(CardPosition.FaceUpDefence);
        return true;
    }

    private bool ZoodiacComboEffect()
    {
        if (Duel.CurrentChain.Count > 0)
            return false;
        if (Card.Location != CardLocation.Grave)
        {
            AI.SelectCard(CardId.Drident);
            AI.SelectNextCard(
                CardId.Whiptail,
                CardId.Ratpier,
                CardId.Thoroughblade
                );
        }
        return true;
    }

    private bool MonsterRebornEffect()
    {
        AI.SelectCard(
            CardId.Ratpier,
            CardId.Whiptail,
            CardId.InvokedMechaba,
            CardId.JizukirutheStarDestroyingKaiju,
            CardId.InvokedMagellanica,
            CardId.Tigermortar,
            CardId.Chakanine,
            CardId.Broadbull
            );
        return true;
    }
}
