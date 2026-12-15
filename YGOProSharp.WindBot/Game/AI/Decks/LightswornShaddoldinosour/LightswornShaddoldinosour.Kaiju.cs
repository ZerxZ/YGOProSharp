namespace WindBot.Game.AI.Decks;

public partial class LightswornShaddoldinosour
{
    private bool GamecieltheSeaTurtleKaijusp()
    {
        if (!Bot.HasInMonstersZone(CardId.UltimateConductorTytanno))
            return DefaultKaijuSpsummon();
        return false;
    }

    private bool RadiantheMultidimensionalKaijusp()
    {
        if (Enemy.HasInMonstersZone(CardId.GamecieltheSeaTurtleKaiju)) return true;
        if (Bot.HasInHand(CardId.DogorantheMadFlameKaiju) && !Bot.HasInMonstersZone(CardId.UltimateConductorTytanno)) return DefaultKaijuSpsummon();
        return false;
    }

    private bool DogorantheMadFlameKaijusp()
    {
        if (Enemy.HasInMonstersZone(CardId.GamecieltheSeaTurtleKaiju)) return true;
        if (Enemy.HasInMonstersZone(CardId.RadiantheMultidimensionalKaiju)) return true;
        return false;
    }

    private bool InterruptedKaijuSlumbereff()
    {
        if (Enemy.GetMonsterCount() - Bot.GetMonsterCount() >= 2)
            return DefaultInterruptedKaijuSlumber();
        return false;
    }
}
