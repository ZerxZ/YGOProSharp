namespace WindBot.Game.AI.Decks;

public partial class LabrynthExecutor
{
    private void ClearChainSelections()
    {
        rollbackCopyCardId = 0;
        currentNegateMonsterList.Clear();
        currentDestroyCardList.Clear();
        escapeTargetList.Clear();
        chainSummoningIdList.Clear();
        summonInChainList.Clear();
        cooclockActivating = false;
        furnitureActivating = false;
        dimensionBarrierAnnouncing = false;
        bigwelcomeEscaseTarget = null;
    }

    public override void OnNewTurn()
    {
        if (Duel.Turn <= 1)
        {
            enemySpSummonFromExLastTurn = 0;
            enemySpSummonFromExThisTurn = 0;
            banSpSummonExceptFiendCount = 0;
        }
        enemySpSummonFromExLastTurn = enemySpSummonFromExThisTurn;
        enemySpSummonFromExThisTurn = 0;
        ClearChainSelections();

        if (banSpSummonExceptFiendCount > 0) banSpSummonExceptFiendCount--;

        summoned = false;
        cooclockAffected = false;
        activatedCardIdList.Clear();
        setTrapThisTurn.Clear();
        summonThisTurn.Clear();
        enemySetThisTurn.Clear();
        dimensionalBarrierAnnouced.Clear();

        base.OnNewTurn();
    }

    public override void OnChaining(int player, ClientCard card)
    {
        if (card == null) return;
        if (chainSummoningIdList.Count() > 0)
            Logger.DebugWriteLine("[Welcome] Summoning: " + string.Join(",", chainSummoningIdList) + "\n");

        base.OnChaining(player, card);
    }

    public override void OnChainSolved(int chainIndex)
    {
        ChainInfo currentChain = Duel.GetCurrentSolvingChainInfo();
        if (currentChain != null && !Duel.IsCurrentSolvingChainNegated())
        {
            if (currentChain.ActivatePlayer == 0)
            {
                if (currentChain.IsActivateCode(CardId.LabrynthCooclock))
                    cooclockAffected = true;
            }
        }

        base.OnChainSolved(chainIndex);
    }

    public override void OnChainEnd()
    {
        ClearChainSelections();
        enemySetThisTurn.RemoveAll(c => c == null || c.Location != CardLocation.SpellZone || c.HasPosition(CardPosition.FaceUp));
        base.OnChainEnd();
    }

    public override void OnMove(ClientCard card, int previousControler, int previousLocation, int currentControler, int currentLocation)
    {
        if (previousControler == 1)
        {
            if (previousLocation == (int)CardLocation.Extra && currentLocation == (int)CardLocation.MonsterZone) enemySpSummonFromExThisTurn ++;
            if (card != null)
            {

                if (card.Location == CardLocation.SpellZone && card.HasPosition(CardPosition.FaceDown))
                    enemySetThisTurn.Add(card);
            }
        }
        if (card != null)
        {
            if (previousControler == 0)
            {
                if (previousLocation == (int)CardLocation.MonsterZone && currentLocation != (int)CardLocation.MonsterZone)
                {
                    if (summonThisTurn.Contains(card)) summonThisTurn.Remove(card);
                    if (summonInChainList.Contains(card)) summonInChainList.Remove(card);
                }
                if (previousLocation == (int)CardLocation.SpellZone && currentLocation != (int)CardLocation.SpellZone)
                {
                    if (setTrapThisTurn.Contains(card)) setTrapThisTurn.Remove(card);
                }
            }
            if (currentControler == 0)
            {
                ChainInfo currentSolvingChain = Duel.GetCurrentSolvingChainInfo();
                if (currentLocation == (int)CardLocation.SpellZone && (currentSolvingChain == null || !currentSolvingChain.IsActivateCode(CardId.AriasTheLabrynthButler))
                    && (card.HasType(CardType.Trap) || card.IsCode(CardId.WelcomeLabrynth, CardId.BigWelcomeLabrynth))
                )
                {
                    Logger.DebugWriteLine("[setTrapThisTurn]set " + card.Name ?? "UnknowCard");
                    setTrapThisTurn.Add(card);
                }
                if (currentLocation == (int)CardLocation.MonsterZone)
                {
                    summonThisTurn.Add(card);
                    if (currentSolvingChain != null) summonInChainList.Add(card);
                }
            }
        }

        base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
    }
}
