namespace WindBot.Game.AI.Decks;

public partial class DogmatikaExecutor
{
    public bool AshBlossomActivate()
    {
        if (CheckWhetherNegated() || !CheckLastChainShouldNegated()) return false;
        if (Duel.LastChainPlayer == 1 && Util.GetLastChainCard()?.IsCode(_CardId.MaxxC) == true && CheckAtAdvantage())
            return false;
        if (!DefaultAshBlossomAndJoyousSpring()) return false;
        CheckDeactiveFlag();
        return true;
    }

    public bool MaxxCActivate()
    {
        if (CheckWhetherNegated() || Duel.LastChainPlayer == 0) return false;
        if (Enemy.HasInMonstersZone(CardId.KnightmareCorruptorIblee, true, false, true) && !confirmLink2) return false;
        return DefaultMaxxC();
    }

    public bool CalledbytheGraveActivate()
    {
        if (CheckWhetherNegated() || !CheckLastChainShouldNegated()) return false;
        if (CheckAtAdvantage() && Duel.LastChainPlayer == 1 && Util.GetLastChainCard().IsCode(_CardId.MaxxC))
        {
            return false;
        }
        if (Duel.LastChainPlayer == 1)
        {
            // negate
            if (Util.GetLastChainCard().IsMonster())
            {
                int code = Util.GetLastChainCard().GetOriginCode();
                if (code == 0) return false;
                if (CheckCalledbytheGrave(code) > 0) return false;
                if (Util.GetLastChainCard().IsCode(_CardId.MaxxC) && CheckAtAdvantage())
                {
                    return false;
                }
                if (Enemy.Graveyard.GetFirstMatchingCard(card => card.IsMonster() && card.IsOriginalCode(code)) != null)
                {
                    if (!(Card.Location == CardLocation.SpellZone))
                    {
                        SelectSTPlace(null, true);
                    }
                    AI.SelectCard(code);
                    currentNegatingIdList.Add(code);
                    CheckDeactiveFlag();
                    return true;
                }
            }

            // banish target
            foreach (ClientCard cards in Enemy.Graveyard)
            {
                if (Duel.ChainTargets.Contains(cards) && cards.IsMonster())
                {
                    if (!(Card.Location == CardLocation.SpellZone))
                    {
                        SelectSTPlace(null, true);
                    }
                    int code = cards.GetOriginCode();
                    AI.SelectCard(cards);
                    currentNegatingIdList.Add(code);
                    return true;
                }
            }

            // become targets
            if (Duel.ChainTargets.Contains(Card))
            {
                List<ClientCard> enemyMonsters = Enemy.Graveyard.GetMatchingCards(card => card.IsMonster()).ToList();
                if (enemyMonsters.Count() > 0)
                {
                    enemyMonsters.Sort(CardContainer.CompareCardAttack);
                    enemyMonsters.Reverse();
                    int code = enemyMonsters[0].Id;
                    AI.SelectCard(enemyMonsters);
                    currentNegatingIdList.Add(code);
                    return true;
                }
            }
        }

        // avoid danger monster in grave
        if (Duel.LastChainPlayer == 1) return false;
        List<ClientCard> targets = GetDangerousCardinEnemyGrave(true);
        if (targets.Count() > 0)
        {
            int code = targets[0].Id;
            if (!(Card.Location == CardLocation.SpellZone))
            {
                SelectSTPlace(null, true);
            }
            AI.SelectCard(targets);
            currentNegatingIdList.Add(code);
            return true;
        }

        return false;
    }

    public bool CrossoutDesignatorActivate()
    {
        if (CheckWhetherNegated() || !CheckLastChainShouldNegated()) return false;
        // negate
        if (Duel.LastChainPlayer == 1 && Util.GetLastChainCard() != null)
        {
            int code = Util.GetLastChainCard().GetOriginCode();
            if (code == 0) return false;
            // do not negate black witch
            if (code == CardId.DiabellstarTheBlackWitch) return false;
            if (CheckCalledbytheGrave(code) > 0) return false;
            if (Bot.HasInDeck(code))
            {
                if (!(Card.Location == CardLocation.SpellZone))
                {
                    SelectSTPlace(null, true);
                }
                AI.SelectAnnounceID(code);
                currentNegatingIdList.Add(code);
                CheckDeactiveFlag();
                return true;
            }
        }
        return false;
    }

    public bool InfiniteImpermanenceActivate()
    {
        if (CheckWhetherNegated()) return false;
        return CounterWithPlannedImpermanence(currentNegateMonsterList,
            () => GetProblematicEnemyMonster(canBeTarget: true),
            () => GetMonsterListForTargetNegate(canBeTrapTarget: true));
    }
}
