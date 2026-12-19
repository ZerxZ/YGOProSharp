namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
    private IList<ClientCard> SelectForTheBystialLubellion(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        Dictionary<int, Func<bool>> lubellionCheckDict = new Dictionary<int, Func<bool>>();
        if (hint == HintMsg.ToField)
        {
            lubellionCheckDict.Add(CardId.BrandedLost, () => {
                bool fusionFlag = Bot.HasInHandOrHasInMonstersZone(CardId.BlazingCartesiaTheVirtuous);
                if (!activatedCardIdList.Contains(CardId.BrandedFusion))
                {
                    if (Bot.HasInHand(CardId.BrandedFusion) || (!summoned && Bot.HasInDeck(CardId.BrandedFusion) && Bot.HasInHand(new int[] {
                CardId.AluberTheJesterOfDespia, CardId.SpringansKitt
            })))
                    {
                        fusionFlag = true;
                    }
                }
                fusionFlag |= !summoned && Bot.HasInHand(CardId.FallenOfAlbaz) && CheckAlbazFusion();
                fusionFlag |= Bot.HasInHandOrInSpellZone(CardId.BrandedInWhite) && BrandedInWhiteActivateCheck();
                fusionFlag |= Bot.HasInHandOrInSpellZone(CardId.BrandedInRed) && BrandedInRedActivateCheck() != null;

                return fusionFlag;
            });
            lubellionCheckDict.Add(CardId.BrandedBeast, () => true);
        }
        else if (hint == HintMsg.AddToHand)
        {
            lubellionCheckDict.Add(CardId.BystialSaronir, () => true);
        }

        foreach (KeyValuePair<int, Func<bool>> pair in lubellionCheckDict)
        {
            ClientCard target = cards.FirstOrDefault(c => c.Id == pair.Key);
            if (target != null && pair.Value())
            {
                SelectSTPlace(target, false);
                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
            }
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForFallenOfAlbaz(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.SpSummon)
        {
            List<int> fusionTargetIdList = new List<int> {
                CardId.MirrorjadeTheIcebladeDragon, CardId.AlbaLenatusTheAbyssDragon, CardId.AlbionTheBrandedDragon, CardId.AlbionTheSanctifireDragon,
                CardId.LubellionTheSearingDragon, CardId.BorreloadFuriousDragon, CardId.TitanikladTheAshDragon, CardId.RindbrummTheStrikingDragon
            };
            foreach (int targetId in fusionTargetIdList)
            {
                if (targetId == CardId.LubellionTheSearingDragon && Bot.Hand.Count == 0) continue;
                ClientCard target = cards.FirstOrDefault(c => c.IsCode(targetId));
                if (target != null)
                {
                    fusionTarget = target;
                    return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                }
            }
        }
        if (hint == HintMsg.FusionMaterial)
        {
            if (cards.Count == 1)
            {
                selectedFusionMaterial.AddRange(cards);
                return Util.CheckSelectCount(cards, cards, min, max);
            }
            // select best enemy monster
            List<ClientCard> sortedResult = cards.OrderByDescending(card => card.GetDefensePower()).ToList();
            selectedFusionMaterial.Add(sortedResult[0]);
            return Util.CheckSelectCount(sortedResult, cards, min, max);
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForGuidingQuemTheVirtuous(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        ClientCard quemDumpCard;
        GetQuemSendToGraveTargetId(out quemDumpCard, cards);
        if (quemDumpCard != null)
            return Util.CheckSelectCount(new List<ClientCard> { quemDumpCard }, cards, min, max);
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForBlazingCartesiaTheVirtuous(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.SpSummon)
        {
            // fix material list
            cartesiaMaterialList = cartesiaMaterialList.Where(c => c != null && (c.Location == CardLocation.MonsterZone || c.Location == CardLocation.Hand)).ToList();

            // filter normal material
            List<ClientCard> materialList = Bot.MonsterZone.Where(c => c != null && c.GetDefensePower() <= 2500 && !c.IsCode(cannotBeFusionMaterialIdList)).ToList();
            materialList.AddRange(Bot.Hand.Where(c => c.IsMonster()
                && !(CheckWhetherCanSummon() &&
                    ((!activatedCardIdList.Contains(CardId.AluberTheJesterOfDespia) && c.IsCode(CardId.AluberTheJesterOfDespia))
                    || (!activatedCardIdList.Contains(CardId.SpringansKitt) && c.IsCode(CardId.SpringansKitt)))
                    )
                )
            );

            if (cartesiaSummonGoal > 0)
            {
                BlazingCartesiaTheVirtuousFusionCheck(cards, cartesiaSummonGoal, materialList, cartesiaMaterialList, out ClientCard _fusionTarget1, out _);
                if (_fusionTarget1 != null)
                {
                    fusionTarget = _fusionTarget1;
                    return Util.CheckSelectCount(new List<ClientCard> { fusionTarget }, cards, min, max);
                }
            }
            BlazingCartesiaTheVirtuousFusionCheck(cards, 0, materialList, cartesiaMaterialList, out ClientCard _fusionTarget2, out _);
            if (_fusionTarget2 != null)
            {
                fusionTarget = _fusionTarget2;
                return Util.CheckSelectCount(new List<ClientCard> { fusionTarget }, cards, min, max);
            }

        }
        if (hint == HintMsg.FusionMaterial)
        {
            List<ClientCard> mustSelectMaterialList = cartesiaMaterialList.Intersect(cards).ToList();
            if (mustSelectMaterialList != null && mustSelectMaterialList.Count > 0)
            {
                selectedFusionMaterial.Add(mustSelectMaterialList[0]);
                return Util.CheckSelectCount(mustSelectMaterialList, cards, min, max);
            }

            ClientCard lubellion = cards.FirstOrDefault(c => c != null && c.IsCode(CardId.TheBystialLubellion) && c.Location == CardLocation.MonsterZone);
            if (lubellion != null && !Bot.HasInHandOrInSpellZone(CardId.BrandedBeast))
            {
                if (activatedCardIdList.Contains(CardId.TheBystialLubellion + 1) || !Bot.HasInDeck(CardId.BrandedLost, CardId.BrandedBeast))
                {
                    if (Util.IsTurn1OrMain2() || Enemy.MonsterZone.Count(c => c != null && c.GetDefensePower() < 2500) > 0)
                    {
                        return Util.CheckSelectCount(new List<ClientCard> { lubellion }, cards, min, max);
                    }
                }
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
}
