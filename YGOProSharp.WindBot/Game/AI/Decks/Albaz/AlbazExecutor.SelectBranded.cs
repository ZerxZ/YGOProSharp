namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
    private IList<ClientCard> SelectForGoldSarcophagus(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        GoldSarcophagusTarget(cards, out ClientCard sarcophagusTarget);
        if (sarcophagusTarget != null)
        {
            return Util.CheckSelectCount(new List<ClientCard> { sarcophagusTarget }, cards, min, max);
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForFoolishBurial(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        FoolishBurialTarget(cards, out ClientCard burialTarget);
        if (burialTarget != null)
        {
            return Util.CheckSelectCount(new List<ClientCard> { burialTarget }, cards, min, max);
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForBrandedInHighSpirits(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        // confirm
        if (hint == HintMsg.Confirm)
        {
            if (Duel.Phase == DuelPhase.End && Bot.HasInMonstersZone(CardId.GuidingQuemTheVirtuous))
            {
                ClientCard cartesia = cards.FirstOrDefault(c => c.IsOriginalCode(CardId.BlazingCartesiaTheVirtuous));
                if (cartesia != null)
                {
                    fusionTarget = cartesia;
                    return Util.CheckSelectCount(new List<ClientCard> { cartesia }, cards, min, max);
                }
            }
            bool activatingShroudedFlag = Duel.CurrentChain.Any(c => c.IsOriginalCode(CardId.AlbionTheShroudedDragon) && c.Location == CardLocation.Hand);
            if (activatingShroudedFlag)
            {
                ClientCard shrouded = cards.FirstOrDefault(c => c.IsOriginalCode(CardId.AlbionTheShroudedDragon));
                if (shrouded != null)
                {
                    fusionTarget = shrouded;
                    return Util.CheckSelectCount(new List<ClientCard> { shrouded }, cards, min, max);
                }
            }
            List<int> discardIdList = new List<int> {
                CardId.BystialSaronir, CardId.AlbionTheShroudedDragon, CardId.TheBystialLubellion, CardId.BlazingCartesiaTheVirtuous,
                CardId.FallenOfAlbaz, CardId.TriBrigadeMercourier
            };
            foreach (int discardId in discardIdList)
            {
                ClientCard target = cards.FirstOrDefault(c => c.IsOriginalCode(discardId));
                if (target != null)
                {
                    // lubellion check
                    if (discardId == CardId.TheBystialLubellion && Duel.Player == 0 && (Duel.Phase <= DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                        && Bot.HasInDeck(CardId.BystialSaronir) && !activatedCardIdList.Contains(CardId.TheBystialLubellion))
                    {
                        continue;
                    }
                    fusionTarget = target;
                    return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                }
            }
        }
        // discard
        if (hint == HintMsg.ToGrave)
        {
            List<int> discardIdList = new List<int> {
                CardId.AlbionTheBrandedDragon, CardId.TitanikladTheAshDragon, CardId.RindbrummTheStrikingDragon, CardId.AlbaLenatusTheAbyssDragon,
                CardId.GranguignolTheDuskDragon
            };
            foreach (int discardId in discardIdList)
            {
                if (sendToGYThisTurn.Any(c => c.IsOriginalCode(discardId))) continue;
                ClientCard target = cards.FirstOrDefault(c => c.IsOriginalCode(discardId));
                if (target != null)
                {
                    return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                }
            }
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForBrandedOpening(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.OperateCard)
        {
            Dictionary<int, Func<bool>> openingCheckDict = new Dictionary<int, Func<bool>>{
                {CardId.AluberTheJesterOfDespia, () => !activatedCardIdList.Contains(CardId.AluberTheJesterOfDespia) && !DefaultCheckWhetherCardIdIsNegated(CardId.AluberTheJesterOfDespia)
                    && !(CheckWhetherCanSummon() && Bot.HasInHand(CardId.AluberTheJesterOfDespia))},
                {CardId.GuidingQuemTheVirtuous, () => true },
                {CardId.DespianTragedy, () => true }
            };
            foreach (KeyValuePair<int, Func<bool>> pair in openingCheckDict)
            {
                ClientCard target = cards.FirstOrDefault(card => card.IsCode(pair.Key));
                if (target != null && pair.Value())
                {
                    return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                }
            }
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForBrandedInRed(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.SpSummon)
        {
            // filter normal material
            List<ClientCard> materialList = Bot.MonsterZone.Where(c => c != null && c.GetDefensePower() <= 2500 && !c.IsCode(cannotBeFusionMaterialIdList)).ToList();
            materialList.AddRange(Bot.Hand.Where(c => c.IsMonster()
                && !(CheckWhetherCanSummon() &&
                    ((!activatedCardIdList.Contains(CardId.AluberTheJesterOfDespia) && c.IsCode(CardId.AluberTheJesterOfDespia))
                    || (!activatedCardIdList.Contains(CardId.SpringansKitt) && c.IsCode(CardId.SpringansKitt)))
                    )
                )
            );

            BrandedInRedFusionCheck(cards, 0, materialList, brandedInRedMaterialList, out ClientCard _fusionTarget, out _);
            if (_fusionTarget != null)
            {
                fusionTarget = _fusionTarget;
                return Util.CheckSelectCount(new List<ClientCard> { fusionTarget }, cards, min, max);
            }

        }
        if (hint == HintMsg.FusionMaterial)
        {
            List<ClientCard> mustSelectMaterialList = brandedInRedMaterialList.Intersect(cards).ToList();
            if (mustSelectMaterialList != null && mustSelectMaterialList.Count > 0)
            {
                selectedFusionMaterial.Add(mustSelectMaterialList[0]);
                return Util.CheckSelectCount(mustSelectMaterialList, cards, min, max);
            }

            ClientCard selectTarget = cards
                .Where(c => c.Attack <= 2500 && !(CheckWhetherCanSummon() &&
                    ((!activatedCardIdList.Contains(CardId.AluberTheJesterOfDespia) && c.IsCode(CardId.AluberTheJesterOfDespia))
                    || (!activatedCardIdList.Contains(CardId.SpringansKitt) && c.IsCode(CardId.SpringansKitt)))
                    )
                )
                .OrderBy(c => c.GetDefensePower()).FirstOrDefault();
            if (selectTarget != null)
            {
                selectedFusionMaterial.Add(selectTarget);
                return Util.CheckSelectCount(new List<ClientCard> { selectTarget }, cards, min, max);
            }
            selectTarget = cards.OrderBy(c => c.GetDefensePower()).FirstOrDefault();
            if (selectTarget != null)
            {
                selectedFusionMaterial.Add(selectTarget);
                return Util.CheckSelectCount(new List<ClientCard> { selectTarget }, cards, min, max);
            }
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForBrightestBlazingBrandedKing(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.Faceup)
        {
            List<int> targetIdList = new List<int>
            {
                CardId.MirrorjadeTheIcebladeDragon, CardId.AlbionTheSanctifireDragon, CardId.RindbrummTheStrikingDragon
            };
            List<Func<ClientCard, bool>> funcList = new List<Func<ClientCard, bool>>
            {
                (c) => Duel.CurrentChain.Contains(c),
                (c) => true
            };
            foreach (Func<ClientCard, bool> func in funcList)
            {
                List<ClientCard> chainedList = cards.Where(c => func(c)).ToList();
                if (chainedList.Count > 0)
                {
                    foreach (int checkId in targetIdList)
                    {
                        ClientCard target = chainedList.FirstOrDefault(c => c.IsOriginalCode(checkId));
                        if (target != null)
                        {
                            return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                        }
                    }
                    ClientCard otherChainTarget = chainedList.FirstOrDefault(c => Duel.CurrentChain.Contains(c));
                    if (otherChainTarget != null)
                    {
                        return Util.CheckSelectCount(new List<ClientCard> { otherChainTarget }, cards, min, max);
                    }
                }
            }
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForBrandedRetribution(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        ClientCard searing = cards.FirstOrDefault(c => c.IsCode(CardId.LubellionTheSearingDragon));
        if (searing != null)
        {
            selectedFusionMaterial.Add(searing);
            return Util.CheckSelectCount(new List<ClientCard> { searing }, cards, min, max);
        }
        List<int> checkIdList = new List<int> { CardId.AlbionTheBrandedDragon, CardId.MirrorjadeTheIcebladeDragon, CardId.TitanikladTheAshDragon, CardId.AlbaLenatusTheAbyssDragon,
            CardId.AlbionTheSanctifireDragon, CardId.SprindTheIrondashDragon};
        foreach (int checkId in checkIdList)
        {
            List<ClientCard> gravePriorityList = cards.Where(c => c != null && c.IsCode(checkId) && c.Location == CardLocation.Grave && !CheckWhetherShouldKeepInGrave(c)).ToList();
            if (gravePriorityList.Count > 0)
            {
                selectedFusionMaterial.Add(gravePriorityList[0]);
                return Util.CheckSelectCount(new List<ClientCard> { gravePriorityList[0] }, cards, min, max);
            }
        }
        List<ClientCard> graveList = cards.Where(c => c != null && c.Location == CardLocation.Grave).ToList();
        if (graveList.Count > 0)
        {
            selectedFusionMaterial.Add(graveList[0]);
            return Util.CheckSelectCount(new List<ClientCard> { graveList[0] }, cards, min, max);
        }
        ClientCard monsterOnField = cards.Where(c => c != null && c.Location == CardLocation.MonsterZone).OrderBy(c => c.GetDefensePower()).FirstOrDefault();
        if (monsterOnField != null)
        {
            selectedFusionMaterial.Add(monsterOnField);
            return Util.CheckSelectCount(new List<ClientCard> { monsterOnField }, cards, min, max);
        }
        return SelectFallback(prompt);
    }
}
