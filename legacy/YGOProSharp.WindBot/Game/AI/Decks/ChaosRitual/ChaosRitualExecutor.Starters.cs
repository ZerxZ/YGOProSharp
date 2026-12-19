namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    private bool GriffohActivate()
    {
        if (ShouldWaitForGallantThief() || Card.Location != CardLocation.Hand ||
            DefaultCheckWhetherCardIsNegated(Card))
            return false;

        return !ShouldDelayForHigherPriorityHandStarter(CardId.Griffoh) &&
            (CanSetGriffohSupportCard() || CanReceiveDamage());
    }

    private bool BlackChaosHandActivate()
    {
        if (ShouldWaitForGallantThief() || Card.Location != CardLocation.Hand ||
            DefaultCheckWhetherCardIsNegated(Card))
            return false;

        // This hand effect can only place the continuous Trap Mind
        // Shuffle. A copy already on our field means the support is
        // established, but a copy in our hand does not: it cannot be
        // activated immediately this turn and must not block this effect.
        if (HasMindShuffleOnField())
            return false;

        bool accept = !ShouldSummonCelticMysticFirst() &&
            !ShouldDelayForHigherPriorityHandStarter(CardId.BlackChaos) &&
            CanSearchBlackChaosSupportCard();
        if (accept)
            _pendingBlackChaosSupportSearch = true;
        return accept;
    }

    private bool BlackSkullDragonFieldActivate()
    {
        return !ShouldWaitForGallantThief() &&
            Card.Location == CardLocation.MonsterZone &&
            !DefaultCheckWhetherCardIsNegated(Card);
    }

    private bool BlackSkullDragonHandActivate()
    {
        if (ShouldWaitForGallantThief() || Card.Location != CardLocation.Hand ||
            DefaultCheckWhetherCardIsNegated(Card))
            return false;

        // Do not discard Light and Darkness Ritual for this summon while
        // the same Ritual Spell is already a legal immediate action.
        return !HasHigherPriorityLightAndDarknessRitualCandidate() &&
            CanUseBlackSkullDragonHandSpecialSummon();
    }

    private bool BlackChaosFieldActivate()
    {
        if (ShouldWaitForGallantThief() || Card.Location != CardLocation.MonsterZone ||
            DefaultCheckWhetherCardIsNegated(Card))
            return false;

        return Duel.Phase < DuelPhase.End && Enemy.GetSpellCount() +
            Enemy.GetMonsterCount() >= 2;
    }

    private bool BlackChaosSpecialSummon()
    {
        // The server already supplies only legal candidates for this
        // special-summon procedure. This callback only delays it while the
        // accepted Gallant Thief normal summon is still pending, or while
        // Celtic Mystic is a legal normal-summon candidate. GameAI checks
        // SpecialSummon before Summon, so this local guard is required to
        // make Celtic Mystic's requested normal-summon priority real.
        if (HasHigherPriorityLightAndDarknessRitualCandidate())
            return false;

        bool accept = !ShouldWaitForGallantThief() &&
            !ShouldSummonCelticMysticFirst() &&
            (Card.Location != CardLocation.Hand ||
                !ShouldDelayForHigherPriorityHandStarter(CardId.BlackChaos));
        if (accept)
            _selectingBlackChaosSpecialSummonReturn = true;
        return accept;
    }

    private bool CelticMysticSummon()
    {
        return !ShouldWaitForGallantThief() &&
            !DefaultCheckWhetherCardIsNegated(Card) &&
            (Bot.Hand.Any(c => c != null && c != Card &&
                 IsRitualRelatedCard(c)) ||
             Bot.Hand.Any(IsRitualMonster));
    }

    private bool BlackLusterSoldierActivate()
    {
        if (ShouldWaitForGallantThief() || Card.Location != CardLocation.MonsterZone ||
            DefaultCheckWhetherCardIsNegated(Card))
            return false;

        // Offset 0 is the summon-success facedown banish and needs an
        // opponent field card. Offset 1 is the post-battle ATK/extra-attack
        // effect and must not be rejected merely because no field target
        // remains after the destroyed monster has left the field.
        if (IsDescription(CardId.BlackLusterSoldierSoldierOfLightAndDarkness, 0))
        {
            return HasFreshOpponentTarget(
                Enemy.GetMonsters().Concat(Enemy.GetSpells()));
        }

        if (IsDescription(CardId.BlackLusterSoldierSoldierOfLightAndDarkness, 1))
            return true;

        if (ActivateDescription == -1)
        {
            if (Duel.Phase >= DuelPhase.BattleStart && Duel.Phase < DuelPhase.Main2)
                return true;
            return HasFreshOpponentTarget(
                Enemy.GetMonsters().Concat(Enemy.GetSpells()));
        }

        return false;
    }

    private bool CanActivateCelticMystic()
    {
        if (ShouldWaitForGallantThief() || Card.Location != CardLocation.MonsterZone ||
            DefaultCheckWhetherCardIsNegated(Card))
            return false;

        return true;
    }

    private bool CelticMysticSearchActivate()
    {
        if (!CanActivateCelticMystic())
            return false;

        // aux.Stringid uses zero-based offsets: the draw-three effect is
        // offset 0 and the Ritual Monster effect is offset 1.
        if (IsDescription(CardId.CelticMystic, 0))
            return Bot.Hand.Any(IsRitualRelatedCard);

        if (IsDescription(CardId.CelticMystic, 1))
            return false;

        // A generic description is accepted here only while the successful
        // normal-summon trigger is still pending. It must not make the
        // later ignition effect inherit the draw-three condition.
        return ActivateDescription == -1 &&
            _celticMysticDrawTriggerPending &&
            Bot.Hand.Any(IsRitualRelatedCard);
    }

    private bool CelticMysticRitualSpecialSummonActivate()
    {
        if (!CanActivateCelticMystic())
            return false;

        // The draw-three effect above is a summon-success trigger and must
        // not be delayed by a stale SpecialSummonableCards snapshot. Only
        // the separate Ritual special-summon effect keeps this strategic
        // priority behind an already legal Black Chaos summon.
        if (Duel.CurrentChain.Count == 0 &&
            Duel.MainPhase.SpecialSummonableCards.Any(c => c != null &&
                c.IsCode(CardId.BlackChaos)))
            return false;

        // Keep Celtic Mystic's Ritual special summon behind a legal
        // hand/field Light and Darkness Ritual activation as well. The
        // same priority is used by Black Chaos; otherwise Celtic Mystic
        // could release itself immediately after the Ritual was placed.
        if (HasHigherPriorityLightAndDarknessRitualCandidate())
            return false;

        // If the server has already offered the Graveyard recovery effect
        // of Light and Darkness Ritual, let that effect resolve before
        // releasing Celtic Mystic to Ritual Summon. The explicit guard
        // keeps this priority correct even if the server's candidate
        // enumeration order changes.
        if (Duel.CurrentChain.Count == 0 &&
            Duel.MainPhase.ActivableCards.Any(c => c != null &&
                c.IsCode(CardId.LightAndDarknessRitual) &&
                c.Location == CardLocation.Grave))
            return false;

        if (IsDescription(CardId.CelticMystic, 0))
            return false;

        if (IsDescription(CardId.CelticMystic, 1))
        {
            return Bot.Hand.Any(IsRitualMonster);
        }

        // A generic description can reach this executor only after the
        // summon-success trigger context has ended. This prevents the two
        // effects from accepting the same unknown-description candidate.
        return ActivateDescription == -1 &&
            !_celticMysticDrawTriggerPending &&
            Bot.Hand.Any(IsRitualMonster);
    }

    private bool EcclesiaActivate()
    {
        if (ShouldWaitForGallantThief() || DefaultCheckWhetherCardIsNegated(Card))
            return false;

        if (Card.Location == CardLocation.MonsterZone)
        {
            if (ShouldSuppressWhiteDragonRouteAfterMaxxC())
                return false;

            // The server already supplies the legal hand/deck targets for
            // White Dragon's Fallen. The strategic restriction is only
            // that no copy is currently on our field.
            return !Bot.HasInMonstersZone(CardId.FallenOfTheWhiteDragon);
        }

        if (Card.Location == CardLocation.Grave)
        {
            // The script records whether a Fusion Monster was sent to our
            // Graveyard this turn. That monster does not need to remain
            // there at the End Phase; the server candidate already proves
            // that the event condition was met.
            return Duel.Phase == DuelPhase.End;
        }

        return false;
    }

    private bool SkullArchfiendOfChaosActivate()
    {
        if (ShouldWaitForGallantThief() || DefaultCheckWhetherCardIsNegated(Card))
            return false;

        // The deck deliberately does not use the hand version of the
        // recycle/special-summon effect. Only accept that route from the
        // Graveyard, and only when at least four post-filter candidates
        // remain. The Graveyard search effect remains a separate legal
        // route when its ritual-spell condition is met.
        if (Card.Location == CardLocation.Hand)
            return false;

        if (Card.Location == CardLocation.Grave)
        {
            // Effect 2 is the separate Ritual Monster search after this
            // card is sent to the Graveyard. The server already offers
            // this activation only when its send/search requirements are
            // legal, so accept it without applying effect 1's timing
            // restriction. Trigger prompts with description 0/221 are
            // normalized to -1 by GameBehavior; for this card that
            // generic trigger prompt is the Graveyard search effect.
            if (IsDescription(CardId.SkullArchfiendOfChaos, 1) ||
                ActivateDescription == -1)
                return true;

            // Do not treat an unexpected description as effect 1. Its
            // three-card subgroup selection has strict script constraints
            // and must only be entered for the explicit offset 0 prompt.
            if (!IsDescription(CardId.SkullArchfiendOfChaos, 0))
                return false;

            // Effect 1 is the explicitly described return-and-special-
            // summon effect. Its timing and inability to chain are already
            // enforced by the server's legal candidate list. Keep only the
            // local guard that prevents it from returning to the field
            // before Light and Darkness Ritual's return has resolved.
            if (IsSkullArchfiendReturnPending(Card))
                return false;

            List<ClientCard> recycleCandidates = GetRitualRecycleCandidates();
            return recycleCandidates.Count >= 4 &&
                recycleCandidates.Any(IsRitualRelatedCard);
        }

        return false;
    }

    private bool MagicianOfDarkChaosActivate()
    {
        if (ShouldWaitForGallantThief() || Card.Location != CardLocation.MonsterZone ||
            DefaultCheckWhetherCardIsNegated(Card))
            return false;

        // The facedown-banish effect is independent of the Graveyard
        // recovery effect. Its server-provided description is offset 1.
        if (IsDescription(CardId.MagicianOfDarkChaosBlackChaos, 1))
        {
            return HasFreshOpponentTarget(
                Enemy.GetMonsters().Concat(Enemy.GetSpells()));
        }

        // The summon-success recovery effect is offset 0 and may also be
        // exposed as a generic optional trigger. Any other explicit
        // description must not inherit its Graveyard-spell condition.
        if (IsDescription(CardId.MagicianOfDarkChaosBlackChaos, 0) ||
            ActivateDescription == -1)
            return Bot.Graveyard.Any(c => c.IsSpell());

        return false;
    }
}
