namespace WindBot.Game.AI.Decks;

internal partial class BraveExecutor
{
    private bool MechaPhantomBeastAuroradonSummon()
    {
        return Bot.GetMonsterCount() <= 4; // has 3 field for tokens
    }

    private bool MechaPhantomBeastAuroradonEffect()
    {
        if (ActivateDescription == -1)
            return true;
        else
        {
            AI.SelectOption(1); // release 2 monsters
            AI.SelectCard(CardId.MechaPhantomBeastAuroradon);
            AI.SelectNextCard(CardId.MechaPhantomBeastToken);
            return true;
        }
    }
}
