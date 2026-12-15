namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    private bool RaggedRecordsOfRitesActivate()
    {
        if (ShouldWaitForGallantThief() || DefaultCheckWhetherCardIsNegated(Card))
            return false;

        if (Card.Location == CardLocation.Grave)
        {
            // Effect 2 only returns this card to the hand. It does not
            // search the Deck, so the availability of a monster for effect
            // 1 must not suppress this delayed Graveyard trigger.
            // Facedown monsters do not expose a non-Ritual type and must
            // not suppress this Graveyard recovery trigger.
            return !Bot.GetMonsters().Any(c => c != null && c.IsFaceup() &&
                !c.HasType(CardType.Ritual));
        }

        return HasRitualMonsterSearchTarget() &&
            (Card.Location == CardLocation.Hand ||
             Card.Location == CardLocation.SpellZone);
    }

    private bool MindShuffleActivate()
    {
        if (ShouldWaitForGallantThief() || DefaultCheckWhetherCardIsNegated(Card) ||
            Card.Location != CardLocation.SpellZone)
            return false;

        if (IsDescription(CardId.MindShuffle, 0))
            return HasRitualMonsterSearchTarget();

        if (IsDescription(CardId.MindShuffle, 1))
            return HasLatestOpponentChain() && CanUseMindShuffleSummon() &&
                HasMindShuffleBreakthroughReason();

        if (HasLatestOpponentChain() &&
            CanUseMindShuffleSummon() && HasMindShuffleBreakthroughReason())
            return true;
        return HasRitualMonsterSearchTarget();
    }

    private bool CrimsonCallActivate()
    {
        if (ShouldWaitForGallantThief() || DefaultCheckWhetherCardIsNegated(Card))
            return false;

        if (Card.Location == CardLocation.Grave)
        {
            return Duel.Phase >= DuelPhase.BattleStart &&
                Bot.HasInMonstersZone(CardId.RedDragonArchfiend);
        }

        // The hand and Spell/Trap Zone effects do not need an additional
        // local target/availability check. The server has already supplied
        // the legal activation candidate.
        return Card.Location == CardLocation.Hand ||
            Card.Location == CardLocation.SpellZone;
    }

    private bool LightAndDarknessRitualGraveActivate()
    {
        return Card != null && Card.Location == CardLocation.Grave &&
            LightAndDarknessRitualActivate();
    }

    private bool LightAndDarknessRitualActivate()
    {
        if (ShouldWaitForGallantThief())
            return false;

        if (Card.Location == CardLocation.Grave)
        {
            // The server only includes this card when the Graveyard
            // recovery effect has a legal resolution. Do not rebuild its
            // return-card filter from the partial client-side Graveyard
            // state: that used to reject a legal recovery effect and let
            // Celtic Mystic's Ritual special-summon effect win first.
            return true;
        }

        if (DefaultCheckWhetherCardIsNegated(Card))
            return false;

        if (Card.Location != CardLocation.Hand && Card.Location != CardLocation.SpellZone)
            return false;

        // On the first turn, perform at most one actual Ritual Summon.
        // The restriction is deliberately applied only to the Ritual
        // Summon route; the Graveyard recovery effect above remains
        // available because it does not perform a Ritual Summon.
        if (Duel.Turn == 1 && _ritualSummonCountThisTurn >= 1)
            return false;

        // The server has already supplied this card as a legal activation
        // candidate, including the Ritual Monster and material checks.
        // Do not re-simulate those checks from the partial client state:
        // Graveyard substitution effects (especially Griffoh and the
        // one-card Kuriboh route) can make the local material estimate
        // disagree with the server and incorrectly let Celtic Mystic win.
        return true;
    }
}
