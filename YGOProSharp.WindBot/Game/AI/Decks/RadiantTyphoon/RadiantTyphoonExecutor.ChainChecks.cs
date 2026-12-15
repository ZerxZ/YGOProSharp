namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private ChainInfo GetBuildingChainInfo()
    {
        if (Duel.GetCurrentChainCard() == null || Duel.CurrentChainInfo.Count == 0)
        {
            return null;
        }
        return Duel.CurrentChainInfo[Duel.CurrentChainInfo.Count - 1];
    }

    private bool IsDescription(int cardId, int offset)
    {
        return ActivateDescription == Util.GetStringId(cardId, offset);
    }

    private bool IsDisabledOwnFieldMonster()
    {
        return Card != null && Card.Controller == 0 &&
            Card.Location == CardLocation.MonsterZone && Card.IsDisabled();
    }

    private bool IsMarineEidolonSummonTrigger()
    {
        return Card != null && Card.IsCode(CardId.RadiantTyphoonVaruroonTheMarineEidolon) &&
            Card.Controller == 0 && Card.Location == CardLocation.MonsterZone &&
            ActivateDescription == -1 &&
            Duel.LastSummonPlayer == 0 &&
            Duel.LastSummonedCards.Any(c => c != null && c.Controller == 0 &&
                c.IsCode(CardId.RadiantTyphoonVaruroonTheMarineEidolon));
    }

    private bool IsMarineEidolonQuickPlayTrigger()
    {
        if (Card == null || !Card.IsCode(CardId.RadiantTyphoonVaruroonTheMarineEidolon) ||
            Card.Controller != 0 || Card.Location != CardLocation.MonsterZone ||
            _marineTrapPlacementResolvedThisTurn)
        {
            return false;
        }

        if (IsDescription(CardId.RadiantTyphoonVaruroonTheMarineEidolon, 2))
        {
            return true;
        }

        if (!_marineQuickPlayTriggerPending || Card.IsDisabled())
        {
            return false;
        }

        // Some trigger candidates use -1 instead of the effect string id.
        // This trigger is a new chain after the Quick-Play chain has ended;
        // use the event recorded by OnChaining instead of CurrentChainInfo.
        return ActivateDescription == -1 && !IsMarineEidolonSummonTrigger() &&
            _marineQuickPlayTriggerPending;
    }

    private bool ContainsOption(IList<int> options, int cardId, params int[] offsets)
    {
        foreach (int offset in offsets)
        {
            if (options.Contains(Util.GetStringId(cardId, offset)))
            {
                return true;
            }
        }
        return false;
    }

    private int GetOptionIndex(IList<int> options, int cardId, int offset)
    {
        return options.IndexOf(Util.GetStringId(cardId, offset));
    }
}
