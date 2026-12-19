namespace WindBot.Game.AI.Decks;

public partial class ChainBurnExecutor
{
    private bool OjamaTrioset()
    {
        if (Bot.HasInSpellZone(CardId.OjamaTrio)) return false;
        return true;
    }

    private bool BrunSpellSet()
    {
        if (Card.IsCode(CardId.OjamaTrio) && Bot.HasInSpellZone(CardId.OjamaTrio)) return false;
        return (Card.IsTrap() || Card.HasType(CardType.QuickPlay)) && Bot.GetSpellCountWithoutField() < 5;
    }
}
