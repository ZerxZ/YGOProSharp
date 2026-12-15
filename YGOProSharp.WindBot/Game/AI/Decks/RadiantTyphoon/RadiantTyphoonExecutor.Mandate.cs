namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private ClientCard GetOwnChainRadiantQuickPlay()
    {
        return Duel.CurrentChain.Reverse().FirstOrDefault(c => c != null && c.Controller == 0 &&
            c.IsOnField() && c.Location == CardLocation.SpellZone && IsRadiantQuickPlay(c));
    }

    private ClientCard GetOpponentFieldCardForChain(ChainInfo chain)
    {
        if (chain == null || chain.ActivatePlayer != 1)
        {
            return null;
        }

        ClientCard related = chain.RelatedCard;
        ClientCard fieldCard = Enemy.GetMonsters().Concat(Enemy.GetSpells())
            .FirstOrDefault(c => c == related);
        if (fieldCard == null && chain.ActivateController == 1 &&
            (chain.HasLocation(CardLocation.MonsterZone) ||
             chain.HasLocation(CardLocation.SpellZone) ||
             chain.HasLocation(CardLocation.FieldZone)))
        {
            fieldCard = Enemy.GetMonsters().Concat(Enemy.GetSpells()).FirstOrDefault(c =>
                c.Location == chain.ActivateLocation && c.Sequence == chain.ActivateSequence);
        }
        if (fieldCard == null && related != null && related.IsOnField() && related.Controller == 1)
        {
            fieldCard = related;
        }
        if (fieldCard == null || !fieldCard.IsFaceup())
        {
            return null;
        }
        return fieldCard;
    }

    private ClientCard GetBestOpponentMandateChainTarget()
    {
        for (int i = Duel.CurrentChainInfo.Count - 1; i >= 0; --i)
        {
            if (Duel.NegatedChainIndexList.Contains(i + 1))
            {
                continue;
            }

            ClientCard target = GetOpponentFieldCardForChain(Duel.CurrentChainInfo[i]);
            if (target != null && !target.IsDisabled())
            {
                return target;
            }
        }
        return null;
    }

    private ClientCard GetLatestOpponentFieldCardForChain()
    {
        for (int i = Duel.CurrentChainInfo.Count - 1; i >= 0; --i)
        {
            ChainInfo chain = Duel.CurrentChainInfo[i];
            if (chain == null || chain.ActivatePlayer != 1 ||
                Duel.NegatedChainIndexList.Contains(i + 1))
            {
                continue;
            }

            ClientCard fieldCard = GetOpponentFieldCardForChain(chain);
            if (fieldCard != null)
            {
                return fieldCard;
            }
        }
        return null;
    }

    private ClientCard GetBestMandateNegationTarget()
    {
        ClientCard chainTarget = GetBestOpponentMandateChainTarget();
        if (chainTarget != null)
        {
            return chainTarget;
        }

        return GetOrderedEnemyCards(Enemy.GetMonsters().Concat(Enemy.GetSpells())
            .Where(c => c.IsFaceup() && !c.IsDisabled())).FirstOrDefault();
    }

    private bool HasLiveOpponentChain()
    {
        for (int i = 0; i < Duel.CurrentChainInfo.Count; ++i)
        {
            ChainInfo chain = Duel.CurrentChainInfo[i];
            if (chain != null && chain.ActivatePlayer == 1 &&
                !Duel.NegatedChainIndexList.Contains(i + 1))
            {
                return true;
            }
        }
        return false;
    }

    private bool CanBuildMandateChainLine()
    {
        return HasLiveOpponentChain() && !HasEffectiveOwnNegationForCurrentChain() &&
            HasFaceupMandate() &&
            GetOwnChainRadiantQuickPlay() != null &&
            GetLatestOpponentFieldCardForChain() != null;
    }

    private bool CanUseMandateToNegateCurrentChain()
    {
        ChainInfo latestChain = Duel.CurrentChainInfo.LastOrDefault();
        return HasLiveOpponentChain() && !HasEffectiveOwnNegationForCurrentChain() &&
            HasFaceupMandate() &&
            GetLatestOpponentFieldCardForChain() != null &&
            latestChain != null && latestChain.IsActivateCode(CardId.MysticalSpaceTyphoon);
    }

    private bool ShouldActivateRadiantQuickPlayForMandate()
    {
        return HasLiveOpponentChain() && !HasEffectiveOwnNegationForCurrentChain() &&
            HasFaceupMandate() &&
            GetLatestOpponentFieldCardForChain() != null &&
            !Duel.CurrentChain.Any(c => c.Controller == 0 && IsRadiantQuickPlay(c)) &&
            !Duel.CurrentChain.Any(c => c.Controller == 0 && c.IsCode(CardId.MysticalSpaceTyphoon)) &&
            _mstOfferedInCurrentChainSelection &&
            _radiantQuickPlayOfferedInCurrentChainSelection;
    }

    private bool HasEffectiveOwnNegationForCurrentChain()
    {
        int latestOpponentIndex = -1;
        for (int i = 0; i < Duel.CurrentChainInfo.Count; ++i)
        {
            ChainInfo chain = Duel.CurrentChainInfo[i];
            if (chain != null && chain.ActivatePlayer == 1)
            {
                latestOpponentIndex = i;
            }
        }

        if (latestOpponentIndex < 0)
        {
            return false;
        }

        // The core may already have reported that this link is negated
        // before the next response query. Treat that as covered as well.
        if (Duel.NegatedChainIndexList.Contains(latestOpponentIndex + 1))
        {
            return true;
        }

        for (int i = latestOpponentIndex + 1; i < Duel.CurrentChainInfo.Count; ++i)
        {
            ChainInfo chain = Duel.CurrentChainInfo[i];
            if (chain == null || chain.ActivatePlayer != 0 ||
                Duel.NegatedChainIndexList.Contains(i + 1))
            {
                continue;
            }

            if (chain.IsActivateCode(CardId.TotemBird))
            {
                return IsOpponentSpellOrTrapEffectChain(Duel.CurrentChainInfo[latestOpponentIndex]);
            }

            if (chain.IsActivateCode(CardId.AshBlossomJoyousSpring))
            {
                // The server only offers Ash when the latest opponent
                // effect is a legal Ash target.
                return true;
            }

            if (chain.IsActivateCode(CardId.InfiniteImpermanence,
                CardId.RadiantTyphoonVaruroonTheVibrantVortex))
            {
                bool isVortexFieldEffect = !chain.IsActivateCode(CardId.RadiantTyphoonVaruroonTheVibrantVortex) ||
                    chain.HasLocation(CardLocation.MonsterZone) ||
                    chain.ActivateDescription ==
                    Util.GetStringId(CardId.RadiantTyphoonVaruroonTheVibrantVortex, 1);
                return isVortexFieldEffect &&
                    IsOpponentMonsterEffectChain(Duel.CurrentChainInfo[latestOpponentIndex]);
            }

            if (chain.IsActivateCode(CardId.ForbiddenDroplet))
            {
                // Droplet may have been chained to our own card, so use
                // the latest opponent link and its available targets.
                return IsOpponentMonsterEffectChain(Duel.CurrentChainInfo[latestOpponentIndex]) &&
                    GetDropletTargetMonsters().Count > 0;
            }

            if (chain.IsActivateCode(CardId.RadiantTyphoonMandate) &&
                chain.ActivateDescription == Util.GetStringId(CardId.RadiantTyphoonMandate, 1))
            {
                // Mandate negates the related chain effects of its selected
                // face-up card, so compare that target with the latest link.
                ClientCard opponentSource = GetOpponentFieldCardForChain(
                    Duel.CurrentChainInfo[latestOpponentIndex]);
                if (opponentSource == null)
                {
                    continue;
                }

                bool targetsLatestOpponentSource = chain.Targets.Any(target =>
                    AreSameVisibleCard(target, opponentSource));
                if (!targetsLatestOpponentSource && _mandateNegationTarget != null)
                {
                    targetsLatestOpponentSource = AreSameVisibleCard(
                        _mandateNegationTarget, opponentSource);
                }
                if (targetsLatestOpponentSource)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool IsOpponentSpellOrTrapEffectChain(ChainInfo chain)
    {
        return chain != null && chain.ActivatePlayer == 1 &&
            ((chain.ActivateType & (int)CardType.Spell) != 0 ||
             (chain.ActivateType & (int)CardType.Trap) != 0);
    }
}
