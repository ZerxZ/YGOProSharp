namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private bool MysticalSpaceTyphoonActivate()
    {
        if (IsTwoCardDropletChainComplete())
        {
            return false;
        }

        if (Duel.CurrentChain.Any(c => c.Controller == 0 && c.IsCode(CardId.MysticalSpaceTyphoon)))
        {
            return false;
        }

        // Do not add a redundant MST when the current chain already has an
        // effective negation for the latest opponent chain link.
        if (HasEffectiveOwnNegationForCurrentChain())
        {
            return false;
        }

        // With a face-up Mandate, first put another Radiant quick-play into
        // the chain. MST then destroys that same quick-play so Mandate can
        // negate the opponent's relevant face-up field card in this chain.
        if (ShouldActivateRadiantQuickPlayForMandate())
        {
            return false;
        }

        ClientCard target = GetMysticalSpaceTyphoonTarget();
        if (target == null)
        {
            return false;
        }
        _mysticalSpaceTyphoonTarget = target;
        _activatedRadiantCardsThisTurn.Add(Card.Id);
        return true;
    }

    private ClientCard GetMysticalSpaceTyphoonTarget()
    {
        if (_mysticalSpaceTyphoonTarget != null && _mysticalSpaceTyphoonTarget.IsOnField())
        {
            return _mysticalSpaceTyphoonTarget;
        }

        if (Duel.Player == 0 && Enemy.GetSpellCount() == 0)
        {
            ClientCard ownAscendance = GetOwnChainRadiantQuickPlay();
            if (ownAscendance != null && ownAscendance.IsCode(CardId.RadiantTyphoonAscendance))
            {
                return ownAscendance;
            }
        }

        bool hasMandate = HasFaceupMandate();
        if (!hasMandate)
        {
            return GetMysticalSpaceTyphoonTargetWithoutMandate();
        }

        ClientCard activatedRadiant = GetOwnChainRadiantQuickPlay();
        if (activatedRadiant != null && CanBuildMandateChainLine())
        {
            return activatedRadiant;
        }

        ClientCard opponentChainTarget = GetBestOpponentMandateChainTarget();
        if (opponentChainTarget != null &&
            (opponentChainTarget.IsSpell() || opponentChainTarget.IsTrap()))
        {
            return opponentChainTarget;
        }

        // If no Radiant quick-play is available, follow the opponent's chain
        // by destroying an opposing spell/trap. The Mandate effect, when
        // legal, will still target the relevant opponent field card above.
        ClientCard enemyTarget = GetBestMandateMstTarget();
        if (enemyTarget != null)
        {
            return enemyTarget;
        }

        ClientCard ownMandate = GetFaceupMandate();
        if (ownMandate != null && ShouldUseMstToTriggerMandateAgainstOpponentMonster())
        {
            return ownMandate;
        }

        if (activatedRadiant != null && CanUseMysticalSpaceTyphoonOnOwnCard())
        {
            return activatedRadiant;
        }

        if (ownMandate != null && ShouldUseMstToTriggerMeghala())
        {
            return ownMandate;
        }

        return null;
    }

    private ClientCard GetMysticalSpaceTyphoonTargetWithoutMandate()
    {
        List<ClientCard> enemySpells = Enemy.GetSpells();
        ClientCard facedown = enemySpells.FirstOrDefault(c => c.IsFacedown());
        if (facedown != null)
        {
            return facedown;
        }

        ClientCard field = enemySpells.FirstOrDefault(c => c.IsFaceup() && c.HasType(CardType.Field));
        if (field != null)
        {
            return field;
        }

        ClientCard continuousTrap = enemySpells.FirstOrDefault(c => c.IsFaceup() &&
            c.IsTrap() && c.HasType(CardType.Continuous));
        if (continuousTrap != null)
        {
            return continuousTrap;
        }

        ClientCard continuousSpell = enemySpells.FirstOrDefault(c => c.IsFaceup() &&
            c.IsSpell() && c.HasType(CardType.Continuous));
        if (continuousSpell != null)
        {
            return continuousSpell;
        }

        return null;
    }

    private ClientCard GetBestMandateMstTarget()
    {
        ClientCard activeOpponentCard = GetBestOpponentMandateChainTarget();
        if (activeOpponentCard != null &&
            (activeOpponentCard.IsSpell() || activeOpponentCard.IsTrap()))
        {
            return activeOpponentCard;
        }

        ClientCard facedown = Enemy.GetSpells().FirstOrDefault(c => c.IsFacedown());
        if (facedown != null)
        {
            return facedown;
        }

        return Enemy.GetSpells().FirstOrDefault(c => c.IsFaceup() &&
            (c.HasType(CardType.Field) || c.HasType(CardType.Continuous))) ??
            Enemy.GetSpells().FirstOrDefault(c => c.IsFaceup());
    }

    private bool HasMysticalSpaceTyphoonPayoff()
    {
        return Bot.HasInMonstersZone(CardId.RadiantTyphoonMeghala) ||
            Bot.HasInMonstersZone(CardId.RadiantTyphoonVaruroonTheMarineEidolon) ||
            Bot.HasInMonstersZone(CardId.RadiantTyphoonFonixTheGreatFlame) ||
            Bot.Graveyard.Any(c => c.IsCode(CardId.RadiantTyphoonVaruroonTheVibrantVortex, CardId.RadiantTyphoonFonixTheGreatFlame));
    }

    private bool CanUseMysticalSpaceTyphoonOnOwnCard()
    {
        if (CanBuildMandateChainLine())
        {
            return true;
        }

        if (!IsRadiantExpansionComplete())
        {
            return false;
        }

        return HasMysticalSpaceTyphoonPayoff() || IsRespondingToEnemyTrap();
    }

    private bool IsRadiantExpansionComplete()
    {
        if (Duel.Player != 0)
        {
            return Bot.GetMonsters().Any(IsRadiantMonster) && !HasPendingRadiantExpansion();
        }

        if (Duel.Phase == DuelPhase.Main2)
        {
            return !HasPendingRadiantExpansion();
        }

        bool hasMarineEidolon = _seaSpiritSummoned || Bot.GetMonsters().Any(c =>
            c.IsCode(CardId.RadiantTyphoonVaruroonTheMarineEidolon));
        return hasMarineEidolon && !HasPendingRadiantExpansion() &&
            !Bot.Hand.Any(c => c.IsCode(CardId.RadiantTyphoonMeghala,
                CardId.RadiantTyphoonSwen,
                CardId.RadiantTyphoonDachs,
                CardId.RadiantTyphoonKrosea));
    }

    private bool IsPostExpansionNormalSummonWindow()
    {
        bool hasMarineEidolon = _seaSpiritSummoned || Bot.GetMonsters().Any(c =>
            c.IsCode(CardId.RadiantTyphoonVaruroonTheMarineEidolon) && c.IsFaceup());
        return Duel.Player == 0 && IsMainPhase() && hasMarineEidolon &&
            Bot.GetMonsterCount() < 5 && !HasPendingRadiantExpansion();
    }

    private bool HasPendingRadiantExpansion()
    {
        return Bot.GetMonsters().Any(c => IsRadiantMonster(c) && ShouldWaitForRadiantTrigger(c));
    }

    private bool IsRespondingToEnemyTrap()
    {
        return Duel.CurrentChainInfo.Any(c => c.ActivatePlayer == 1 &&
            (c.ActivateType & (int)CardType.Trap) != 0);
    }

    private bool HasFaceupMandate()
    {
        return GetFaceupMandate() != null;
    }

    private bool HasEstablishedMandate()
    {
        return Bot.GetSpells().Any(c => c.IsCode(CardId.RadiantTyphoonMandate) &&
            c.IsFaceup());
    }

    private ClientCard GetFaceupMandate()
    {
        return Bot.GetSpells().FirstOrDefault(c => c.IsCode(CardId.RadiantTyphoonMandate) &&
            c.IsFaceup() && !c.IsDisabled());
    }

    private bool ShouldUseMstToTriggerMeghala()
    {
        if (Card == null || !Card.IsCode(CardId.MysticalSpaceTyphoon) ||
            Card.Location != CardLocation.Hand || Duel.Player != 0 || !IsMainPhase() ||
            Duel.CurrentChain.Count != 0 || Enemy.GetSpellCount() != 0)
        {
            return false;
        }

        if (!Bot.GetMonsters().Any(c => c.IsCode(CardId.RadiantTyphoonMeghala) &&
            c.IsFaceup() && !c.IsDisabled() &&
            !_usedMeghalaDeckSummon))
        {
            return false;
        }

        return !HasOtherSuitableActivationEffect();
    }

    private bool ShouldUseMstToTriggerMandateAgainstOpponentMonster()
    {
        if (Card == null || !Card.IsCode(CardId.MysticalSpaceTyphoon) ||
            Duel.Player != 1 || Card.Location != CardLocation.SpellZone ||
            !Card.IsFacedown() || !HasMstResourceForMandateMonsterLine() ||
            !HasFaceupMandate() || Duel.CurrentChain.Count == 0 ||
            Enemy.GetSpellCount() != 0 || _radiantQuickPlayOfferedInCurrentChainSelection ||
            Duel.CurrentChain.Any(c => c.Controller == 0 && IsRadiantQuickPlay(c)))
        {
            return false;
        }

        ClientCard opponentSource = GetLatestOpponentFieldCardForChain();
        return opponentSource != null && opponentSource.IsMonster() &&
            !opponentSource.IsDisabled();
    }

    private bool HasMstResourceForMandateMonsterLine()
    {
        int mstCount = GetFaceDownMysticalSpaceTyphoonCount();
        if (mstCount == 0)
        {
            return false;
        }

        // Keep the existing last-copy line. When several MST are set and
        // no other Radiant Quick-Play is available, spend only one MST and
        // preserve the remaining copies for later back-row interaction.
        return mstCount == 1 || !HasFaceDownRadiantQuickPlayBesidesMst();
    }

    private bool HasFaceDownRadiantQuickPlayBesidesMst()
    {
        return Bot.GetSpells().Any(c => c != null && c.IsFacedown() &&
            IsRadiantQuickPlay(c));
    }

    private bool HasOtherSuitableActivationEffect()
    {
        if (Duel.MainPhase == null)
        {
            return false;
        }

        return Duel.MainPhase.ActivableCards.Any(c => c != null &&
            !c.IsCode(CardId.MysticalSpaceTyphoon, CardId.RadiantTyphoonMandate,
                CardId.RadiantTyphoonMeghala) && !AreSameVisibleCard(c, Card));
    }
}
