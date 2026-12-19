namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private bool IsMainPhase()
    {
        return Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2;
    }

    private bool CanSummonFromHandAfterPurulia()
    {
        return !_enemyPuruliaResolved || !_botSummonedFromHandAfterPurulia;
    }

    private bool ShouldStopRadiantSpecialSummon(CardLocation summonLocation)
    {
        bool lockBirdActive = _enemyDrollResolved || Duel.CurrentChainInfo.Any(chain =>
            chain != null && chain.ActivatePlayer == 0 &&
            chain.IsActivateCode(CardId.DrollLockBird));
        if (lockBirdActive || (Duel.Turn > 1 && Duel.Phase < DuelPhase.Main2))
        {
            return false;
        }

        // Maxx "C" starts restricting Special Summons only after its chain
        // has resolved successfully. While it is still being chained, keep
        // the hand-triggered Special Summon responses available.
        bool enemyMaxxCActive = _enemyMaxxCResolved;
        bool enemyFuwalosActive = _enemyFuwalosResolved || Duel.CurrentChainInfo.Any(chain =>
            chain != null && chain.ActivatePlayer == 1 &&
            chain.IsActivateCode(CardId.MulcharmyFuwalos));
        bool atAdvantage = Util.GetProblematicEnemyMonster() == null &&
            (Duel.Player == 0 || Bot.GetMonsterCount() > 0);

        if (enemyMaxxCActive && atAdvantage)
        {
            return true;
        }

        return enemyFuwalosActive && (summonLocation & (CardLocation.Deck | CardLocation.Extra)) != 0;
    }

    private bool ShouldPrioritizeGallantThiefSummon()
    {
        return Bot.GetMonsterCount() == 0 && CanUseEnemyTributesForGallantThief() &&
            Bot.HasInHand(CardId.TheWorldsGreatestGallantThief) &&
            !_skipGallantThiefSummonThisTurn;
    }

    private bool ShouldPrioritizeMonsterSummonAgainstExtraDeck()
    {
        return Duel.Player == 0 && Bot.HasInHand(CardId.ForbiddenDroplet) &&
            Enemy.GetMonsters().Count(c => c != null && c.IsExtraCard()) >= 2;
    }

    private bool HasMainPhaseMonsterSummonCandidate()
    {
        return Duel.MainPhase != null &&
            (Duel.MainPhase.SummonableCards.Any(c =>
                IsMainPhaseMonsterSummonCandidate(c, false)) ||
             Duel.MainPhase.SpecialSummonableCards.Any(c =>
                IsMainPhaseMonsterSummonCandidate(c, true)));
    }

    private bool IsMainPhaseMonsterSummonCandidate(ClientCard card, bool specialSummon)
    {
        if (card == null)
        {
            return false;
        }

        if (!CanSummonFromHandAfterPurulia())
        {
            return false;
        }

        if (specialSummon)
        {
            if (Bot.GetMonsterCount() >= 5 || IsMaxxCStoppingRadiantSpecialSummon())
            {
                return false;
            }

            if (card.IsCode(CardId.RadiantTyphoonSwen) &&
                Bot.Hand.Any(c => c.IsCode(CardId.RadiantTyphoonMeghala)) &&
                IsCurrentSpecialSummonCandidate(CardId.RadiantTyphoonMeghala))
            {
                return false;
            }

            if (card.IsCode(CardId.RadiantTyphoonDachs) &&
                Bot.Hand.Any(c => c.IsCode(CardId.RadiantTyphoonSwen)) &&
                IsCurrentSpecialSummonCandidate(CardId.RadiantTyphoonSwen))
            {
                return false;
            }
        }

        if (card.IsCode(CardId.RadiantTyphoonSwen, CardId.RadiantTyphoonDachs,
            CardId.RadiantTyphoonMeghala))
        {
            return !specialSummon || IsMainPhase();
        }

        return !specialSummon && card.IsCode(CardId.TheWorldsGreatestGallantThief) &&
            ShouldPrioritizeGallantThiefSummon();
    }

    private bool IsMaxxCStoppingRadiantSpecialSummon()
    {
        return _enemyMaxxCResolved && Util.GetProblematicEnemyMonster() == null &&
            (Duel.Player == 0 || Bot.GetMonsterCount() > 0);
    }

    private bool ShouldRequireMain1MonsterSummon()
    {
        return _mustStartMain1WithMonsterSummon && Duel.Player == 0 &&
            Duel.Phase == DuelPhase.Main1 && Duel.CurrentChain.Count == 0 &&
            HasMainPhaseMonsterSummonCandidate();
    }

    private bool NeedMstStarter()
    {
        if (_enemyDrollResolved || Enemy.GetSpellCount() == 0)
        {
            return false;
        }

        // During the opponent's turn, a Mystical Space Typhoon in our
        // hand or Graveyard cannot be activated immediately. Only a
        // usable Set MST counts as an available response, and the
        // starter route itself must answer an effective opponent field
        // chain rather than begin the turn proactively.
        if (Duel.Player == 1)
        {
            return !HasFaceDownMysticalSpaceTyphoon() &&
                HasLiveOpponentFieldChain();
        }

        // During our turn, MST in hand is directly usable and a Graveyard
        // copy can be recovered by the deck's own effects, so retain the
        // broader resource check here.
        return !Bot.HasInHand(CardId.MysticalSpaceTyphoon) &&
            !Bot.HasInGraveyard(CardId.MysticalSpaceTyphoon) &&
            !HasFaceDownMysticalSpaceTyphoon();
    }

    private bool HasFaceDownMysticalSpaceTyphoon()
    {
        return Bot.GetSpells().Any(c => c != null &&
            c.IsCode(CardId.MysticalSpaceTyphoon) && c.IsFacedown() &&
            !c.IsDisabled());
    }

    private int GetFaceDownMysticalSpaceTyphoonCount()
    {
        return Bot.GetSpells().Count(c => c != null &&
            c.IsCode(CardId.MysticalSpaceTyphoon) && c.IsFacedown() &&
            !c.IsDisabled());
    }

    private bool HasLiveOpponentFieldChain()
    {
        if (!HasLiveOpponentChain())
        {
            return false;
        }

        ClientCard source = GetLatestOpponentFieldCardForChain();
        return source != null && !source.IsDisabled();
    }

    private bool ShouldDelayOpponentAscendanceMstStarter()
    {
        return Card != null && Card.IsCode(CardId.RadiantTyphoonAscendance) &&
            Duel.Player == 1 && !HasLiveOpponentFieldChain();
    }

    private bool CanSpecialSummonMeghalaFromHandNow()
    {
        if (!CanSummonFromHandAfterPurulia() || !IsMainPhase() || _usedMeghalaHandSummon ||
            Bot.GetMonsterCount() >= 5 ||
            !Bot.HasInHand(CardId.RadiantTyphoonMeghala) ||
            !IsCurrentSpecialSummonCandidate(CardId.RadiantTyphoonMeghala))
        {
            return false;
        }
        return Bot.HasInGraveyard(CardId.MysticalSpaceTyphoon) || Enemy.GetSpellCount() == 0;
    }

    private bool CanSpecialSummonSmallRadiantFromHandNow()
    {
        if (!CanSummonFromHandAfterPurulia() || !IsMainPhase() || Bot.GetMonsterCount() >= 5 ||
            (!Bot.HasInGraveyard(CardId.MysticalSpaceTyphoon) && Enemy.GetSpellCount() > 0))
        {
            return false;
        }

        return (Bot.Hand.Any(c => c.IsCode(CardId.RadiantTyphoonMeghala) && !_usedMeghalaHandSummon) &&
                IsCurrentSpecialSummonCandidate(CardId.RadiantTyphoonMeghala)) ||
            (Bot.Hand.Any(c => c.IsCode(CardId.RadiantTyphoonSwen) && !_usedSwenHandSummon) &&
                IsCurrentSpecialSummonCandidate(CardId.RadiantTyphoonSwen)) ||
            (Bot.Hand.Any(c => c.IsCode(CardId.RadiantTyphoonDachs) && !_usedDachsHandSummon) &&
                IsCurrentSpecialSummonCandidate(CardId.RadiantTyphoonDachs));
    }

    private bool HasDirectSmallRadiantSpecialSummonNow()
    {
        if (!CanSummonFromHandAfterPurulia() || !IsMainPhase() || Bot.GetMonsterCount() >= 5 ||
            ShouldStopRadiantSpecialSummon(CardLocation.Hand))
        {
            return false;
        }

        return (Bot.Hand.Any(c => c.IsCode(CardId.RadiantTyphoonMeghala) && !_usedMeghalaHandSummon) &&
                IsCurrentSpecialSummonCandidate(CardId.RadiantTyphoonMeghala)) ||
            (Bot.Hand.Any(c => c.IsCode(CardId.RadiantTyphoonSwen) && !_usedSwenHandSummon) &&
                IsCurrentSpecialSummonCandidate(CardId.RadiantTyphoonSwen)) ||
            (Bot.Hand.Any(c => c.IsCode(CardId.RadiantTyphoonDachs) && !_usedDachsHandSummon) &&
                IsCurrentSpecialSummonCandidate(CardId.RadiantTyphoonDachs));
    }
}
