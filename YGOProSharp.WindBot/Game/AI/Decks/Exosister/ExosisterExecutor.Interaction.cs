namespace WindBot.Game.AI.Decks;

internal partial class ExosisterExecutor
{
    public bool AshBlossomActivate()
    {
        if (CheckWhetherNegated(true) || !CheckLastChainShouldNegated()) return false;
        if (Duel.LastChainPlayer == 1 && Util.GetLastChainCard().IsCode(_CardId.MaxxC))
        {
            if (CheckAtAdvantage())
            {
                return false;
            }
        }
        return DefaultAshBlossomAndJoyousSpring();
    }

    public bool MaxxCActivate()
    {
        if (CheckWhetherNegated(true) || Duel.LastChainPlayer == 0) return false;
        return DefaultMaxxC();
    }

    public bool InfiniteImpermanenceActivate() =>
        !CheckWhetherNegated() && TryCounterWithImpermanence(priorityTarget: () => GetProblematicEnemyMonster(canBeTarget: true));

    public bool CalledbytheGraveActivate()
    {
        if (CheckWhetherNegated(true)) return false;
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
                if (code == CardId.DimensionShifter)
                {
                    return false;
                }
                ClientCard targetCard = Enemy.Graveyard.GetFirstMatchingCard(card => card.IsMonster() && card.IsOriginalCode(code));
                if (targetCard != null)
                {
                    if (!(Card.Location == CardLocation.SpellZone))
                    {
                        SelectSTPlace(null, true);
                    }
                    AI.SelectCard(targetCard);
                    currentNegatingIdList.Add(code);
                    return true;
                }
            }

            // banish target
            foreach (ClientCard cards in Enemy.Graveyard)
            {
                if (Duel.ChainTargets.Contains(cards))
                {
                    int code = cards.Id;
                    AI.SelectCard(cards);
                    currentNegatingIdList.Add(code);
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
                    currentNegatingIdList.Add(code);
                    return true;
                }
            }
        }

        // avoid danger monster in grave
        if (Duel.LastChainPlayer == 1) return false;
        List<ClientCard> targets = CheckDangerousCardinEnemyGrave(true);
        if (targets.Count() > 0)
        {
            int code = targets[0].GetOriginCode();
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
}
