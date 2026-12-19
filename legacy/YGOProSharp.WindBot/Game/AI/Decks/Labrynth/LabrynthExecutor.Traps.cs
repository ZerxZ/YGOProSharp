namespace WindBot.Game.AI.Decks;

public partial class LabrynthExecutor
{
    public bool TransactionRollbackActivate()
    {
        if (Card.Location == CardLocation.Grave)
        {
            SortedList<int, Func<bool>> checkList = new SortedList<int, Func<bool>> {
                {CardId.BigWelcomeLabrynth, BigWelcomeLabrynthActivateCopy},
                {_CardId.DimensionalBarrier, DimensionalBarrierActivate},
                {CardId.EscapeOfTheUnchained, EscapeOfTheUnchainedActivateCopy},
                {_CardId.InfiniteImpermanence, InfiniteImpermanenceActivateCopy},
                {CardId.WelcomeLabrynth, WelcomeLabrynthActivateCopy},
                {CardId.DestructiveDarumaKarmaCannon, DestructiveDarumaKarmaCannonActivate}
            };
            foreach (KeyValuePair<int, Func<bool>> pair in checkList)
            {
                if (Bot.HasInGraveyard(pair.Key) && pair.Value())
                {
                    rollbackCopyCardId = pair.Key;
                    AI.SelectCard(pair.Key);
                    return true;
                }
            }
        }
        if (Card.Location == CardLocation.SpellZone)
        {
            if (CheckWhetherNegated()) return false;
            SortedList<int, Func<bool>> checkList = new SortedList<int, Func<bool>> {
                {CardId.WelcomeLabrynth, WelcomeLabrynthActivateCopy},
                {_CardId.CompulsoryEvacuationDevice, DefaultCompulsoryEvacuationDevice },
                {CardId.DestructiveDarumaKarmaCannon, DestructiveDarumaKarmaCannonActivate},
                {_CardId.DimensionalBarrier, DimensionalBarrierActivate},
                {CardId.EscapeOfTheUnchained, EscapeOfTheUnchainedActivateCopy},
                {_CardId.InfiniteImpermanence, InfiniteImpermanenceActivateCopy},
                {_CardId.BreakthroughSkill, DefaultBreakthroughSkill},
                {CardId.BigWelcomeLabrynth, BigWelcomeLabrynthActivateCopy}
            };
            foreach (KeyValuePair<int, Func<bool>> pair in checkList)
            {
                if (Enemy.HasInGraveyard(pair.Key) && pair.Value())
                {
                    rollbackCopyCardId = pair.Key;
                    AI.SelectCard(pair.Key);
                    ResetCooclockEffect(false);
                    return true;
                }
            }
        }
        return false;
    }

    public bool InfiniteImpermanenceActivate()
    {
        return InfiniteImpermanenceActivateCheck(false);
    }

    public bool InfiniteImpermanenceActivateCopy()
    {
        return InfiniteImpermanenceActivateCheck(true);
    }

    public bool InfiniteImpermanenceSetCheck()
    {
        return InfiniteImpermanenceActivateCheck(true, true);
    }

    public bool InfiniteImpermanenceActivateCheck(bool onlyCheck = false, bool noSelect = false)
    {
        if (CheckWhetherNegated()) return false;

        ClientCard LastChainCard = Util.GetLastChainCard();

        // negate spells
        if (Card.Location == CardLocation.SpellZone)
        {
            int thisSeq = -1;
            int thatSeq = -1;
            for (int i = 0; i < 5; ++i)
            {
                if (Bot.SpellZone[i] == Card) thisSeq = i;
                if (LastChainCard != null
                    && LastChainCard.Controller == 1 && LastChainCard.Location == CardLocation.SpellZone && Enemy.SpellZone[i] == LastChainCard) thatSeq = i;
                else if (Duel.Player == 0 && Util.GetProblematicEnemySpell() != null
                    && Enemy.SpellZone[i] != null && Enemy.SpellZone[i].IsFloodgate()) thatSeq = i;
            }
            if ( (thisSeq * thatSeq >= 0 && thisSeq + thatSeq == 4)
                || Util.IsChainTarget(Card)
                || (LastChainCard != null && LastChainCard.Controller == 1 && LastChainCard.IsCode(_CardId.HarpiesFeatherDuster)))
            {
                ClientCard target = GetProblematicEnemyMonster(canBeTarget: true, selfType: CardType.Trap);
                if (!noSelect)
                {
                    if (target != null)
                    {
                        AI.SelectCard(target);
                    } else {
                        AI.SelectCard(Enemy.GetMonsters());
                    }
                }
                if (!onlyCheck)
                {

                    if (cooclockAffected && setTrapThisTurn.Contains(Card))
                    {
                        cooclockAffected = false;
                        setTrapThisTurn.Remove(Card);
                    }
                }
                return true;
            }
        }

        // negate monster
        List<ClientCard> shouldNegateList = GetMonsterListForTargetNegate(true, CardType.Trap);
        if (shouldNegateList.Count() > 0)
        {
            ClientCard negateTarget = shouldNegateList[0];
            currentNegateMonsterList.Add(negateTarget);

            if (Card.Location == CardLocation.Hand)
            {
                SelectSTPlace(Card, true);
            }
            if (!noSelect) AI.SelectCard(negateTarget);
            currentDestroyCardList.Add(negateTarget);
            ResetCooclockEffect(onlyCheck);
            return true;
        }

        return false;
    }

    public bool DestructiveDarumaKarmaCannonActivate()
    {
        return DestructiveDarumaKarmaCannonActivateCheck(false);
    }

    public bool DestructiveDarumaKarmaCannonSetCheck()
    {
        return DestructiveDarumaKarmaCannonActivateCheck(true);
    }

    public bool DestructiveDarumaKarmaCannonActivateCheck(bool noSelect = false)
    {
        bool becomeTarget = Card.Location == CardLocation.SpellZone && DefaultOnBecomeTarget();
        bool activateFlag = becomeTarget && Util.IsOneEnemyBetter(true);
        bool canTriggerLovely =
            (!activatedCardIdList.Contains(CardId.BigWelcomeLabrynth) && Bot.GetSpells().Any(card => card.IsFacedown() && card.IsCode(CardId.BigWelcomeLabrynth) && (!cooclockAffected || !setTrapThisTurn.Contains(card)))
                || Util.ChainContainsCard(CardId.BigWelcomeLabrynth))
            && (Bot.HasInMonstersZone(CardId.LovelyLabrynthOfTheSilverCastle, true, false, true) || (CheckBigWelcomeCanSpSummon(CardId.LovelyLabrynthOfTheSilverCastle) && Bot.GetMonsterCount() > 0))
            && !activatedCardIdList.Contains(CardId.LovelyLabrynthOfTheSilverCastle + 1);

        activateFlag |= Bot.UnderAttack && (Bot.BattlingMonster?.GetDefensePower() ?? 0) <= (Enemy.BattlingMonster?.GetDefensePower() ?? 0) && !Util.ChainContainPlayer(0) && !canTriggerLovely;
        activateFlag |= Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2 && Bot.GetMonsterCount() == 0 && Enemy.GetMonsterCount() > 0;
        activateFlag |= Enemy.HasInMonstersZone(CardId.AccesscodeTalker, true) && !Util.ChainContainPlayer(0);
        int linkCount = 0;
        foreach (ClientCard monster in Enemy.GetMonsters())
        {
            if (monster.IsFacedown()) continue;
            if (!monster.HasType(CardType.Link)) linkCount++;
            else linkCount += monster.LinkCount;
        }
        activateFlag |= linkCount >= 6 && Util.IsOneEnemyBetter(true);
        if (activateFlag)
        {
            if (!noSelect)
            {
                currentDestroyCardList.AddRange(Enemy.GetMonsters());
                escapeTargetList.AddRange(Bot.GetMonsters());
            }
            return true;
        }

        return false;
    }

    public bool EscapeOfTheUnchainedActivate()
    {
        return EscapeOfTheUnchainedActivateCheck(false);
    }

    public bool EscapeOfTheUnchainedActivateCopy()
    {
        return EscapeOfTheUnchainedActivateCheck(true);
    }

    public bool EscapeOfTheUnchainedActivateCheck(bool onlyCheck = false, bool noSelect = false)
    {
        if (Card.Location == CardLocation.SpellZone || onlyCheck)
        {
            // select targeted unchained
            ClientCard selfTarget = Bot.GetMonsters().FirstOrDefault(card => card.IsFaceup() && card.HasSetcode(SetcodeUnchained)
                && Duel.ChainTargets.Contains(card) && !escapeTargetList.Contains(card));
            if (selfTarget == null)
            {
                selfTarget = Bot.GetMonsters().Where(card => card.IsFaceup() && card.HasSetcode(SetcodeUnchained))
                    .OrderBy(card => card.Attack).FirstOrDefault();
            }
            if (selfTarget == null) return false;
            // destroy danger card
            List<ClientCard> dangerList = GetProblematicEnemyCardList(true, selfType: CardType.Trap);
            if (dangerList.Count() > 0 && Duel.LastChainPlayer != 0)
            {
                if (!noSelect)
                {
                    AI.SelectCard(selfTarget);
                    AI.SelectNextCard(dangerList);
                    escapeTargetList.Add(selfTarget);
                    currentDestroyCardList.Add(dangerList[0]);
                    activatedCardIdList.Add(Card.Id);
                }
                return true;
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
                    if (!noSelect)
                    {
                        AI.SelectCard(selfTarget);
                        AI.SelectNextCard(dangerMonsters);
                        escapeTargetList.Add(selfTarget);
                        currentDestroyCardList.Add(dangerMonsters[0]);
                        activatedCardIdList.Add(Card.Id);
                    }
                    return true;
                }
            }

            // end phase
            bool activateFlag = Duel.Player == 1 && Duel.Phase > DuelPhase.Main2
                && ((Bot.HasInGraveyard(CardId.UnchainedSoulLordOfYama) && !activatedCardIdList.Contains(CardId.UnchainedSoulLordOfYama + 1))
                || (Bot.HasInMonstersZone(CardId.LovelyLabrynthOfTheSilverCastle, true, false, true) && !activatedCardIdList.Contains(CardId.LovelyLabrynthOfTheSilverCastle + 1)));
            activateFlag |= DefaultOnBecomeTarget() && Card.Location == CardLocation.SpellZone && !Util.ChainContainsCard(_CardId.EvenlyMatched);
            if (activateFlag)
            {
                List<ClientCard> destroyTarget = GetNormalEnemyTargetList(true, true, CardType.Trap);
                if (destroyTarget.Count() > 0)
                {
                    if (!noSelect)
                    {
                        AI.SelectCard(selfTarget);
                        AI.SelectNextCard(destroyTarget);
                        escapeTargetList.Add(selfTarget);
                        currentDestroyCardList.Add(destroyTarget[0]);
                        activatedCardIdList.Add(Card.Id);
                    }
                    return true;
                }
            }

        } else {
            if (!noSelect)
            {
                AI.SelectCard(CardId.UnchainedSoulOfSharvara);
                activatedCardIdList.Add(Card.Id + 1);
            }
            return true;
        }

        return false;
    }
}
