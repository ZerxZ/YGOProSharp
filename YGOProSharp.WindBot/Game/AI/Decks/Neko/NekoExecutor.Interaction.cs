namespace WindBot.Game.AI.Decks;

public partial class NekoExecutor
{
    private bool ActivateObedienceSchooled()
    {
        Count.SetBeastOnly();
        return true;
    }

    private bool EffectMeteorite()
    {
        return Bot.GetMonsterCount() == 0 || Enemy.GetMonsterCount() == Bot.GetMonsterCount() + 2;
    }

    private bool EffectInfiniteImpermanence()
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
}
