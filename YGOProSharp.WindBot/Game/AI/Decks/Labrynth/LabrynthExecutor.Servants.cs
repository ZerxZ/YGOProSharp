namespace WindBot.Game.AI.Decks;

public partial class LabrynthExecutor
{
    public bool UnchainedSoulOfSharvaraActivate()
    {
        // search
        if (Card.Location == CardLocation.Grave)
        {
            activatedCardIdList.Add(Card.Id + 1);
            SelectSTPlace(null, false);
            return true;
        }

        // sp summon
        if (Bot.HasInSpellZone(CardId.TransactionRollback) && GetEmptyMainMonsterZoneCount() > chainSummoningIdList.Count()
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Trap, CardLocation.SpellZone) && !CheckShouldNoMoreSpSummon(CardLocation.Hand, false))
        {
            AI.SelectCard(CardId.TransactionRollback);
            activatedCardIdList.Add(Card.Id);
            return true;
        }

        // escape target
        if (Duel.LastChainPlayer == 1)
        {
            ClientCard chainCard = Util.GetLastChainCard();
            if (chainCard != null && chainCard.IsCode(targetNegateIdList))
            {
                if (Duel.LastChainTargets.Any(card => card.Controller == 0 && card.IsFaceup() && card.HasRace(CardRace.Fiend)
                    && Duel.CurrentChain.Any(chain => chain == card) && !card.IsCode(CardId.UnchainedSoulOfRage, CardId.UnchainedSoulOfAnguish)))
                {
                    escapeTargetList.AddRange(Duel.LastChainTargets);
                    AI.SelectCard(Duel.LastChainTargets);
                    activatedCardIdList.Add(Card.Id);
                    return true;
                }
            }
        }

        // for link
        bool destroySpells = Duel.Player == 0 && GetEmptyMainMonsterZoneCount() > chainSummoningIdList.Count() && Bot.GetMonsterCount() > 0 && CurrentTiming <= 0;
        if (destroySpells)
        {
            List<ClientCard> materialList = GetCanBeUsedForLinkMaterial(true, card => !card.HasRace(CardRace.Fiend));
            destroySpells = CheckAtAdvantage() && !Bot.HasInMonstersZone(CardId.UnchainedSoulOfRage)
                    && Bot.HasInExtra(CardId.UnchainedSoulOfRage) && materialList.Count() == 1;
            if (Bot.HasInExtra(CardId.UnchainedSoulOfAnguish) && !Bot.HasInMonstersZone(CardId.UnchainedSoulOfAnguish)
                && !activatedCardIdList.Contains(CardId.UnchainedSoulOfAnguish) && Enemy.GetMonsters().Where(card => card.IsFaceup()).Count() > 0)
            {
                destroySpells |= materialList.Count() == 2;
                destroySpells |= materialList.Count() == 1 && materialList.Any(card => card.HasType(CardType.Link) && card.LinkCount == 2);
            }
        }
        // for attack
        destroySpells |= CheckCanDirectAttack() && GetBotCurrentTotalAttack() < Enemy.LifePoints && GetBotCurrentTotalAttack() + 2000 >= Enemy.LifePoints
            && GetEmptyMainMonsterZoneCount() > chainSummoningIdList.Count();
        // for avoid lose
        destroySpells |= Duel.Player == 1 && Duel.Phase == DuelPhase.Main1 && Bot.GetMonsterCount() == 0 && (CurrentTiming & hintTimingMainEnd) != 0
            && Util.GetTotalAttackingMonsterAttack(1) >= Bot.LifePoints;
        if (destroySpells)
        {
            List<int> destroyIdList = new List<int>{_CardId.InfiniteImpermanence, CardId.TransactionRollback, CardId.WelcomeLabrynth,
                _CardId.DimensionalBarrier, CardId.DestructiveDarumaKarmaCannon, CardId.BigWelcomeLabrynth};
            foreach (int checkId in destroyIdList)
            {
                ClientCard target = Bot.GetSpells().FirstOrDefault(card => card.IsFacedown() && card.IsCode(checkId));
                if (target != null)
                {
                    AI.SelectCard(target);
                    activatedCardIdList.Add(Card.Id);
                    return true;
                }
            }
        }

        return false;
    }

    public bool AriasTheLabrynthButlerActivate()
    {
        if (Card.Location != CardLocation.Grave)
        {
            if (Util.ChainContainsCard(new int[] { _CardId.DivineArsenalAAZEUS_SkyThunder, _CardId.EvenlyMatched, _CardId.EvilswarmExcitonKnight })) return false;
            if (Duel.CurrentChain.Any(card => card.Controller == 0 && card.IsCode(CardId.AriannaTheLabrynthServant))) return false;

            // set trap to activate
            SortedList<int, Func<bool>> checkList = new SortedList<int, Func<bool>> {
                {CardId.BigWelcomeLabrynth, BigWelcomeLabrynthSetCheck},
                {CardId.WelcomeLabrynth, WelcomeLabrynthSetCheck},
                {CardId.DestructiveDarumaKarmaCannon, DestructiveDarumaKarmaCannonSetCheck},
                {_CardId.DimensionalBarrier, DimensionalBarrierActivate}
            };
            foreach (KeyValuePair<int, Func<bool>> pair in checkList)
            {
                ClientCard setTarget = Bot.Hand.FirstOrDefault(card => card.IsCode(pair.Key));
                if (setTarget != null && !activatedCardIdList.Contains(pair.Key) && pair.Value())
                {
                    AI.SelectOption(1);
                    AI.SelectCard(pair.Key);
                    activatedCardIdList.Add(Card.Id);
                    SelectSTPlace(setTarget, true);
                    return true;
                }
            }

            // special summon monster
            if (Bot.HasInHand(CardId.LovelyLabrynthOfTheSilverCastle))
            {
                // before main end
                if (Duel.Player == 0 || (CurrentTiming & hintTimingMainEnd) != 0)
                {
                    AI.SelectOption(0);
                    AI.SelectCard(CardId.LovelyLabrynthOfTheSilverCastle);
                    chainSummoningIdList.Add(CardId.LovelyLabrynthOfTheSilverCastle);
                    activatedCardIdList.Add(Card.Id);
                    return true;
                }
            }
            if (Bot.HasInHand(CardId.AriannaTheLabrynthServant) && !activatedCardIdList.Contains(CardId.AriannaTheLabrynthServant)
                && !CheckWhetherNegated(true, true) && !chainSummoningIdList.Contains(CardId.AriannaTheLabrynthServant)
                && DefaultCheckWhetherBotCanSearch())
            {
                bool searchFlag = false;
                if (Duel.Player == 1)
                {
                    searchFlag |= (CurrentTiming & hintTimingMainEnd) != 0;
                    searchFlag |= GetProblematicEnemyCardList(false).Count() > 0
                        && (Bot.HasInMonstersZoneOrInGraveyard(CardId.LovelyLabrynthOfTheSilverCastle) || Bot.HasInDeck(CardId.LovelyLabrynthOfTheSilverCastle))
                        && !activatedCardIdList.Contains(CardId.LovelyLabrynthOfTheSilverCastle + 1);
                }
                if (Duel.Player == 0) searchFlag |= summoned && !CheckShouldNoMoreSpSummon(CardLocation.Hand);
                if (searchFlag)
                {
                    AI.SelectOption(0);
                    AI.SelectCard(CardId.AriannaTheLabrynthServant);
                    chainSummoningIdList.Add(CardId.AriannaTheLabrynthServant);
                    activatedCardIdList.Add(Card.Id);
                    return true;
                }
            }
        }
        return false;
    }

    public bool ArianeTheLabrynthServantSummon()
    {
        // for attack
        if (Duel.Turn > 1 && Enemy.GetMonsterCount() == 0)
        {
            summoned = true;
            return true;
        }
        // for activate effect
        if (!activatedCardIdList.Contains(Card.Id) && !CheckWhetherNegated(true, true))
        {
            bool haveCost = Bot.Hand.Any(card => card.Type == (int)CardType.Trap && !DefaultCheckWhetherBotWillBeBanished(card))
                || Bot.GetSpells().Any(card => card.IsFacedown() && card.Type == (int)CardType.Trap && !DefaultCheckWhetherBotWillBeBanished(card));
            if (haveCost && !CheckShouldNoMoreSpSummon(CardLocation.Hand | CardLocation.Deck))
            {
                summoned = true;
                return true;
            }
        }

        return false;
    }

    public bool ArianeTheLabrynthServantForRollbackSummon()
    {
        if (activatedCardIdList.Contains(Card.Id)) return false;
        bool haveCost = Bot.Hand.Any(card => card.IsCode(CardId.TransactionRollback) && !DefaultCheckWhetherBotWillBeBanished(card))
            || Bot.GetSpells().Any(card => card.IsFacedown() && card.IsCode(CardId.TransactionRollback) && !DefaultCheckWhetherBotWillBeBanished(card));
        if (haveCost)
        {
            summoned = true;
            return true;
        }

        return false;
    }

    public bool ArianeTheLabrynthServantActivate()
    {
        // special summon
        if (ActivateDescription == Util.GetStringId(Card.Id, 0))
        {
            bool haveRollback = Bot.HasInHandOrInSpellZone(CardId.TransactionRollback);
            if (CheckWhetherNegated() && !haveRollback) return false;
            if (CheckShouldNoMoreSpSummon(CardLocation.Deck) && !(haveRollback && Bot.Graveyard.Any(card => card.IsCode(CardId.WelcomeLabrynth, CardId.BigWelcomeLabrynth)))) return false;
            int specialSummonId = 0;
            // arianna
            if (!activatedCardIdList.Contains(CardId.AriannaTheLabrynthServant) && Bot.HasInDeck(CardId.AriannaTheLabrynthServant)
                && DefaultCheckWhetherBotCanSearch())
            {
                specialSummonId = CardId.AriannaTheLabrynthServant;
            }
            // sp summon not used furniture
            if (specialSummonId == 0)
            {
                List<int> checkIdList = new List<int>{CardId.LabrynthStovieTorbie, CardId.LabrynthChandraglier, CardId.LabrynthCooclock};
                foreach (int checkId in checkIdList)
                {
                    if (!Bot.HasInHandOrInMonstersZoneOrInGraveyard(checkId) && Bot.HasInDeck(checkId))
                    {
                        specialSummonId = checkId;
                        break;
                    }
                }
            }
            // for attack/link
            if (specialSummonId == 0)
            {
                List<int> checkIdList = new List<int>();
                if (Enemy.GetMonsterCount() == 0) checkIdList.AddRange(new List<int>{
                    CardId.AriannaTheLabrynthServant, CardId.LabrynthChandraglier, CardId.LabrynthStovieTorbie, CardId.LabrynthCooclock
                });
                else checkIdList.AddRange(new List<int>{
                    CardId.LabrynthChandraglier, CardId.LabrynthStovieTorbie, CardId.LabrynthCooclock, CardId.AriannaTheLabrynthServant
                });
                foreach (int checkId in checkIdList)
                {
                    if (Bot.HasInDeck(checkId))
                    {
                        specialSummonId = checkId;
                        break;
                    }
                }
            }

            if (specialSummonId > 0)
            {
                bool costSelected = false;
                if (haveRollback)
                {
                    AI.SelectCard(CardId.TransactionRollback);
                    costSelected = true;
                }
                if (!costSelected) {
                    ClientCard welcome = Bot.GetSpells().FirstOrDefault(card => card.IsCode(CardId.WelcomeLabrynth));
                    if (welcome != null)
                    {
                        AI.SelectCard(welcome);
                        costSelected = true;
                    }
                }
                List<ClientCard> costCheckList = Bot.Hand.Where(card => card.IsFacedown() && card.Type == (int)CardType.Trap).ToList();
                costCheckList.AddRange(Bot.GetSpells().Where(card => card.IsFacedown() && card.Type == (int)CardType.Trap).ToList());
                if (!costSelected)
                {
                    List<int> checkIdList = new List<int>{_CardId.InfiniteImpermanence, CardId.WelcomeLabrynth, CardId.BigWelcomeLabrynth};
                    foreach (int checkId in checkIdList)
                    {
                        ClientCard dumpCard = costCheckList.FirstOrDefault(card => card.IsCode(checkId));
                        if (costCheckList.Count(card => card.IsCode(checkId)) > 1 && dumpCard != null)
                        {
                            AI.SelectCard(dumpCard);
                            costSelected = true;
                            break;
                        }
                    }
                }
                if (!costSelected)
                {
                    List<int> checkIdList = new List<int>{_CardId.InfiniteImpermanence, _CardId.DimensionalBarrier, CardId.DestructiveDarumaKarmaCannon,
                        CardId.WelcomeLabrynth, CardId.BigWelcomeLabrynth};
                    foreach (int checkId in checkIdList)
                    {
                        ClientCard checkCard = costCheckList.FirstOrDefault(card => card.IsCode(checkId));
                        if (checkCard != null)
                        {
                            AI.SelectCard(checkCard);
                            costSelected = true;
                            break;
                        }
                    }
                }
            }
        } else {
            // draw
            activatedCardIdList.Add(Card.Id + 1);
            return true;
        }

        return false;
    }

    public bool AriannaTheLabrynthServantSummon()
    {
        // summon for search
        if (!CheckWhetherNegated(true, true) && !activatedCardIdList.Contains(Card.Id) && DefaultCheckWhetherBotCanSearch())
        {
            summoned = true;
            return true;
        }

        // summon for attack
        if (Duel.Turn > 1 && Duel.Player == 0 && Duel.Phase < DuelPhase.Main2 && Enemy.GetMonsterCount() == 0 && !Bot.HasInHand(CardId.ArianeTheLabrynthServant))
        {
            summoned = true;
            return true;
        }

        return false;
    }

    public bool AriannaTheLabrynthServantActivate()
    {
        if (CheckWhetherNegated()) return false;
        // search or draw
        // search target is overrided in OnSelectCard()
        activatedCardIdList.Add(Card.Id);
        return true;
    }
}
