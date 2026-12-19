namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private bool RadiantQuickPlayMstStarterActivate()
    {
        if (Card.Location != CardLocation.Grave &&
            (!HasUnusedRadiantQuickPlayEffect(Card.Id) ||
             ShouldDelayDuplicateRadiantQuickPlay() ||
             ShouldDelayRadiantMstSearchUntilExpansion()))
        {
            return false;
        }

        if (Card.Location == CardLocation.Grave || !NeedMstStarter() ||
            ShouldDelayOpponentAscendanceMstStarter())
        {
            return false;
        }

        if (IsTwoCardDropletChainComplete())
        {
            return false;
        }

        if (Card.IsCode(CardId.RadiantTyphoonAscendance) && !CanActivateAscendanceInCurrentTurn())
        {
            return false;
        }

        if (Card.IsCode(CardId.RadiantTyphoonAscendance) && !CanActivateAscendanceNow())
        {
            return false;
        }

        if (Card.IsCode(CardId.RadiantTyphoonVision) && !CanActivateVisionInCurrentTurn())
        {
            return false;
        }

        if (IsMainPhase() && Duel.CurrentChain.Count == 0 && CanSummonSeaSpiritNow())
        {
            return false;
        }

        if (CanSpecialSummonMeghalaFromHandNow())
        {
            return false;
        }

        return AcceptRadiantQuickPlayActivation();
    }

    private bool RadiantQuickPlayActivate()
    {
        if (Card.Location != CardLocation.Grave &&
            (!HasUnusedRadiantQuickPlayEffect(Card.Id) ||
             ShouldDelayDuplicateRadiantQuickPlay() ||
             ShouldDelayRadiantMstSearchUntilExpansion()))
        {
            return false;
        }

        if (Card.IsCode(CardId.RadiantTyphoonVision) && !CanActivateVisionInCurrentTurn())
        {
            return false;
        }

        if (Card.Location == CardLocation.Grave)
        {
            return AcceptRadiantQuickPlayActivation();
        }

        // On the opponent's turn, Ascendance's MST-starter route is a
        // response line, not an opening action. A hand/field Ascendance
        // must wait for an effective opponent field chain.
        if (Card.IsCode(CardId.RadiantTyphoonAscendance) && NeedMstStarter() &&
            ShouldDelayOpponentAscendanceMstStarter())
        {
            return false;
        }

        if (Card.IsCode(CardId.RadiantTyphoonAscendance) &&
            (!CanActivateAscendanceInCurrentTurn() || !CanActivateAscendanceNow()))
        {
            return false;
        }

        if (ShouldContinueTwoCardDropletChain())
        {
            return AcceptRadiantQuickPlayActivation();
        }

        if (IsTwoCardDropletChainComplete())
        {
            return false;
        }

        if (IsDescription(Card.Id, 1))
        {
            return AcceptRadiantQuickPlayActivation();
        }

        if (ShouldActivateRadiantQuickPlayForMandate())
        {
            return AcceptRadiantQuickPlayActivation();
        }

        if (CanSummonFromHandAfterPurulia() && Bot.HasInHand(CardId.RadiantTyphoonMeghala))
        {
            if (CanSpecialSummonMeghalaFromHandNow() || !NeedMstStarter())
            {
                return false;
            }
        }

        if (Util.IsChainTarget(Card))
        {
            return AcceptRadiantQuickPlayActivation();
        }

        if (NeedMstStarter())
        {
            return AcceptRadiantQuickPlayActivation();
        }

        // Going first, Vision should be used as early as the turn-one Draw Phase.
        if (Card.IsCode(CardId.RadiantTyphoonVision) && Duel.Player == 0 &&
            Duel.Turn == 1 && Duel.Phase == DuelPhase.Draw)
        {
            return AcceptRadiantQuickPlayActivation();
        }

        if (ShouldPrioritizeMstAgainstBackrow())
        {
            return AcceptRadiantQuickPlayActivation();
        }

        bool hasPayoff = HasQuickPlayActivationPayoff();
        if (_enemyDrollResolved && !hasPayoff)
        {
            return false;
        }

        if (IsMainPhase() && Duel.CurrentChain.Count == 0 && CanSummonSeaSpiritNow())
        {
            return false;
        }

        if (IsMainPhase() && Duel.Player == 0)
        {
            return AcceptRadiantQuickPlayActivation();
        }
        if (hasPayoff && Duel.CurrentChain.Count > 0)
        {
            return AcceptRadiantQuickPlayActivation();
        }
        return false;
    }

    private bool RadiantQuickPlayMandateChainActivate()
    {
        if (Card.Location != CardLocation.Grave &&
            (!HasUnusedRadiantQuickPlayEffect(Card.Id) ||
             ShouldDelayDuplicateRadiantQuickPlay()))
        {
            return false;
        }

        if (!ShouldActivateRadiantQuickPlayForMandate())
        {
            return false;
        }

        if (IsTwoCardDropletChainComplete())
        {
            return false;
        }

        if (Card.IsCode(CardId.RadiantTyphoonVision) && !CanActivateVisionInCurrentTurn())
        {
            return false;
        }

        return CanActivateAscendanceForMandateChain() &&
            AcceptRadiantQuickPlayActivation();
    }

    private bool AcceptRadiantQuickPlayActivation()
    {
        _activatedRadiantCardsThisTurn.Add(Card.Id);
        return true;
    }

    private bool HasUnusedRadiantQuickPlayEffect(int cardId) =>
        !_quickPlay.Used(cardId, 2) || !_quickPlay.Used(cardId, 3);

    private bool HasSameRadiantQuickPlayInCurrentChain(int cardId)
    {
        return Duel.CurrentChain.Any(c => c != null && c.Controller == 0 &&
            c.IsCode(cardId));
    }

    private bool ShouldDelayDuplicateRadiantQuickPlay()
    {
        if (Card == null || Card.Location == CardLocation.Grave || Duel.Player != 0 ||
            Duel.CurrentChain.Count == 0 || HasLiveOpponentChain() ||
            !IsRadiantQuickPlay(Card))
        {
            return false;
        }

        return HasSameRadiantQuickPlayInCurrentChain(Card.Id) &&
            !IsRadiantExpansionComplete();
    }

    private bool ShouldDelayRadiantMstSearchUntilExpansion()
    {
        if (Card == null || Card.Location == CardLocation.Grave || Duel.Player != 0 ||
            HasLiveOpponentChain() || IsRadiantExpansionComplete() ||
            Enemy.GetSpellCount() > 0)
        {
            return false;
        }
        return _quickPlay.Used(Card.Id, 2) && !_quickPlay.Used(Card.Id, 3);
    }

    private bool HasQuickPlayActivationPayoff()
    {
        return Bot.Hand.Any(c => c.IsCode(CardId.RadiantTyphoonKrosea,
                CardId.RadiantTyphoonVaruroonTheVibrantVortex,
                CardId.RadiantTyphoonFonixTheGreatFlame)) ||
            Bot.GetMonsters().Any(c => c.IsCode(CardId.RadiantTyphoonMeghala,
                CardId.RadiantTyphoonVaruroonTheMarineEidolon,
                CardId.RadiantTyphoonFonixTheGreatFlame));
    }

    private bool ShouldPrioritizeMstAgainstBackrow()
    {
        return Duel.Player == 0 && Duel.Turn > 1 && Enemy.GetSpellCount() > 0 && !_enemyDrollResolved;
    }
}
