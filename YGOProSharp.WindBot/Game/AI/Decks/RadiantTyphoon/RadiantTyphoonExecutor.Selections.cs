namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        ChainInfo buildingChain = GetBuildingChainInfo();
        if (buildingChain != null && buildingChain.ActivatePlayer == 0)
        {
            IList<ClientCard> activationSelection = SelectActivationCard(buildingChain, cards, min, max, hint);
            if (activationSelection != null)
            {
                return activationSelection;
            }
        }

        ChainInfo solvingChain = Duel.GetCurrentSolvingChainInfo();
        if (solvingChain != null && solvingChain.ActivatePlayer == 0)
        {
            IList<ClientCard> resolutionSelection = SelectResolutionCard(solvingChain, cards, min, max, hint);
            if (resolutionSelection != null)
            {
                return resolutionSelection;
            }
        }

        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    private IList<ClientCard> SelectActivationCard(ChainInfo chain, IList<ClientCard> cards, int min, int max, int hint)
    {
        if (chain.IsActivateCode(CardId.ForbiddenDroplet) &&
            (hint == HintMsg.ToGrave || hint == HintMsg.Discard))
            return SelectDropletCost(cards, min, max);

        if (chain.IsActivateCode(CardId.TheFallenTheVirtuous))
        {
            if (hint == HintMsg.ToGrave)
            {
                return SelectByIds(cards, min, max, 1,
                    CardId.AlbionTheBrandedDragon,
                    CardId.EcclesiaAndTheDarkDragon);
            }
            if (hint == HintMsg.Destroy || hint == HintMsg.Target)
            {
                if (_fallenDodgeTarget != null)
                {
                    ClientCard dodgeTarget = cards.FirstOrDefault(c => c == _fallenDodgeTarget);
                    if (dodgeTarget == null)
                    {
                        dodgeTarget = cards.FirstOrDefault(c => c.Controller == _fallenDodgeTarget.Controller &&
                            c.Location == _fallenDodgeTarget.Location &&
                            c.Sequence == _fallenDodgeTarget.Sequence);
                    }
                    if (dodgeTarget != null)
                    {
                        return new List<ClientCard> { dodgeTarget };
                    }
                }
                List<ClientCard> targets = GetOrderedFallenTargets(cards.Where(c => c.Controller == 1));
                return SelectCount(targets, cards, min, max, 1);
            }
        }

        if (chain.IsActivateCode(CardId.EcclesiaAndTheDarkDragon) &&
            (hint == HintMsg.Target || hint == HintMsg.ToDeck))
        {
            // The script selects the Level 8 Fusion first, then a card on
            // the field. The server supplies the legal candidates for each
            // request, so apply the priority only within that request.
            List<ClientCard> fusionTargets = cards.Where(IsEcclesiaFusionTarget)
                .OrderByDescending(c => Math.Max(c.Attack, c.Defense)).ToList();
            if (fusionTargets.Count > 0)
            {
                return SelectCount(fusionTargets, cards, min, max, 1);
            }

            List<ClientCard> fieldTargets = GetOrderedEcclesiaFieldTargets(cards);
            return SelectCount(fieldTargets, cards, min, max, 1);
        }

        if (chain.IsActivateCode(CardId.MysticalSpaceTyphoon))
        {
            ClientCard storedTarget = FindMatchingCard(cards, _mysticalSpaceTyphoonTarget);
            if (storedTarget != null)
            {
                return new List<ClientCard> { storedTarget };
            }
            ClientCard preferred = GetMysticalSpaceTyphoonTarget();
            if (preferred != null && cards.Contains(preferred))
            {
                return new List<ClientCard> { preferred };
            }
        }

        if (chain.IsActivateCode(CardId.RadiantTyphoonFonixTheGreatFlame))
        {
            List<ClientCard> targets = GetOrderedEnemyCards(cards.Where(c => c.Controller == 1));
            return SelectCount(targets, cards, min, max, Math.Min(2, max));
        }

        if (chain.IsActivateCode(CardId.RadiantTyphoonMandate))
        {
            if (chain.ActivateDescription == Util.GetStringId(CardId.RadiantTyphoonMandate, 0))
            {
                return SelectMandateRecycle(cards, min, max);
            }
            ClientCard mandateTarget = FindMatchingCard(cards, _mandateNegationTarget);
            if (mandateTarget == null)
            {
                mandateTarget = FindMatchingCard(cards, GetBestMandateNegationTarget());
            }
            if (mandateTarget != null)
            {
                _mandateNegationTarget = mandateTarget;
                return new List<ClientCard> { mandateTarget };
            }
        }

        if (chain.IsActivateCode(CardId.RadiantTyphoonVaruroonTheMarineEidolon) &&
            chain.ActivateDescription == Util.GetStringId(CardId.RadiantTyphoonVaruroonTheMarineEidolon, 1))
        {
            return SelectMarineEidolonTargets(chain, cards, min, max);
        }

        return null;
    }

    private IList<ClientCard> SelectResolutionCard(ChainInfo chain, IList<ClientCard> cards, int min, int max, int hint)
    {
        if (chain.IsActivateCode(CardId.SuperStarslayerTYPHONSkyCrisis))
            return SelectTyphonReturn(cards, min, max);

        if (chain.IsActivateCode(CardId.FavoriteHEROShiningFlareWingman))
        {
            List<ClientCard> priority = cards.OrderBy(GetShiningFlareRecyclePriority)
                .ThenBy(GetMaterialPriority).ToList();
            return SelectCount(priority, cards, min, max, 5);
        }

        if (chain.IsActivateCode(CardId.FavoriteHEROFlameWingman))
        {
            ClientCard shiningFlareWingman = cards.FirstOrDefault(c =>
                c.IsCode(CardId.FavoriteHEROShiningFlareWingman));
            if (shiningFlareWingman != null)
            {
                _favoriteHEROFusionTargetId = CardId.FavoriteHEROShiningFlareWingman;
                return SelectCount(new List<ClientCard> { shiningFlareWingman },
                    cards, min, max, 1);
            }

            if (cards.Any(c => c.Location == CardLocation.Hand && c.IsMonster()))
            {
                return SelectFavoriteHEROFlameWingmanHandSummon(cards, min, max);
            }
        }

        if (chain.IsActivateCode(CardId.AlbionTheBrandedDragon))
        {
            return SelectByIds(cards, min, max, 1, CardId.TheFallenTheVirtuous);
        }

        if (chain.IsActivateCode(CardId.ForbiddenDroplet))
        {
            int desired = _dropletCostCount > 0 ? _dropletCostCount : min;
            List<ClientCard> targets = new List<ClientCard>();
            ClientCard respondingMonster = GetResolvingOpponentMonsterEffectSource();
            ClientCard respondingMonsterCandidate = FindMatchingCard(cards, respondingMonster);
            if (respondingMonsterCandidate != null)
            {
                targets.Add(respondingMonsterCandidate);
            }
            targets.AddRange(GetOrderedDropletTargets(cards.Where(c => c.Controller == 1 &&
                !targets.Contains(c))));
            return SelectCount(targets, cards, min, max, desired);
        }

        if (chain.IsActivateCode(CardId.RadiantTyphoonMeghala))
        {
            return SelectMeghalaSummon(cards, min, max);
        }
        if (chain.IsActivateCode(CardId.RadiantTyphoonDachs))
        {
            return SelectDachsSearch(cards, min, max);
        }
        if (chain.IsActivateCode(CardId.RadiantTyphoonSwen))
        {
            return SelectSwenSearch(cards, min, max);
        }
        if (chain.IsActivateCode(CardId.RadiantTyphoonKrosea))
        {
            return SelectKroseaSearch(cards, min, max);
        }
        if (chain.IsActivateCode(CardId.RadiantTyphoonChant))
        {
            return SelectChantSearch(cards, min, max);
        }
        if (chain.IsActivateCode(CardId.RadiantTyphoonAscendance))
        {
            return SelectAscendance(cards, min, max);
        }
        if (chain.IsActivateCode(CardId.RadiantTyphoonVision))
            return SelectVision(cards, min, max, hint);
        if (chain.IsActivateCode(CardId.RadiantTyphoonMandate) && hint == HintMsg.ToDeck)
        {
            return SelectMandateRecycle(cards, min, max);
        }
        if (chain.IsActivateCode(CardId.RadiantTyphoonVaruroonTheMarineEidolon))
        {
            List<int> priority = BuildSearchPriorityWithoutFieldMeghala(
                CardId.MysticalSpaceTyphoon,
                CardId.RadiantTyphoonMandate);
            return SelectByIds(cards, min, max, 1, priority.ToArray());
        }
        if (chain.IsActivateCode(CardId.WynnTheWindCharmerVerdant) && hint == HintMsg.AddToHand)
        {
            List<int> priority = BuildSearchPriorityWithoutFieldMeghala(
                CardId.RadiantTyphoonSwen,
                CardId.RadiantTyphoonDachs,
                CardId.RadiantTyphoonMeghala,
                CardId.RadiantTyphoonKrosea);
            return SelectByIds(cards, min, max, 1, priority.ToArray());
        }
        if (chain.IsActivateCode(CardId.PhantomFortressEnterblathnir))
        {
            List<ClientCard> targets = GetOrderedEnemyCards(cards.Where(c => c.Controller == 1));
            if (targets.Count == 0)
            {
                targets = cards.ToList();
            }
            return SelectCount(targets, cards, min, max, 1);
        }
        return null;
    }

    private IList<ClientCard> SelectByIds(IList<ClientCard> cards, int min, int max, int desired, params int[] ids)
    {
        List<ClientCard> selected = new List<ClientCard>();
        foreach (int id in ids)
        {
            ClientCard card = cards.FirstOrDefault(c => c.IsCode(id) && !selected.Contains(c));
            if (card != null)
            {
                selected.Add(card);
            }
            if (selected.Count >= desired)
            {
                break;
            }
        }
        return SelectCount(selected, cards, min, max, desired);
    }

    private IList<ClientCard> SelectCount(IList<ClientCard> priority, IList<ClientCard> cards, int min, int max, int desired)
    {
        int count = Math.Min(max, Math.Max(min, desired));
        if (count == 0)
        {
            return min == 0 ? new List<ClientCard>() : null;
        }
        List<ClientCard> selected = priority.Where(cards.Contains).Distinct().Take(count).ToList();
        return Util.CheckSelectCount(selected, cards, min, count);
    }
}
