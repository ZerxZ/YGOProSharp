namespace WindBot.Game.AI.Decks;

public partial class MalissOCGExecutor
{
    private bool MonsterRepos()
    {
        if (!Enemy.GetMonsters().Any(i => i.IsDefense())
            && Util.GetTotalAttackingMonsterAttack(0) + Card.Attack >= Enemy.LifePoints + Util.GetTotalAttackingMonsterAttack(1)
            && Card.IsDefense()
        )
            return true;
        return Card.IsFacedown();
    }

    private bool SpellSet()
    {
        return Card.HasType(CardType.Trap | CardType.QuickPlay);
    }

    private bool SpellSet_Maliss()
    {
        return Card.HasType(CardType.Trap) && Card.HasSetcode(SetCode.Maliss) && Bot.GetMonsters().Any(i => i.HasSetcode(SetCode.Maliss));
    }

    private bool Effect_Enemy_Turn()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Card.Id == CardId.Dimension_Shifter)
        {
            if (Duel.Player == 1 && Count.CheckCard(Card.Id))
            {
                Count.AddCard(Card.Id);
                return true;
            }
        }
        return Duel.Player == 1;
    }

    private bool Effect_Enemy_Chain()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        ClientCard LastChainCard = Util.GetLastChainCard();
        return LastChainCard != null && LastChainCard.Controller == 1;
    }

    private bool Effect_Infinite_Impermanence()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;

        ClientCard LastChainCard = Util.GetLastChainCard();

        if (Card.Location == CardLocation.SpellZone)
        {
            int this_seq = -1;
            int that_seq = -1;
            for (int i = 0; i < 5; ++i)
            {
                if (Bot.SpellZone[i] == Card) this_seq = i;
                if (Count.CheckPosition(this_seq)) return false;
                if (LastChainCard != null
                    && LastChainCard.Controller == 1 && LastChainCard.Location == CardLocation.SpellZone && Enemy.SpellZone[i] == LastChainCard) that_seq = i;
                else if (Duel.Player == 0 && Util.GetProblematicEnemySpell() != null
                    && Enemy.SpellZone[i] != null && Enemy.SpellZone[i].IsFloodgate()) that_seq = i;
            }
            if ((this_seq * that_seq >= 0 && this_seq + that_seq == 4)
                || Util.IsChainTarget(Card)
                || (LastChainCard != null && LastChainCard.Controller == 1 && LastChainCard.IsCode(_CardId.HarpiesFeatherDuster)))
            {
                Count.AddPosition(this_seq);
                return true;
            }
        }
        else
        {
            if (LastChainCard != null && LastChainCard.Controller == 1 && LastChainCard.Location == CardLocation.MonsterZone)
            {
                AI.SelectCard(LastChainCard);
                return true;
            }
        }
        return false;
    }

    private bool GoToBattlePhase()
    {
        if (!Enemy.GetMonsters().Any(i => i.IsDefense()))
        {
            if (Util.GetTotalAttackingMonsterAttack(0) >= Enemy.LifePoints + Util.GetTotalAttackingMonsterAttack(1))
            {
                return true;
            }
        }
        return false;
    }
}
