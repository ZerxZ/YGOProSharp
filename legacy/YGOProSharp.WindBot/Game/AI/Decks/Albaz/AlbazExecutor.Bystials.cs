namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
    public bool TheBystialLubellionSpSummon()
    {
        if (Card.Location == CardLocation.Hand)
        {
            return false;
        }
        ClientCard costTarget = TheBystialLubellionSpSummonCost(Bot.GetMonsters());
        if (costTarget != null)
        {
            theBystialLubellionSelecting = true;
            activatedCardIdList.Add(Card.Id - 1);
            return true;
        }
        return false;
    }

    public ClientCard TheBystialLubellionSpSummonCost(IList<ClientCard> costList)
    {
        Dictionary<int, Func<ClientCard, bool>> checkDict = new Dictionary<int, Func<ClientCard, bool>>{
            {CardId.AlbionTheBrandedDragon, (card) => sendToGYThisTurn.All(c => !c.IsCode(CardId.AlbionTheBrandedDragon))},
            {CardId.BystialSaronir, (card) => !activatedCardIdList.Contains(CardId.BystialSaronir + 1) && !DefaultCheckWhetherBotWillBeBanished(card) },
            {CardId.TitanikladTheAshDragon, (card) => Util.IsTurn1OrMain2() || card.GetDefensePower() < 2500 },
            {CardId.AlbaLenatusTheAbyssDragon, (card) => Util.IsTurn1OrMain2() || card.IsDisabled() || card.GetDefensePower() < 2500 },
            {CardId.AlbionTheShroudedDragon, (card) => Util.IsTurn1OrMain2() || card.GetDefensePower() < 2500 },
            {CardId.BorreloadFuriousDragon, (card) => card.IsDisabled() && Bot.HasInDeck(CardId.BrandedBeast, CardId.BrandedLost) },
        };

        foreach (KeyValuePair<int, Func<ClientCard, bool>> pair in checkDict)
        {
            List<ClientCard> targetList = costList.Where(card => card.IsCode(pair.Key)).ToList();
            foreach (ClientCard target in targetList)
            {
                if (target != null && pair.Value(target))
                {
                    return target;
                }
            }
        }
        return null;
    }

    public bool TheBystialLubellionActivate()
    {
        if (CheckWhetherNegated(true, Card.Location == CardLocation.MonsterZone, CardType.Monster)) return false;
        if (Card.Location == CardLocation.Hand)
        {
            activatedCardIdList.Add(Card.Id);
        } else
        {
            activatedCardIdList.Add(Card.Id + 1);
        }
        return true;
    }

    public bool AlbionTheShroudedDragonActivate()
    {
        if (CheckWhetherNegated(true, false, CardType.Monster) || DefaultCheckWhetherBotWillBeBanished(CardType.Spell | CardType.Trap, CardLocation.Hand | CardLocation.Deck)) return false;
        bool checkFlag = Bot.HasInDeck(CardId.BrandedRetribution, CardId.BrandedOpening, CardId.BrightestBlazingBrandedKing, CardId.BrandedInHighSpirits);
        if (Bot.HasInGraveyard(CardId.BrandedRetribution))
        {
            checkFlag |= Bot.HasInDeck(CardId.BrandedFusion, CardId.BrandedBeast, CardId.BrandedInRed, CardId.BrandedInWhite, CardId.BrandedLost);
        }
        if (Bot.HasInSpellZone(CardId.BrandedBeast))
        {
            checkFlag |= Bot.HasInDeck(CardId.BrandedLost);
        }
        if (Card.Location == CardLocation.Grave)
        {
            checkFlag |= Bot.HasInDeck(CardId.BrandedInWhite);
        }
        // for abyss dragon
        if (FallenOfAlbazSetCheck() && (summoned || !Bot.HasInHand(new List<int> { CardId.FallenOfAlbaz, CardId.BrandedInHighSpirits })))
        {
            checkFlag |= Bot.HasInHand(new List<int> { CardId.BrandedBeast, CardId.BrandedInHighSpirits, CardId.BrandedInWhite, CardId.BrandedInRed, CardId.BrandedLost, CardId.BrandedOpening, CardId.BrandedRetribution, CardId.BrightestBlazingBrandedKing });
        }

        if (checkFlag)
        {
            activatedCardIdList.Add(Card.Id);
            albionTheShroudedDragonSelecting = true;
            return true;
        }
        return false;
    }

    public bool BystialSaronirActivate()
    {
        if (CheckWhetherNegated(true, false, CardType.Monster)) return false;
        // banish & spsummon
        if (Card.Location == CardLocation.Hand)
        {
            // banish enemy target
            if (Util.GetLastChainCard() != null && Duel.LastChainPlayer == 1)
            {
                List<ClientCard> chainTargetList = Duel.LastChainTargets.Where(c => CheckBystialCanBanish(c)).ToList();
                if (chainTargetList.Count > 0)
                {
                    AI.SelectCard(chainTargetList);
                    currentDestroyCardList.Add(chainTargetList[0]);
                    activatedCardIdList.Add(Card.Id);
                    return true;
                }
            }

            List<ClientCard> enemyChainList = Duel.CurrentChain.Where(c => c != null && c.Controller == 1 && CheckBystialCanBanish(c) && !currentDestroyCardList.Contains(c))
                .OrderByDescending(c => c.GetDefensePower()).ToList();
            if (enemyChainList.Count > 0)
            {
                AI.SelectCard(enemyChainList);
                currentDestroyCardList.Add(enemyChainList[0]);
                activatedCardIdList.Add(Card.Id);
                return true;
            }

            // banish cards with effect
            if (!CheckShouldNoMoreSpSummon(CardLocation.Hand))
            {
                ClientCard mercourier = Bot.Graveyard.FirstOrDefault(c => c != null && c.IsCode(CardId.TriBrigadeMercourier));
                if (mercourier != null && !activatedCardIdList.Contains(CardId.TriBrigadeMercourier + 1))
                {
                    AI.SelectCard(mercourier);
                    currentDestroyCardList.Add(mercourier);
                    activatedCardIdList.Add(Card.Id);
                    return true;
                }
                ClientCard tragedy = Bot.Graveyard.FirstOrDefault(c => c != null && c.IsCode(CardId.DespianTragedy));
                if (tragedy != null && !activatedCardIdList.Contains(CardId.DespianTragedy))
                {
                    AI.SelectCard(tragedy);
                    currentDestroyCardList.Add(tragedy);
                    activatedCardIdList.Add(Card.Id);
                    return true;
                }
                if (Bot.HasInGraveyard(CardId.TheBystialLubellion) && !activatedCardIdList.Contains(CardId.TheBystialLubellion)
                    && Duel.Player == 0 && Bot.HasInDeck(CardId.BrandedLost, CardId.BrandedBeast)
                    && CurrentTiming == -1)
                {
                    List<ClientCard> targetList = Enemy.Graveyard.Where(c => c != null && CheckBystialCanBanish(c)).OrderByDescending(card => card.Attack).ToList();
                    targetList.AddRange(Bot.Graveyard
                        .Where(c => c != null && CheckBystialCanBanish(c) && !c.IsCode(CardId.TheBystialLubellion) && !CheckWhetherShouldKeepInGrave(c))
                        .OrderBy(card => card.Attack).ToList()
                        );
                    if (targetList.Count > 0)
                    {
                        AI.SelectCard(targetList);
                        currentDestroyCardList.Add(targetList[0]);
                        activatedCardIdList.Add(Card.Id);
                        return true;
                    }
                }
            }

            // defense
            if (Bot.UnderAttack && Bot.BattlingMonster == null)
            {
                List<ClientCard> targetList = Enemy.Graveyard.Where(c => CheckBystialCanBanish(c)).OrderByDescending(c => c.GetDefensePower()).ToList();
                targetList.AddRange(Bot.Graveyard.Where(c => CheckBystialCanBanish(c)).OrderBy(c => c.GetDefensePower()));
                if (targetList.Count > 0)
                {
                    AI.SelectCard(targetList);
                    currentDestroyCardList.Add(targetList[0]);
                    activatedCardIdList.Add(Card.Id);
                    return true;
                }
            }

            // trigger beast
            if (Duel.Player == 1 && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                && !activatedCardIdList.Contains(CardId.BrandedBeast) && Bot.SpellZone.Any(c => c != null && c.IsCode(CardId.BrandedBeast) && (c.IsFacedown() || !c.IsDisabled()))
                && !Bot.MonsterZone.Any(c => c != null && c.IsFaceup() && c.HasSetcode(SetcodeBystial)))
            {
                List<ClientCard> dangerList = GetProblematicEnemyCardList(true, false, CardType.Trap);
                if (dangerList.Count > 0)
                {
                    List<ClientCard> targetList = Enemy.Graveyard.Where(c => CheckBystialCanBanish(c)).OrderByDescending(c => c.GetDefensePower()).ToList();
                    targetList.AddRange(Bot.Graveyard.Where(c => CheckBystialCanBanish(c)).OrderBy(c => c.GetDefensePower()));
                    if (targetList.Count > 0)
                    {
                        AI.SelectCard(targetList);
                        currentDestroyCardList.Add(targetList[0]);
                        activatedCardIdList.Add(Card.Id);
                        return true;
                    }
                }
            }

        }
        // send to GY
        if (Card.Location == CardLocation.Grave && !DefaultCheckWhetherBotWillBeBanished(CardType.Spell | CardType.Trap, CardLocation.Deck))
        {
            if (Bot.HasInGraveyard(CardId.BrandedRetribution))
            {
                activatedCardIdList.Add(Card.Id + 1);
                return true;
            } else if (Bot.HasInDeck(CardId.TheBystialLubellion, CardId.BrandedRetribution, CardId.BrandedInHighSpirits, CardId.BrightestBlazingBrandedKing, CardId.BrandedOpening))
            {
                activatedCardIdList.Add(Card.Id + 1);
                return true;
            }
        }
        return false;
    }

    public bool CheckBystialCanBanish(ClientCard c)
    {
        return c != null && c.Location == CardLocation.Grave && c.IsMonster() && c.HasAttribute(CardAttribute.Light | CardAttribute.Dark);
    }
}
