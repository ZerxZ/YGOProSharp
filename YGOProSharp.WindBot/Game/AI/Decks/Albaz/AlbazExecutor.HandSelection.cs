namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
    private IList<ClientCard> SelectFallback(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, cancelable) = prompt;
        var currentSolvingChain = Duel.GetCurrentSolvingChainInfo();
        if (min == 1 && max == 1 && (hint == HintMsg.Discard ||
            (hint == HintMsg.ToDeck && cards.All(c => c.Location == CardLocation.Hand))))
        {
            if (SelectHandCost(prompt, currentSolvingChain) is { } cost) return cost;
        }
        else if (hint == HintMsg.Discard && min > 0 && min == max)
            return SelectMultipleDiscards(cards, min, max);

        // for The Bystial Lubellion
        if (theBystialLubellionSelecting)
        {
            theBystialLubellionSelecting = false;
            ClientCard target = TheBystialLubellionSpSummonCost(cards);
            if (target != null)
            {
                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
            } else
            {
                List<ClientCard> targetList = new List<ClientCard>(cards);
                targetList.Sort(CardContainer.CompareCardAttack);
                return Util.CheckSelectCount(targetList, cards, min, max);
            }
        }

        if (albionTheShroudedDragonSelecting || currentSolvingChain?.IsActivateCode(CardId.BystialSaronir) == true)
            return SelectDragonSend(prompt);
        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    private IList<ClientCard> SelectHandCost(CardSelectionPrompt prompt, ChainInfo currentSolvingChain)
    {
        var (cards, min, max, _, _) = prompt;
        bool discardHand = prompt.Hint == HintMsg.Discard;
        if (currentSolvingChain != null && currentSolvingChain.IsActivateCode(CardId.BrandedOpening))
        {
            ClientCard tragedy = cards.FirstOrDefault(card => card.IsCode(CardId.DespianTragedy));
            if (tragedy != null)
            {
                return Util.CheckSelectCount(new List<ClientCard> { tragedy }, cards, min, max);
            }
        }
        if (discardHand)
        {
            // discard activating shrouded
            foreach (ClientCard target in cards)
            {
                if (target.IsCode(CardId.AlbionTheShroudedDragon) && Duel.CurrentChain.Contains(target))
                {
                    return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                }
            }

            List<int> discardList = new List<int> {
                CardId.BrandedRetribution, CardId.AlbionTheShroudedDragon, CardId.BystialSaronir, CardId.BrightestBlazingBrandedKing,
                CardId.BrandedInHighSpirits, CardId.BlazingCartesiaTheVirtuous, CardId.DespianTragedy };
            foreach (int id in discardList)
            {
                ClientCard card = cards.FirstOrDefault(c => c.IsCode(id));
                if (card != null)
                {
                    return Util.CheckSelectCount(new List<ClientCard> { card }, cards, min, max);
                }
            }
        }
        // return dump card
        foreach (ClientCard card in cards)
        {
            if (cards.Where(c => c.IsCode(card.Id)).Count() > 1)
            {
                return Util.CheckSelectCount(new List<ClientCard> { card }, cards, min, max);
            }
        }
        List<int> improperCardIdList = new List<int>
        {
            CardId.BrandedRetribution, CardId.BrandedInHighSpirits, CardId.DespianTragedy, CardId.FusionDeployment, CardId.BrandedBeast,
            CardId.AlbionTheShroudedDragon, CardId.BrandedOpening, CardId.GoldSarcophagus, CardId.FoolishBurial, CardId.FallenOfAlbaz,
            CardId.BrandedInRed, _CardId.InfiniteImpermanence, CardId.TheBystialLubellion, CardId.BrandedLost, CardId.SpringansKitt,
            CardId.GuidingQuemTheVirtuous, _CardId.CrossoutDesignator, _CardId.CalledByTheGrave, CardId.TriBrigadeMercourier, _CardId.AshBlossom, _CardId.MaxxC
        };
        foreach (int id in improperCardIdList)
        {
            if (id == CardId.BrandedLost && Bot.HasInHand(CardId.BrandedFusion) && BrandedFusionActivateCheck()) continue;
            ClientCard target = cards.FirstOrDefault(c => c.IsCode(id));
            if (target != null)
            {
                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
            }
        }
        return null;
    }

    private IList<ClientCard> SelectMultipleDiscards(IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> discardList = new List<ClientCard>();
        List<int> graveEffectIdList = new List<int> { CardId.AlbionTheShroudedDragon, CardId.BrandedRetribution, CardId.BrandedInHighSpirits,
                CardId.BrightestBlazingBrandedKing, CardId.DespianTragedy };
        discardList.AddRange(Util.ShuffleList(cards.Where(c => c.IsCode(graveEffectIdList)).ToList()));
        List<ClientCard> remainHandList = cards.Except(discardList).ToList();

        HashSet<int> seenIds = new HashSet<int>();
        for (int idx = remainHandList.Count - 1; idx >= 0; idx --)
        {
            ClientCard currentCard = remainHandList[idx];
            if (!seenIds.Add(currentCard.Id))
            {
                discardList.Add(currentCard);
                remainHandList.Remove(currentCard);
            }
        }

        List<int> improperCardIdList = new List<int>
        {
            CardId.FusionDeployment, CardId.BrandedBeast, CardId.AlbionTheShroudedDragon, CardId.BrandedOpening, CardId.GoldSarcophagus,
            CardId.FoolishBurial, CardId.FallenOfAlbaz, CardId.BrandedInRed, _CardId.InfiniteImpermanence, CardId.TheBystialLubellion,
            CardId.BrandedLost, CardId.SpringansKitt, CardId.GuidingQuemTheVirtuous, _CardId.CrossoutDesignator, _CardId.CalledByTheGrave,
            CardId.TriBrigadeMercourier, _CardId.AshBlossom, _CardId.MaxxC
        };
        foreach (int id in improperCardIdList)
        {
            ClientCard target = remainHandList.FirstOrDefault(c => c.IsCode(id));
            if (target != null)
            {
                discardList.Add(target);
            }
        }
        if (discardList.Count > min)
        {
            discardList = discardList.Take(min).ToList();
        }

        return Util.CheckSelectCount(discardList, cards, min, max);
    }

    private IList<ClientCard> SelectDragonSend(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        // send retribution first
        ClientCard retribution = cards.FirstOrDefault(c => c.IsCode(CardId.BrandedRetribution));
        if (retribution != null)
        {
            if (retribution.Location == CardLocation.Deck || Bot.GetGraveyardMonsters().Where(c => c.IsCode(albazFusionMonster)).Count() < 2)
            {
                return Util.CheckSelectCount(new List<ClientCard> { retribution }, cards, min, max);
            }
        }
        // send spells to recycle
        if (Bot.HasInGraveyard(CardId.BrandedRetribution) || (Bot.HasInGraveyard(CardId.DespianTragedy) && !activatedCardIdList.Contains(CardId.DespianTragedy)))
        {
            Dictionary<int, Func<bool>> deckCheckDict = new Dictionary<int, Func<bool>>{
                    {CardId.BrandedFusion, () => BrandedFusionActivateCheck()},
                    {CardId.BrandedLost, () => {
                        if (Duel.Player == 0 && Duel.Phase >= DuelPhase.End) return false;
                        if (Bot.HasInHandOrInSpellZone(CardId.BrandedFusion) && BrandedFusionActivateCheck()) return true;
                        if (Bot.HasInHandOrInSpellZone(CardId.BrandedInWhite) && BrandedInWhiteActivateCheck()) return true;
                        if (Bot.HasInHandOrInSpellZone(CardId.BrandedInRed) && BrandedInRedActivateCheck() != null) return true;
                        if (!summoned && Bot.HasInHand(CardId.FallenOfAlbaz) && CheckAlbazFusion()) return true;
                        if ((Bot.HasInMonstersZone(CardId.BlazingCartesiaTheVirtuous) || (!summoned && Bot.HasInHand(CardId.BlazingCartesiaTheVirtuous)))) return true;
                        return false;
                    } },
                    {CardId.BrandedInHighSpirits, BrandedInHighSpiritsActivateCheck},
                    {CardId.BrandedInRed, () => BrandedInRedActivateCheck() != null },
                    {CardId.BrandedInWhite, BrandedInWhiteActivateCheck },
                    {CardId.BrandedRetribution, () => cards.Any(c => c.IsCode(CardId.BrandedRetribution) && c.Location == CardLocation.Removed) },
                    {CardId.BrightestBlazingBrandedKing, () => Bot.GetMonsters().Any(c => c.IsFaceup() && c.IsCode(albazFusionMonster)) },
                    {CardId.BrandedOpening, () => Bot.Hand.Count > 2 }
                };
            foreach (KeyValuePair<int, Func<bool>> pair in deckCheckDict)
            {
                ClientCard target = cards.FirstOrDefault(card => card.Location == CardLocation.Deck && card.IsCode(pair.Key));
                if (target != null && pair.Value())
                {
                    return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                }
            }
        }

        // for abyss dragon
        if (albionTheShroudedDragonSelecting &&
            FallenOfAlbazSetCheck() && (summoned || !Bot.HasInHand(new List<int> { CardId.FallenOfAlbaz, CardId.BrandedInHighSpirits })))
        {
            List<int> checkIdList = new List<int> {
                    CardId.BrandedRetribution, CardId.BrandedInHighSpirits, CardId.BrightestBlazingBrandedKing, CardId.BrandedInWhite, CardId.BrandedOpening,
                    CardId.BrandedInRed, CardId.BrandedBeast, CardId.BrandedLost
                };
            if (!BrandedFusionActivateCheck())
            {
                checkIdList.Add(CardId.BrandedFusion);
            }
            foreach (int checkId in checkIdList)
            {
                ClientCard target = cards.FirstOrDefault(c => c.Id == checkId);
                if (target != null)
                {
                    return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                }
            }
        }

        // send from deck
        List<int> checkList = new List<int> { CardId.BrandedInHighSpirits, CardId.BrandedOpening, CardId.BrightestBlazingBrandedKing, CardId.BrandedBeast, CardId.BrandedLost };
        foreach (int checkId in checkList)
        {
            ClientCard target = cards.FirstOrDefault(c => c.IsCode(checkId) && c.Location == CardLocation.Deck);
            if (target != null)
            {
                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
            }
        }
        return Util.CheckSelectCount(Util.ShuffleList(cards), cards, min, max);
    }
}
