namespace WindBot.Game.AI.Decks;

[Deck("Dogmatika", "AI_Dogmatika")]
public partial class DogmatikaExecutor : DefaultExecutor
{
    public DogmatikaExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        // startup effect
        AddExecutor(ExecutorType.Activate, CardId.WANTED_SeekerOfSinfulSpoils, WANTED_SeekerOfSinfulSpoilsActivate);
        AddExecutor(ExecutorType.Activate, CardId.SalamangreatAlmiraj, SalamangreatAlmirajActivate);

        AddExecutor(ExecutorType.Activate, CardId.PSYFramelordOmega, PSYFramelordOmegaActivate);
        AddExecutor(ExecutorType.Activate, CardId.DogmatikaAlbaZoa, DogmatikaAlbaZoaActivate);
        AddExecutor(ExecutorType.Activate, CardId.DogmatikaMaximus, DogmatikaMaximusActivate);
        AddExecutor(ExecutorType.Activate, CardId.DiabellstarTheBlackWitch, DiabellstarTheBlackWitchActivate);

        // quick effect
        AddExecutor(ExecutorType.Activate, CardId.ThesIrisSwordsoul, ThesIrisSwordsoulActivate);
        AddExecutor(ExecutorType.Activate, _CardId.CalledByTheGrave, CalledbytheGraveActivate);
        AddExecutor(ExecutorType.Activate, _CardId.CrossoutDesignator, CrossoutDesignatorActivate);
        AddExecutor(ExecutorType.Activate, _CardId.AshBlossom, AshBlossomActivate);
        AddExecutor(ExecutorType.Activate, CardId.Linguriboh, LinguribohActivate);
        AddExecutor(ExecutorType.Activate, CardId.DogmatikaPunishment, DogmatikaPunishmentActivate);
        AddExecutor(ExecutorType.Activate, CardId.DogmatikaFleurdelis, DogmatikaFleurdelisActivate);
        AddExecutor(ExecutorType.Activate, _CardId.InfiniteImpermanence, InfiniteImpermanenceActivate);
        AddExecutor(ExecutorType.Activate, CardId.SinfulSpoilsOfDoom_Rciela, SinfulSpoilsOfDoom_RcielaActivate);
        AddExecutor(ExecutorType.Activate, ClearIrisFlag);

        AddExecutor(ExecutorType.Activate, CardId.HeraldOfTheArcLight, HeraldOfTheArcLightActivate);
        AddExecutor(ExecutorType.Activate, CardId.ElderEntityNtss, ElderEntityNtssActivate);
        AddExecutor(ExecutorType.Activate, CardId.GranguignolTheDuskDragon, GranguignolTheDuskDragonActivate);
        AddExecutor(ExecutorType.Activate, CardId.GaruraWingsOfResonantLife, GaruraWingsOfResonantLifeActivate);
        AddExecutor(ExecutorType.Activate, CardId.KnightmareCorruptorIblee, KnightmareCorruptorIbleeActivate);
        AddExecutor(ExecutorType.Activate, CardId.TitanikladTheAshDragon, TitanikladTheAshDragonActivate);
        AddExecutor(ExecutorType.Activate, CardId.DespianLuluwalilith, DespianLuluwalilithActivate);

        // free chain
        AddExecutor(ExecutorType.Activate, _CardId.MaxxC, MaxxCActivate);
        AddExecutor(ExecutorType.Activate, CardId.SuperStarslayerTYPHON, SuperStarslayerTYPHONActivate);

        // spsummon
        AddExecutor(ExecutorType.SpSummon, CardId.Linguriboh, LinguribohSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.SalamangreatAlmiraj, SalamangreatAlmirajSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.SecureGardna, SecureGardnaSpSummon);

        // startup effect
        AddExecutor(ExecutorType.Summon, CardId.KnightmareCorruptorIblee, KnightmareCorruptorIbleeSummon);
        AddExecutor(ExecutorType.Activate, CardId.NadirServant, NadirServantActivate);

        // summon
        AddExecutor(ExecutorType.Summon, CardId.DogmatikaEcclesia, DogmatikaEcclesiaSummon);
        AddExecutor(ExecutorType.Activate, CardId.DogmatikaEcclesia, DogmatikaEcclesiaActivate);

        // ritual
        AddExecutor(ExecutorType.Activate, CardId.DogmatikaMatrix, DogmatikaMatrixActivate);
        AddExecutor(ExecutorType.Activate, CardId.DogmatikaLamity, DogmatikaLamityActivate);
        AddExecutor(ExecutorType.Activate, CardId.DogmatikaMacabre, DogmatikaMacabreActivate);

        // other
        AddExecutor(ExecutorType.Activate, CardId.DogmatikaFleurdelis, DogmatikaFleurdelisDelayActivate);
        AddExecutor(ExecutorType.Repos, MonsterRepos);
        AddExecutor(ExecutorType.Summon, SummonForTYPHONCheck);
        AddExecutor(ExecutorType.SpSummon, CardId.DiabellstarTheBlackWitch, DiabellstarTheBlackWitchSpSummon);
        AddExecutor(ExecutorType.Activate, CardId.DogmatikaLamity, DogmatikaLamityDelayActivate);
        AddExecutor(ExecutorType.SpSummon, CardId.SuperStarslayerTYPHON, SuperStarslayerTYPHONSpSummon);
        AddExecutor(ExecutorType.SpellSet, SpellSetCheck);
    }
}
