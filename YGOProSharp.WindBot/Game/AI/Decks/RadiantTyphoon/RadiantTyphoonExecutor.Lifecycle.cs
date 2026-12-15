namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private void ClearChainSelections()
    {
        _marineTrapPlacementPending = false;
        _fallenDodgeTarget = null;
        _mysticalSpaceTyphoonTarget = null;
        _mandateNegationTarget = null;
        _mstOfferedInCurrentChainSelection = false;
        _radiantQuickPlayOfferedInCurrentChainSelection = false;
        _dropletCostCount = 0;
        _favoriteHEROFusionTargetId = 0;
    }

    public override bool OnSelectHand()
    {
        return true;
    }

    public override bool OnPreActivate(ClientCard card)
    {
        if (card != null && Duel.Player == 0 &&
            Duel.CurrentChain.Count == 0 &&
            ShouldPrioritizeMonsterSummonAgainstExtraDeck() &&
            (Duel.Phase == DuelPhase.Draw || Duel.Phase == DuelPhase.Standby) &&
            card.IsSpell())
        {
            return false;
        }

        if (ShouldRequireMain1MonsterSummon())
        {
            return false;
        }

        if (Duel.Player == 0 && ShouldPrioritizeGallantThiefSummon() &&
            (Duel.Phase == DuelPhase.Draw || Duel.Phase == DuelPhase.Standby))
        {
            return false;
        }
        return base.OnPreActivate(card);
    }

    public override void OnNewPhase()
    {
        _mustStartMain1WithMonsterSummon = Duel.Player == 0 &&
            Duel.Phase == DuelPhase.Main1 &&
            ShouldPrioritizeMonsterSummonAgainstExtraDeck();
        base.OnNewPhase();
    }

    public override void OnSelectChain(IList<ClientCard> cards)
    {
        _mstOfferedInCurrentChainSelection = cards.Any(c => c != null &&
            c.Controller == 0 && c.IsCode(CardId.MysticalSpaceTyphoon));
        _radiantQuickPlayOfferedInCurrentChainSelection = cards.Any(c => c != null &&
            c.Controller == 0 && IsRadiantQuickPlay(c));
        base.OnSelectChain(cards);
    }

    public override void OnNewTurn()
    {
        _usedMeghalaDeckSummon = false;
        _usedMeghalaHandSummon = false;
        _usedFonixHandSummon = false;
        _usedVortexHandSummon = false;
        _usedFonixFieldEffect = false;
        _usedVortexFieldEffect = false;
        _usedSwenHandSummon = false;
        _usedDachsHandSummon = false;
        _usedDachsSearch = false;
        _usedSwenSearch = false;
        _usedKroseaSearch = false;

        _seaSpiritSummoned = false;
        _marineQuickPlayTriggerPending = false;

        _marineTrapPlacementResolvedThisTurn = false;
        _fonixMstTriggerPending = false;
        _vortexMstTriggerPending = false;
        _enemyDrollResolved = false;
        _botDrawHandTrapResolved = false;
        _enemyPuruliaResolved = false;
        _enemyMaxxCResolved = false;
        _enemyFuwalosResolved = false;
        _botSummonedFromHandAfterPurulia = false;
        _mustStartMain1WithMonsterSummon = false;

        _selectingGallantThiefTributes = false;
        _skipGallantThiefSummonThisTurn = false;

        _activatedRadiantCardsThisTurn.Clear();
        ClearChainSelections();
        _quickPlay.NewTurn();
        base.OnNewTurn();
    }

    public override void OnChaining(int player, ClientCard card)
    {
        // Marine's third effect is EVENT_CHAINING. The trigger is offered as a
        // new response after that chain, so CurrentChainInfo is no longer a
        // reliable source when the trigger is queried. Record the actual
        // Quick-Play activation and keep it through OnChainEnd.
        if (card != null && card.HasType(CardType.QuickPlay) &&
            Bot.GetMonsters().Any(c => c != null &&
                c.IsCode(CardId.RadiantTyphoonVaruroonTheMarineEidolon) && c.IsFaceup()))
        {
            _marineQuickPlayTriggerPending = true;
        }
        if (card != null && card.IsCode(CardId.MysticalSpaceTyphoon))
        {
            if (Bot.Graveyard.Any(c => c.IsCode(CardId.RadiantTyphoonFonixTheGreatFlame)))
            {
                _fonixMstTriggerPending = true;
            }
            if (Bot.Graveyard.Any(c => c.IsCode(CardId.RadiantTyphoonVaruroonTheVibrantVortex)))
            {
                _vortexMstTriggerPending = true;
            }
        }
        base.OnChaining(player, card);
    }

    public override void OnMove(ClientCard card, int previousControler, int previousLocation,
        int currentControler, int currentLocation)
    {
        if (card != null && _botFacedownSpellsSetFromGrave.Contains(card) &&
            (currentControler != 0 || (currentLocation & (int)CardLocation.SpellZone) == 0 ||
             !card.IsFacedown()))
        {
            _botFacedownSpellsSetFromGrave.Remove(card);
        }
        if (card != null && currentControler == 0 &&
            (previousLocation & (int)CardLocation.Grave) != 0 &&
            (currentLocation & (int)CardLocation.SpellZone) != 0 && card.IsFacedown())
        {
            _botFacedownSpellsSetFromGrave.Add(card);
        }
        if (card != null && card.IsCode(CardId.RadiantTyphoonVaruroonTheMarineEidolon) &&
            (previousLocation & (int)CardLocation.MonsterZone) != 0 &&
            (currentLocation & (int)CardLocation.MonsterZone) == 0)
        {
            _marineQuickPlayTriggerPending = false;
        }
        if (card != null && card.IsCode(CardId.RadiantTyphoonFonixTheGreatFlame) &&
            (previousLocation & (int)CardLocation.Grave) != 0 &&
            (currentLocation & (int)CardLocation.Grave) == 0)
        {
            _fonixMstTriggerPending = false;
        }
        if (card != null && card.IsCode(CardId.RadiantTyphoonVaruroonTheVibrantVortex) &&
            (previousLocation & (int)CardLocation.Grave) != 0 &&
            (currentLocation & (int)CardLocation.Grave) == 0)
        {
            _vortexMstTriggerPending = false;
        }
        if (card != null && card.IsCode(CardId.RadiantTyphoonMandate) &&
            currentControler == 0 &&
            (currentLocation & (int)CardLocation.SpellZone) != 0 && card.IsFaceup())
        {
            _marineMandatePayoffSecured = true;
            if (_marineTrapPlacementPending)
            {
                _marineTrapPlacementResolvedThisTurn = true;
            }
        }
        base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
    }

    public override void OnChainSolved(int chainIndex)
    {
        ChainInfo currentChain = Duel.GetCurrentSolvingChainInfo();
        if (currentChain != null)
        {
            if (currentChain.ActivatePlayer == 0)
            {
                _activatedRadiantCardsThisTurn.Add(currentChain.ActivateId);
            }

            if (currentChain.ActivatePlayer == 0 &&
                currentChain.IsActivateCode(CardId.RadiantTyphoonVaruroonTheMarineEidolon))
            {
                bool isTrapPlacement = currentChain.ActivateDescription ==
                    Util.GetStringId(CardId.RadiantTyphoonVaruroonTheMarineEidolon, 2) ||
                    _marineTrapPlacementPending;
                if (isTrapPlacement && !Duel.IsCurrentSolvingChainNegated() &&
                    HasEstablishedMandate())
                {
                    _marineTrapPlacementResolvedThisTurn = true;
                    _marineMandatePayoffSecured = true;
                }
                _marineTrapPlacementPending = false;
            }

            if (!Duel.IsCurrentSolvingChainNegated())
            {
                if (currentChain.IsActivateCode(CardId.DrollLockBird))
                {
                    _enemyDrollResolved = true;
                }

                if (currentChain.ActivatePlayer == 1 &&
                    currentChain.IsActivateCode(CardId.MulcharmyPurulia))
                {
                    _enemyPuruliaResolved = true;
                }

                if (currentChain.ActivatePlayer == 1 &&
                    currentChain.IsActivateCode(CardId.MaxxC))
                {
                    _enemyMaxxCResolved = true;
                }

                if (currentChain.ActivatePlayer == 1 &&
                    currentChain.IsActivateCode(CardId.MulcharmyFuwalos))
                {
                    _enemyFuwalosResolved = true;
                }

                if (currentChain.ActivatePlayer == 0 && currentChain.IsActivateCode(CardId.MaxxC, CardId.MulcharmyFuwalos))
                {
                    _botDrawHandTrapResolved = true;
                }
            }
        }
        base.OnChainSolved(chainIndex);
    }

    public override void OnChainEnd()
    {
        ClearChainSelections();
        _quickPlay.EndChain();
        base.OnChainEnd();
    }

    public override void OnSummoning()
    {
        _selectingGallantThiefTributes = false;
        _mustStartMain1WithMonsterSummon = false;
        if (_enemyPuruliaResolved && Duel.LastSummonPlayer == 0 &&
            Duel.SummoningCards.Any(c => c != null && c.Controller == 0 &&
                (c.LastLocation & CardLocation.Hand) != 0))
        {
            _botSummonedFromHandAfterPurulia = true;
        }
        base.OnSummoning();
    }

    public override void OnSpSummoning()
    {
        _mustStartMain1WithMonsterSummon = false;
        base.OnSpSummoning();
    }

    public override void OnSpSummoned()
    {
        if (_enemyPuruliaResolved && Duel.LastSummonPlayer == 0 &&
            Duel.LastSummonedCards.Any(c => c != null && c.Controller == 0 &&
                (c.LastLocation & CardLocation.Hand) != 0))
        {
            _botSummonedFromHandAfterPurulia = true;
        }
        base.OnSpSummoned();
    }
}
