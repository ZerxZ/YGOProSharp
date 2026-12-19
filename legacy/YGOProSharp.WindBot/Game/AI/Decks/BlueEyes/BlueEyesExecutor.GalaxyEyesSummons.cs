namespace WindBot.Game.AI.Decks;

internal partial class BlueEyesExecutor
{
    private bool GalaxyEyesCipherDragonSummon()
    {
        if (Duel.Turn == 1 || SoulChargeUsed) return false;
        var monsters = Enemy.GetMonsters();
        static bool StrongDefense(ClientCard card) => card.IsDefense() && card.GetDefensePower() >= 3000;
        if (monsters.Count == 1)
            return !monsters[0].IsFacedown() && StrongDefense(monsters[0]) && monsters[0].HasType(CardType.Xyz);
        return monsters.Count >= 3 && monsters.Any(card => !card.IsFacedown()
            && (StrongDefense(card) || card.HasType(CardType.Xyz)));
    }

    private bool GalaxyEyesPrimePhotonDragonSummon() => Duel.Turn != 1 && Util.IsOneEnemyBetterThanValue(2999, false);

    private bool GalaxyEyesFullArmorPhotonDragonSummon()
    {
        if (Bot.HasInMonstersZone(CardId.GalaxyEyesCipherDragon))
        {
            foreach (ClientCard monster in Bot.GetMonsters())
            {
                if ((monster.IsDisabled() && monster.HasType(CardType.Xyz) && !monster.Equals(UsedGalaxyEyesCipherDragon))
                    || (Duel.Phase == DuelPhase.Main2 && monster.Equals(UsedGalaxyEyesCipherDragon)))
                {
                    AI.SelectCard(monster);
                    return true;
                }
            }
        }
        if (Bot.HasInMonstersZone(CardId.GalaxyEyesPrimePhotonDragon))
        {
            if (!Util.IsOneEnemyBetterThanValue(4000, false))
            {
                AI.SelectCard(CardId.GalaxyEyesPrimePhotonDragon);
                return true;
            }
        }
        return false;
    }

    private bool GalaxyEyesCipherBladeDragonSummon()
    {
        if (Bot.HasInMonstersZone(CardId.GalaxyEyesFullArmorPhotonDragon) && Util.GetProblematicEnemyCard() != null)
        {
            AI.SelectCard(CardId.GalaxyEyesFullArmorPhotonDragon);
            return true;
        }
        return false;
    }

    private bool GalaxyEyesDarkMatterDragonSummon()
    {
        if (Bot.HasInMonstersZone(CardId.GalaxyEyesFullArmorPhotonDragon))
        {
            AI.SelectCard(CardId.GalaxyEyesFullArmorPhotonDragon);
            return true;
        }
        return false;
    }
}
