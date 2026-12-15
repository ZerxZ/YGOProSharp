namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
    private IList<ClientCard> SelectForGuardianChimera(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<ClientCard> targetList = new List<ClientCard>();

        targetList.AddRange(GetProblematicEnemyCardList(false, false, CardType.Monster));
        int bestBotPower = Util.GetBestPower(Bot);
        targetList.AddRange(Enemy.MonsterZone.Where(c => c != null && !targetList.Contains(c) && c.GetDefensePower() >= bestBotPower).OrderByDescending(c => c.GetDefensePower()));
        targetList.AddRange(Util.ShuffleList(enemyPlaceThisTurn));

        return Util.CheckSelectCount(targetList, cards, min, max);
    }

    private IList<ClientCard> SelectForAlbionTheSanctifireDragon(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == Util.GetStringId(CardId.AlbionTheSanctifireDragon, 1))
        {
            ClientCard albaz = cards.FirstOrDefault(c => c.IsOriginalCode(CardId.FallenOfAlbaz));
            if (albaz != null && CheckAlbazFusion())
            {
                return Util.CheckSelectCount(new List<ClientCard> { albaz }, cards, min, max);
            }

            ClientCard floogate = cards.Where(c => c.IsFloodgate()).OrderByDescending(c => c.GetDefensePower()).FirstOrDefault();
            if (floogate != null)
            {
                return Util.CheckSelectCount(new List<ClientCard> { floogate }, cards, min, max);
            }

            return Util.CheckSelectCount(cards.OrderByDescending(c => c.GetDefensePower()).ToList(), cards, min, max);
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForMirrorjadeTheIcebladeDragon(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<ClientCard> floodgateList = Util.ShuffleList(cards.Where(c => c.Controller == 1 && c.IsFloodgate()).ToList());
        if (floodgateList.Count > 0)
        {
            return Util.CheckSelectCount(floodgateList, cards, min, max);
        }

        List<ClientCard> extraMonsterList = cards.Where(c => c.Controller == 1 && (
            c.HasType(CardType.Fusion | CardType.Ritual | CardType.Synchro | CardType.Xyz)
                || (c.HasType(CardType.Link) && c.LinkCount >= 2))).OrderByDescending(c => c.GetDefensePower()).ToList();
        if (extraMonsterList.Count > 0)
        {
            return Util.CheckSelectCount(extraMonsterList, cards, min, max);
        }

        ClientCard worstBotMonster = Util.GetWorstBotMonster();
        int worstBotPower = worstBotMonster == null ? 0 : worstBotMonster.GetDefensePower();
        List<ClientCard> betterMonsterList = cards.Where(c => c.Controller == 1 && c.GetDefensePower() >= worstBotPower).OrderByDescending(c => c.GetDefensePower()).ToList();
        if (betterMonsterList.Count > 0)
        {
            return Util.CheckSelectCount(betterMonsterList, cards, min, max);
        }

        List<ClientCard> dangerMonsterList = cards.Where(c => c.Controller == 1 && (c.IsMonsterDangerous() || c.IsMonsterInvincible()))
            .OrderByDescending(c => c.GetDefensePower()).ToList();
        if (dangerMonsterList.Count > 0)
        {
            return Util.CheckSelectCount(dangerMonsterList, cards, min, max);
        }

        List<ClientCard> allEnemyMonsterList = cards.Where(c => c.Controller == 1).OrderByDescending(c => c.IsFacedown() ? 0 : c.GetDefensePower()).ToList();
        if (allEnemyMonsterList.Count > 0)
        {
            return Util.CheckSelectCount(allEnemyMonsterList, cards, min, max);
        }

        ClientCard botMonsterWithEffect = cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(new[] { CardId.DespianTragedy, CardId.TriBrigadeMercourier }));
        if (botMonsterWithEffect != null)
        {
            return Util.CheckSelectCount(new List<ClientCard> { botMonsterWithEffect }, cards, min, max);
        }
        ClientCard botLubellion = cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(CardId.TheBystialLubellion));
        if (botLubellion != null)
        {
            return Util.CheckSelectCount(new List<ClientCard> { botLubellion }, cards, min, max);
        }

        List<ClientCard> allBotMonster = cards.Where(c => c.Controller == 0).OrderBy(c => c.IsFacedown() ? 0 : c.GetDefensePower()).ToList();
        if (allBotMonster.Count > 0)
        {
            return Util.CheckSelectCount(allBotMonster, cards, min, max);
        }
        return SelectFallback(prompt);
    }

    private IList<ClientCard> SelectForLubellionTheSearingDragon(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, cancelable) = prompt;
        if (hint == HintMsg.SpSummon)
        {
            LubellionTheSearingDragonFusionTarget(cards, out ClientCard target);
            if (target != null)
            {
                fusionTarget = target;
                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
            }
        }
        if (hint == HintMsg.FusionMaterial && fusionTarget != null)
        {
            if (fusionTarget.IsCode(CardId.BorreloadFuriousDragon))
            {
                // select 2 dark dragon monster
                List<Func<ClientCard, bool>> furiousFuncList = new List<Func<ClientCard, bool>>
            {
                (c) => c.IsFaceup() && c.Location == CardLocation.Removed && c.IsCode(CardId.AlbionTheBrandedDragon),
                (c) => c.IsFaceup() && c.Location == CardLocation.Removed && c.IsCode(CardId.FallenOfAlbaz),
                (c) => c.Location == CardLocation.Grave && c.IsCode(CardId.AlbionTheBrandedDragon) && !CheckWhetherShouldKeepInGrave(c),
                (c) => c.IsFaceup() && c.Location == CardLocation.Removed && c.IsCode(CardId.TitanikladTheAshDragon),
                (c) => c.IsFaceup() && c.Location == CardLocation.Removed,
                (c) => c.Location == CardLocation.Grave && !CheckWhetherShouldKeepInGrave(c),
                (c) => c.Location == CardLocation.Grave,
                (c) => c.Location == CardLocation.Hand || c.Location == CardLocation.MonsterZone
            };

                foreach (Func<ClientCard, bool> func in furiousFuncList)
                {
                    List<ClientCard> cardWithFunc = cards.Where(c => func(c)).OrderBy(c => c.GetDefensePower()).ToList();
                    if (cardWithFunc.Count > 0)
                    {
                        selectedFusionMaterial.Add(cardWithFunc[0]);
                        return Util.CheckSelectCount(new List<ClientCard> { cardWithFunc[0] }, cards, min, max);
                    }
                }
            }
            List<Func<ClientCard, bool>> funcList = new List<Func<ClientCard, bool>>
            {
                (c) => c.IsFaceup() && c.Location == CardLocation.Removed,
                (c) => c.Location == CardLocation.Grave && !CheckWhetherShouldKeepInGrave(c),
                (c) => c.IsCode(CardId.LubellionTheSearingDragon),
                (c) => c.Location == CardLocation.Grave,
                (c) => c.Location == CardLocation.MonsterZone,
                (c) => c.Location == CardLocation.Hand,
            };
            if (selectedFusionMaterial.Count == 0)
            {
                if (fusionTarget.IsOriginalCode(CardId.DespianQuaeritis))
                {
                    foreach (Func<ClientCard, bool> func in funcList)
                    {
                        List<ClientCard> cardsWithFunc = cards.Where(c => func(c) && c.HasSetcode(SetcodeDespain)).OrderBy(c => c.GetDefensePower()).ToList();
                        if (cardsWithFunc.Count > 0)
                        {
                            selectedFusionMaterial.Add(cardsWithFunc[0]);
                            return Util.CheckSelectCount(cardsWithFunc, cards, min, max);
                        }
                    }
                }
                if (fusionTarget.IsCode(albazFusionMonster))
                {
                    foreach (Func<ClientCard, bool> func in funcList)
                    {
                        List<ClientCard> cardsWithFunc = cards.Where(c => func(c) && c.IsCode(CardId.FallenOfAlbaz)).OrderBy(c => c.GetDefensePower()).ToList();
                        if (cardsWithFunc.Count > 0)
                        {
                            selectedFusionMaterial.Add(cardsWithFunc[0]);
                            return Util.CheckSelectCount(cardsWithFunc, cards, min, max);
                        }
                    }
                }
            }
            if (fusionTarget.IsCode(CardId.AlbaLenatusTheAbyssDragon))
            {
                // select non-albaz
                if (selectedFusionMaterial.Count > 0)
                {
                    funcList = new List<Func<ClientCard, bool>>
                {
                    (c) => c.IsFaceup() && c.Location == CardLocation.Removed,
                    (c) => c.Location == CardLocation.Grave && !CheckWhetherShouldKeepInGrave(c),
                    (c) => c.IsCode(CardId.LubellionTheSearingDragon),
                };
                }
            }
            foreach (Func<ClientCard, bool> func in funcList)
            {
                List<ClientCard> cardsWithFunc = cards.Where(c => func(c)).OrderBy(c => c.GetDefensePower()).ToList();
                if (cardsWithFunc.Count > 0)
                {
                    selectedFusionMaterial.Add(cardsWithFunc[0]);
                    return Util.CheckSelectCount(cardsWithFunc, cards, min, max);
                }
            }
            if (fusionTarget.IsOriginalCode(CardId.AlbaLenatusTheAbyssDragon) && cancelable)
            {
                return null;
            }
        }
        return SelectFallback(prompt);
    }
}
