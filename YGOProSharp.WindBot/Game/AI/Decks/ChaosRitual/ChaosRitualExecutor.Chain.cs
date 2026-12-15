namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    private bool WasCardActivatedThisTurn(ClientCard card)
    {
        return card != null && card.Id != 0 &&
            _activatedFirstEffectCardIdsThisTurn.Contains(card.Id);
    }

    private bool IsMultiEffectCard(ClientCard card)
    {
        return card != null && card.IsCode(
            CardId.TheWorldsGreatestGallantThief,
            CardId.BlackSkullDragonTheArchfiendDragonOfUnity,
            CardId.BlackChaos,
            CardId.CelticMystic,
            CardId.RaggedRecordsOfRites,
            CardId.MindShuffle,
            CardId.CrimsonCall,
            CardId.LightAndDarknessRitual,
            CardId.FallenOfTheWhiteDragon,
            CardId.IncredibleEcclesiaTheVirtuous,
            CardId.SkullArchfiendOfChaos,
            CardId.MagicianOfDarkChaosBlackChaos,
            CardId.TheFallenTheVirtuous,
            CardId.SpellShatteringSword,
            CardId.BlackLusterSoldierSoldierOfLightAndDarkness,
            CardId.FydraulisHarmonia);
    }

    private bool IsFirstEffect(ChainInfo chain)
    {
        if (chain == null)
            return false;
        if (!chain.IsActivateCode(
            CardId.TheWorldsGreatestGallantThief,
            CardId.BlackSkullDragonTheArchfiendDragonOfUnity,
            CardId.BlackChaos,
            CardId.CelticMystic,
            CardId.RaggedRecordsOfRites,
            CardId.MindShuffle,
            CardId.CrimsonCall,
            CardId.LightAndDarknessRitual,
            CardId.FallenOfTheWhiteDragon,
            CardId.IncredibleEcclesiaTheVirtuous,
            CardId.SkullArchfiendOfChaos,
            CardId.MagicianOfDarkChaosBlackChaos,
            CardId.TheFallenTheVirtuous,
            CardId.SpellShatteringSword,
            CardId.BlackLusterSoldierSoldierOfLightAndDarkness,
            CardId.FydraulisHarmonia))
            return true;

        // Gallant Thief's offset 0 belongs to its Summon procedure. Its
        // first activatable monster effect is offset 1; all other tracked
        // multi-effect cards use offset 0 for their first effect.
        int offset = chain.IsActivateCode(
            CardId.TheWorldsGreatestGallantThief) ? 1 : 0;
        return chain.ActivateDescription ==
            Util.GetStringId(chain.ActivateId, offset);
    }

    private bool IsDescription(int cardId, int offset)
    {
        return ActivateDescription == Util.GetStringId(cardId, offset);
    }

    private int GetOptionIndex(IList<int> options, int cardId, int offset)
    {
        return options.IndexOf(Util.GetStringId(cardId, offset));
    }

    private bool IsOpponentMonsterEffectChain(ChainInfo chain)
    {
        return chain != null && chain.ActivatePlayer == 1 &&
            (chain.ActivateType & (int)CardType.Monster) != 0 &&
            chain.HasLocation(CardLocation.MonsterZone);
    }

    private ClientCard GetChainSourceCard(ChainInfo chain)
    {
        if (!IsOpponentMonsterEffectChain(chain))
            return null;

        ClientCard source = Enemy.GetMonsters().FirstOrDefault(c => c != null &&
            c.Location == chain.ActivateLocation &&
            c.Sequence == chain.ActivateSequence && c.IsFaceup());
        if (source != null)
            return source;

        return Enemy.GetMonsters().FirstOrDefault(c => c != null &&
            c == chain.RelatedCard && c.IsFaceup());
    }

    private ChainInfo GetLatestOpponentChainInfo()
    {
        if (Duel.CurrentChainInfo == null)
            return null;

        for (int i = Duel.CurrentChainInfo.Count - 1; i >= 0; --i)
        {
            ChainInfo chain = Duel.CurrentChainInfo[i];
            if (chain != null && chain.ActivatePlayer == 1)
                return chain;
        }

        return null;
    }

    private ClientCard FindMatchingCard(IList<ClientCard> cards,
        ClientCard source)
    {
        if (source == null)
            return null;

        ClientCard exact = cards.FirstOrDefault(c => c == source);
        if (exact != null)
            return exact;

        return cards.FirstOrDefault(c => c != null &&
            c.Controller == source.Controller &&
            c.Location == source.Location &&
            c.Sequence == source.Sequence);
    }

    private ChainInfo GetLatestChainInfo()
    {
        if (Duel.CurrentChainInfo == null || Duel.CurrentChainInfo.Count == 0)
            return null;
        return Duel.CurrentChainInfo[Duel.CurrentChainInfo.Count - 1];
    }

    private bool HasFreshOpponentTarget(IEnumerable<ClientCard> candidates)
    {
        return candidates != null && candidates.Any(c => c != null &&
            c.Controller == 1 && !IsOpponentTargetReserved(c));
    }

    private ChainInfo GetCurrentActivationChainInfo()
    {
        ClientCard current = Duel.GetCurrentChainCard();
        if (current == null)
            return null;

        for (int i = Duel.CurrentChainInfo.Count - 1; i >= 0; --i)
        {
            ChainInfo chain = Duel.CurrentChainInfo[i];
            if (chain == null || chain.ActivatePlayer != 0)
                continue;

            if (chain.RelatedCard == current ||
                (chain.ActivateId == current.Id &&
                    chain.ActivateController == current.Controller &&
                    chain.ActivateSequence == current.Sequence))
                return chain;
        }

        return null;
    }

    private ClientCard GetCurrentOpponentChainCard()
    {
        ClientCard current = Duel.GetCurrentChainCard();
        if (current != null && current.Controller == 1)
            return current;

        ClientCard last = Util.GetLastChainCard();
        return last != null && last.Controller == 1 ? last : null;
    }
}
