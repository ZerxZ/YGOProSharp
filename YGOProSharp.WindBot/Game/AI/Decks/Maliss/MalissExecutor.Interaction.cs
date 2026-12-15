namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        => PreferDefence(cardId) ? CardPosition.FaceUpDefence : base.OnSelectPosition(cardId, positions);

    public bool AshBlossomActivate()
    {
        if (CheckWhetherNegated(true) || !CheckLastChainShouldNegated()) return false;
        if (Duel.LastChainPlayer == 1 && Util.GetLastChainCard().IsCode(_CardId.MaxxC))
        {
            if (CheckAtAdvantage() && Duel.Turn > 1)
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

    public bool InfiniteImpermanenceActivate()
    {
        if (CheckWhetherNegated()) return false;
        foreach (ClientCard m in Enemy.GetMonsters())
        {
            if (m.IsMonsterShouldBeDisabledBeforeItUseEffect() && !m.IsDisabled() && Duel.LastChainPlayer != 0)
            {

                if (Card.Location == CardLocation.Hand)
                {
                    SelectSTPlace(Card, true);
                }
                AI.SelectCard(m);
                return true;
            }
        }

        ClientCard LastChainCard = Util.GetLastChainCard();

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
                || (Util.IsChainTarget(Card))
                || (LastChainCard != null && LastChainCard.Controller == 1 && LastChainCard.IsCode(_CardId.HarpiesFeatherDuster)))
            {
                ClientCard target = GetProblematicEnemyMonster(canBeTarget: true);
                List<ClientCard> enemyMonsters = Enemy.GetMonsters();
                AI.SelectCard(target);

                return true;
            }
        }
        if ((LastChainCard == null || LastChainCard.Controller != 1 || LastChainCard.Location != CardLocation.MonsterZone
            || LastChainCard.IsDisabled() || LastChainCard.IsShouldNotBeTarget() || LastChainCard.IsShouldNotBeSpellTrapTarget()))
            return false;

        if (Card.Location == CardLocation.Hand)
        {
            SelectSTPlace(Card, true);
        }
        if (LastChainCard != null) AI.SelectCard(LastChainCard);
        else
        {
            List<ClientCard> enemyMonsters = Enemy.GetMonsters();
            enemyMonsters.Sort(CardContainer.CompareCardAttack);
            enemyMonsters.Reverse();
            foreach (ClientCard card in enemyMonsters)
            {
                if (card.IsFaceup() && !card.IsShouldNotBeTarget() && !card.IsShouldNotBeSpellTrapTarget())
                {
                    AI.SelectCard(card);
                    return true;
                }
            }
        }
        return true;
    }

    public bool CrossoutDesignatorActivate()
        => !CheckWhetherNegated() && CheckLastChainShouldNegated() && DeclareCrossout(currentNegateCardList);

    public bool CalledbytheGraveActivate()
    {
        if (CheckWhetherNegated() || !CheckLastChainShouldNegated())
        {
            return false;
        }
        if (Duel.LastChainPlayer == 1)
        {
            if (Util.GetLastChainCard().IsMonster())
            {
                int code = Util.GetLastChainCard().GetOriginCode();
                if (code == 0) return false;
                if (DefaultCheckWhetherCardIdIsNegated(code)) return false;
                if (Util.GetLastChainCard().IsCode(_CardId.MaxxC) && CheckAtAdvantage() && Duel.Turn > 1)
                {
                    return false;
                }
                ClientCard graveTarget = Enemy.Graveyard.GetFirstMatchingCard(card => card.IsMonster() && card.GetOriginCode() == code);
                if (graveTarget != null)
                {
                    if (!(Card.Location == CardLocation.SpellZone))
                    {
                        SelectSTPlace(null, true);
                    }
                    AI.SelectCard(graveTarget);
                    currentDestroyCardList.Add(graveTarget);
                    return true;
                }
            }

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
}
