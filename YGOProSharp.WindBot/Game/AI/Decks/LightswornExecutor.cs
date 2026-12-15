namespace WindBot.Game.AI.Decks;

[Deck("Lightsworn", "AI_Lightsworn", "Normal")]
public partial class LightswornExecutor : DefaultExecutor
{
    public LightswornExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        AddExecutor(ExecutorType.Activate, CardId.NaturiaBeast, NaturiaBeastEffect);
        AddExecutor(ExecutorType.Activate, CardId.PSYFramelordOmega, PSYFramelordOmegaEffect);
        AddExecutor(ExecutorType.Activate, CardId.PSYFramelordZeta, PSYFramelordZetaEffect);
        AddExecutor(ExecutorType.Activate, CardId.Number39Utopia, Number39UtopiaEffect);
        AddExecutor(ExecutorType.Activate, CardId.NumberS39UtopiatheLightning, NumberS39UtopiaTheLightningEffect);
        AddExecutor(ExecutorType.Activate, CardId.Honest, DefaultHonestEffect);
        AddExecutor(ExecutorType.Activate, CardId.TrishulaDragonOfTheIceBarrier, TrishulaEffect);

        AddExecutor(ExecutorType.Activate, CardId.Wulf);
        AddExecutor(ExecutorType.Activate, CardId.Felis, FelisSpecialSummonEffect);
        AddExecutor(ExecutorType.Activate, CardId.Garoth, GarothEffect);
        AddExecutor(ExecutorType.Activate, CardId.Minerva, MinervaEffect);
        AddExecutor(ExecutorType.Activate, CardId.Ryko);
        AddExecutor(ExecutorType.Activate, CardId.PerformageTrickClown, PerformageTrickClownEffect);
        AddExecutor(ExecutorType.Activate, CardId.ThousandBlades, ThousandBladesEffect);

        AddExecutor(ExecutorType.Activate, CardId.HarpiesFeatherDuster, DefaultHarpiesFeatherDusterFirst);
        AddExecutor(ExecutorType.Activate, CardId.GalaxyCyclone, DefaultGalaxyCyclone);
        AddExecutor(ExecutorType.Activate, CardId.MetalfoesFusion, MetalfoesFusionEffect);
        AddExecutor(ExecutorType.Activate, CardId.SolarRecharge, SolarRechargeEffect);
        AddExecutor(ExecutorType.Activate, CardId.ChargeOfTheLightBrigade, ChargeOfTheLightBrigadeEffect);
        AddExecutor(ExecutorType.Activate, CardId.ReinforcementOfTheArmy, ReinforcementOfTheArmyEffect);
        AddExecutor(ExecutorType.Activate, CardId.HarpiesFeatherDuster);

        AddExecutor(ExecutorType.Activate, CardId.JudgmentDragon, JudgmentDragonEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.JudgmentDragon, JudgmentDragonSummon);

        AddExecutor(ExecutorType.Activate, CardId.Goblindbergh, GoblindberghEffect);
        AddExecutor(ExecutorType.Activate, CardId.Felis, FelisDestroyEffect);
        AddExecutor(ExecutorType.Activate, CardId.Lyla, LylaEffect);
        AddExecutor(ExecutorType.Activate, CardId.Raiden, RaidenEffect);
        AddExecutor(ExecutorType.Activate, CardId.Lumina, LuminaEffect);
        AddExecutor(ExecutorType.Activate, CardId.GlowUpBulb, GlowUpBulbEffect);
        AddExecutor(ExecutorType.Activate, CardId.MinervaTheExalted, MinervaTheExaltedEffect);
        AddExecutor(ExecutorType.Activate, CardId.Michael, MichaelEffect);
        AddExecutor(ExecutorType.Activate, CardId.EvilswarmExcitonKnight, EvilswarmExcitonKnightEffect);
        AddExecutor(ExecutorType.Activate, CardId.Number101SilentHonorARK, Number101SilentHonorARKEffect);
        AddExecutor(ExecutorType.Activate, CardId.CastelTheSkyblasterMusketeer, CastelEffect);
        AddExecutor(ExecutorType.Activate, CardId.ScarlightRedDragonArchfiend, DefaultScarlightRedDragonArchfiendEffect);
        AddExecutor(ExecutorType.Activate, CardId.DanteTravelerOfTheBurningAbyss, DanteEffect);

        AddExecutor(ExecutorType.Summon, CardId.Goblindbergh, GoblindberghSummon);
        AddExecutor(ExecutorType.Summon, CardId.Lumina, LuminaSummon);
        AddExecutor(ExecutorType.Summon, CardId.Lyla, LylaSummonFirst);
        AddExecutor(ExecutorType.Summon, CardId.Raiden, RaidenSummon);
        AddExecutor(ExecutorType.Summon, CardId.Minerva, MinervaSummon);
        AddExecutor(ExecutorType.Summon, CardId.Garoth);
        AddExecutor(ExecutorType.Summon, CardId.Lyla);
        AddExecutor(ExecutorType.Summon, CardId.PerformageTrickClown, Level4ExtenderSummon);
        AddExecutor(ExecutorType.Summon, CardId.ThousandBlades, Level4ExtenderSummon);

        AddExecutor(ExecutorType.SpSummon, CardId.EvilswarmExcitonKnight, EvilswarmExcitonKnightSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.TrishulaDragonOfTheIceBarrier, TrishulaSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.Number101SilentHonorARK, Number101SilentHonorARKSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.CastelTheSkyblasterMusketeer, CastelSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.Michael, MichaelSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.ScarlightRedDragonArchfiend, ScarlightRedDragonArchfiendSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.NaturiaBeast, NaturiaBeastSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.MinervaTheExalted, MinervaTheExaltedSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.Number39Utopia, Number39UtopiaSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.NumberS39UtopiatheLightning);
        AddExecutor(ExecutorType.SpSummon, CardId.PSYFramelordZeta, PSYFramelordZetaSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.PSYFramelordOmega, PSYFramelordOmegaSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.DanteTravelerOfTheBurningAbyss, DanteSummon);

        AddExecutor(ExecutorType.MonsterSet, CardId.Ryko, RykoSet);
        AddExecutor(ExecutorType.MonsterSet, CardId.PerformageTrickClown);
        AddExecutor(ExecutorType.MonsterSet, CardId.ThousandBlades);
        AddExecutor(ExecutorType.MonsterSet, CardId.GlowUpBulb);
        AddExecutor(ExecutorType.MonsterSet, CardId.Raiden);

        AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
    }
}
