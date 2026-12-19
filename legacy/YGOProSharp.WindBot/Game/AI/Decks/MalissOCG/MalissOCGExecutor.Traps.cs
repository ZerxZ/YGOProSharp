namespace WindBot.Game.AI.Decks;

public partial class MalissOCGExecutor
{
    private bool Effect_Maliss_TB_11()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Bot.GetMonsterCount() > 1
            && (!Bot.HasInMonstersZone(CardId.Maliss_Red_Ransom) || !Bot.HasInMonstersZone(CardId.Maliss_White_Binder))
        )
            return false;
        if (Bot.GetMonsters().Any(i => Count.CheckCardRemoved(i.Id)))
        {
            Count.AddCard(Card.Id);
            return true;
        }
        if (Bot.HasInMonstersZone(CardId.Maliss_Red_Ransom) && Count.CheckCardRemoved(CardId.Maliss_Red_Ransom))
        {
            Count.AddCard(Card.Id);
            return true;
        }
        return false;
    }

    private bool Effect_Maliss_MTP_07()
    {
        if (Duel.LastChainPlayer == 0) return false;
        if (DefaultCheckWhetherCardIsNegated(Card) || Duel.Player == 0 || Enemy.GetMonsters().Count(i => !i.IsShouldNotBeTarget()) + Enemy.GetSpells().Count(i => !i.IsShouldNotBeTarget() && (i.HasType(CardType.Field | CardType.Continuous | CardType.Equip) || i.IsFacedown())) == 0 || !Bot.GetMonsters().Any(i => i.HasSetcode(SetCode.Maliss) && i.HasType(CardType.Link))) return false;
        if (Bot.GetMonsterCount() > 1
            && (!Bot.HasInMonstersZone(CardId.Maliss_Red_Ransom) || !Bot.HasInMonstersZone(CardId.Maliss_White_Binder))
        )
            return false;
        if (Bot.GetMonsters().Any(i => Count.CheckCardRemoved(i.Id))
            && ((Count.CheckCard(CardId.Maliss_March_Hare) && !Bot.HasInHand(CardId.Maliss_March_Hare) && Check_Maliss_March_Hare(CardLocation.Hand))
                || (Count.CheckSummon() && (
                        (Count.CheckCard(CardId.Maliss_Dormouse) && !Bot.HasInMonstersZone(CardId.Maliss_Dormouse) && Check_Maliss_Dormouse())
                        || (Count.CheckCard(CardId.Maliss_White_Rabbit) && !Bot.HasInMonstersZone(CardId.Maliss_White_Rabbit) && Check_Maliss_White_Rabbit())
                        || (Count.CheckCard(CardId.Maliss_Chessy_Cat) && !Bot.HasInMonstersZone(CardId.Maliss_Chessy_Cat) && Check_Maliss_Chessy_Cat(null))
                    )
                )
            )
        )
        {
            Count.AddCard(Card.Id);
            return true;
        }
        if (Bot.HasInMonstersZone(CardId.Maliss_Red_Ransom) && Count.CheckCardRemoved(CardId.Maliss_Red_Ransom))
        {
            Count.AddCard(Card.Id);
            return true;
        }
        return false;
    }

    private bool Effect_Maliss_GWC_06()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Duel.Player == 0 && Bot.HasInGraveyard(CardId.Maliss_White_Binder))
            return false;
        if (Bot.GetMonsters().Any(i => Count.CheckCardRemoved(i.Id)) && Bot.Graveyard.Any(i => i.HasSetcode(SetCode.Maliss) && i.HasType(CardType.Link)))
        {
            Count.AddCard(Card.Id);
            return true;
        }
        return false;
    }

    private bool Effect_Remove()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        return (
            (!Bot.HasInMonstersZone(CardId.Maliss_Dormouse) && Count.CheckCard(CardId.Maliss_Dormouse) && Count.CheckCardRemoved(CardId.Maliss_Dormouse) && Check_Maliss_Dormouse())
            || (!Bot.HasInMonstersZone(CardId.Maliss_White_Rabbit) && Count.CheckCard(CardId.Maliss_White_Rabbit) && Count.CheckCardRemoved(CardId.Maliss_White_Rabbit) && Check_Maliss_White_Rabbit())
            || (!Bot.HasInMonstersZone(CardId.Maliss_Chessy_Cat) && Count.CheckCard(CardId.Maliss_Chessy_Cat) && Count.CheckCardRemoved(CardId.Maliss_White_Rabbit) && Check_Maliss_Chessy_Cat(null))
            || (Count.CheckCardRemoved(CardId.Maliss_March_Hare) && Check_Maliss_March_Hare(CardLocation.Removed) && Bot.Banished.Any(i => i.HasSetcode(SetCode.Maliss) && i.HasType(CardType.Monster)))
        );
    }
}
