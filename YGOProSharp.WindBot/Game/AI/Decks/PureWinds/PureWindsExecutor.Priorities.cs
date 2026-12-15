namespace WindBot.Game.AI.Decks;

internal partial class PureWindsExecutor
{
    private static readonly int[] TaketomborgPartners =
    [
        CardId.WindwitchGlassBell,
        CardId.GustoGulldo,
        CardId.GustoEgul,
        CardId.SpeedroidRedEyedDice,
        CardId.WindwitchSnowBell,
        CardId.SpeedroidTerrortop
    ];
    private static readonly int[] LevelOneTuners =
    [
        CardId.GustoEgul,
        CardId.SpeedroidRedEyedDice,
        CardId.WindwitchSnowBell
    ];
    private static readonly int[] PilicaSynchros =
    [
        CardId.ClearWingSynchroDragon,
        CardId.WindwitchWinterBell,
        CardId.StardustChargeWarrior
    ];
    private static readonly int[] LevelThreeMonsters =
    [
        CardId.PilicaDescendantOfGusto,
        CardId.WindwitchIceBell,
        CardId.SpeedroidTaketomborg
    ];
    private static readonly int[] ProtectedExtraMonsters =
    [
        CardId.DaigustoSphreez,
        CardId.CrystalWingSynchroDragon,
        CardId.ClearWingSynchroDragon,
        CardId.WindwitchWinterBell,
        CardId.GreatFly,
        CardId.WynnTheWindCharmerVerdant
    ];
    private static readonly int[] PriorityRevivalTargets =
    [
        CardId.CrystalWingSynchroDragon,
        CardId.DaigustoSphreez,
        CardId.ClearWingSynchroDragon,
        CardId.WindwitchWinterBell
    ];
    private static readonly int[] BackupRevivalTargets =
    [
        CardId.ClearWingSynchroDragon,
        CardId.DaigustoSphreez,
        CardId.WindwitchWinterBell,
        CardId.PilicaDescendantOfGusto,
        CardId.OldEntityHastorr,
        CardId.HiSpeedroidChanbara,
        CardId.DaigustoGulldos
    ];
    private static readonly int[] GulldoBlockedBy =
    [
        CardId.CrystalWingSynchroDragon,
        CardId.MistWurm,
        CardId.ClearWingSynchroDragon,
        CardId.WindwitchWinterBell,
        CardId.StardustChargeWarrior
    ];
    private static readonly int[] GulldoPartners =
    [
        CardId.SpeedroidTerrortop,
        CardId.PilicaDescendantOfGusto,
        CardId.WindaPriestessOfGusto,
        CardId.WindwitchIceBell,
        CardId.SpeedroidTaketomborg,
        CardId.OldEntityHastorr,
        CardId.HiSpeedroidChanbara,
        CardId.DaigustoGulldos,
        CardId.DaigustoSphreez
    ];
    private static readonly int[] EgulPartners =
    [
        CardId.SpeedroidTerrortop,
        CardId.PilicaDescendantOfGusto,
        CardId.WindaPriestessOfGusto,
        CardId.WindwitchIceBell,
        CardId.SpeedroidTaketomborg,
        CardId.OldEntityHastorr,
        CardId.HiSpeedroidChanbara,
        CardId.DaigustoGulldos,
        CardId.DaigustoSphreez,
        CardId.StardustChargeWarrior,
        CardId.WindwitchWinterBell,
        CardId.ClearWingSynchroDragon
    ];
    private static readonly int[] BuddyForceTargets =
    [
        CardId.CrystalWingSynchroDragon,
        CardId.ClearWingSynchroDragon,
        CardId.SpeedroidTerrortop,
        CardId.PilicaDescendantOfGusto,
        CardId.WindwitchIceBell,
        CardId.SpeedroidTaketomborg,
        CardId.OldEntityHastorr,
        CardId.HiSpeedroidChanbara,
        CardId.DaigustoGulldos,
        CardId.DaigustoSphreez,
        CardId.StardustChargeWarrior,
        CardId.WindwitchWinterBell,
        CardId.MistWurm
    ];
    private static readonly int[] SynchroMonsters =
    [
        CardId.OldEntityHastorr,
        CardId.HiSpeedroidChanbara,
        CardId.DaigustoGulldos,
        CardId.DaigustoSphreez,
        CardId.StardustChargeWarrior,
        CardId.WindwitchWinterBell,
        CardId.ClearWingSynchroDragon,
        CardId.CrystalWingSynchroDragon,
        CardId.MistWurm
    ];
    private static readonly int[] Tuners =
    [
        CardId.GustoGulldo,
        CardId.GustoEgul,
        CardId.SpeedroidRedEyedDice,
        CardId.WindwitchGlassBell,
        CardId.WindwitchSnowBell
    ];
    private static readonly int[] GustoMonsters =
    [
        CardId.GustoGulldo,
        CardId.GustoEgul,
        CardId.WindaPriestessOfGusto,
        CardId.PilicaDescendantOfGusto,
        CardId.DaigustoGulldos,
        CardId.DaigustoSphreez
    ];
    private static readonly int[] LevelSevenSynchros =
    [
        CardId.ClearWingSynchroDragon,
        CardId.WindwitchWinterBell
    ];
}
