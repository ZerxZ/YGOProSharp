namespace WindBot.Game.AI.Decks;

public partial class LabrynthExecutor
{
    public bool AshBlossomActivate()
    {
        if (CheckWhetherNegated() || !CheckLastChainShouldNegated()) return false;
        if (Util.GetLastChainCard().IsCode(_CardId.MaxxC)) return false;
        if (DefaultAshBlossomAndJoyousSpring())
        {
            if (Util.GetLastChainCard().Location == CardLocation.MonsterZone) currentNegateMonsterList.Add(Util.GetLastChainCard());
            return true;
        }
        return false;
    }

    public bool MaxxCActivate()
    {
        if (CheckWhetherNegated(true) || Duel.LastChainPlayer == 0) return false;
        return DefaultMaxxC();
    }

    public bool FurnitureSetWelcomeActivate()
    {
        if (furnitureActivating && (Card.Location == CardLocation.Hand || !DefaultOnBecomeTarget())) return false;
        if (Util.ChainContainsCard(new int[]{ _CardId.DivineArsenalAAZEUS_SkyThunder, _CardId.EvenlyMatched, _CardId.EvilswarmExcitonKnight })) return false;

        if (CheckWhetherNegated()) return false;
        if (Card.Location != CardLocation.Grave)
        {
            bool becomeTarget = Card.Location == CardLocation.MonsterZone && DefaultOnBecomeTarget() && !escapeTargetList.Contains(Card);
            bool lackUnimportantCost = Bot.GetSpells().Any(card => card.IsFacedown() && card.IsCode(CardId.WelcomeLabrynth, CardId.BigWelcomeLabrynth));
            if (lackUnimportantCost)
            {
                List<ClientCard> handCost = Bot.Hand.Where(card => card != Card).ToList();
                lackUnimportantCost &= handCost.Count() <= 2 && handCost.All(card => card.IsCode(_CardId.MaxxC, _CardId.AshBlossom));
            }
            bool activateFlag = becomeTarget;
            // set big welcome for lovely
            bool canActivateSetBigWelcomeThisTurn = Bot.HasInDeck(CardId.BigWelcomeLabrynth) && cooclockAffected && !activatedCardIdList.Contains(CardId.BigWelcomeLabrynth)
                && (Bot.HasInMonstersZone(CardId.LovelyLabrynthOfTheSilverCastle, true, false, true) || CheckBigWelcomeCanSpSummon(CardId.LovelyLabrynthOfTheSilverCastle))
                && (!Bot.GetSpells().Any(card => card.IsFacedown() && card.IsCode(CardId.BigWelcomeLabrynth) && !setTrapThisTurn.Contains(card)))
                && (
                    Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasSetcode(SetcodeLabrynth))
                    || (Bot.HasInGraveyard(CardId.LabrynthCooclock) && !activatedCardIdList.Contains(CardId.LabrynthCooclock + 1))
                    || (Bot.HasInHand(CardId.LadyLabrynthOfTheSilverCastle) && !activatedCardIdList.Contains(CardId.LadyLabrynthOfTheSilverCastle))
                );
            if (canActivateSetBigWelcomeThisTurn && ShouldSetBigWelcome())
            {
                bool force = becomeTarget | GetProblematicEnemyCardList(false).Count() > 0;
                ClientCard cost = FurnitureGetCost(force);
                if (cost != null)
                {
                    AI.SelectCard(cost);
                    AI.SelectNextCard(CardId.BigWelcomeLabrynth);
                    activatedCardIdList.Add(Card.Id);
                    furnitureActivating = true;
                    SelectSTPlace(null, true);
                    return true;
                }
            }
            bool keepOnField = (cooclockActivating || cooclockAffected) && activatedCardIdList.Contains(CardId.LabrynthCooclock + 1)
                && Card.Location == CardLocation.MonsterZone && !Bot.GetMonsters().Any(card => card.IsFaceup() && card != Card && card.HasSetcode(SetcodeLabrynth))
                && setTrapThisTurn.Count() > 0;
            // normal set
            activateFlag |= Duel.Phase > DuelPhase.Main2 && !lackUnimportantCost && !keepOnField;
            activateFlag |= Bot.HasInGraveyard(new List<int> { CardId.WelcomeLabrynth, CardId.BigWelcomeLabrynth })
                    && Bot.HasInHand(CardId.TransactionRollback) && !activatedCardIdList.Contains(CardId.TransactionRollback);
            if (Duel.CurrentChain.Any(card => card != null && card.Controller == 0 && card.IsCode(CardId.BigWelcomeLabrynth) && card.Location == CardLocation.SpellZone)
                && !(Bot.GetMonsterCount() == 1 && Card.Location == CardLocation.MonsterZone))
            {
                activateFlag |= !lackUnimportantCost && Bot.GetMonsters().Any(card => card != Card) && !Bot.HasInGraveyard(Card.Id) && !activatedCardIdList.Contains(Card.Id + 1);
            }
            // trigger cooclock to defense
            activateFlag |= !Util.ChainContainPlayer(0) && Duel.Player == 1 && Bot.UnderAttack && Bot.GetMonsterCount() == 0
                && Bot.HasInGraveyard(CardId.LabrynthCooclock) && !activatedCardIdList.Contains(CardId.LabrynthCooclock + 1)
                && !(Bot.HasInHand(CardId.LadyLabrynthOfTheSilverCastle) && !activatedCardIdList.Contains(CardId.LadyLabrynthOfTheSilverCastle));

            if (activateFlag)
            {
                ClientCard cost = FurnitureGetCost(becomeTarget);
                if (cost != null)
                {
                    AI.SelectCard(cost);
                    activatedCardIdList.Add(Card.Id);
                    furnitureActivating = true;
                    bool setWelcome = Bot.GetSpells().Any(card => card.IsFacedown() && card.IsCode(CardId.BigWelcomeLabrynth));
                    setWelcome |= Bot.GetMonsterCount() == 0 && !Bot.HasInHandOrInSpellZone(CardId.WelcomeLabrynth)
                        && (!Bot.HasInGraveyard(CardId.LabrynthCooclock) || activatedCardIdList.Contains(CardId.LabrynthCooclock + 1))
                        && ((Duel.Player == 0 && Duel.Phase > DuelPhase.Main2) || !Bot.Hand.Any(card => card != Card && card.Level <= 4));
                    if (setWelcome)
                    {
                        AI.SelectNextCard(CardId.WelcomeLabrynth);
                    } else {
                        AI.SelectNextCard(CardId.BigWelcomeLabrynth);
                    }
                    SelectSTPlace(null, true);
                    return true;
                }
            }
        }

        return false;
    }

    public ClientCard FurnitureGetCost(bool force = false, List<ClientCard> ignoreList = null)
    {
        if (ignoreList == null) ignoreList = new List<ClientCard>();
        // advance cost
        List<int> advancedCostIdList = new List<int>{
            CardId.TransactionRollback, CardId.LovelyLabrynthOfTheSilverCastle, CardId.AriasTheLabrynthButler, CardId.LabrynthChandraglier, CardId.LabrynthStovieTorbie,
            CardId.WelcomeLabrynth
        };
        foreach (int checkId in advancedCostIdList)
        {
            ClientCard cost = Bot.Hand.FirstOrDefault(card => !ignoreList.Contains(card) && card.IsCode(checkId) && card != Card);
            if (cost != null) return cost;
        }
        // dump cost
        List<ClientCard> canCostHand = Bot.Hand.Where(card => !ignoreList.Contains(card)).ToList();
        List<int> appearedCode = new List<int>(canCostHand.Count());
        foreach (ClientCard hand in canCostHand)
        {
            if (Duel.CurrentChain.Contains(hand)) continue;
            if (appearedCode.Contains(hand.Id)) return hand;
            appearedCode.Add(hand.Id);
        }
        List<int> costIdList = new List<int>{
            _CardId.InfiniteImpermanence, _CardId.DimensionalBarrier, CardId.UnchainedSoulOfSharvara, CardId.EscapeOfTheUnchained, CardId.DestructiveDarumaKarmaCannon,
            CardId.LabrynthCooclock, CardId.ArianeTheLabrynthServant, CardId.WelcomeLabrynth, CardId.PotOfExtravagance, CardId.LadyLabrynthOfTheSilverCastle
        };
        if (force) costIdList.AddRange(new List<int>{CardId.AriannaTheLabrynthServant, _CardId.AshBlossom, CardId.BigWelcomeLabrynth, _CardId.MaxxC});
        foreach (int checkId in costIdList)
        {
            ClientCard target = canCostHand.FirstOrDefault(card => !Duel.CurrentChain.Contains(card) && card.IsCode(checkId) && !Duel.CurrentChain.Contains(card));
            if (target != null) return target;
        }
        foreach (int checkId in costIdList)
        {
            ClientCard target = canCostHand.FirstOrDefault(card => card.IsCode(checkId) && !Duel.CurrentChain.Contains(card));
            if (target != null) return target;
        }

        return null;
    }

    public bool ShouldSetBigWelcome(bool checkArianna = true)
    {
        if (DefaultCheckWhetherBotWillBeBanished()) return false;
        bool shouldTriggerBigWelcomeFlag = GetProblematicEnemyCardList(false).Count() > 0;
        shouldTriggerBigWelcomeFlag |= Duel.Player == 1 && Duel.Phase > DuelPhase.Main2;
        shouldTriggerBigWelcomeFlag |= Duel.Player == 1 && GetProblematicEnemyCardList(false).Count() == 0 && GetProblematicEnemyMonster(selfType: CardType.Monster) == null
            && Enemy.Hand.Count() == 1;
        if (checkArianna) shouldTriggerBigWelcomeFlag |= Duel.Player == 0 && !summoned && Bot.HasInHandOrHasInMonstersZone(CardId.AriannaTheLabrynthServant)
            && !activatedCardIdList.Contains(CardId.AriannaTheLabrynthServant) && DefaultCheckWhetherBotCanSearch();
        shouldTriggerBigWelcomeFlag |= Duel.Player == 0 && Duel.Phase <= DuelPhase.Main2;
        return shouldTriggerBigWelcomeFlag;
    }

    public bool LabrynthCooclockActivate()
    {
        if (Card.Location == CardLocation.Hand)
        {
            bool shouldTriggerBigWelcomeFlag = false;
            if (Bot.HasInMonstersZone(CardId.LovelyLabrynthOfTheSilverCastle, true, false, true) || CheckBigWelcomeCanSpSummon(CardId.LovelyLabrynthOfTheSilverCastle)) {
                shouldTriggerBigWelcomeFlag |= ShouldSetBigWelcome();
            }
            shouldTriggerBigWelcomeFlag &= !activatedCardIdList.Contains(CardId.BigWelcomeLabrynth);
            if (shouldTriggerBigWelcomeFlag && !Bot.GetSpells().Any(card => card.IsFacedown() && !setTrapThisTurn.Contains(card) && card.IsCode(CardId.BigWelcomeLabrynth)))
            {
                // whether have labrynth to trigger cooclock
                bool haveBigWelcome = Duel.Player == 0 && Bot.HasInHand(CardId.BigWelcomeLabrynth)
                    && (Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasSetcode(SetcodeLabrynth)) || (!summoned && Bot.Hand.Any(card => card != Card && card.HasType(CardType.Monster) && card.Level <= 4 && card.HasSetcode(SetcodeLabrynth))));
                if (Bot.HasInDeck(CardId.BigWelcomeLabrynth))
                {
                    foreach (int checkId in new List<int> { CardId.LabrynthChandraglier, CardId.LabrynthStovieTorbie })
                    {
                        if (activatedCardIdList.Contains(checkId) || CheckCalledbytheGrave(checkId) > 0) continue;
                        if (Bot.HasInHand(checkId) && Bot.Hand.Count > 2 || Bot.GetMonsters().Any(card => card.IsFaceup() && !card.IsDisabled() && card.IsCode(checkId)) && Bot.Hand.Count > 1)
                        {
                            haveBigWelcome = true;
                            break;
                        }
                    }
                }
                if (haveBigWelcome)
                {
                    activatedCardIdList.Add(Card.Id);
                    cooclockActivating = true;
                    return true;
                }
            }

            bool haveLabrynth = Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasSetcode(SetcodeLabrynth));
            bool triggerFlag = Duel.Player == 1 && Duel.Phase <= DuelPhase.Main2 && setTrapThisTurn.Any(card => !activatedCardIdList.Contains(card.Id)) && haveLabrynth;
            triggerFlag |= Duel.Player == 1 && activatedCardIdList.Contains(CardId.LadyLabrynthOfTheSilverCastle + 1)
                && (Bot.GetSpells().Any(card => card.IsFacedown() && card.Type == (int)CardType.Trap) || Util.ChainContainsCard(CardId.LadyLabrynthOfTheSilverCastle));
            triggerFlag |= setTrapThisTurn.Any(card => card.IsFacedown() && card.IsCode(CardId.BigWelcomeLabrynth) && !activatedCardIdList.Contains(CardId.BigWelcomeLabrynth)) && haveLabrynth;
            triggerFlag |= setTrapThisTurn.Any(card => card.IsFacedown() && card.IsCode(CardId.WelcomeLabrynth) && !activatedCardIdList.Contains(CardId.WelcomeLabrynth)) && haveLabrynth;

            if (triggerFlag)
            {
                activatedCardIdList.Add(Card.Id);
                cooclockActivating = true;
                return true;
            }
        }

        return false;
    }

    public bool RecycleActivate()
    {
        if (Card.Location == CardLocation.Grave)
        {
            if (Card.IsCode(CardId.LabrynthStovieTorbie, CardId.AriasTheLabrynthButler))
            {
                if (CheckShouldNoMoreSpSummon(CardLocation.Grave) || GetEmptyMainMonsterZoneCount() + chainSummoningIdList.Count() <= 0) return false;
                chainSummoningIdList.Add(Card.Id);
            }
            if (Card.IsCode(CardId.WelcomeLabrynth)) SelectSTPlace(Card, false);
            activatedCardIdList.Add(Card.Id + 1);
            return true;
        }

        return false;
    }
}
