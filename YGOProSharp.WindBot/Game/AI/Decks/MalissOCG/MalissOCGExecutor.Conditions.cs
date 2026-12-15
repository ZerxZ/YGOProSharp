namespace WindBot.Game.AI.Decks;

public partial class MalissOCGExecutor
{
    private bool Check_Maliss_in_the_Mirror(CardLocation loc)
    {
        if (loc == CardLocation.Removed)
        {
            if (!Count.CheckCard(CardId.Artifact_Lancea) || !Count.CheckCardRemoved(CardId.Maliss_March_Hare))
                return false;
            List<ClientCard> cards = Bot.Hand.ToList();
            cards.AddRange(Bot.GetMonsters());
            cards.AddRange(Bot.GetSpells());
            cards.AddRange(Bot.Graveyard);
            cards.AddRange(Bot.Banished);
            return Bot.Graveyard.Any(i => i.HasSetcode(SetCode.Maliss)
                && (
                    (i.HasType(CardType.Monster) && cards.Count(j => j.HasType(CardType.Monster)) < 10)
                    || (i.HasType(CardType.Spell) && cards.Count(j => j.HasType(CardType.Spell)) < 4)
                    || (i.HasType(CardType.Trap) && cards.Count(j => j.HasType(CardType.Trap)) < 3)
                )
            );
        }
        else
        {
            List<ClientCard> cards = Bot.Hand.GetMonsters();
            cards.AddRange(Bot.GetMonsters());
            return cards.Any(i => Count.CheckCardRemoved(i.Id));
        }
    }

    private bool Check_Maliss_Chessy_Cat(ClientCard chessyCat)
    {
        return Bot.Hand.Any(i => i.HasSetcode(SetCode.Maliss)
                && !i.HasType(CardType.Trap)
                && i != chessyCat
                && Count.CheckCardRemoved(i.Id)
            ) && Count.CheckCard(CardId.Maliss_Chessy_Cat);
    }

    private bool Check_Maliss_White_Rabbit()
    {
        return Bot.Graveyard.Count(i => i.HasSetcode(SetCode.Maliss) && i.HasType(CardType.Trap)) < 3
            && Count.CheckCard(CardId.Maliss_White_Rabbit);
    }

    private bool Check_Maliss_Dormouse()
    {
        List<ClientCard> cards = Bot.Hand.ToList();
        cards.AddRange(Bot.GetMonsters());
        cards.AddRange(Bot.GetSpells());
        cards.AddRange(Bot.Graveyard);
        cards.AddRange(Bot.Banished);
        return cards.Count(i => i.HasSetcode(SetCode.Maliss) && i.HasType(CardType.Monster)) < 9
            && Count.CheckCard(CardId.Maliss_Dormouse);
    }

    private bool Check_Maliss_March_Hare(CardLocation loc)
    {
        if (loc == CardLocation.Removed)
        {
            if (!Count.CheckCard(CardId.Artifact_Lancea))
                return false;
            return (Bot.Banished.Any(i => i.HasSetcode(SetCode.Maliss)
                && i.HasType(CardType.Monster)
            ) || Count.CheckCard(CardId.Maliss_March_Hare)) && Count.CheckCardRemoved(CardId.Maliss_March_Hare);
        }
        else
        {
            if (!Count.CheckCard(CardId.Artifact_Lancea))
                return false;
            return Bot.Graveyard.GetMonsters().Any(i => i.HasSetcode(SetCode.Maliss));
        }
    }
}
