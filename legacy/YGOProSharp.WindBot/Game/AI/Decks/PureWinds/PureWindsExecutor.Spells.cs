namespace WindBot.Game.AI.Decks;

internal partial class PureWindsExecutor
{
    private bool Reasoningeff()
    {
        if (ExtraDeckBlocked() || CanSummonSnowBell())
            return false;
        AI.SelectPosition(CardPosition.FaceUpDefence);
        return true;
    }

    private bool CanSummonSnowBell() =>
        Bot.HasInMonstersZone(LevelThreeMonsters) && Bot.HasInMonstersZone(CardId.WindwitchGlassBell) &&
        Bot.HasInHand(CardId.WindwitchSnowBell);

    private bool KingsConsonanceeff()
    {
        AI.SelectCard(CardId.CrystalWingSynchroDragon,
            CardId.DaigustoSphreez,
            CardId.ClearWingSynchroDragon,
            CardId.HiSpeedroidChanbara,
            CardId.OldEntityHastorr);
        return true;
    }

    private bool Reborneff()
    {
        if (Bot.HasInGraveyard(PriorityRevivalTargets))
        {
            AI.SelectCard(PriorityRevivalTargets);
            return true;
        }
        if (!Util.IsOneEnemyBetter(true)) return false;
        if (!Bot.HasInGraveyard(BackupRevivalTargets))
        {
            return false;
        }
        AI.SelectCard(BackupRevivalTargets);
        return true;
    }

    private bool EmergencyTeleporteff()
    {
        if (Duel.Player == 0 && Duel.Phase < DuelPhase.Main1)
            return false;
        if (pilicaUsed || ExtraDeckBlocked() || CanSummonSnowBell())
            return false;
        if (Bot.HasInMonstersZone(Tuners) && Bot.HasInMonstersZone(LevelThreeMonsters))
            return false;
        if (!Bot.HasInHandOrInMonstersZoneOrInGraveyard(Tuners))
            return false;
        if (!Bot.HasInHandOrInMonstersZoneOrInGraveyard(LevelOneTuners) && Bot.HasInMonstersZone(LevelSevenSynchros))
            return false;
        AI.SelectCard(CardId.PilicaDescendantOfGusto);
        AI.SelectPosition(CardPosition.FaceUpDefence);
        return true;
    }

    private bool QuillPenOfGulldoseff()
    {
        var windMonsters = Bot.Graveyard.Where(c => c.Attribute == (int)CardAttribute.Wind).ToList();
        if (windMonsters.Count < 2)
            return false;

        var target = Bot.GetSpells().FirstOrDefault(c => c.IsCode(CardId.OldEntityHastorr)) ??
            Util.GetProblematicEnemyCard();
        if (target == null)
            return false;

        AI.SelectCard(windMonsters);
        AI.SelectNextCard(target);
        return true;
    }
}
