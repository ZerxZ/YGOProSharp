namespace WindBot.Game.AI.Decks;

[Deck("DarkMagician", "AI_DarkMagician")]
public partial class DarkMagicianExecutor : DefaultExecutor
{
    public DarkMagicianExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        //counter
        AddExecutor(ExecutorType.Activate, CardId.SolemnStrike, SolemnStrikeeff);
        AddExecutor(ExecutorType.Activate, CardId.AshBlossom, ChainEnemy);
        AddExecutor(ExecutorType.Activate, CardId.CrystalWingSynchroDragon, CrystalWingSynchroDragoneff);
        AddExecutor(ExecutorType.Activate, CardId.MaxxC, MaxxCeff);
        //AddExecutor(ExecutorType.Activate, CardId.Scapegoat,Scapegoateff);
        //first do
        AddExecutor(ExecutorType.Activate, CardId.UpstartGoblin, UpstartGoblineff);
        AddExecutor(ExecutorType.Activate, CardId.DarkMagicalCircle, DarkMagicalCircleeff);
        AddExecutor(ExecutorType.Activate, CardId.SpellbookOfSecrets, SpellbookOfSecreteff);
        AddExecutor(ExecutorType.Activate, CardId.DarkMagicInheritance, DarkMagicInheritanceeff);
        AddExecutor(ExecutorType.Activate, CardId.DarkMagicAttack, DarkMagicAttackeff);
        //trap set
        AddExecutor(ExecutorType.SpellSet, CardId.SolemnStrike);
        AddExecutor(ExecutorType.SpellSet, CardId.MagicianNavigation, MagicianNavigationset);
        AddExecutor(ExecutorType.SpellSet, CardId.EternalSoul, EternalSoulset);
        /*AddExecutor(ExecutorType.SpellSet, CardId.Scapegoat, Scapegoatset);
        //sheep
        AddExecutor(ExecutorType.SpSummon, CardId.Hidaruma, Hidarumasp);
        AddExecutor(ExecutorType.SpSummon, CardId.Linkuriboh, Linkuribohsp);
        AddExecutor(ExecutorType.Activate, CardId.Linkuriboh, Linkuriboheff);
        AddExecutor(ExecutorType.SpSummon, CardId.LinkSpider, Linkuribohsp);
        AddExecutor(ExecutorType.SpSummon, CardId.BorreloadDragon, BorreloadDragonsp);
        AddExecutor(ExecutorType.SpSummon, CardId.BorreloadDragon, BorreloadDragoneff);*/
        //plan A
        AddExecutor(ExecutorType.Activate, CardId.WindwitchIceBell, WindwitchIceBelleff);
        AddExecutor(ExecutorType.Activate, CardId.WindwitchGlassBell, WindwitchGlassBelleff);
        AddExecutor(ExecutorType.Activate, CardId.WindwitchSnowBell, WindwitchSnowBellsp);
        AddExecutor(ExecutorType.SpSummon, CardId.WindwitchWinterBell, WindwitchWinterBellsp);
        AddExecutor(ExecutorType.Activate, CardId.WindwitchWinterBell, WindwitchWinterBelleff);

        AddExecutor(ExecutorType.SpSummon, CardId.CrystalWingSynchroDragon, CrystalWingSynchroDragonsp);
        // if fail
        AddExecutor(ExecutorType.SpSummon, CardId.ClearWingFastDragon, ClearWingFastDragonsp);
        AddExecutor(ExecutorType.Activate, CardId.ClearWingFastDragon, ClearWingFastDragoneff);
        // plan B
        //AddExecutor(ExecutorType.Activate, CardId.GrinderGolem, GrinderGolemeff);
        // AddExecutor(ExecutorType.SpSummon, CardId.Linkuriboh, Linkuribohsp);
        //AddExecutor(ExecutorType.SpSummon, CardId.LinkSpider, LinkSpidersp);
        //AddExecutor(ExecutorType.SpSummon, CardId.AkashicMagician);
        //plan C
        AddExecutor(ExecutorType.SpSummon, CardId.OddEyesAbsoluteDragon, OddEyesAbsoluteDragonsp);
        AddExecutor(ExecutorType.Activate, CardId.OddEyesAbsoluteDragon, OddEyesAbsoluteDragoneff);
        AddExecutor(ExecutorType.Activate, CardId.OddEyesWingDragon);
        //summon
        AddExecutor(ExecutorType.Summon, CardId.WindwitchGlassBell, WindwitchGlassBellsummonfirst);
        AddExecutor(ExecutorType.Summon, CardId.SpellbookMagicianOfProphecy, SpellbookMagicianOfProphecysummon);
        AddExecutor(ExecutorType.Activate, CardId.SpellbookMagicianOfProphecy, SpellbookMagicianOfProphecyeff);
        AddExecutor(ExecutorType.Summon, CardId.MagiciansRod, MagiciansRodsummon);
        AddExecutor(ExecutorType.Activate, CardId.MagiciansRod, MagiciansRodeff);
        AddExecutor(ExecutorType.Summon, CardId.WindwitchGlassBell, WindwitchGlassBellsummon);
        //activate
        AddExecutor(ExecutorType.Activate, CardId.LllusionMagic, LllusionMagiceff);
        AddExecutor(ExecutorType.SpellSet, CardId.LllusionMagic, LllusionMagicset);
        AddExecutor(ExecutorType.Activate, CardId.SpellbookOfKnowledge, SpellbookOfKnowledgeeff);
        AddExecutor(ExecutorType.Activate, CardId.WonderWand, WonderWandeff);
        AddExecutor(ExecutorType.Activate, CardId.TheEyeOfTimaeus, TheEyeOfTimaeuseff);
        AddExecutor(ExecutorType.SpSummon, CardId.ApprenticeLllusionMagician, ApprenticeLllusionMagiciansp);
        AddExecutor(ExecutorType.Activate, CardId.ApprenticeLllusionMagician, ApprenticeLllusionMagicianeff);
        //other thing
        AddExecutor(ExecutorType.Activate, CardId.MagicianOfLllusion);
        AddExecutor(ExecutorType.Activate, CardId.MagicianNavigation, MagicianNavigationeff);
        AddExecutor(ExecutorType.Activate, CardId.EternalSoul, EternalSouleff);
        AddExecutor(ExecutorType.SpSummon, CardId.BigEye, BigEyesp);
        AddExecutor(ExecutorType.Activate, CardId.BigEye, BigEyeeff);
        AddExecutor(ExecutorType.SpSummon, CardId.Dracossack, Dracossacksp);
        AddExecutor(ExecutorType.Activate, CardId.Dracossack, Dracossackeff);
        AddExecutor(ExecutorType.SpSummon, CardId.ApprenticeWitchling, ApprenticeWitchlingsp);
        AddExecutor(ExecutorType.Activate, CardId.ApprenticeWitchling, ApprenticeWitchlingeff);
        AddExecutor(ExecutorType.SpSummon, CardId.VentriloauistsClaraAndLucika, VentriloauistsClaraAndLucikasp);
        AddExecutor(ExecutorType.Repos, MonsterRepos);
    }
}
