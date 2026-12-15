namespace WindBot.Game.AI.Decks;

internal partial class BlueEyesExecutor
{
    private bool AlternativeWhiteDragonEffect()
    {
        var target = Util.GetProblematicEnemyMonster(Card.GetDefensePower());
        if (target == null && CanUseAlternativeAsMaterial()) target = Util.GetBestEnemyMonster(false, true);
        if (target == null) return false;

        AI.SelectCard(target);
        UsedAlternativeWhiteDragon.Add(Card);
        return true;
    }

    private bool CanUseAlternativeAsMaterial() =>
        Util.GetBotAvailZonesFromExtraDeck(Card) > 0 && (Bot.HasInMonstersZone(new[]
        {
            CardId.SageWithEyesOfBlue, CardId.WhiteStoneOfAncients, CardId.WhiteStoneOfLegend,
            CardId.WhiteDragon, CardId.DragonSpiritOfWhite
        }) || Bot.MonsterZone.GetCardCount(CardId.AlternativeWhiteDragon) >= 2);

    private bool DragonSpiritOfWhiteEffect()
    {
        if (ActivateDescription == -1)
        {
            var target = Util.GetBestEnemySpell();
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }
        if (!HaveEnoughWhiteDragonInHand()) return false;
        if (Duel.Player == 0 && Duel.Phase == DuelPhase.BattleStart) return Card.Attacked;
        if (Duel.Player == 1 && Duel.Phase == DuelPhase.End)
            return Bot.HasInMonstersZone(CardId.AzureEyesSilverDragon, true)
                && !Bot.HasInGraveyard(CardId.DragonSpiritOfWhite) && !Bot.HasInGraveyard(CardId.WhiteDragon);
        return Util.IsChainTarget(Card);
    }

    private bool BlueEyesSpiritDragonEffect()
    {
        if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.BlueEyesSpiritDragon, 0))
            return Duel.LastChainPlayer == 1;
        bool swapOnOpponentTurn = Duel.Player == 1 && (Duel.Phase is DuelPhase.BattleStart or DuelPhase.End);
        if (!swapOnOpponentTurn && !Util.IsChainTarget(Card)) return false;
        AI.SelectCard(CardId.AzureEyesSilverDragon);
        return true;
    }

    private bool HopeHarbingerDragonTitanicGalaxyEffect()
    {
        if (ActivateDescription == Util.GetStringId(CardId.HopeHarbingerDragonTitanicGalaxy, 0))
        {
            return Duel.LastChainPlayer == 1;
        }
        return true;
    }

    private bool AlternativeWhiteDragonSummon()
    {
        return true;
    }
}
