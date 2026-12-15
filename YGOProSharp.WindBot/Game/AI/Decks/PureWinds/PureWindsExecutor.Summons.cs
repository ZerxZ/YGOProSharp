namespace WindBot.Game.AI.Decks;

internal partial class PureWindsExecutor
{
    private bool windaset() => CanSetGusto();

    private bool egulset() => CanSetGusto();

    private bool gulldoset() => CanSetGusto();

    private bool CanSetGusto() => !Enemy.HasInMonstersZoneOrInGraveyard(CardId.ChaosMax);
    private bool SpeedroidRedEyedDiceset() => CanSetTuner();

    private bool WindwitchSnowBellset() => CanSetTuner();

    private bool CanSetTuner() => !Enemy.HasInMonstersZone(CardId.ChaosMax) && Bot.GetMonsterCount() == 0;

    private bool GustoGulldosu()
    {
        if (Bot.HasInMonstersZone(GulldoBlockedBy) && Util.GetBotAvailZonesFromExtraDeck() == 0)
            return false;
        return PlanNormalSummon(Bot.HasInMonstersZone(GulldoPartners) ||
            Bot.HasInHand(CardId.EmergencyTeleport) || Bot.HasInHand(CardId.SpeedroidTaketomborg));
    }

    private bool PlanNormalSummon(bool available)
    {
        if (available)
            normalSummonUsed = true;
        return available;
    }

    private bool ExtraDeckBlocked() =>
        (Bot.HasInMonstersZone(CardId.CrystalWingSynchroDragon) || Bot.HasInMonstersZone(CardId.MistWurm)) &&
        Util.GetBotAvailZonesFromExtraDeck() == 0;

    private bool GustoEgulsu()
    {
        if (Bot.HasInMonstersZone(CardId.DaigustoSphreez) && !Bot.HasInHand(CardId.GustoGulldo))
            return PlanNormalSummon(true);
        return PlanNormalSummon(!ExtraDeckBlocked() &&
            (Bot.HasInMonstersZone(EgulPartners) || Bot.HasInHand(CardId.SpeedroidTaketomborg)));
    }

    private bool WindaPriestessOfGustosu()
    {
        bool attackWithSphreez = Bot.HasInMonstersZone(CardId.DaigustoSphreez) &&
            !Bot.HasInHand(CardId.GustoGulldo) && !Bot.HasInHand(CardId.GustoEgul);
        bool hasTuner = Bot.HasInMonstersZone(CardId.GustoGulldo) || Bot.HasInMonstersZone(CardId.WindwitchGlassBell);
        bool canSynchro = (Bot.HasInMonstersZone(LevelThreeMonsters) || Bot.HasInMonstersZone(CardId.WindaPriestessOfGusto)) &&
            Bot.HasInMonstersZone(Tuners);
        bool canUseHastorr = Bot.HasInMonstersZone(CardId.OldEntityHastorr) &&
            Bot.HasInMonstersZone(LevelOneTuners) && Util.GetBotAvailZonesFromExtraDeck() >= 1;
        return PlanNormalSummon(attackWithSphreez || hasTuner || canSynchro || canUseHastorr);
    }

    private bool SpeedroidRedEyedDicesu()
    {
        if ((Bot.HasInMonstersZone(CardId.CrystalWingSynchroDragon) ||
            Bot.HasInMonstersZone(CardId.MistWurm) ||
            Bot.HasInMonstersZone(CardId.DaigustoSphreez)) &&
            (Util.GetBotAvailZonesFromExtraDeck() == 0))
            return false;
        return PlanNormalSummon(Bot.HasInMonstersZone(EgulPartners));
    }

    private bool PilicaDescendantOfGustosu()
    {
        if (ExtraDeckBlocked())
            return false;
        if (Bot.HasInMonstersZone(PilicaSynchros) && !Bot.HasInGraveyard(LevelOneTuners) &&
            Util.GetBotAvailZonesFromExtraDeck() == 0)
            return false;
        return PlanNormalSummon(Bot.HasInMonstersZoneOrInGraveyard(Tuners));
    }
}
