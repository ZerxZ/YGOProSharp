namespace WindBot.Game.AI.Decks;

public partial class ApophisExecutor
{
    private IList<ClientCard> SelectSerpentTarget(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.Destroy)
        {
            List<ClientCard> targetList = GetNormalEnemyTargetList();
            foreach (ClientCard target in targetList)
            {
                if (cards.Contains(target))
                {
                    currentNegateCardList.Add(target);
                    return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                }
            }
        }
        if (hint == HintMsg.Set)
        {
            int targetId = CardId.ApophisTheSwampDeity;
            // if no other continuous trap can be found, then use ApophisTheSerpent
            bool hasOtherContinuousTrap = false;
            if (Bot.GetSpellCountWithoutField() <= 3 && Bot.HasInGraveyard(CardId.ApophisTheSerpent))
            {
                hasOtherContinuousTrap = true;
            }
            if (Bot.GetSpells().Any(c => c.HasType(CardType.Continuous)) || Bot.GetMonsters().Any(c => c.HasType(CardType.Continuous)))
            {
                hasOtherContinuousTrap = true;
            }
            if (!hasOtherContinuousTrap)
            {
                targetId = CardId.ApophisTheSerpent;
            }
            ClientCard target = cards.FirstOrDefault(c => c.IsCode(targetId));
            if (target != null)
            {
                currentNegateCardList.Add(target);
                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
            }
            // select remaining cards
            return Util.CheckSelectCount(cards, cards, min, max);
        }
        return null;
    }

    private IList<ClientCard> SelectTrapTarget(CardSelectionPrompt prompt, int code)
    {
        var (cards, min, max, _, _) = prompt;
        switch (code)
        {
            case CardId.AnubisTheLastJudge:
                {
                    List<ClientCard> targetList = GetNormalEnemyTargetList(canBeTarget: true, ignoreCurrentDestroy: true, selfType: CardType.Monster, forNegate: false);
                    foreach (ClientCard target in targetList)
                    {
                        if (cards.Contains(target))
                        {
                            return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                        }
                    }
                    // destroy set this turn
                    foreach (ClientCard target in cards)
                    {
                        if (enemyPlaceThisTurn.Contains(target))
                        {
                            return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                        }
                    }
                    break;
                }
            case CardId.PrimiteDrillbeam:
                {
                    // negate cards on chain
                    foreach (ClientCard card in Duel.CurrentChain)
                    {
                        if (card.Controller == 1 && card.IsOnField() && card.IsFaceup() && !card.IsDisabled() && !currentNegateCardList.Contains(card)
                            && CheckCanBeTargeted(card, true, CardType.Spell) && CheckCardShouldNegate(card) && cards.Contains(card))
                        {
                            currentNegateCardList.Add(card);
                            return Util.CheckSelectCount(new List<ClientCard> { card }, cards, min, max);
                        }
                    }
                    // remove problematic enemy cards
                    List<ClientCard> targetList = GetNormalEnemyTargetList(canBeTarget: true, ignoreCurrentDestroy: true, selfType: CardType.Monster, forNegate: false);
                    foreach (ClientCard target in targetList)
                    {
                        if (cards.Contains(target))
                        {
                            currentNegateCardList.Add(target);
                            return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                        }
                    }
                    // select enemy cards
                    List<ClientCard> enemyCards = Util.ShuffleList(cards.Where(c => c.Controller == 1).ToList());
                    foreach (ClientCard target in enemyCards)
                    {
                        if (cards.Contains(target))
                        {
                            currentNegateCardList.Add(target);
                            return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                        }
                    }
                    break;
                }
            case CardId.DominusSpark:
                {
                    List<ClientCard> targetList = GetNormalEnemyTargetList(ignoreCurrentDestroy: false);
                    foreach (ClientCard target in targetList)
                    {
                        if (cards.Contains(target))
                        {
                            currentNegateCardList.Add(target);
                            return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                        }
                    }
                    break;
                }
        }
        return null;
    }

    private IList<ClientCard> SelectExtraDeckTarget(CardSelectionPrompt prompt, int code)
    {
        var (cards, min, max, hint, _) = prompt;
        switch (code)
        {
            case CardId.BaronneDeFleur:
                {
                    if (hint == HintMsg.Destroy)
                    {
                        List<ClientCard> targetList = GetNormalEnemyTargetList();
                        foreach (ClientCard target in targetList)
                        {
                            if (cards.Contains(target))
                            {
                                currentNegateCardList.Add(target);
                                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                            }
                        }
                    }
                    break;
                }
            case CardId.SuperdreadnoughtRailCannonFlyingLauncher:
                {
                    List<ClientCard> targetList = GetNormalEnemySpellTargetList(true, false, CardType.Monster);
                    if (hint == HintMsg.RemoveXyz)
                    {
                        int detachCount = Math.Max(min, Math.Min(targetList.Count, max));
                        return Util.CheckSelectCount(cards, cards, detachCount, detachCount);
                    }
                    if (hint == HintMsg.Destroy)
                    {
                        List<ClientCard> destroyList = new List<ClientCard>();
                        foreach (ClientCard target in targetList)
                        {
                            if (cards.Contains(target))
                            {
                                destroyList.Add(target);
                                if (destroyList.Count >= max)
                                {
                                    currentNegateCardList.AddRange(destroyList);
                                    return Util.CheckSelectCount(destroyList, cards, min, max);
                                }
                            }
                        }
                    }
                    break;
                }

            case CardId.SilhouhatteRabbit:
                {
                    if (hint == HintMsg.Destroy)
                    {
                        List<ClientCard> targetList = GetNormalEnemySpellTargetList(true, false, CardType.Monster, false);
                        foreach (ClientCard target in targetList)
                        {
                            if (cards.Contains(target))
                            {
                                currentNegateCardList.Add(target);
                                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                            }
                        }
                    }
                    break;
                }
        }
        return null;
    }
}
