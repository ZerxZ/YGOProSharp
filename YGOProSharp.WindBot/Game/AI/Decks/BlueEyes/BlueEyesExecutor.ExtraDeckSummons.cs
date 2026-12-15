namespace WindBot.Game.AI.Decks;

internal partial class BlueEyesExecutor
{
    private bool GiganticastleSummon()
    {
        if (Duel.Phase != DuelPhase.Main1 || Duel.Turn == 1 || SoulChargeUsed)
            return false;
        int bestSelfAttack = Util.GetBestAttack(Bot);
        int bestEnemyAttack = Util.GetBestPower(Enemy);
        return bestSelfAttack <= bestEnemyAttack && bestEnemyAttack > 2500 && bestEnemyAttack <= 3100;
    }

    private bool BlueEyesSpiritDragonSummon()
    {
        if (Duel.Phase == DuelPhase.Main1 && UsedAlternativeWhiteDragon.Count > 0) return true;
        if (!ShouldBuildDefensiveBoard()) return false;
        AI.SelectPosition(CardPosition.FaceUpDefence);
        return true;
    }

    private bool ShouldBuildDefensiveBoard() =>
        Duel.Phase == DuelPhase.Main2 || (Duel.Phase == DuelPhase.Main1 && (Duel.Turn == 1 || SoulChargeUsed));
    private bool HopeHarbingerDragonTitanicGalaxySummon() => ShouldBuildDefensiveBoard()
        || (Duel.Phase == DuelPhase.Main1 && UsedAlternativeWhiteDragon.Count > 0);
    private bool SylvanPrincesspriteSummon() =>
        Duel.Turn == 1 || Duel.Phase == DuelPhase.Main2 || SoulChargeUsed
        || (Duel.Phase == DuelPhase.Main1 && !HasBlueEyesOnField());

    private bool SylvanPrincesspriteEffect()
    {
        AI.SelectCard(CardId.WhiteStoneOfLegend, CardId.WhiteStoneOfAncients);
        return true;
    }
}
