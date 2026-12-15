namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
    public override void OnSpSummoned()
    {
        var wicckid = GetWicckid();
        if (_preferWicckidArrows && wicckid != null
            && !Duel.LastSummonedCards.Contains(wicckid)
            && Duel.LastSummonedCards.Any(c => c != null && c.Controller == 0
                && c.Location == CardLocation.MonsterZone
                && (GetLinkedMaskFor(wicckid) & (1 << c.Sequence)) != 0))
        {
            _didSummonToWicckidArrow = true;
            _preferWicckidArrows = false;
        }
        base.OnSpSummoned();
    }

    public override void OnChainSolved(int chainIndex)
    {
        ChainInfo currentChain = Duel.GetCurrentSolvingChainInfo();
        if (currentChain != null && !Duel.IsCurrentSolvingChainNegated() && currentChain.ActivatePlayer == 1)
        {
            if (currentChain.IsActivateCode(CardId.Lancea)) enemyActivateLancea = true;
            if (currentChain.IsActivateCode(_CardId.MaxxC)) enemyActivateMaxxC = true;
            if (currentChain.IsActivateCode(CardId.Fuwalos)) enemyActivateFuwalos = true;

            if (currentChain.IsSpell() && (currentChain.HasType(CardType.Field) || currentChain.HasType(CardType.Continuous) || currentChain.HasType(CardType.Equip)))
                _oppJustActivatedPersistentSpell = true;
            _prefWindowTTL = Math.Max(_prefWindowTTL, 2);
        }
        if (currentChain != null && currentChain.ActivatePlayer == 0 && currentChain.IsActivateCode(CardId.SplashMage))
        {
            if (Duel.IsCurrentSolvingChainNegated())
                splashNegatedThisTurn = true;
        }
        base.OnChainSolved(chainIndex);
    }

    public override void OnChainEnd()
    {
        escapeTargetList.Clear();
        currentNegateCardList.Clear();
        currentDestroyCardList.Clear();
        _oppJustActivatedPersistentSpell = false;
        int curMon = Enemy.GetMonsterCount();
        if (curMon > _enemyMonsterCountSnap) _oppJustSummoned = true;
        _enemyMonsterCountSnap = curMon;
        int curFD = Enemy.SpellZone.Count(c => c != null && c.IsFacedown());
        if (curFD > _enemyFacedownSTSnap) _oppJustSet = true;
        _enemyFacedownSTSnap = curFD;
        for (int idx = enemyPlaceThisTurn.Count - 1; idx >= 0; idx--)
        {
            ClientCard checkTarget = enemyPlaceThisTurn[idx];
            if (checkTarget == null || (checkTarget.Location != CardLocation.SpellZone && checkTarget.Location != CardLocation.MonsterZone))
            {
                enemyPlaceThisTurn.RemoveAt(idx);
            }
        }
        base.OnChainEnd();
    }

    public override void OnNewTurn()
    {
        if (Duel.Player == 0)
        {
            myTurnCount++;
        }
        enemyActivateLancea = false; //added for Maliss
        enemyActivateFuwalos = false; //added
        enemyActivateMaxxC = false;
        if (dimensionShifterCount > 0) dimensionShifterCount--;

        currentNegateCardList.Clear();
        currentDestroyCardList.Clear();
        sendToGYThisTurn.Clear();
        activatedCardIdList.Clear();
        enemyPlaceThisTurn.Clear();
        summonThisTurn.Clear();

        // reset Maliss flags
        usedNormalSummon = false;
        ssChessyCat = false;
        ssDormouse = false;
        ssMarchHare = false;
        ssWhiteRabbit = false;
        ActiveMarchHare = false;
        ActiveUnderground = false;
        step1Done = false;
        step2Done = false;
        lastRevivedIdBySplash = 0;
        mtp07SetThisTurn = false;
        gwc06SetThisTurn = false;
        splashNegatedThisTurn = false;
        ssRRThisTurn = false;
        ssWBThisTurn = false;
        ssHCThisTurn = false;
        _didSplashToRR = _didRRtoWicckid = _didSummonToWicckidArrow = false;

        _preferWicckidArrows = false;
        _rrSelfSSPlacing = false;
        _oppJustActivatedPersistentSpell = false;
        _oppJustSummoned = false;
        _oppJustSet = false;
        _enemyMonsterCountSnap = Enemy.GetMonsterCount();
        _enemyFacedownSTSnap = Enemy.SpellZone.Count(c => c != null && c.IsFacedown());
        _prefWindowTTL = 0;
        Allied_End = false;
        nsplan = false;
        nsBackupplan = false;
        NSDorMouse = false;
        base.OnNewTurn();
    }
}
