namespace WindBot.Game.AI.Decks;

internal partial class BraveExecutor
{
    private bool MechaPhantomBeastOLionEffect()
    {
        if (Bot.GetMonsterCount() >= 3
            && ((Bot.HasInExtra(CardId.MechaPhantomBeastAuroradon) && Bot.HasInMonstersZone(CardId.CrystronHalqifibrax))
                || Bot.HasInMonstersZone(CardId.MechaPhantomBeastAuroradon)))
            return false;
        if (ActivateDescription == -1)
        {
            BeastOLionUsed = true;
            return true;
        }
        return !BeastOLionUsed;
    }

    private bool JetSynchronEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        int[] materials = new[] {
            CardId.MechaPhantomBeastToken
        };
        if (Bot.MonsterZone.GetMatchingCardsCount(card => card.IsCode(materials)) >= 2 || Bot.GetMonsterCount() <= 3)
        {
            JetSynchronUsed = true;
            AI.SelectCard(GetHandCost());
            return true;
        }
        return false;
    }
}
