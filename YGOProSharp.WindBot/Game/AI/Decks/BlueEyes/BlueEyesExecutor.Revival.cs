namespace WindBot.Game.AI.Decks;

internal partial class BlueEyesExecutor
{
    private bool RebornEffect()
    {
        if (Duel.Player == 0 && Duel.CurrentChain.Count > 0)
        {
            // Silver's Cry spsummon Dragon Spirit at chain 2 will miss the timing
            return false;
        }
        if (Duel.Player == 0 && (Duel.Phase == DuelPhase.Draw || Duel.Phase == DuelPhase.Standby))
        {
            // Let Azure-Eyes spsummon first
            return false;
        }
        IList<int> targets = new[] {
                CardId.HopeHarbingerDragonTitanicGalaxy,
                CardId.GalaxyEyesDarkMatterDragon,
                CardId.AlternativeWhiteDragon,
                CardId.AzureEyesSilverDragon,
                CardId.BlueEyesSpiritDragon,
                CardId.WhiteDragon,
                CardId.DragonSpiritOfWhite
            };
        if (!Bot.HasInGraveyard(targets))
        {
            return false;
        }
        ClientCard floodgate = Enemy.SpellZone.GetFloodgate();
        if (floodgate != null && Bot.HasInGraveyard(CardId.DragonSpiritOfWhite))
        {
            AI.SelectCard(CardId.DragonSpiritOfWhite);
        }
        else
        {
            AI.SelectCard(targets);
        }
        return true;
    }

    private int PreferredBlueEyes() => Enemy.GetSpellCount() > 0 ? CardId.DragonSpiritOfWhite : CardId.WhiteDragon;

    private bool AzureEyesSilverDragonEffect()
    {
        AI.SelectCard(PreferredBlueEyes());
        return true;
    }

    private bool SoulChargeEffect()
    {
        if (Bot.HasInMonstersZone(CardId.BlueEyesSpiritDragon, true)) return false;
        int space = 5 - Bot.GetMonstersInMainZone().Count;
        int count = Math.Min(Bot.GetGraveyardMonsters().Count, space);
        if (count < 2 || Bot.LifePoints <= count * 1000) return false;
        if (Duel.Turn != 1 && CanWinByBattle()) return false;

        AI.SelectCard(CardId.BlueEyesSpiritDragon, CardId.HopeHarbingerDragonTitanicGalaxy,
            CardId.AlternativeWhiteDragon, CardId.WhiteDragon, CardId.DragonSpiritOfWhite,
            CardId.AzureEyesSilverDragon, CardId.WhiteStoneOfAncients, CardId.WhiteStoneOfLegend);
        SoulChargeUsed = true;
        return true;
    }

    private bool CanWinByBattle()
    {
        int attack = Bot.GetMonsters().Where(card => !card.IsDefense()).Sum(card => card.Attack);
        int defense = Enemy.GetMonsters().Sum(card => card.GetDefensePower());
        return attack - defense >= Enemy.LifePoints;
    }
}
