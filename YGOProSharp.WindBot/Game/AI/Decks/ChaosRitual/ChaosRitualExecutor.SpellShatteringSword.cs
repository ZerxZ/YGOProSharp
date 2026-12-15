namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    private IList<ClientCard> SelectSpellShatteringSwordCard(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.Confirm)
            return SelectPreferredIds(cards, min, max, CardId.LightAndDarknessRitual);
        if (hint == HintMsg.Target || hint == HintMsg.Disable)
            return SelectSpellShatteringSwordMonsterTarget(cards, min, max);
        if (hint == HintMsg.Destroy)
            return SelectEffectTarget(cards, min, max, false, false);
        return null;
    }

    private bool SpellShatteringSwordActivate()
    {
        if (ShouldWaitForGallantThief() || DefaultCheckWhetherCardIsNegated(Card))
            return false;

        // This is a delayed trigger from the Graveyard. The activating
        // chain has already ended by the time the server asks for it, so
        // it must not be rejected by the current-chain guard used by the
        // hand/field effects.
        if (Card.Location == CardLocation.Grave ||
            Card.Location == CardLocation.Removed)
            return IsDescription(CardId.SpellShatteringSword, 3) ||
                ActivateDescription == -1;

        if (Duel.CurrentChain.Count == 0)
            return false;

        ChainInfo latest = GetLatestChainInfo();
        if (latest == null || latest.ActivatePlayer != 1)
            return false;

        // Both branches are evaluated only against the immediately
        // preceding opponent link. Older opponent links in the same chain
        // are not valid reasons to activate this card now.
        _pendingSpellShatteringSwordSpellDestroy =
            CanUseSpellShatteringSwordSpellDestroy(latest);
        _pendingSpellShatteringSwordMonsterTarget =
            GetSpellShatteringSwordMonsterTarget(latest);
        bool canClearSpells = _pendingSpellShatteringSwordSpellDestroy;
        bool canDisableMonster =
            _pendingSpellShatteringSwordMonsterTarget != null;
        return canClearSpells || canDisableMonster;
    }

    private bool CanUseSpellShatteringSwordSpellDestroy()
    {
        if (_pendingSpellShatteringSwordSpellDestroy)
            return true;

        return CanUseSpellShatteringSwordSpellDestroy(GetLatestChainInfo());
    }

    private bool CanUseSpellShatteringSwordSpellDestroy(ChainInfo chain)
    {
        if (chain == null || chain.ActivatePlayer != 1 ||
            !chain.HasLocation(CardLocation.SpellZone))
            return false;

        bool isSpell = (chain.ActivateType & (int)CardType.Spell) != 0;
        bool isContinuousOrField = (chain.ActivateType &
            (int)(CardType.Continuous | CardType.Field)) != 0;
        return isSpell && isContinuousOrField && HasFreshOpponentTarget(
            Enemy.GetSpells());
    }

    private bool CanUseSpellShatteringSwordMonsterNegate()
    {
        if (_pendingSpellShatteringSwordMonsterTarget != null &&
            _pendingSpellShatteringSwordMonsterTarget.Controller == 1 &&
            _pendingSpellShatteringSwordMonsterTarget.IsOnField() &&
            _pendingSpellShatteringSwordMonsterTarget.IsFaceup())
            return true;

        _pendingSpellShatteringSwordMonsterTarget =
            GetSpellShatteringSwordMonsterTarget(GetLatestChainInfo());
        return _pendingSpellShatteringSwordMonsterTarget != null;
    }

    private ClientCard GetSpellShatteringSwordMonsterTarget(ChainInfo chain)
    {
        if (!Bot.Hand.Concat(Bot.Graveyard).Any(c => c.IsCode(
            CardId.LightAndDarknessRitual)))
            return null;

        ClientCard source = GetChainSourceCard(chain);
        if (source == null || source.IsDisabled() ||
            !HasFreshOpponentTarget(new ClientCard[] { source }))
            return null;
        return source;
    }

    private IList<ClientCard> SelectSpellShatteringSwordMonsterTarget(
        IList<ClientCard> cards, int min, int max)
    {
        ClientCard target = FindMatchingCard(cards,
            _pendingSpellShatteringSwordMonsterTarget);
        if (target == null || target.Controller != 1 || !target.IsOnField() ||
            !target.IsMonster() || !target.IsFaceup())
            return null;

        _pendingSpellShatteringSwordMonsterTarget = null;
        return SelectCount(new List<ClientCard> { target }, cards, min, max, 1);
    }
}
