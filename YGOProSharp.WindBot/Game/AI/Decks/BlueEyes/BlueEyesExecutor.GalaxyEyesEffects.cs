namespace WindBot.Game.AI.Decks;

internal partial class BlueEyesExecutor
{
    private bool GalaxyEyesPrimePhotonDragonEffect()
    {
        return true;
    }

    private bool GalaxyEyesCipherDragonEffect()
    {
        var monsters = Enemy.GetMonsters();
        var target = monsters.FirstOrDefault(card => card.HasType(CardType.Xyz))
            ?? monsters.FirstOrDefault(card => card.IsDefense());
        if (target != null) AI.SelectCard(target);
        UsedGalaxyEyesCipherDragon = Card;
        return true;
    }

    private bool GalaxyEyesFullArmorPhotonDragonEffect()
    {
        var target = Util.GetProblematicEnemySpell() ?? Util.GetProblematicEnemyMonster()
            ?? Enemy.GetSpells().FirstOrDefault(card => card.IsFaceup())
            ?? FullArmorMonsterTarget();
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private ClientCard FullArmorMonsterTarget()
    {
        var monsters = Enemy.GetFaceupMonsters();
        if (monsters.Count == 2)
        {
            var threat = monsters.FirstOrDefault(card => card.IsMonsterInvincible() ||
                card.IsMonsterDangerous() || card.GetDefensePower() > 4000);
            if (threat != null) return threat;
        }
        return monsters.FirstOrDefault(card => card.IsDefense()) ?? monsters.FirstOrDefault();
    }

    private bool GalaxyEyesCipherBladeDragonEffect()
    {
        if (Card.Location == CardLocation.Grave) return true;
        var monsters = Enemy.GetMonsters();
        var spells = Enemy.GetSpells();
        var target = Util.GetProblematicEnemyCard()
            ?? monsters.FirstOrDefault(card => card.IsDefense()) ?? monsters.FirstOrDefault()
            ?? spells.FirstOrDefault(card => card.IsFacedown()) ?? spells.FirstOrDefault();
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private bool GalaxyEyesDarkMatterDragonEffect()
    {
        int[] costs = [CardId.WhiteStoneOfAncients, CardId.WhiteStoneOfLegend, CardId.DragonSpiritOfWhite, CardId.WhiteDragon];
        AI.SelectCard(costs);
        AI.SelectNextCard(costs);
        return true;
    }
}
