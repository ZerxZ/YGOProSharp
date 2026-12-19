namespace WindBot.Game.AI.Decks;

internal partial class PureWindsExecutor
{
    private bool SpeedroidRedEyedDiceeff()
    {
        if (!Bot.HasInMonstersZone(CardId.SpeedroidTerrortop) && !Bot.HasInMonstersZone(CardId.SpeedroidTaketomborg))
            return false;
        AI.SelectCard(CardId.SpeedroidTerrortop, CardId.SpeedroidTaketomborg);
        AI.SelectNumber(6);
        return true;
    }

    private bool SpeedroidTaketomborgeff()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Bot.HasInDeck(CardId.SpeedroidRedEyedDice) &&
            Bot.HasInMonstersZone(CardId.SpeedroidTerrortop))
        {
            AI.SelectCard(CardId.SpeedroidRedEyedDice);
            return true;
        }
        return false;
    }

    private bool SpeedroidTaketomborgsp()
    {
        if (Util.GetBotAvailZonesFromExtraDeck() == 0)
            return false;
        if (Bot.HasInMonstersZone(CardId.DaigustoSphreez))
            return false;
        if (Bot.HasInMonstersZone(TaketomborgPartners))
        {
            AI.SelectPosition(CardPosition.FaceUpDefence);
            return true;
        }
        return false;

    }

    private bool SpeedroidTerrortopeff()
    {
        AI.SelectCard(CardId.SpeedroidTaketomborg, CardId.SpeedroidRedEyedDice);
        return true;
    }
}
