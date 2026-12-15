namespace WindBot.Game.AI.Decks;

public partial class LabrynthExecutor
{
    public void ResetCooclockEffect(bool onlyCheck)
    {
        if (!onlyCheck && cooclockAffected && setTrapThisTurn.Contains(Card))
        {
            cooclockAffected = false;
            setTrapThisTurn.Remove(Card);
        }
    }

    public bool LadyLabrynthOfTheSilverCastleFieldActivate()
    {
        if (Card.Location == CardLocation.MonsterZone && (Util.GetLastChainCard() == null || !Util.GetLastChainCard().IsCode(_CardId.EvenlyMatched))
            && (!CheckWhetherNegated() || Enemy.HasInMonstersZone(CardId.LadyLabrynthOfTheSilverCastle)))
        {
            activatedCardIdList.Add(Card.Id + 1);
            return true;
        }
        return false;
    }

    public bool LadyLabrynthOfTheSilverCastleHandActivate()
    {
        if (Card.Location == CardLocation.Hand)
        {
            // sp summon from hand
            if (CheckShouldNoMoreSpSummon(CardLocation.Hand) || Util.ChainContainsCard(_CardId.EvenlyMatched)) return false;
            bool activateFlag = false;
            activateFlag |= CheckChainContainEnemyMaxxC();
            if (!activateFlag && GetEmptyMainMonsterZoneCount() + chainSummoningIdList.Count() <= 0)
            {
                return false;
            }
            activateFlag |= cooclockAffected && setTrapThisTurn.Count() > 0 && !Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasSetcode(SetcodeLabrynth));
            activateFlag |= Bot.GetSpells().Any(card => card.IsFacedown() && card.HasType(CardType.Trap) && !setTrapThisTurn.Contains(card))
                && !Bot.HasInMonstersZone(Card.Id, true, faceUp: true);
            activateFlag |= Duel.Player == 1 && Duel.Phase >= DuelPhase.End;
            activateFlag |= setTrapThisTurn.Count() > 0 && Duel.Phase >= DuelPhase.End;
            activateFlag |= Bot.UnderAttack && Bot.GetMonsterCount() == 0 && !Util.ChainContainsCard(CardId.DestructiveDarumaKarmaCannon);
            // for link
            if (Bot.HasInExtra(CardId.UnchainedSoulLordOfYama) && Duel.Player == 0 && Duel.Phase < DuelPhase.End)
            {
                // check whether need summon for material count
                List<ClientCard> materialList = GetCanBeUsedForLinkMaterial(true, card => !card.HasRace(CardRace.Fiend));
                int materialCount = materialList.Count();
                if (!activatedCardIdList.Contains(CardId.UnchainedSoulOfSharvara) && Bot.GetSpells().Any(card => card.IsFacedown())
                    && (!activatedCardIdList.Contains(CardId.UnchainedSoulLordOfYama) || Bot.HasInHand(CardId.UnchainedSoulOfSharvara))) materialCount++;
                if ( (materialCount == 2 || materialCount == 1 && materialList.Any(card => card.IsCode(CardId.UnchainedSoulLordOfYama)))
                    && Bot.HasInExtra(CardId.UnchainedSoulLordOfYama) || materialList.Any(card => card.HasSetcode(SetcodeUnchained)))
                {
                    activateFlag |= Enemy.GetMonsterCount() > 0 && Bot.HasInExtra(CardId.UnchainedSoulOfAnguish);
                    activateFlag |= Bot.HasInExtra(CardId.UnchainedSoulOfRage);
                }
            }

            if (activateFlag)
            {
                activatedCardIdList.Add(Card.Id);
                chainSummoningIdList.Add(Card.Id);
                return true;
            }
        }
        return false;
    }

    public bool LovelyLabrynthOfTheSilverCastleActivate()
    {
        if (CheckWhetherNegated()) return false;
        if (ActivateDescription == Util.GetStringId(CardId.LovelyLabrynthOfTheSilverCastle, 0))
        {
            // set from GY
            List<int> checkIdList = new List<int>{CardId.BigWelcomeLabrynth, _CardId.InfiniteImpermanence, _CardId.DimensionalBarrier,
                CardId.DestructiveDarumaKarmaCannon, CardId.WelcomeLabrynth};
            foreach (int checkId in checkIdList)
            {
                if (Bot.HasInGraveyard(checkId) && !Bot.HasInHandOrInSpellZone(checkId))
                {
                    AI.SelectCard(checkId);
                    activatedCardIdList.Add(Card.Id);
                    return true;
                }
            }
            foreach (int checkId in checkIdList)
            {
                if (Bot.HasInGraveyard(checkId))
                {
                    AI.SelectCard(checkId);
                    activatedCardIdList.Add(Card.Id);
                    return true;
                }
            }

            if (GetCanBeUsedForLinkMaterial(true, card => !card.HasRace(CardRace.Fiend)).Count() == 2
                && !activatedCardIdList.Contains(CardId.UnchainedSoulLordOfYama)
                && (Bot.HasInGraveyard(CardId.UnchainedSoulOfSharvara) || Bot.HasInDeck(CardId.UnchainedSoulOfSharvara)))
            {
                activatedCardIdList.Add(Card.Id);
                return true;
            }
        }
        else
        {
            // destroy
            if (Enemy.GetHandCount() == 0)
            {
                int botWorstAttack = 0;
                ClientCard botWorstMonster = Util.GetWorstBotMonster(true);
                if (botWorstMonster != null)
                {
                    botWorstAttack = botWorstMonster.Attack;
                }
                List<ClientCard> targetList = GetProblematicEnemyCardList(false);
                List<ClientCard> enemyMonster = Enemy.GetMonsters().Where(card => card.IsFaceup() && !targetList.Contains(card)
                    && card.GetDefensePower() >= botWorstAttack && !currentDestroyCardList.Contains(card)).ToList();
                enemyMonster.Sort(CardContainer.CompareCardAttack);
                enemyMonster.Reverse();
                targetList.AddRange(enemyMonster);
                targetList.AddRange(Util.ShuffleList(Enemy.GetSpells().Where(card => !currentDestroyCardList.Contains(card)).ToList()));

                if (targetList.Count() > 0)
                {
                    currentDestroyCardList.Add(targetList[0]);
                    AI.SelectCard(targetList);
                    AI.SelectOption(1);
                }
                else
                {
                    AI.SelectOption(0);
                }
            }
            activatedCardIdList.Add(Card.Id + 1);
            return true;
        }

        return false;
    }
}
