namespace WindBot.Game.AI.Decks;

[Deck("PureWinds", "AI_PureWinds")]
internal partial class PureWindsExecutor : DefaultExecutor
{
    // Made by Pluani (AniHelp) and Szefo

    public PureWindsExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        //counter
        AddExecutor(ExecutorType.Activate, CardId.SolemnWarning, DefaultSolemnWarning);
        AddExecutor(ExecutorType.Activate, CardId.ForbiddenChalice, ForbiddenChaliceeff);
        AddExecutor(ExecutorType.Activate, CardId.CrystalWingSynchroDragon, CrystalWingSynchroDragoneff);
        AddExecutor(ExecutorType.Activate, CardId.SolemnStrike, DefaultSolemnStrike);
        AddExecutor(ExecutorType.Activate, CardId.GustoGulldo, GustoGulldoeff);
        AddExecutor(ExecutorType.Activate, CardId.GustoEgul, GustoEguleff);
        AddExecutor(ExecutorType.Activate, CardId.WindaPriestessOfGusto, WindaPriestessOfGustoeff);
        AddExecutor(ExecutorType.Activate, CardId.PilicaDescendantOfGusto, PilicaDescendantOfGustoeff);
        AddExecutor(ExecutorType.Activate, CardId.OldEntityHastorr, OldEntityHastorreff);
        AddExecutor(ExecutorType.Activate, CardId.WynnTheWindCharmerVerdant, WynnTheWindCharmerVerdanteff);
        AddExecutor(ExecutorType.Activate, CardId.GreatFly, GreatFlyeff);
        AddExecutor(ExecutorType.Activate, CardId.QuillPenOfGulldos, QuillPenOfGulldoseff);
        AddExecutor(ExecutorType.Activate, CardId.CosmicCyclone, CosmicCycloneeff);
        AddExecutor(ExecutorType.Activate, CardId.MonsterReborn, Reborneff);
        //plan A
        AddExecutor(ExecutorType.Activate, CardId.WindwitchIceBell, WindwitchIceBelleff);
        AddExecutor(ExecutorType.Activate, CardId.WindwitchGlassBell, WindwitchGlassBelleff);
        AddExecutor(ExecutorType.Activate, CardId.WindwitchSnowBell, WindwitchSnowBellsp);
        AddExecutor(ExecutorType.Activate, CardId.StardustChargeWarrior);
        AddExecutor(ExecutorType.Activate, CardId.WindwitchWinterBell, WindwitchWinterBelleff);
        AddExecutor(ExecutorType.Activate, CardId.ClearWingSynchroDragon, ClearWingSynchroDragoneff);
        AddExecutor(ExecutorType.Activate, CardId.DaigustoSphreez, DaigustoSphreezeff);
        AddExecutor(ExecutorType.Activate, CardId.SpeedroidTerrortop, SpeedroidTerrortopeff);
        AddExecutor(ExecutorType.Activate, CardId.SpeedroidTaketomborg, SpeedroidTaketomborgeff);
        AddExecutor(ExecutorType.Activate, CardId.SpeedroidRedEyedDice, SpeedroidRedEyedDiceeff);
        AddExecutor(ExecutorType.Activate, CardId.MistWurm);
        AddExecutor(ExecutorType.Activate, CardId.DaigustoGulldos, DaigustoGulldoseff);
        AddExecutor(ExecutorType.SpSummon, CardId.WindwitchWinterBell, WindwitchWinterBellsp);

        AddExecutor(ExecutorType.SpSummon, CardId.CrystalWingSynchroDragon, CrystalWingSynchroDragonsp);
        // if fail
        AddExecutor(ExecutorType.SpSummon, CardId.ClearWingSynchroDragon, ClearWingSynchroDragonsp);
        // if fail
        AddExecutor(ExecutorType.SpSummon, CardId.DaigustoSphreez, DaigustoSphreezsp);
        // plan B
        AddExecutor(ExecutorType.SpSummon, CardId.SpeedroidTerrortop);
        AddExecutor(ExecutorType.SpSummon, CardId.SpeedroidTaketomborg, SpeedroidTaketomborgsp);
        //summon
        AddExecutor(ExecutorType.Summon, CardId.PilicaDescendantOfGusto, PilicaDescendantOfGustosu);
        AddExecutor(ExecutorType.Summon, CardId.GustoGulldo, GustoGulldosu);
        AddExecutor(ExecutorType.Summon, CardId.GustoEgul, GustoEgulsu);
        AddExecutor(ExecutorType.Summon, CardId.WindaPriestessOfGusto, WindaPriestessOfGustosu);
        AddExecutor(ExecutorType.Summon, CardId.SpeedroidRedEyedDice, SpeedroidRedEyedDicesu);
        //other thing
        AddExecutor(ExecutorType.SpSummon, CardId.MistWurm);
        AddExecutor(ExecutorType.SpSummon, CardId.DaigustoGulldos);
        AddExecutor(ExecutorType.SpSummon, CardId.HiSpeedroidChanbara);
        AddExecutor(ExecutorType.SpSummon, CardId.StardustChargeWarrior);
        AddExecutor(ExecutorType.SpSummon, CardId.OldEntityHastorr);
        AddExecutor(ExecutorType.SpSummon, CardId.GreatFly, GreatFlysp);
        AddExecutor(ExecutorType.SpSummon, CardId.WynnTheWindCharmerVerdant, WynnTheWindCharmerVerdantsp);
        AddExecutor(ExecutorType.Activate, CardId.HarpiesFeatherDuster);
        AddExecutor(ExecutorType.Activate, CardId.Raigeki);
        AddExecutor(ExecutorType.Activate, CardId.GozenMatch);
        AddExecutor(ExecutorType.Activate, CardId.KingsConsonance, KingsConsonanceeff);
        //trap set
        AddExecutor(ExecutorType.SpellSet, CardId.KingsConsonance);
        AddExecutor(ExecutorType.SpellSet, CardId.SolemnStrike);
        AddExecutor(ExecutorType.SpellSet, CardId.SolemnWarning);
        AddExecutor(ExecutorType.SpellSet, CardId.ForbiddenChalice);
        AddExecutor(ExecutorType.SpellSet, CardId.SuperTeamBuddyForceUnite);
        AddExecutor(ExecutorType.SpellSet, CardId.GozenMatch);
        AddExecutor(ExecutorType.MonsterSet, CardId.GustoGulldo, gulldoset);
        AddExecutor(ExecutorType.MonsterSet, CardId.GustoEgul, egulset);
        AddExecutor(ExecutorType.MonsterSet, CardId.WindaPriestessOfGusto, windaset);
        AddExecutor(ExecutorType.Summon, CardId.WindwitchGlassBell, WindwitchGlassBellsummonfirst);
        AddExecutor(ExecutorType.Summon, CardId.WindwitchGlassBell, WindwitchGlassBellsummon);
        AddExecutor(ExecutorType.MonsterSet, CardId.SpeedroidRedEyedDice, SpeedroidRedEyedDiceset);
        AddExecutor(ExecutorType.MonsterSet, CardId.WindwitchSnowBell, WindwitchSnowBellset);
        AddExecutor(ExecutorType.Activate, CardId.EmergencyTeleport, EmergencyTeleporteff);
        AddExecutor(ExecutorType.Activate, CardId.Reasoning, Reasoningeff);
        AddExecutor(ExecutorType.Activate, CardId.SuperTeamBuddyForceUnite, SuperTeamBuddyForceUniteeff);

        AddExecutor(ExecutorType.Repos, MonsterRepos);
    }
}
