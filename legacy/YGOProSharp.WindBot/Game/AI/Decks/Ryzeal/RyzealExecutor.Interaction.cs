namespace WindBot.Game.AI.Decks;

public partial class RyzealExecutor
{
    public bool MulcharmyFuwalosActivate()
    {
        if (CheckWhetherNegated(true) || Duel.Player == 0) return false;
        if (!DefaultCheckWhetherBotCanDraw() || Duel.CurrentChain.Any(c => c.IsCode(_CardId.LockBird))) return false;
        if (Duel.Phase > DuelPhase.Main1) return false;

        botActivateMulcharmy = true;
        return true;
    }

    public bool MulcharmyPuruliaActivate()
    {
        if (CheckWhetherNegated(true) || Duel.Player == 0) return false;
        if (!DefaultCheckWhetherBotCanDraw() || Duel.CurrentChain.Any(c => c.IsCode(_CardId.LockBird))) return false;
        if (Duel.Phase > DuelPhase.Main1) return false;
        if (botActivateMulcharmy) return false;

        botActivateMulcharmy = true;
        return true;
    }

    public bool MulcharmyNyalusActivate()
    {
        if (CheckWhetherNegated(true) || Duel.Player == 0) return false;
        if (!DefaultCheckWhetherBotCanDraw() || Duel.CurrentChain.Any(c => c.IsCode(_CardId.LockBird))) return false;
        if (Duel.Phase > DuelPhase.Main1) return false;
        if (botActivateMulcharmy) return false;

        botActivateMulcharmy = true;
        return true;
    }

    public bool AshBlossomActivate()
    {
        if (CheckWhetherNegated(true) || !CheckLastChainShouldNegated()) return false;
        if (DefaultAshBlossomAndJoyousSpring())
        {
            ClientCard lastChainCard = Util.GetLastChainCard();
            if (lastChainCard.Location == CardLocation.MonsterZone || lastChainCard.Location == CardLocation.SpellZone) currentNegateCardList.Add(Util.GetLastChainCard());
            return true;
        }
        return false;
    }

    public bool GhostOgreAndSnowRabbitActivate()
    {
        if (CheckWhetherNegated(true) || Duel.LastChainPlayer == 0) return false;
        ClientCard lastChainCard = Util.GetLastChainCard();
        if (lastChainCard == null || lastChainCard.IsDisabled()) return false;
        if (lastChainCard.IsMonster() && !lastChainCard.HasType(CardType.Link | CardType.Fusion | CardType.Synchro | CardType.Xyz)) return false;
        return true;
    }

    public bool MaxxCActivate()
    {
        if (CheckWhetherNegated(true) || Duel.LastChainPlayer == 0 || !DefaultCheckWhetherBotCanDraw()) return false;
        return DefaultMaxxC();
    }

    public bool LockBirdActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        if (Duel.Player == 0) return false;
        List<int> mulcharmyCheckIdList = new List<int> { _CardId.MulcharmyPurulia, _CardId.MulcharmyFuwalos };
        if (mulcharmyCheckIdList.Intersect(botSolvedCardIdList).Any())
        {
            int enemyFieldCount = Enemy.GetMonsterCount() + Enemy.GetSpellCount();
            if (enemyFieldCount + 6 < Bot.Hand.Count()) return false;
        }
        if (botSolvedCardIdList.Contains(_CardId.MaxxC))
        {
            if (!activatedCardIdList.Contains(_CardId.AshBlossom) || !activatedCardIdList.Contains(_CardId.EffectVeiler)) return false;
        }
        return true;
    }

    public bool EffectVeilerActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        // negate monster
        List<ClientCard> shouldNegateList = GetMonsterListForTargetNegate(true, CardType.Monster);
        if (shouldNegateList.Count > 0)
        {
            ClientCard negateTarget = shouldNegateList[0];
            currentNegateCardList.Add(negateTarget);
            AI.SelectCard(negateTarget);
            return true;
        }

        return false;
    }

    public bool CalledbytheGraveActivate()
    {
        if (CheckWhetherNegated() || !CheckLastChainShouldNegated()) return false;
        ClientCard lastChainCard = Util.GetLastChainCard();
        if (Duel.LastChainPlayer == 1)
        {
            // negate
            if (lastChainCard != null && lastChainCard.IsMonster())
            {
                int code = Util.GetLastChainCard().GetOriginCode();
                if (code == 0) return false;
                if (DefaultCheckWhetherCardIdIsNegated(code)) return false;

                // not to negate same card in hand
                List<int> mulcharmyIdList = new List<int> { _CardId.MulcharmyPurulia, _CardId.MulcharmyFuwalos, _CardId.MulcharmyNyalus };
                if (Duel.Player == 0 && Bot.HasInHand(code) && !mulcharmyIdList.Contains(code)) return false;

                ClientCard graveTarget = Enemy.Graveyard.GetFirstMatchingCard(card => card.IsMonster() && card.GetOriginCode() == code);
                if (graveTarget != null)
                {
                    if (!(Card.Location == CardLocation.SpellZone))
                    {
                        SelectSTPlace(null, true);
                    }
                    AI.SelectCard(graveTarget);
                    currentDestroyCardList.Add(graveTarget);
                    currentNegateCardList.AddRange(Enemy.MonsterZone.Where(c => c != null && c.IsFaceup() && c.IsCode(code)));
                    return true;
                }
            }

            // banish target
            foreach (ClientCard graveCard in Enemy.Graveyard)
            {
                if (Duel.ChainTargets.Contains(graveCard) && graveCard.IsMonster())
                {
                    if (!(Card.Location == CardLocation.SpellZone))
                    {
                        SelectSTPlace(null, true);
                    }
                    int code = graveCard.Id;
                    AI.SelectCard(graveCard);
                    currentDestroyCardList.Add(graveCard);
                    return true;
                }
            }

            // become targets
            if (Duel.ChainTargets.Contains(Card))
            {
                List<ClientCard> enemyMonsters = Enemy.Graveyard.GetMatchingCards(card => card.IsMonster()).ToList();
                if (enemyMonsters.Count > 0)
                {
                    enemyMonsters.Sort(CardContainer.CompareCardAttack);
                    enemyMonsters.Reverse();
                    int code = enemyMonsters[0].Id;
                    AI.SelectCard(code);
                    currentDestroyCardList.Add(enemyMonsters[0]);
                    return true;
                }
            }
        }

        // avoid danger monster in grave
        if (Duel.LastChainPlayer == 1) return false;
        List<ClientCard> targets = GetDangerousCardinEnemyGrave(true);
        if (targets.Count > 0)
        {
            int code = targets[0].Id;
            if (!(Card.Location == CardLocation.SpellZone))
            {
                SelectSTPlace(null, true);
            }
            AI.SelectCard(code);
            currentDestroyCardList.Add(targets[0]);
            return true;
        }

        return false;
    }

    public bool CrossoutDesignatorActivate()
        => !CheckWhetherNegated() && CheckLastChainShouldNegated() && DeclareCrossout(currentNegateCardList);

    public bool InfiniteImpermanenceActivate()
    {
        if (CheckWhetherNegated()) return false;

        ClientCard LastChainCard = Util.GetLastChainCard();

        // negate spells
        if (Card.Location == CardLocation.SpellZone)
        {
            int this_seq = -1;
            int that_seq = -1;
            for (int i = 0; i < 5; ++i)
            {
                if (Bot.SpellZone[i] == Card) this_seq = i;
                if (LastChainCard != null
                    && LastChainCard.Controller == 1 && LastChainCard.Location == CardLocation.SpellZone && Enemy.SpellZone[i] == LastChainCard) that_seq = i;
                else if (Duel.Player == 0 && Util.GetProblematicEnemySpell() != null
                    && Enemy.SpellZone[i] != null && Enemy.SpellZone[i].IsFloodgate()) that_seq = i;
            }
            if ((this_seq * that_seq >= 0 && this_seq + that_seq == 4)
                || Util.IsChainTarget(Card)
                || (LastChainCard != null && LastChainCard.Controller == 1 && LastChainCard.IsCode(_CardId.HarpiesFeatherDuster)))
            {
                ClientCard target = GetProblematicEnemyMonster(canBeTarget: true);
                if (target != null)
                {
                    AI.SelectCard(target);
                }
                else
                {
                    AI.SelectCard(Enemy.GetMonsters());
                }

                return true;
            }
        }

        // negate monster
        List<ClientCard> shouldNegateList = GetMonsterListForTargetNegate(true, CardType.Trap);
        if (shouldNegateList.Count > 0)
        {
            ClientCard negateTarget = shouldNegateList[0];
            currentNegateCardList.Add(negateTarget);

            if (Card.Location == CardLocation.Hand)
            {
                SelectSTPlace(Card, true);
            }
            AI.SelectCard(negateTarget);
            return true;
        }

        return false;
    }
}
