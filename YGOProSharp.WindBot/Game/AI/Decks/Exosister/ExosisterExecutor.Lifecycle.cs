namespace WindBot.Game.AI.Decks;

internal partial class ExosisterExecutor
{
    /// <summary>
    /// check whether enemy activate important card
    /// </summary>
    public override void OnChaining(int player, ClientCard card)
    {
        if (card == null) return;

        if (player == 1)
        {

            if (Duel.LastChainLocation == CardLocation.Grave && card.Location == CardLocation.Grave)
            {
                Logger.DebugWriteLine("===Exosister: enemy activate effect from GY.");
                enemyMoveGrave = true;
            }
        }
        base.OnChaining(player, card);
    }

    public override void OnSelectChain(IList<ClientCard> cards)
    {
        int player = Duel.LastChainPlayer;
        ClientCard card = Util.GetLastChainCard();
        if (player == 1)
        {
            foreach (ClientCard targetCard in Duel.LastChainTargets)
            {
                if (targetCard.Location == CardLocation.Grave)
                {
                    Logger.DebugWriteLine("===Exosister: enemy target cards of GY.");
                    enemyMoveGrave = true;
                    break;
                }
            }
        }
        base.OnSelectChain(cards);
    }

    public override void OnChainSolved(int chainIndex) =>
        base.OnChainSolved(chainIndex);

    /// <summary>
    /// clear chain information
    /// </summary>
    public override void OnChainEnd()
    {
        enemyMoveGrave = false;
        paxCallToField = false;
        potActivate = false;
        transformDestList.Clear();
        targetedMagnificaList.Clear();
        if (activatedMagnificaList.Count() > 0)
        {
            for (int idx = activatedMagnificaList.Count() - 1; idx >= 0; --idx)
            {
                ClientCard checkTarget = activatedMagnificaList[idx];
                if (checkTarget == null || checkTarget.IsFacedown() || checkTarget.Location != CardLocation.MonsterZone)
                {
                    activatedMagnificaList.RemoveAt(idx);
                }
            }
        }
        if (spSummonThisTurn.Count() > 0)
        {
            for (int idx = spSummonThisTurn.Count() - 1; idx >= 0; --idx)
            {
                ClientCard checkTarget = spSummonThisTurn[idx];
                if (checkTarget == null || checkTarget.IsFacedown() || checkTarget.Location != CardLocation.MonsterZone)
                {
                    spSummonThisTurn.RemoveAt(idx);
                }
            }
        }
        base.OnChainEnd();
    }

    public override void OnNewTurn()
    {

        currentNegatingIdList.Clear();

        summoned = false;
        elisEffect1Activated = false;
        stellaEffect1Activated = false;
        irenaEffect1Activated = false;
        sophiaEffect1Activated = false;
        marthaEffect1Activated = false;
        mikailisEffect1Activated = false;
        mikailisEffect3Activated = false;
        kaspitellEffect1Activated = false;
        kaspitellEffect3Activated = false;
        gibrineEffect1Activated = false;
        asophielEffect1Activated = false;
        sakitamaEffect1Activated = false;
        exosisterTransformEffectList.Clear();
        oncePerTurnEffectActivatedList.Clear();
        activatedMagnificaList.Clear();
        spSummonThisTurn.Clear();
        base.OnNewTurn();
    }
}
