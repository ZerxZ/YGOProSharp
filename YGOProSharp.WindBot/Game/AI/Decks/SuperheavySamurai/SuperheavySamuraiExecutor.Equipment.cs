namespace WindBot.Game.AI.Decks;

public partial class SuperheavySamuraiExecutor
{
    private bool SoulpiercerEquipFunction() =>
        !DefaultCheckWhetherCardIdIsNegated(Card.Id) && EquipFromHand(CardId.Wagon, CardId.Wakaushi);

    private bool EquipFromHand(int primary, int secondary)
    {
        if (Card.Location != CardLocation.Hand) return false;
        if (!Bot.HasInMonstersZone(primary) && !Bot.HasInMonstersZone(secondary)) return false;
        AI.SelectCard(primary, secondary);
        return true;
    }

    private bool SoulpeacemakerEquipFunction()
    {
        if (Card.Location != CardLocation.Hand) return false;
        var scarecrow = Bot.GetMonstersInExtraZone().FirstOrDefault(card => card.Id == CardId.Scarecrow);
        if (scarecrow == null) return EquipFromHand(CardId.Scarecrow, CardId.Soulpiercer);
        AI.SelectCard(scarecrow);
        return true;
    }

    private bool SoulhornsEquipFunction() => EquipFromHand(CardId.Masurawo, CardId.Sarutobi);

    private bool SoulpeacemakerFunction()
    {
        if (Card.Location != CardLocation.SpellZone) return false;
        if (Bot.HasInMonstersZone(CardId.Soulpiercer))
            AI.SelectCard(CardId.Wakaushi);
        else if (Bot.HasInGraveyard(CardId.Soulpiercer) || !turn.ScalesUsed)
            AI.SelectCard(CardId.Scales);
        else
            AI.SelectCard(CardId.Soulpiercer);
        turn.SoulpeacemakerUsed = true;
        return true;
    }
}
