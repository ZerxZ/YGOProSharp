namespace WindBot.Game.AI.Decks;

public partial class ApophisExecutor
{
    private void PlanSwampNegations()
    {
        // 其余表侧永续陷阱决定能无效的张数。
        int negateCount = Bot.GetSpells().Count(c => c != Card && c.IsFaceup() && c.HasType(CardType.Continuous) && c.HasType(CardType.Trap));
        negateCount += Bot.GetMonsters().Count(c => c.IsFaceup() && c.HasType(CardType.Continuous) && c.HasType(CardType.Trap));
        // 优先预留当前连锁中的目标。
        if (negateCount > 0)
        {
            foreach (ClientCard chain in Duel.CurrentChain)
            {
                if (chain.IsFaceup() && chain.IsOnField() && !currentNegateCardList.Contains(chain) && CheckCardShouldNegate(chain))
                {
                    negateCount--;
                    currentNegateCardList.Add(chain);
                    if (negateCount <= 0) break;
                }
            }
        }

        if (negateCount > 0)
        {
            // Find negatable enemy spell/trap cards on field that are not yet negated
            List<ClientCard> negatableSpellsTraps = Enemy.GetSpells().Where(c =>
                c.IsFaceup() &&
                !c.IsDisabled() &&
                !currentNegateCardList.Contains(c)
            ).ToList();

            // Mark negatable spell/trap cards as negated, up to the available count
            foreach (ClientCard card in negatableSpellsTraps)
            {
                currentNegateCardList.Add(card);
                negateCount--;
                if (negateCount <= 0) break;
            }
        }

        if (negateCount > 0)
        {
            // Find negatable enemy monsters on field that are not yet negated
            List<ClientCard> negatableMonsters = Enemy.GetMonsters().Where(c =>
                c.IsFaceup() &&
                !c.IsDisabled() &&
                !currentNegateCardList.Contains(c)
            ).ToList();

            // Mark negatable monsters as negated, up to the remaining count
            foreach (ClientCard card in negatableMonsters)
            {
                currentNegateCardList.Add(card);
                negateCount--;
                if (negateCount <= 0) break;
            }
        }
    }

    public bool ApophisTheSwampDeityActivate()
    {
        return ApophisTheSwampDeityActivateCheck(1);
    }

    public bool ApophisTheSwampDeityActivateForAttack()
    {
        return ApophisTheSwampDeityActivateCheck(2);
    }

    public bool ApophisTheSwampDeityActivateCheck(int activatePriority = 0)
    {
        if (CheckWhetherNegated()) return false;
        if (currentSummoningCount + Bot.GetMonsters().Count(c => c.Sequence < 5) >= 5) return false;

        bool shouldActivate = CanDisruptChain() || EnablesExtraDeckSummon() || EnablesMonsterEffect()
            || EnablesDrillbeam() || NeedsBattleBody(activatePriority);
        if (!shouldActivate) return false;

        PlanSwampNegations();
        currentSummoningCount++;
        return true;
    }
}
