namespace WindBot.Game.AI.Decks;

public partial class VoicelessExecutor
{
    private bool SkullCounter() =>
        ActivateDescription == Util.GetStringId(CardId.VVSkullGuard, 1) && Duel.LastChainPlayer == 1;

    private bool SkullSearch()
    {
        if (ActivateDescription == Util.GetStringId(CardId.VVSkullGuard, 1)) return false;
        if (!Bot.HasInHandOrHasInMonstersZone(CardId.Lo) && !Bot.HasInGraveyard(CardId.Lo))
            AI.SelectCard(CardId.Lo, CardId.Sauravis);
        else if (Bot.HasInHand(CardId.Sauravis))
            AI.SelectCard(CardId.VVSauravis, CardId.Saffira);
        else
            AI.SelectCard(CardId.Sauravis, CardId.VVSauravis);
        return true;
    }

    private bool SaffEffect()
    {
        if (Card.Location != CardLocation.Hand)
            return false;
        AI.SelectCard(CardId.VVPrayer);
        AI.SelectNextCard(CardId.VVSkullGuard, CardId.Sauravis);
        return true;
    }

    private bool SaffiraRitual()
    {
        if (Card.Location != CardLocation.Grave)
            return false;

        if (Bot.HasInHand(CardId.VVSkullGuard) && !Bot.HasInMonstersZone(CardId.VVSkullGuard))
            AI.SelectCard(CardId.VVSkullGuard);
        else if (Bot.HasInHand(CardId.Sauravis))
            AI.SelectCard(CardId.Sauravis);
        else
            return false;

        if (Bot.HasInHandOrHasInMonstersZone(CardId.Trias))
            AI.SelectNextCard(CardId.Trias);
        else if (Bot.HasInHandOrHasInMonstersZone(CardId.Lo))
            AI.SelectNextCard(CardId.Lo);
        return true;
    }

    public override bool OnSelectYesNo(int desc)
    {
        if (desc == Util.GetStringId(CardId.Saffira, 1)) // 是否检索仪式怪兽
            return true;
        if (desc == Util.GetStringId(CardId.VVPrayer, 0)) // reinforce ritual monsters?
            return true;
        return base.OnSelectYesNo(desc);
    }
}
