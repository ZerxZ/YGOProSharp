namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    public override bool OnSelectHand()
    {
        return true;
    }

    public override bool OnSelectYesNo(int desc)
    {
        return base.OnSelectYesNo(desc);
    }

    public override void OnNewTurn()
    {
        _selectingGallantThiefTributes = false;
        _ownMonsterReleasedToGraveThisTurn = false;
        _mindShufflePriorityOverrideApplied = false;
        _pendingMindShuffleSummonId = 0;
        _pendingMindShuffleReturnCards.Clear();
        _performedRitualSummonThisTurn = false;
        _enemyMaxxCResolved = false;
        _ritualSummonCountThisTurn = 0;
        _celticMysticDrawTriggerPending = false;
        _preserveCelticMysticDrawTriggerAtChainEnd = false;
        _selectingLightAndDarknessRitualMaterials = false;
        _selectingBlackChaosSpecialSummonReturn = false;
        _pendingSpellShatteringSwordMonsterTarget = null;
        _pendingSpellShatteringSwordSpellDestroy = false;
        _pendingFydraulisSynchroToGraveId = 0;
        _pendingFydraulisDestructionTarget = null;
        _pendingReleaseCards.Clear();
        _pendingLightAndDarknessReturnCards.Clear();
        _reservedOpponentTargets.Clear();
        _pendingDeckSearchIds.Clear();
        _pendingBlackChaosSupportSearch = false;
        _mindShuffleFieldCount = 0;
        _activatedFirstEffectCardIdsThisTurn.Clear();
        ResetMindShuffleSummonOrder();
        ResetMindShuffleReturnOrder();
        _mindShuffleFieldCount = Bot.SpellZone.Count(c => c != null &&
            c.IsCode(CardId.MindShuffle));
        base.OnNewTurn();
    }

    public override void OnChaining(int player, ClientCard card)
    {
        if (player == 0 && card != null && card.IsCode(CardId.CelticMystic) &&
            _celticMysticDrawTriggerPending)
        {
            // The summon-success effect has now actually been activated.
            // Track it immediately even if the protocol used description
            // -1, then release the pending trigger context.
            _activatedFirstEffectCardIdsThisTurn.Add(card.Id);
            _celticMysticDrawTriggerPending = false;
            _preserveCelticMysticDrawTriggerAtChainEnd = false;
        }

        if (player == 0 && card != null && card.Id != 0 &&
            !IsMultiEffectCard(card))
        {
            // Single-effect cards can be recorded at activation time.
            _activatedFirstEffectCardIdsThisTurn.Add(card.Id);
        }

        base.OnChaining(player, card);
    }

    public override void OnChainSolved(int chainIndex)
    {
        ChainInfo currentChain = Duel.GetCurrentSolvingChainInfo();
        if (currentChain != null && currentChain.ActivatePlayer == 0 &&
            IsFirstEffect(currentChain))
        {
            // Multi-effect cards are resolved here because the activation
            // callback does not expose the packet's effect description.
            // This remains activation tracking: a negated activation still
            // counts as having been used this turn.
            _activatedFirstEffectCardIdsThisTurn.Add(currentChain.ActivateId);
        }

        if (currentChain != null && !Duel.IsCurrentSolvingChainNegated())
        {
            if (currentChain.ActivatePlayer == 1 &&
                currentChain.IsActivateCode(CardId.MaxxC))
            {
                // Maxx "C" is only considered active after its chain link
                // has actually resolved. This must not be set merely when
                // the opponent activates the card, because the effect may
                // still be negated later in the same chain.
                _enemyMaxxCResolved = true;
            }
        }

        base.OnChainSolved(chainIndex);
    }

    public override void OnChainEnd()
    {
        if (_preserveCelticMysticDrawTriggerAtChainEnd)
            _preserveCelticMysticDrawTriggerAtChainEnd = false;
        else
            _celticMysticDrawTriggerPending = false;
        _selectingLightAndDarknessRitualMaterials = false;
        _pendingSpellShatteringSwordMonsterTarget = null;
        _pendingSpellShatteringSwordSpellDestroy = false;
        _pendingFydraulisSynchroToGraveId = 0;
        _pendingFydraulisDestructionTarget = null;
        _reservedOpponentTargets.Clear();
        _pendingDeckSearchIds.Clear();
        _pendingBlackChaosSupportSearch = false;
        _pendingLightAndDarknessReturnCards.Clear();
        base.OnChainEnd();
    }

    public override void OnMove(ClientCard card, int previousControler, int previousLocation,
        int currentControler, int currentLocation)
    {
        if (card != null && currentControler == 0 &&
            (currentLocation & (int)CardLocation.Grave) != 0)
        {
            if (_pendingReleaseCards.Contains(card))
            {
                _ownMonsterReleasedToGraveThisTurn = true;
                _pendingReleaseCards.Remove(card);
            }
        }

        if (card != null && card.IsCode(CardId.MindShuffle) &&
            currentControler == 0)
        {
            bool wasInSpellZone = (previousLocation & (int)CardLocation.SpellZone) != 0;
            bool isInSpellZone = (currentLocation & (int)CardLocation.SpellZone) != 0;
            if (!wasInSpellZone && isInSpellZone)
                ++_mindShuffleFieldCount;
            else if (wasInSpellZone && !isInSpellZone &&
                _mindShuffleFieldCount > 0)
                --_mindShuffleFieldCount;
        }

        if (card != null && _pendingMindShuffleSummonId != 0 &&
            card.IsCode(_pendingMindShuffleSummonId) && currentControler == 0 &&
            (currentLocation & (int)CardLocation.MonsterZone) != 0)
        {
            MoveMindShuffleSummonToEnd(card.Id);
            _pendingMindShuffleSummonId = 0;
        }

        if (card != null && _pendingMindShuffleReturnCards.Contains(card) &&
            currentControler == 0 &&
            (previousLocation & (int)CardLocation.MonsterZone) != 0 &&
            (currentLocation & (int)CardLocation.Hand) != 0)
        {
            MoveMindShuffleReturnToEnd(card.Id);
            _pendingMindShuffleReturnCards.Remove(card);
        }

        if (card != null && card.IsCode(CardId.CelticMystic) &&
            (previousLocation & (int)CardLocation.MonsterZone) != 0 &&
            (currentLocation & (int)CardLocation.MonsterZone) == 0)
        {
            _celticMysticDrawTriggerPending = false;
            _preserveCelticMysticDrawTriggerAtChainEnd = false;
        }

        base.OnMove(card, previousControler, previousLocation, currentControler,
            currentLocation);
    }

    public override void OnSummoning()
    {
        ClientCard celticMystic = Duel.SummoningCards.FirstOrDefault(c => c != null &&
            c.Controller == 0 && c.IsCode(CardId.CelticMystic));
        _celticMysticDrawTriggerPending = celticMystic != null &&
            Bot.Hand.Any(c => c != null && c != celticMystic &&
                IsRitualRelatedCard(c));
        _preserveCelticMysticDrawTriggerAtChainEnd = false;
        base.OnSummoning();
    }

    public override void OnNewPhase()
    {
        _celticMysticDrawTriggerPending = false;
        _preserveCelticMysticDrawTriggerAtChainEnd = false;
        _selectingBlackChaosSpecialSummonReturn = false;
        base.OnNewPhase();
    }

    public override void OnSpSummoned()
    {
        ChainInfo solvingChain = Duel.GetCurrentSolvingChainInfo();
        if (solvingChain != null &&
            solvingChain.IsActivateCode(CardId.LightAndDarknessRitual) &&
            Duel.LastSummonedCards.Any(c => c != null && c.Controller == 0 &&
                IsRitualMonster(c)))
        {
            _performedRitualSummonThisTurn = true;
            ++_ritualSummonCountThisTurn;
        }

        _selectingLightAndDarknessRitualMaterials = false;

        if (Duel.LastSummonedCards.Any(c => c != null &&
            c.Controller == 0 && c.IsCode(CardId.CelticMystic)))
        {
            _celticMysticDrawTriggerPending =
                Bot.Hand.Any(IsRitualRelatedCard);
            _preserveCelticMysticDrawTriggerAtChainEnd =
                _celticMysticDrawTriggerPending &&
                Duel.CurrentChain.Count > 0;
        }

        base.OnSpSummoned();
    }
}
