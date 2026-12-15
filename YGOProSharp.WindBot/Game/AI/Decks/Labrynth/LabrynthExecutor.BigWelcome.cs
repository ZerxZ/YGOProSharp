namespace WindBot.Game.AI.Decks;

public partial class LabrynthExecutor
{
    public bool BigWelcomeLabrynthActivate()
    {
        return BigWelcomeLabrynthActivateCheck(false);
    }

    public bool BigWelcomeLabrynthBecomeTargetActivate()
    {
        if (DefaultOnBecomeTarget()) return BigWelcomeLabrynthActivateCheck(false);
        return false;
    }

    public bool BigWelcomeLabrynthActivateCopy()
    {
        return BigWelcomeLabrynthActivateCheck(true);
    }

    public bool BigWelcomeLabrynthSetCheck()
    {
        return !CheckShouldNoMoreSpSummon() && BigWelcomeLabrynthActivateCheck(true, true);
    }

    public bool BigWelcomeLabrynthActivateCheck(bool onlyCheck = false, bool noSelect = false)
    {
        if (CheckWhetherNegated()) return false;
        if (Card.Location != CardLocation.SpellZone && !onlyCheck) return false;
        if (GetEmptyMainMonsterZoneCount() == 0) return false;
        if (CheckShouldNoMoreSpSummon()) return false;
        bool activateTimingFlag = Duel.Phase > DuelPhase.Main2 || (Card.IsCode(CardId.AriasTheLabrynthButler) && (CurrentTiming & hintTimingMainEnd) > 0);

        bool needDestroyFlag = GetProblematicEnemyCardList(false).Count() > 0;
        needDestroyFlag |= activatedCardIdList.Contains(CardId.AriannaTheLabrynthServant) && activateTimingFlag;
        needDestroyFlag |= Bot.UnderAttack && (Bot.BattlingMonster?.GetDefensePower() ?? 0) <= (Enemy.BattlingMonster?.GetDefensePower() ?? 0) && Duel.LastChainPlayer != 0;
        needDestroyFlag |= Duel.Turn == 1 && Duel.Player == 0 && !activatedCardIdList.Contains(CardId.LovelyLabrynthOfTheSilverCastle + 1);
        needDestroyFlag |= Duel.Turn == 1 && Enemy.GetMonsterCount() == 0 && Enemy.GetSpellCount() == 0 && Enemy.Hand.Count > 0
            && (CurrentTiming & hintTimingMainEnd) > 0;

        // do not activate when welcome is activating
        bool haveEnemyChain = false;
        bool haveWelcome = false;
        foreach (ClientCard chain in Duel.CurrentChain)
        {
            if (chain != null)
            {
                if (chain.Controller == 1)
                {
                    haveEnemyChain = true;
                    break;
                }
                if (chain.IsCode(CardId.WelcomeLabrynth, CardId.TransactionRollback, CardId.LadyLabrynthOfTheSilverCastle)) haveWelcome = true;
            }
        }
        if (haveWelcome && !haveEnemyChain) return false;

        // escape target
        List<ClientCard> targetList = Bot.GetMonsters();
        foreach (ClientCard target in targetList)
        {
            if (Duel.ChainTargets.Contains(target) && !escapeTargetList.Contains(target)
                    && !(target.IsCode(CardId.UnchainedSoulOfRage, CardId.UnchainedSoulOfAnguish) && Duel.CurrentChain.Contains(target)))
            {
                Logger.DebugWriteLine("[BigWelcome]escape target");
                if (!noSelect)
                {
                    bigwelcomeEscaseTarget = target;
                    escapeTargetList.Add(target);
                    activatedCardIdList.Add(Card.Id);
                }
                return true;
            }
        }

        if (Bot.GetMonsterCount() > 0)
        {
            bool flag1 = needDestroyFlag && !activatedCardIdList.Contains(CardId.LovelyLabrynthOfTheSilverCastle + 1) && (Util.ChainContainPlayer(1) || Duel.LastChainPlayer != 0);
            bool flag2 = DefaultOnBecomeTarget();
            bool flag3 = Duel.Player == 1 && !activatedCardIdList.Contains(CardId.BigWelcomeLabrynth) && activateTimingFlag;
            bool flag4 = Duel.Player == 0 && Duel.LastChainPlayer != 0 && !activatedCardIdList.Contains(CardId.BigWelcomeLabrynth);
            Logger.DebugWriteLine("[BigWelcome count>0]flag: "+ flag1 + " " + flag2 + " " + flag3 + " " + flag4);
            needDestroyFlag |= flag3;
            if (flag1 || flag2 || flag3 || flag4)
            {
                bool spSummonLovely = CheckBigWelcomeCanSpSummon(CardId.LovelyLabrynthOfTheSilverCastle) && !activatedCardIdList.Contains(CardId.LovelyLabrynthOfTheSilverCastle + 1);
                bool haveLovely = Bot.GetMonsters().Any(card => card.IsFaceup() && card.IsCode(CardId.LovelyLabrynthOfTheSilverCastle));
                if (!noSelect)
                {
                    activatedCardIdList.Add(Card.Id);
                }
                ResetCooclockEffect(onlyCheck);
                return true;
            }
        }
        else {
            bool activateFlag = DefaultOnBecomeTarget();
            activateFlag |= Duel.Player == 1 && !activatedCardIdList.Contains(CardId.BigWelcomeLabrynth) && activateTimingFlag;
            activateFlag |= Duel.Player == 0 && !summoned && !Bot.HasInHand(CardId.AriannaTheLabrynthServant) && !activatedCardIdList.Contains(CardId.AriannaTheLabrynthServant)
                && DefaultCheckWhetherBotCanSearch()
                && !(Duel.Phase < DuelPhase.Main1 && Bot.HasInHand(CardId.PotOfExtravagance) && Bot.ExtraDeck.Count() >= 3)
                && !(Duel.CurrentChain.Any(card => card.IsCode(CardId.PotOfExtravagance) && card.Controller == 0));
            if (activateFlag && !noSelect)
            {
                activatedCardIdList.Add(Card.Id);
                ResetCooclockEffect(onlyCheck);
                return true;
            }
        }

        return false;
    }

    public bool BigWelcomeLabrynthGraveActivate()
    {
        if (Card.Location == CardLocation.Grave)
        {
            // bounce enemy
            if (Bot.GetMonsters().Any(card => card.Level >= 8 && card.IsFaceup() && card.HasRace(CardRace.Fiend) && !card.HasType(CardType.Xyz | CardType.Link)))
            {
                // danger monster
                ClientCard problemCard = GetProblematicEnemyMonster(-1, true, true, CardType.Trap);
                if (problemCard != null)
                {
                    AI.SelectCard(problemCard);
                    currentDestroyCardList.Add(problemCard);
                    activatedCardIdList.Add(Card.Id);
                    return true;
                }
                // problem spell
                if (!Bot.HasInMonstersZone(CardId.LovelyLabrynthOfTheSilverCastle, true, false, true) ||
                        activatedCardIdList.Contains(CardId.LovelyLabrynthOfTheSilverCastle) && activatedCardIdList.Contains(CardId.LovelyLabrynthOfTheSilverCastle + 1))
                {
                    List<ClientCard> problemEnemySpellList = Enemy.SpellZone.Where(c => c?.Data != null && c.IsFaceup()
                    && c.IsFloodgate()
                    && !c.IsShouldNotBeTarget() && (c.HasType(CardType.Trap) || Duel.Player == 0)).ToList();

                    problemEnemySpellList.AddRange(Enemy.SpellZone.Where(c => c?.Data != null && c.IsFaceup() && !problemEnemySpellList.Contains(c)
                    && c.HasType(CardType.Equip | CardType.Pendulum | CardType.Field | CardType.Continuous)
                    && !c.IsShouldNotBeTarget() && (c.HasType(CardType.Trap) || Duel.Player == 0)).ToList());

                    if (problemEnemySpellList.Count() > 0)
                    {
                        AI.SelectCard(problemEnemySpellList);
                        currentDestroyCardList.Add(problemEnemySpellList[0]);
                        activatedCardIdList.Add(Card.Id);
                        return true;
                    }
                }
                // best monster
                int botBestPower = Util.GetBestPower(Bot);
                if (Duel.Player == 1 && Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)
                {
                    List<ClientCard> dangerMonsters = Enemy.GetMonsters().Where(card => card.IsFaceup() && card.Attack >= botBestPower
                        && !currentDestroyCardList.Contains(card) && !card.IsShouldNotBeTarget() && !card.IsShouldNotBeSpellTrapTarget())
                        .OrderByDescending(card => card.Attack).ToList();
                    if (dangerMonsters.Count() > 0)
                    {
                        AI.SelectCard(dangerMonsters);
                        currentDestroyCardList.Add(dangerMonsters[0]);
                        activatedCardIdList.Add(Card.Id);
                        return true;
                    }
                }
                // end phase
                if (Duel.Phase > DuelPhase.Main2)
                {
                    List<ClientCard> returnList = GetNormalEnemyTargetList(true, true, CardType.Trap);
                    if (returnList.Count() > 0)
                    {
                        AI.SelectCard(returnList);
                        currentDestroyCardList.Add(returnList[0]);
                        activatedCardIdList.Add(Card.Id);
                        return true;
                    }
                }
            }

            // escape target
            List<ClientCard> targetList = Bot.GetMonsters().Where(card => card.IsFaceup() && card.HasRace(CardRace.Fiend)).ToList();
            foreach (ClientCard target in targetList)
            {
                if (Duel.ChainTargets.Contains(target) && !escapeTargetList.Contains(target)
                    && !(target.IsCode(CardId.UnchainedSoulOfRage, CardId.UnchainedSoulOfAnguish) && Duel.CurrentChain.Contains(target)))
                {
                    AI.SelectCard(target);
                    escapeTargetList.Add(target);
                    activatedCardIdList.Add(Card.Id);
                    return true;
                }
            }

            // bounce arianna
            if (Duel.Player == 0 && Duel.Phase <= DuelPhase.Main2 && !summoned && !Bot.HasInHand(CardId.AriannaTheLabrynthServant)
                && !activatedCardIdList.Contains(CardId.AriannaTheLabrynthServant) && !chainSummoningIdList.Contains(CardId.AriannaTheLabrynthServant)
                && DefaultCheckWhetherBotCanSearch())
            {
                ClientCard target = targetList.FirstOrDefault(card => card.IsCode(CardId.AriannaTheLabrynthServant));
                if (target != null)
                {
                    AI.SelectCard(target);
                    escapeTargetList.Add(target);
                    activatedCardIdList.Add(Card.Id);
                    return true;
                }
            }

            // trigger furniture/welcome
            List<ClientCard> checkFurnitureList = new List<ClientCard>(Bot.Hand);
            checkFurnitureList.AddRange(Bot.GetMonsters());
            if ((!Bot.HasInDeck(CardId.WelcomeLabrynth, CardId.BigWelcomeLabrynth)
                || !checkFurnitureList.Any(card => card.IsCode(CardId.LabrynthChandraglier, CardId.LabrynthStovieTorbie)))
                && Duel.LastChainPlayer < 0 && Duel.Player == 0 && !Bot.HasInMonstersZone(CardId.LovelyLabrynthOfTheSilverCastle, true, false, true)
                && !(cooclockAffected && Bot.HasInHandOrInSpellZone(CardId.BigWelcomeLabrynth)))
            {
                int checkCount = 0;
                List<int> checkIdList = new List<int> { CardId.LabrynthChandraglier, CardId.LabrynthStovieTorbie, CardId.WelcomeLabrynth };
                foreach (int checkId in checkIdList)
                {
                    if (Bot.HasInGraveyard(checkId) && !activatedCardIdList.Contains(checkId + 1)) checkCount++;
                }
                if (checkCount > 0)
                {
                    ClientCard target = targetList.FirstOrDefault(card => card.IsFaceup() && card.HasRace(CardRace.Fiend) &&
                        ((card.Level <= 4 && !card.HasType(CardType.Link | CardType.Xyz | CardType.Synchro)) || card.IsCode(CardId.LadyLabrynthOfTheSilverCastle)));
                    if (target != null)
                    {
                        AI.SelectCard(target);
                        escapeTargetList.Add(target);
                        activatedCardIdList.Add(Card.Id);
                        return true;
                    }
                }
            }
        }

        return false;
    }
}
