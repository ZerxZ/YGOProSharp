namespace WindBot.Game.AI.Decks;

public partial class MalissOCGExecutor
{
    private bool Effect_Maliss_Removed(int lp = 300)
    {
        int ct = 5 - Bot.GetMonstersInMainZone().Count;
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Card.HasType(CardType.Monster) && !Card.IsCode(CardId.Maliss_March_Hare)
            && ct - Duel.CurrentChain.Count(i => i.HasSetcode(SetCode.Maliss)
                && i.Location == CardLocation.Removed
                && i.HasType(CardType.Monster)
            ) <= 0
        ) return false;
        if (Bot.LifePoints > lp && Card.Location == CardLocation.Removed)
        {
            Count.AddCardRemoved(Card.Id);
            return true;
        }
        return false;
    }

    private bool Effect_Maliss_Chessy_Cat()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (ActivateDescription == Util.GetStringId(CardId.Maliss_Chessy_Cat, 0))
        {
            if (CanUseShifterBanish())
            {
                if (Bot.Hand.Any(i => i.HasSetcode(SetCode.Maliss)
                && Count.CheckCardRemoved(i.Id)
                    && !i.HasType(CardType.Trap)
                        && (!i.IsCode(CardId.Maliss_in_the_Mirror) || Check_Maliss_in_the_Mirror(CardLocation.Removed))
                ))
                {
                    Count.AddCard(Card.Id);
                    return true;
                }
                if (Bot.HasInHand(CardId.Maliss_March_Hare) && !Bot.Graveyard.Any(i => i.HasSetcode(SetCode.Maliss)))
                {
                    Count.AddCard(Card.Id);
                    return true;
                }
                return false;
            }

            if (Bot.Hand.Any(i => i.HasSetcode(SetCode.Maliss)
                && Count.CheckCardRemoved(i.Id)
                    && !i.HasType(CardType.Trap)
            ))
            {
                Count.AddCard(Card.Id);
                return true;
            }
            return false;
        }
        else
            return Effect_Maliss_Removed();
    }

    private bool Effect_Maliss_March_Hare()
    {
        if (Util.GetLastChainCard() != null && Util.GetLastChainCard().IsCode(CardId.Allied_Code_Talker_Ignister)) return false;
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Card.Location == CardLocation.Hand)
        {
            if (Duel.Player == 1
                && (!Bot.Graveyard.Any(i => i.HasSetcode(SetCode.Maliss) && i.HasType(CardType.Link))
                || Bot.GetMonstersInMainZone().Count() > 3)
            )
                return false;
            if (Bot.HasInMonstersZone(CardId.Maliss_Chessy_Cat) && Count.CheckCard(CardId.Maliss_Chessy_Cat))
                return false;
            if (Check_Maliss_March_Hare(CardLocation.Hand))
            {
                Count.AddCard(Card.Id);
                return true;
            }
            return false;
        }
        else
            return Effect_Maliss_Removed();
    }

    private bool Effect_Maliss_Dormouse()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Card.Location == CardLocation.MonsterZone)
        {
            Count.AddCard(Card.Id);
            return true;
        }
        else
            return Effect_Maliss_Removed();
    }

    private bool Summon_Maliss_Chessy_Cat()
    {
        if (Check_Maliss_Chessy_Cat(Card))
        {
            Count.AddSummon();
            return true;
        }
        return false;
    }

    private bool Effect_White_Rabbit()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Card.Location == CardLocation.MonsterZone)
        {
            Count.AddCard(Card.Id);
            return true;
        }
        else
            return Effect_Maliss_Removed();
    }

    private bool Summon_Maliss_Dormouse()
    {
        if (Check_Maliss_Dormouse())
        {
            Count.AddSummon();
            return true;
        }
        return false;
    }

    private bool Summon_Maliss_White_Rabbit()
    {
        if (Check_Maliss_White_Rabbit())
        {
            Count.AddSummon();
            return true;
        }
        return false;
    }
}
