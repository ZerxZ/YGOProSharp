namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private bool HasSmallPumpkingOnField()
    {
        return Bot.HasInMonstersZone(CardId.PumpkingTheKingOfGraveGhosts, faceUp: true);
    }

    private bool IsFriendlyChainInProgress()
    {
        return Duel.CurrentChain.Count > 0 && Duel.LastChainPlayer == 0;
    }

    private bool HasChangshiOnField()
    {
        return Bot.HasInMonstersZone(CardId.ChangshiTheSpiridao, faceUp: true);
    }

    private bool HasSamuelOnField()
    {
        return Bot.HasInMonstersZone(CardId.OfficiatorOfDoomSamuel, faceUp: true);
    }

    private bool HasGreatPumpkingOnField()
    {
        return Bot.HasInMonstersZone(CardId.PumpkingTheGreatGhostKing, faceUp: true);
    }

    private bool HasSettableCallForPumpking()
    {
        return Bot.HasInDeck(CardId.CallOfTheHaunted)
            || Bot.Graveyard.Any(c => c != null
                && c.IsCode(CardId.CallOfTheHaunted));
    }

    private bool HasPumpkingDeckSummonTargetInDeck()
    {
        return Bot.HasInDeck(
            CardId.Hublot,
            CardId.GreatMammothOfTheNetherworld,
            CardId.ChangshiTheSpiridao,
            CardId.StareOfTheSnakeHair,
            CardId.OfficiatingReverie,
            CardId.ArmyOfTheHaunted,
            CardId.VampireGrace
        );
    }

    private bool CanUsePumpkingHandEffectNow()
    {
        return Duel.Player == 0
            && HasPumpkingInHand()
            && !pumpkingHandEffectAttempted
            && HasSettableCallForPumpking()
            && HasPumpkingDeckSummonTargetInDeck()
            && HasOpenSpellZone()
            && GetOpenMainMonsterZoneCount() >= 2;
    }

    private bool CanRecoverPumpkingFromHublotNow()
    {

        return Duel.Player == 0
            && !HasPumpkingInHand()
            && !pumpkingHandEffectAttempted
            && HasSettableCallForPumpking()
            && HasPumpkingDeckSummonTargetInDeck()
            && HasOpenSpellZone()
            && GetOpenMainMonsterZoneCount() >= 2;
    }

    private bool HasImmediatePumpkingActionPending()
    {
        if (CanUsePumpkingHandEffectNow())
            return true;

        bool unusedSetCallAvailable = callSetByPumpking
            && Bot.GetSpells().Any(c => c != null
                && c.IsCode(CardId.CallOfTheHaunted)
                && c.IsFacedown());
        if (unusedSetCallAvailable
            && HasPumpkingInGrave()
            && !pumpkingSummonEffectAttempted
            && GetOpenMainMonsterZoneCount() >= 2
            && HasPumpkingDeckSummonTargetInDeck())
        {
            return true;
        }

        if (HasSmallPumpkingOnField()
            && !HasChangshiOnField()
            && !pumpkingSummonEffectAttempted
            && HasOpenMainMonsterZone()
            && HasPumpkingDeckSummonTargetInDeck())
        {
            return true;
        }
        if (HasChangshiOnField() && !changshiMillAttempted)
            return true;
        return false;
    }

    private bool CanTakeProductivePumpkingMainDeckStepNow()
    {
        if (Duel.Player != 0)
            return false;

        if (summonCount > 0
            && HasOpenMainMonsterZone()
            && HasHublotInHand())
        {
            return true;
        }

        return HasImmediatePumpkingActionPending();
    }

    private bool CanTakeProductivePumpkingActionNow()
    {
        return CanTakeProductivePumpkingMainDeckStepNow()
            || CanTakeProductivePumpkingExtraDeckStep();
    }

    private bool HasSafeGreatPumpkingBounceTarget()
    {
        if (!HasGreatPumpkingOnField())
            return false;

        if (GetEnemyFieldPriority().Count > 0)
            return true;

        return GetGreatPumpkingOwnUtilityBounceTarget(
            Bot.GetMonsters().Concat(Bot.GetSpells())) != null;
    }

    private ClientCard GetGreatPumpkingOwnUtilityBounceTarget(
        IEnumerable<ClientCard> source)
    {
        if (source == null)
            return null;

        ClientCard ash = source.FirstOrDefault(c => c != null
            && c.Controller == 0
            && c.Location == CardLocation.MonsterZone
            && c.IsFaceup()
            && c.IsCode(CardId.AshBlossom));
        if (ash != null)
            return ash;

        ClientCard gravityController = source.FirstOrDefault(c => c != null
            && c.Controller == 0
            && c.Location == CardLocation.MonsterZone
            && c.IsFaceup()
            && c.IsCode(CardId.GravityController));
        if (gravityController != null)
            return gravityController;

        List<ClientCard> faceupCalls = source.Where(c => c != null
                && c.Controller == 0
                && c.Location == CardLocation.SpellZone
                && c.IsFaceup()
                && c.IsCode(CardId.CallOfTheHaunted))
            .ToList();
        if (faceupCalls.Count >= 2)
        {

            return faceupCalls.FirstOrDefault(c => GetCallLinkedMonster(c) == null);
        }

        return null;
    }

    private bool HasFaceupCall()
    {
        return Bot.HasInSpellZone(CardId.CallOfTheHaunted, notDisabled: true, faceUp: true);
    }

    private bool HasAnyCall()
    {
        return Bot.HasInHand(CardId.CallOfTheHaunted)
            || Bot.HasInSpellZone(CardId.CallOfTheHaunted)
            || Bot.HasInGraveyard(CardId.CallOfTheHaunted);
    }

    private bool HasFaceupFieldSpell()
    {
        return Bot.SpellZone[5] != null && Bot.SpellZone[5].IsFaceup();
    }

    private bool HasOpenMainMonsterZone()
    {
        return Bot.MonsterZone.Take(5).Any(c => c == null);
    }

    private int GetOpenMainMonsterZoneCount()
    {
        return Bot.MonsterZone.Take(5).Count(c => c == null);
    }

    private bool HasOpenSpellZone()
    {
        return Bot.GetSpellCountWithoutField() < 5;
    }

    private bool IsZombie(ClientCard card)
    {
        return card != null && card.IsMonster() && card.HasRace(CardRace.Zombie);
    }

    private bool IsLevel6Zombie(ClientCard card)
    {
        return IsZombie(card)
            && card.Level == 6
            && !card.HasType(CardType.Xyz | CardType.Link);
    }

    private bool IsKnownRank6ZombieXyz(ClientCard card)
    {

        return card != null
            && card.IsFaceup()
            && IsZombie(card)
            && card.HasType(CardType.Xyz)
            && card.IsCode(
                CardId.OfficiatorOfDoomSamuel,
                CardId.PumpkingTheGreatGhostKing,
                CardId.DhampirVampireSheridan,
                CardId.WollowFounderOfTheDrudgeDragons);
    }

    private List<ClientCard> GetUndyingOverlayBases()
    {
        return Bot.GetMonsters()
            .Where(c => IsKnownRank6ZombieXyz(c)
                && c.Overlays != null
                && c.Overlays.Count >= 1)
            .ToList();
    }

    private bool CanMammothDestroyTarget(ClientCard card)
    {
        if (!IsLiveEnemyFieldCard(card) || card.IsShouldNotBeTarget())
            return false;

        if (card.Location == CardLocation.MonsterZone)
        {
            return card.IsFaceup()
                && !card.IsMonsterInvincible();
        }

        return card.Location == CardLocation.SpellZone;
    }

    private bool CanUseEarthMonsterEffects()
    {
        return !dominusImpulseHandLock;
    }

    private bool CanUseWindMonsterEffects()
    {
        return !dominusImpulseHandLock;
    }

    private bool CanUseLightMonsterEffects()
    {
        return !dominusImpulseHandLock;
    }

    private bool IsCardEffectNegated(ClientCard card = null)
    {
        return DefaultCheckWhetherCardIsNegated(card ?? Card);
    }

    private bool IsOpponentChainWorthNegating(ClientCard card)
    {
        if (card == null || card.Controller != 1 || card.IsDisabled())
            return false;
        if (currentNegateCardList.Contains(card))
            return false;

        return true;
    }

    private bool HasPumpkingInHand()
    {
        return Bot.HasInHand(CardId.PumpkingTheKingOfGraveGhosts);
    }

    private bool HasPumpkingInGrave()
    {
        return Bot.HasInGraveyard(CardId.PumpkingTheKingOfGraveGhosts);
    }

    private bool HasPumpkingAccessible()
    {
        return HasPumpkingInHand() || HasPumpkingInGrave()
            || Bot.HasInMonstersZone(CardId.PumpkingTheKingOfGraveGhosts, faceUp: true);
    }

    private bool HasHublotOnField()
    {
        return Bot.GetMonsters().Any(c => IsHublot(c) && c.IsFaceup());
    }

    private bool HasHublotInHand()
    {

        return Bot.Hand.Any(IsHublot);
    }

    private int GetEctoplasmicSearchTargetId()
    {

        if (!HasHublotInHand())
        {
            if (Bot.HasInDeck(CardId.Hublot))
                return CardId.Hublot;

            if (!HasPumpkingInHand()
                && Bot.HasInDeck(CardId.PumpkingTheKingOfGraveGhosts))
            {
                return CardId.PumpkingTheKingOfGraveGhosts;
            }

            return 0;
        }

        if (!HasPumpkingInHand()
            && Bot.HasInDeck(CardId.PumpkingTheKingOfGraveGhosts))
        {
            return CardId.PumpkingTheKingOfGraveGhosts;
        }

        return 0;
    }
}
