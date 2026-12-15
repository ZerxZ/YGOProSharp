namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    /// <summary>
    /// Always go first.
    /// </summary>
    public override bool OnSelectHand()
    {
        return true;
    }

    public override void OnNewTurn()
    {
        summonCount = 1;
        activatedCardIdList.Clear();
        spSummonedCardIdList.Clear();
        enemyPlaceThisTurn.Clear();
        currentNegateCardList.Clear();
        currentDestroyCardList.Clear();
        _white10.NewTurn();
        redFieldPendingNegateTarget = null;
        preferNegateCard = null;
        nsChickenOffCenterForWhite10 = false;
        chickenDodgeSynchroThisChain = false;
        chickenDodgeSynchroCardId = 0;
        accel2PreferWindChicken = false;
        jailGateResolvedThisTurn = false;
        base.OnNewTurn();
    }

    public override void OnChainSolved(int chainIndex)
    {
        ChainInfo currentChain = Duel.GetCurrentSolvingChainInfo();
        if (currentChain != null && currentChain.ActivatePlayer == 0
            && currentChain.IsActivateCode(CardId.JailGodGate)
            && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
            && !Duel.IsCurrentSolvingChainNegated())
        {
            jailGateResolvedThisTurn = true;
            ElfnoteLog("Jail Gate resolved, non-Jail attack lock");
        }
        base.OnChainSolved(chainIndex);
    }

    public override void OnChainEnd()
    {
        currentNegateCardList.Clear();
        currentDestroyCardList.Clear();
        _white10.EndChain();
        redFieldPendingNegateTarget = null;
        preferNegateCard = null;
        chickenDodgeSynchroThisChain = false;
        chickenDodgeSynchroCardId = 0;
        accel2PreferWindChicken = false;
        for (int idx = enemyPlaceThisTurn.Count - 1; idx >= 0; idx--)
        {
            ClientCard checkTarget = enemyPlaceThisTurn[idx];
            if (checkTarget == null || !checkTarget.IsOnField())
                enemyPlaceThisTurn.RemoveAt(idx);
        }
        base.OnChainEnd();
    }

    public override void OnMove(ClientCard card, int previousControler, int previousLocation, int currentControler, int currentLocation)
    {
        if (card != null && card.IsCode(CardId.MediusTheInnocent))
        {
            // GY ② is aux.Stringid(id, 1). ① SS from deck is offset 0 and is not this move.
            if (previousControler == 0 && previousLocation == (int)CardLocation.Grave
                && currentControler == 0 && currentLocation == (int)CardLocation.MonsterZone)
            {
                ChainInfo solving = Duel.GetCurrentSolvingChainInfo();
                if (solving != null && solving.ActivatePlayer == 0 && solving.IsActivateCode(CardId.MediusTheInnocent)
                    && solving.ActivateDescription == Util.GetStringId(CardId.MediusTheInnocent, 1))
                {
                    if (!mediusSsByOwnGyEffect.Contains(card))
                        mediusSsByOwnGyEffect.Add(card);
                    ElfnoteLog("Medius GY ② SS tracked " + CardStr(card));
                }
            }
            if (mediusSsByOwnGyEffect.Contains(card)
                && (currentLocation & (int)CardLocation.MonsterZone) == 0)
            {
                mediusSsByOwnGyEffect.Remove(card);
                ElfnoteLog("Medius GY ② leave-field untrack " + CardStr(card));
            }
        }
        if (card != null && card.IsCode(CardId.InnocentArt)
            && (previousControler == 0 || currentControler == 0))
        {
            artSearched = false;
            ElfnoteLog("Innocent Art moved, reset artSearched prevLoc=" + previousLocation
                + " curLoc=" + currentLocation);
        }
        if (card != null && previousControler == 1)
        {
            if (currentControler == 1 && (currentLocation == (int)CardLocation.MonsterZone || currentLocation == (int)CardLocation.SpellZone))
            {
                if (!enemyPlaceThisTurn.Contains(card))
                    enemyPlaceThisTurn.Add(card);
            }
        }
        base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
    }

    public override void OnPosChange(ClientCard card, int previousPosition, int currentPosition)
    {
        if (card != null && mediusSsByOwnGyEffect.Contains(card))
        {
            mediusSsByOwnGyEffect.Remove(card);
            ElfnoteLog("Medius GY ② pos-change untrack " + CardStr(card));
        }
        base.OnPosChange(card, previousPosition, currentPosition);
    }

    public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders)
    {
        if (JailGateGyBanishReady() && PickJailGateBanishTarget(defenders) != null)
        {
            ClientCard jail = attackers.FirstOrDefault(c => c != null && c.HasSetcode(SetcodeJailGod));
            if (jail != null) return jail;
        }
        return base.OnSelectAttacker(attackers, defenders);
    }

    public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
    {
        if (attacker != null && attacker.HasSetcode(SetcodeJailGod) && JailGateGyBanishReady())
        {
            ClientCard best = PickJailGateBanishTarget(defenders);
            if (best != null)
            {
                ElfnoteLog("Jail God attack for Gate GY banish " + CardStr(best));
                return AI.Attack(attacker, best);
            }
        }
        return base.OnSelectAttackTarget(attacker, defenders);
    }

    public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
    {
        if (ShouldSkipBattleForBomber() && Duel.BattlePhase.CanMainPhaseTwo)
            return new BattlePhaseAction(BattlePhaseAction.BattleAction.ToMainPhaseTwo);
        if (JailGateGyBanishReady())
        {
            ClientCard jail = attackers.FirstOrDefault(c => c != null && c.HasSetcode(SetcodeJailGod));
            if (jail != null && defenders != null && defenders.Count > 0)
            {
                BattlePhaseAction hit = OnSelectAttackTarget(jail, defenders);
                if (hit != null) return hit;
            }
        }
        return base.OnBattle(attackers, defenders);
    }
}
