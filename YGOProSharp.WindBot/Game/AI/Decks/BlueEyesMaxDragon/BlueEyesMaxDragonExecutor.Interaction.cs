namespace WindBot.Game.AI.Decks;

public partial class BlueEyesMaxDragonExecutor
{
    private bool MaxxCeff()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        return Duel.Player == 1;
    }

    private bool CalledByTheGraveeff()
    {
        if (Duel.LastChainPlayer != 1 || Util.GetLastChainCard() is not { } last
            || !last.IsCode(CardId.MaxxC, CardId.LockBird, CardId.Ghost, CardId.AshBlossom)
            || !UniqueFaceupSpell()) return false;

        AI.SelectCard(last.Id);
        if (Util.ChainContainsCard(CardId.TheMelodyOfAwakeningDragon)) QueueMelodySearch();
        return true;
    }

    private bool BlueEyesAlternativeWhiteDragoneff()
    {
        if (Card.Location == CardLocation.Hand) return Duel.Turn != 1;
        var target = Util.GetProblematicEnemyMonster(3000, true);
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private bool CreatureSwapeff()
    {
        if (Bot.HasInMonstersZone(CardId.BlueEyesChaosMaxDragon, true) && Duel.Phase == DuelPhase.Main1 &&
            (Bot.HasInMonstersZone(CardId.DeviritualTalismandra) || Bot.HasInMonstersZone(CardId.DevirrtualCandoll)))
        {
            AI.SelectCard(CardId.DevirrtualCandoll, CardId.DeviritualTalismandra);
            return true;
        }
        return false;
    }
}
