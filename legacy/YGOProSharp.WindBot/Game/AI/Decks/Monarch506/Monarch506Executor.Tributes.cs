namespace WindBot.Game.AI.Decks;

internal partial class Monarch506Executor
{
    // ===== 怪兽的召唤与效果 =====
    private bool LightAndDarknessDragonSummon()
    {
        return ShouldSummonLightAndDarknessDragon(
            GetLikelyTributes(2));
    }

    private bool ShouldSummonLightAndDarknessDragon(
        IList<ClientCard> tributes)
    {
        if (_normalSummoned ||
            OwnLightAndDarknessDragonCanNegate())
            return false;

        bool soulExchangeSuppliesOne =
            _soulExchangeTurn == Duel.Turn &&
            tributes.Count == 1;
        if (tributes.Count < 2 && !soulExchangeSuppliesOne)
            return false;

        int lowValueCount = tributes.Count(IsLowValueTribute);
        bool underPressure =
            Util.GetProblematicEnemyCard() != null ||
            Util.IsAllEnemyBetter(true) ||
            Enemy.GetMonsterCount() >= 2;
        if (soulExchangeSuppliesOne)
            return lowValueCount > 0 || underPressure;
        if (lowValueCount >= 2)
            return Bot.GetSpellCount() <= 1 || underPressure;

        int tributePower = tributes.Sum(card => card.GetDefensePower());
        return (underPressure ||
            tributes.Any(card => card.Owner == 1)) &&
            tributePower <= 3000 &&
            Bot.GetSpellCount() <= 1;
    }

    private bool RaizaTheStormMonarchSummon()
    {
        return ShouldSummonRaizaTheStormMonarch(
            GetLikelyTributes(1));
    }

    private bool ShouldSummonRaizaTheStormMonarch(
        IList<ClientCard> tributes)
    {
        int returnableMonsterCount = Enemy.GetMonsters()
            .Count(card =>
                !card.HasType(CardType.Token) &&
                !card.IsShouldNotBeTarget() &&
                !card.IsShouldNotBeMonsterTarget());
        int returnableSpellCount = Enemy.GetSpells()
            .Count(card =>
                !card.IsShouldNotBeTarget() &&
                !card.IsShouldNotBeMonsterTarget());
        if (_normalSummoned ||
            OwnLightAndDarknessDragonCanNegate() ||
            returnableMonsterCount + returnableSpellCount == 0)
            return false;

        bool soulExchangeUsed = _soulExchangeTurn == Duel.Turn;
        if (soulExchangeUsed &&
            returnableSpellCount == 0 &&
            (Enemy.GetMonsterCount() < 2 ||
            returnableMonsterCount == 0))
            return false;

        if (tributes.Count == 0)
            return soulExchangeUsed;

        ClientCard tribute = tributes[0];
        bool valuableTarget =
            Util.GetProblematicEnemyCard(0, true) != null ||
            Enemy.GetMonsters().Any(card =>
                card.IsMonsterDangerous() ||
                card.GetDefensePower() >= 1800) ||
            Enemy.GetSpells().Any(card =>
                card.IsFacedown() || card.IsFloodgate());
        return IsLowValueTribute(tribute) ||
            valuableTarget &&
            tribute.GetDefensePower() < 2400;
    }
}
