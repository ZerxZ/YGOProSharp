namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private bool MaxxCActivate()
    {
        if (_enemyDrollResolved || Duel.CurrentChain.Any(c => c.IsCode(CardId.DrollLockBird)))
        {
            return false;
        }
        return DefaultMaxxC();
    }

    private bool MulcharmyFuwalosActivate()
    {
        if (Duel.Player == 0 || _enemyDrollResolved || Duel.Phase > DuelPhase.Main1)
        {
            return false;
        }
        return !DefaultCheckWhetherCardIsNegated(Card);
    }

    private bool DrollLockBirdActivate()
    {
        if (Duel.Player != 1 || DefaultCheckWhetherCardIsNegated(Card))
        {
            return false;
        }
        return !_botDrawHandTrapResolved;
    }

    private bool TotemBirdActivate()
    {
        if (IsDisabledOwnFieldMonster())
        {
            return false;
        }

        ClientCard lastChainCard = Util.GetLastChainCard();
        return Duel.LastChainPlayer == 1 && lastChainCard != null &&
            (lastChainCard.IsSpell() || lastChainCard.IsTrap()) && !lastChainCard.IsDisabled();
    }

    private bool VibrantVortexActivate()
    {
        if (IsDisabledOwnFieldMonster())
        {
            return false;
        }

        if (IsDescription(CardId.RadiantTyphoonVaruroonTheVibrantVortex, 0) || Card.Location == CardLocation.Hand)
        {
            bool shouldActivate = CanSummonFromHandAfterPurulia() &&
                !ShouldStopRadiantSpecialSummon(CardLocation.Hand);
            if (shouldActivate)
            {
                _usedVortexHandSummon = true;
            }
            return shouldActivate;
        }

        if (IsDescription(CardId.RadiantTyphoonVaruroonTheVibrantVortex, 1) || Card.Location == CardLocation.MonsterZone)
        {
            ClientCard lastChainCard = Util.GetLastChainCard();
            bool shouldActivate = Duel.LastChainPlayer == 1 && lastChainCard != null &&
                lastChainCard.IsMonster() && !lastChainCard.IsDisabled();
            if (shouldActivate)
            {
                _usedVortexFieldEffect = true;
            }
            return shouldActivate;
        }

        if (IsDescription(CardId.RadiantTyphoonVaruroonTheVibrantVortex, 2) || Card.Location == CardLocation.Grave)
        {
            bool shouldActivate = IsDescription(CardId.RadiantTyphoonVaruroonTheVibrantVortex, 2) ||
                ActivateDescription == -1 && _vortexMstTriggerPending;
            if (shouldActivate)
            {
                _vortexMstTriggerPending = false;
            }
            return shouldActivate && !ShouldStopRadiantSpecialSummon(CardLocation.Grave);
        }
        return false;
    }

    private bool FonixActivate()
    {
        if (IsDisabledOwnFieldMonster())
        {
            return false;
        }

        if (IsDescription(CardId.RadiantTyphoonFonixTheGreatFlame, 0) || Card.Location == CardLocation.Hand)
        {
            bool shouldActivate = CanSummonFromHandAfterPurulia() &&
                !ShouldStopRadiantSpecialSummon(CardLocation.Hand);
            if (shouldActivate)
            {
                _usedFonixHandSummon = true;
            }
            return shouldActivate;
        }

        if (IsDescription(CardId.RadiantTyphoonFonixTheGreatFlame, 1) || Card.Location == CardLocation.MonsterZone)
        {
            List<ClientCard> targets = GetOrderedEnemyCards(Enemy.GetMonsters().Concat(Enemy.GetSpells()))
                .Take(2).ToList();
            if (targets.Count == 0)
            {
                return false;
            }
            _usedFonixFieldEffect = true;
            return true;
        }

        if (IsDescription(CardId.RadiantTyphoonFonixTheGreatFlame, 2) || Card.Location == CardLocation.Grave)
        {
            bool shouldActivate = IsDescription(CardId.RadiantTyphoonFonixTheGreatFlame, 2) ||
                ActivateDescription == -1 && _fonixMstTriggerPending;
            if (shouldActivate)
            {
                _fonixMstTriggerPending = false;
            }
            return shouldActivate && !ShouldStopRadiantSpecialSummon(CardLocation.Grave);
        }
        return false;
    }

    private bool MandateActivate()
    {
        // A face-down Continuous Spell is being offered as a card
        // activation, not as one of Mandate's face-up effect descriptions.
        // Do not let a non-(-1) description make the set card fall through
        // to the effect-specific branches; the server has already confirmed
        // that flipping this card is legal.
        if (Card != null && Card.IsFacedown())
        {
            bool shouldActivate = !Bot.GetSpells().Any(c => c != Card &&
                c.IsCode(CardId.RadiantTyphoonMandate) && c.IsFaceup());
            if (shouldActivate)
            {
                _activatedRadiantCardsThisTurn.Add(Card.Id);
            }
            return shouldActivate;
        }

        if (ActivateDescription == -1)
        {
            bool shouldActivate = !Bot.GetSpells().Any(c => c != Card &&
                c.IsCode(CardId.RadiantTyphoonMandate) && c.IsFaceup());
            if (shouldActivate)
            {
                _activatedRadiantCardsThisTurn.Add(Card.Id);
            }
            return shouldActivate;
        }

        if (IsDescription(CardId.RadiantTyphoonMandate, 0))
        {
            List<ClientCard> quickPlays = Bot.Graveyard.Where(c => c.HasType(CardType.QuickPlay)).ToList();
            List<ClientCard> recyclableQuickPlays = GetMandateRecycleCandidates(quickPlays);
            bool shouldRecycle = quickPlays.Count >= 4 && recyclableQuickPlays.Count >= 3 &&
                recyclableQuickPlays.Any(IsRadiantCard);
            if (shouldRecycle)
            {
                _activatedRadiantCardsThisTurn.Add(Card.Id);
            }
            return shouldRecycle;
        }

        if (IsDescription(CardId.RadiantTyphoonMandate, 1))
        {
            if (!CanUseMandateToNegateCurrentChain())
            {
                return false;
            }
            ClientCard target = GetBestMandateNegationTarget();
            if (target == null)
            {
                return false;
            }
            _mandateNegationTarget = target;
            _activatedRadiantCardsThisTurn.Add(Card.Id);
            return true;
        }

        if (IsDescription(CardId.RadiantTyphoonMandate, 2) || Card.Location == CardLocation.Grave)
        {
            _activatedRadiantCardsThisTurn.Add(Card.Id);
            return true;
        }
        return false;
    }

    private bool SPLittleKnightActivate()
    {
        if (IsDisabledOwnFieldMonster())
        {
            return false;
        }

        if (IsDescription(CardId.SPLittleKnight, 0))
        {
            ClientCard target = Util.GetProblematicEnemyCard(0, true) ?? Util.GetBestEnemyCard(false, true);
            if (target == null)
            {
                return false;
            }
            AI.SelectCard(target);
            return true;
        }

        if (IsDescription(CardId.SPLittleKnight, 1))
        {
            ClientCard enemyTarget = Util.GetProblematicEnemyMonster(0, true) ?? Util.GetBestEnemyMonster(true, true);
            ClientCard ownTarget = Bot.GetMonsters().Where(c => c != Card && c.IsFaceup())
                .OrderBy(GetMaterialPriority).FirstOrDefault();
            if (ownTarget == null && Card.IsFaceup())
            {
                ownTarget = Card;
            }
            if (enemyTarget == null || ownTarget == null)
            {
                return false;
            }
            AI.SelectCard(new List<ClientCard> { ownTarget, enemyTarget });
            return Duel.LastChainPlayer == 1;
        }
        return false;
    }
}
