namespace WindBot.Game.AI.Decks;

public partial class RyzealExecutor
{
    public List<ClientCard> CanDestroyList(bool ignoreCurrentDestroy = false)
    {
        List<ClientCard> destroyTargetList = GetNormalEnemyTargetList(true, ignoreCurrentDestroy, CardType.Monster).Except(currentNegateCardList).ToList();

        List<int> cannotDestroyList = new List<int>(NotToDestroySpellTrap);
        destroyTargetList.RemoveAll(c => c.IsCode(cannotDestroyList));

        List<int> undestoryableCardIdlist = new List<int> { 94977269, 58604027, 8062132, 10817524, 53315891, 10000090, 86221741, 71222868,
            83257450, 97489701, 97165977, 24550676, 55410871, 72664875, 85908279, 13331639, 20654247, 43228023, 99585850, 92770064, 10497636, 77313225 };
        destroyTargetList.RemoveAll(c => !c.IsDisabled() && c.IsCode(undestoryableCardIdlist));

        destroyTargetList.RemoveAll(c => !c.IsDisabled() && c.HasSetcode(SetcodeMajespecter));

        if (Enemy.GetSpells().Any(c => c.IsFacedown()) || Enemy.GetMonsters().Any(c => c.IsFacedown()))
        {
            destroyTargetList.RemoveAll(c => c.IsCode(81497285));
        }
        destroyTargetList.RemoveAll(c => !c.IsDisabled() && c.HasSetcode(SetcodeMajespecter));

        return destroyTargetList;
    }

    public bool TornadoDragonActivate()
    {
        if (CheckWhetherNegated(true)) return false;

        List<ClientCard> spells = Enemy.GetSpells();
        if (spells.Count == 0)
            return false;

        // destroy faceup card first
        ClientCard selected = Enemy.SpellZone.GetFloodgate();
        if (selected == null && Duel.Player == 1)
        {
            List<ClientCard> targetList = spells.Where(c => c.IsFaceup() && !NotToDestroySpellTrap.Contains(c.Id) && !currentDestroyCardList.Contains(c)
                && c.HasType(CardType.Continuous | CardType.Equip | CardType.Field | CardType.Pendulum)).ToList();
            if (targetList.Count() > 0)
            {
                selected = Util.ShuffleList(targetList)[0];
            }
        }

        if (selected != null)
        {
            currentDestroyCardList.Add(selected);
            AI.SelectCard(selected);
            return true;
        }

        // destroy face-down card
        if (selected == null)
        {
            List<ClientCard> setThisTurnList = Enemy.SpellZone.Where(c => c != null && c.IsFacedown() && !currentDestroyCardList.Contains(c)
                && enemyPlaceThisTurn.Contains(c)).ToList();
            if (setThisTurnList.Count() > 0)
            {
                selected = Util.ShuffleList(setThisTurnList)[0];
            }
        }
        if (selected == null)
        {
            List<ClientCard> setThisTurnList = Enemy.SpellZone.Where(c => c != null && c.IsFacedown() && !currentDestroyCardList.Contains(c)).ToList();
            if (setThisTurnList.Count() > 0)
            {
                selected = Util.ShuffleList(setThisTurnList)[0];
            }
        }

        bool flag = Duel.Player == 0;
        flag |= Duel.Player == 1 && Duel.Phase == DuelPhase.End;
        flag |= DefaultOnBecomeTarget();

        if (flag)
        {
            currentDestroyCardList.Add(selected);
            AI.SelectCard(selected);
            return true;
        }

        return false;
    }

    public bool EvilswarmExcitonKnightActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        return DefaultEvilswarmExcitonKnightEffect();
    }

    public bool AbyssDwellerActivate()
    {
        if (botSolvedCardIdList.Contains(CardId.AbyssDweller)) return false;

        if (Duel.Player == 0 && Bot.HasInHandOrInSpellZone(CardId.RyzealPlugIn))
        {
            List<int> checkIdList = new List<int> { CardId.NodeRyzeal, CardId.ThodeRyzeal, CardId.ExRyzeal };
            foreach (int checkId in checkIdList)
            {
                if (Card.Overlays.Contains(checkId) && !Bot.HasInHand(checkId) && !activatedCardIdList.Contains(checkId))
                {
                    return true;
                }
                return false;
            }
        }
        if (Duel.Player == 1)
        {
            if (CheckWhetherNegated(true)) return false;
            if (EnemyDeckHasType(SetcodeAtlantean)) return true;
            return Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0;
        }

        return false;
    }

    public bool Number60DugaresTheTimelessActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        if (Number60DugaresTheTimelessDrawEffect() || Number60DugaresTheTimelessDoubleTarget() != null || Number60DugaresTheTimelessRebornEffect())
        {
            activatedCardIdList.Add(Card.Id);
            return true;
        }
        return false;
    }

    public bool Number60DugaresTheTimelessDrawEffect()
    {
        if (!DefaultCheckWhetherBotCanDraw() || Bot.Deck.Count < 2) return false;
        activatedCardIdList.Add(CardId.Number60DugaresTheTimeless);
        return true;
    }

    public ClientCard Number60DugaresTheTimelessDoubleTarget()
    {
        if (Util.IsTurn1OrMain2()) return null;
        ClientCard maxAttackMonster = Bot.MonsterZone.Where(c => c != null && (c.HasPosition(CardPosition.FaceUpAttack) || !summonThisTurn.Contains(c)))
            .OrderByDescending(c => c.Attack).FirstOrDefault();

        if (maxAttackMonster != null)
        {
            int maxBotAttack = maxAttackMonster.Attack;

            // defeat enemy monster
            ClientCard bestEnemyMonster = Enemy.MonsterZone.Where(c => c != null && c.IsFaceup() && (c.IsDisabled() || !c.IsMonsterInvincible()))
                .OrderByDescending(c => c.GetDefensePower()).FirstOrDefault();
            if (bestEnemyMonster != null)
            {
                int maxEnemyPower = bestEnemyMonster.GetDefensePower();
                if (bestEnemyMonster.IsAttack()) maxEnemyPower -= 1;
                if (maxBotAttack < maxEnemyPower && maxBotAttack * 2 > maxEnemyPower)
                {
                    return maxAttackMonster;
                }
            }

            // direct attack
            if (!botSolvedCardIdList.Contains(_CardId.EvilswarmExcitonKnight))
            {
                int currentAttack = GetBotCurrentTotalAttack();
                if (currentAttack < Enemy.LifePoints && currentAttack + maxBotAttack >= Enemy.LifePoints)
                {
                    return maxAttackMonster;
                }
            }
        }

        return null;
    }

    public bool Number60DugaresTheTimelessRebornEffect()
    {
        // not used

        return false;
    }

    public bool DonnerDaggerFurHireActivate()
    {
        if (CheckAtAdvantage() && !Bot.HasInHand(CardId.ExRyzeal))
        {
            return false;
        }

        ClientCard targetCard = GetProblematicEnemyMonster(canBeTarget: true, selfType: CardType.Monster);
        if (targetCard == null)
        {
            List<ClientCard> enemyMonsters = Enemy.GetMonsters();
            if (enemyMonsters.Count() > 0)
            {
                enemyMonsters.Sort(CardContainer.CompareCardAttack);
                enemyMonsters.Reverse();
                targetCard = enemyMonsters[0];
            }
        }

        if (targetCard != null)
        {
            AI.SelectCard(Card);
            AI.SelectNextCard(targetCard);
            currentDestroyCardList.Add(targetCard);
            return true;
        }

        return false;
    }
}
