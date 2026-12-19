namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    private bool CanUseMindShuffleSummon()
    {
        ClientCard returnTarget = GetMindShuffleReturnTarget();
        ClientCard summonTarget = GetMindShuffleSummonTarget();
        if (returnTarget == null || summonTarget == null)
            return false;

        // Once every hand monster that Mind Shuffle could summon has
        // already used its relevant effect this turn, do not keep
        // returning and resummoning cards for marginal value. The only
        // exception is when the selected return monster is itself being
        // targeted by the opponent and must be moved away.
        if (!IsOpponentTargetedByCurrentChain(returnTarget) &&
            !HasFreshMindShuffleSummonCandidate(returnTarget))
            return false;

        if (IsMindShuffleTargetedByOpponentChain() &&
            returnTarget.IsCode(CardId.MagicianOfDarkChaosBlackChaos) &&
            !HasNonMagicianMindShuffleReturnCandidate())
            return false;

        return !summonTarget.IsCode(returnTarget.Id);
    }

    private bool HasMindShuffleBreakthroughReason()
    {
        if (IsMindShuffleProtectionThreat())
            return true;

        if (Enemy.GetMonsterCount() > 0)
            return true;

        if (Enemy.GetSpells().Any(c => c.IsFacedown() || c.HasType(CardType.Continuous)))
            return true;

        return Bot.GetMonsters().Any(c => c.Level >= 7 && Util.IsChainTarget(c));
    }

    private bool HasLatestOpponentChain()
    {
        ClientCard latest = Duel.GetCurrentChainCard();
        return latest != null && latest.Controller == 1;
    }

    private bool IsMindShuffleTargetedByOpponentChain()
    {
        return Bot.GetSpells().Any(c => c != null &&
            c.IsCode(CardId.MindShuffle) && c.IsFaceup() &&
            IsOpponentTargetedByCurrentChain(c));
    }

    private bool IsMindShuffleProtectionThreat()
    {
        return IsMindShuffleTargetedByOpponentChain() ||
            IsOpponentNonTargetingMassDestructionChain();
    }

    private bool IsOpponentNonTargetingMassDestructionChain()
    {
        ChainInfo chain = GetLatestOpponentChainInfo();
        if (chain == null || chain.ActivatePlayer != 1 ||
            (chain.Targets != null && chain.Targets.Count > 0))
            return false;

        // These are the common non-targeting board-wipe effects. The
        // server does not expose a general "destroy all" flag, so keep
        // the card list explicit instead of guessing from an unrelated
        // non-targeting effect.
        return chain.IsActivateCode(CardId.BlackRoseDragon,
                CardId.HarpiesFeatherDuster, CardId.Raigeki,
                CardId.LightningStorm);
    }

    private ClientCard GetMindShuffleSummonTarget()
    {
        ClientCard returnTarget = GetMindShuffleReturnTarget();
        foreach (int id in GetMindShuffleSummonOrderForCurrentChain())
        {
            ClientCard target = Bot.Hand.FirstOrDefault(c => c != null && c.IsCode(id) &&
                !WasCardActivatedThisTurn(c) &&
                (returnTarget == null || !c.IsCode(returnTarget.Id)));
            if (target != null)
                return target;
        }

        if (returnTarget != null && IsOpponentTargetedByCurrentChain(returnTarget))
        {
            foreach (int id in GetMindShuffleSummonOrderForCurrentChain())
            {
                ClientCard target = Bot.Hand.FirstOrDefault(c => c != null &&
                    c.IsCode(id) && c.IsMonster() &&
                    (returnTarget == null || !c.IsCode(returnTarget.Id)));
                if (target != null)
                    return target;
            }
        }
        return null;
    }

    private List<int> GetMindShuffleSummonOrderForCurrentChain()
    {
        EnsureMindShufflePriorityOverride();
        List<int> order = _mindShuffleSummonOrder.ToList();
        if (IsMindShuffleProtectionThreat())
        {
            order.Remove(CardId.MagicianOfDarkChaosBlackChaos);
            order.Insert(0, CardId.MagicianOfDarkChaosBlackChaos);
        }
        return order;
    }

    private bool HasNonMagicianMindShuffleReturnCandidate()
    {
        return Bot.GetMonsters().Any(c => IsMindShuffleReturnCandidate(c) &&
            !c.IsCode(CardId.MagicianOfDarkChaosBlackChaos));
    }

    private ClientCard GetMindShuffleReturnTarget()
    {
        List<ClientCard> candidates = Bot.GetMonsters()
            .Where(IsMindShuffleReturnCandidate).ToList();

        bool magicianTargeted = candidates.Any(c =>
            c.IsCode(CardId.MagicianOfDarkChaosBlackChaos) &&
            IsOpponentTargetedByCurrentChain(c));

        // When the opponent is removing Mind Shuffle itself, or is using
        // a non-targeting board wipe, never spend the Magician as the
        // return cost. Return another eligible monster if possible; if it
        // is the only candidate, returning null makes the activation
        // decline and leaves the Magician on the field.
        if (IsMindShuffleProtectionThreat() && !magicianTargeted)
        {
            candidates = candidates.Where(c =>
                !c.IsCode(CardId.MagicianOfDarkChaosBlackChaos)).ToList();
            if (candidates.Count == 0)
                return null;
        }

        ClientCard selected = candidates
            .OrderByDescending(IsOpponentTargetedByCurrentChain)
            .ThenByDescending(WasCardActivatedThisTurn)
            .ThenBy(GetMindShuffleReturnPriority)
            .FirstOrDefault();

        // If the Magician is the only normal return target, do not keep
        // cycling it once both hand monsters that Mind Shuffle could
        // summon have already used their effects this turn. A direct
        // opponent target still overrides this resource-saving rule.
        if (selected != null &&
            selected.IsCode(CardId.MagicianOfDarkChaosBlackChaos) &&
            !IsOpponentTargetedByCurrentChain(selected) &&
            !candidates.Any(c => !c.IsCode(CardId.MagicianOfDarkChaosBlackChaos)) &&
            HaveUsedMindShuffleHandTargets())
            return null;

        return selected;
    }

    private bool HaveUsedMindShuffleHandTargets()
    {
        return Bot.Hand.Any(c => c != null && c.IsCode(
                CardId.BlackLusterSoldierSoldierOfLightAndDarkness)) &&
            Bot.Hand.Any(c => c != null && c.IsCode(
                CardId.BlackSkullDragonTheArchfiendDragonOfUnity)) &&
            _activatedFirstEffectCardIdsThisTurn.Contains(
                CardId.BlackLusterSoldierSoldierOfLightAndDarkness) &&
            _activatedFirstEffectCardIdsThisTurn.Contains(
                CardId.BlackSkullDragonTheArchfiendDragonOfUnity);
    }

    private bool HasFreshMindShuffleSummonCandidate(ClientCard returnTarget)
    {
        return Bot.Hand.Any(c => c != null && c.IsMonster() &&
            c.IsCode(CardId.MagicianOfDarkChaosBlackChaos,
                CardId.BlackSkullDragonTheArchfiendDragonOfUnity,
                CardId.BlackLusterSoldierSoldierOfLightAndDarkness,
                CardId.BlackChaos) &&
            !WasCardActivatedThisTurn(c) &&
            (returnTarget == null || !c.IsCode(returnTarget.Id)));
    }

    private bool IsOpponentTargetedByCurrentChain(ClientCard card)
    {
        if (card == null || card.Controller != 0 ||
            Duel.CurrentChainInfo == null)
            return false;

        // Prefer the per-chain target snapshot. This covers every
        // opponent effect that targeted our monster, regardless of the
        // monster's card name.
        if (Duel.CurrentChainInfo.Any(chain => chain != null &&
            chain.ActivatePlayer == 1 && chain.Targets != null &&
            chain.Targets.Contains(card)))
            return true;

        // Some protocol sequences update the shared target lists before
        // the ChainInfo target snapshot. Keep both lists as fallbacks,
        // but only while an opponent link is part of the current chain.
        return Duel.CurrentChainInfo.Any(chain => chain != null &&
            chain.ActivatePlayer == 1) &&
            (Duel.ChainTargets.Contains(card) ||
                Duel.LastChainTargets.Contains(card));
    }

    private bool ShouldUseMindShuffleFallback()
    {
        return !Bot.HasInDeck(CardId.LightAndDarknessRitual) ||
            !Bot.HasInDeck(CardId.SkullArchfiendOfChaos);
    }
}
