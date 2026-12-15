namespace WindBot.Game.AI.Decks;

internal partial class BlueEyesExecutor
{
    private readonly List<ClientCard> UsedAlternativeWhiteDragon = new();
    private ClientCard UsedGalaxyEyesCipherDragon;
    private bool AlternativeWhiteDragonSummoned = false;
    private bool SoulChargeUsed = false;

    public override void OnNewTurn()
    {
        // reset
        UsedAlternativeWhiteDragon.Clear();
        UsedGalaxyEyesCipherDragon = null;
        AlternativeWhiteDragonSummoned = false;
        SoulChargeUsed = false;
        base.OnNewTurn();
    }

    public override void OnSpSummoned()
    {
        if (Duel.GetCurrentSolvingChainInfo() == null && Duel.LastSummonedCards.Any(card =>
            card.Controller == 0 && card.IsCode(CardId.AlternativeWhiteDragon)))
            AlternativeWhiteDragonSummoned = true;
        base.OnSpSummoned();
    }

    private bool Repos()
    {
        bool enemyBetter = Util.IsAllEnemyBetter(true);

        if (Card.IsAttack() && enemyBetter)
            return true;
        if (Card.IsFacedown())
            return true;
        if (Card.IsDefense() && !enemyBetter && Card.Attack >= Card.Defense)
            return true;
        if (Card.IsDefense() && Card.IsCode(CardId.BlueEyesSpiritDragon, CardId.AzureEyesSilverDragon))
            return true;
        if (Card.IsAttack() && Card.IsCode(CardId.SageWithEyesOfBlue, CardId.WhiteStoneOfAncients, CardId.WhiteStoneOfLegend))
            return true;
        return false;
    }

    private bool SpellSet()
    {
        return (Card.IsTrap() || Card.IsCode(CardId.SilversCry)) && Bot.GetSpellCountWithoutField() < 4;
    }
}
