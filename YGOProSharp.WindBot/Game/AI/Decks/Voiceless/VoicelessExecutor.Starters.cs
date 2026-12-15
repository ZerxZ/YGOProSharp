namespace WindBot.Game.AI.Decks;

public partial class VoicelessExecutor
{
    private bool HeraldSearch()
    {
        if (Bot.HasInHand(CardId.VVPrayer))
            AI.SelectCard(CardId.VVSkullGuard, CardId.Sauravis);
        else
            AI.SelectCard(CardId.VVPrayer);
        return true;
    }

    private bool TriasEffect()
    {
        if (Bot.HasInHand(CardId.Trias) && Util.ChainContainPlayer(0))
            return false;
        AI.SelectCard(CardId.Diviner);
        return true;
    }

    private bool BarrierFirst()
    {
        // 从手牌发动永续魔法和场上起动检索是两次独立的询问。
        if (Card.Location != CardLocation.SpellZone || !Card.IsFaceup())
            return !Bot.HasInSpellZone(CardId.VVBarrier, faceUp: true);

        if (!Bot.HasInHandOrHasInMonstersZone(CardId.Lo) && !Bot.HasInGraveyard(CardId.Lo) && !Bot.HasInHand(CardId.Diviner))
            AI.SelectCard(CardId.Lo, CardId.Saffira, CardId.VVSkullGuard);
        else if (!Bot.HasInHand(CardId.Saffira) && !Bot.HasInGraveyard(CardId.Saffira))
            AI.SelectCard(CardId.Saffira, CardId.VVSkullGuard, CardId.VVRadiance);
        else if (!Bot.HasInHandOrHasInMonstersZone(CardId.VVSkullGuard))
            AI.SelectCard(CardId.VVSkullGuard, CardId.VVRadiance, CardId.VVSauravis);
        else
            AI.SelectCard(CardId.VVRadiance, CardId.VVSauravis, CardId.Saffira);
        return true;
    }

    private bool DivinerEffect()
    {
        if (Card.Location == CardLocation.Grave)
            AI.SelectCard(CardId.Lo);
        else if (!Bot.HasInHand(CardId.Trias) && !Bot.HasInGraveyard(CardId.Trias))
            AI.SelectCard(CardId.Trias);
        else if (Util.GetProblematicEnemyMonster() != null)
            AI.SelectCard(CardId.Ntss, CardId.Herald);
        else
            AI.SelectCard(CardId.Herald, CardId.Ntss);
        return true;
    }

    private bool LoSummon() => !Bot.HasInMonstersZone(CardId.Lo, faceUp: true);

    private bool PrePrepSearch()
    {
        // 仪式的事前准备先选仪式魔法，再选其记述的仪式怪兽。
        AI.SelectCard(CardId.VVPrayer);
        AI.SelectNextCard(CardId.VVSkullGuard, CardId.Sauravis);
        return true;
    }

    private bool LoEffect()
    {
        if (Card.Location == CardLocation.Grave) return true;
        if (Bot.HasInSpellZone(CardId.VVBarrier) || Bot.HasInHand(CardId.VVBarrier))
            AI.SelectCard(CardId.VVRadiance, CardId.VVBarrier);
        else
            AI.SelectCard(CardId.VVBarrier, CardId.VVRadiance);
        return true;
    }
}
