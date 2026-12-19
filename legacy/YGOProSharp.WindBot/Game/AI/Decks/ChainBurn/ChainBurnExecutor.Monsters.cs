namespace WindBot.Game.AI.Decks;

public partial class ChainBurnExecutor
{
    private bool MichionTimelordsummon()
    {
        if (Duel.Turn == 1)
            return false;
        return true;
    }

    private bool SandaionTheTimelord_summon()
    {
        Logger.DebugWriteLine("&&&&&&&&&SandaionTheTimelord_summon");
        return true;
    }

    private bool AbouluteKingBackJacksummon()
    {
        return !noSpecialSummons;
    }

    private bool AbouluteKingBackJackeff()
    {
        if (ActivateDescription == -1)
        {
            AI.SelectCard(AbouluteKingBackJack_List_1());
            AI.SelectNextCard(AbouluteKingBackJack_List_2());
        }

        return true;
    }

    private bool SandaionTheTimelordeff()
    {
        Logger.DebugWriteLine("***********SandaionTheTimelordeff");
        return true;
    }

    private bool Mathematicianeff()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            AI.SelectCard(CardId.AbouluteKingBackJack);
            return true;
        }
        return true;
    }

    private bool DiceJarfacedown()
    {
        foreach (ClientCard card in Bot.GetMonsters())

        {
            if (card.IsCode(CardId.DiceJar) && card.IsFacedown())
                return true;
            break;
        }
        return false;
    }
}
