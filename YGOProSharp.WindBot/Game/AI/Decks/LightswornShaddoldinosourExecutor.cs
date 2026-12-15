namespace WindBot.Game.AI.Decks;

[Deck("LightswornShaddoldinosour", "AI_LightswornShaddoldinosour")]
public partial class LightswornShaddoldinosour : DefaultExecutor
{
    public LightswornShaddoldinosour(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        //counter
        AddExecutor(ExecutorType.Activate, CardId.GhostOgre, Hand_act_eff);
        AddExecutor(ExecutorType.Activate, CardId.AshBlossom, Hand_act_eff);
        AddExecutor(ExecutorType.Activate, CardId.MaxxC, MaxxC);
        //first do
        AddExecutor(ExecutorType.Activate, CardId.HarpiesFeatherDuster, DefaultHarpiesFeatherDusterFirst);
        AddExecutor(ExecutorType.Activate, CardId.infiniteTransience, DefaultBreakthroughSkill);
        AddExecutor(ExecutorType.Activate, CardId.ThatGrassLooksgreener);
        AddExecutor(ExecutorType.Summon, CardId.SouleatingOviraptor);
        AddExecutor(ExecutorType.Activate, CardId.SouleatingOviraptor, SouleatingOviraptoreff);
        AddExecutor(ExecutorType.Activate, CardId.AllureofDarkness, DefaultAllureofDarkness);
        AddExecutor(ExecutorType.Activate, CardId.PotOfAvarice, PotofAvariceeff);
        AddExecutor(ExecutorType.Activate, CardId.ChargeOfTheLightBrigade, ChargeOfTheLightBrigadeEffect);
        AddExecutor(ExecutorType.Activate, CardId.FoolishBurial, FoolishBurialEffect);
        AddExecutor(ExecutorType.Activate, CardId.InterruptedKaijuSlumber, InterruptedKaijuSlumbereff);
        AddExecutor(ExecutorType.Activate, CardId.ShaddollFusion, ShaddollFusioneff);
        //Normal Summon
        AddExecutor(ExecutorType.Summon, CardId.Raiden);
        AddExecutor(ExecutorType.Activate, CardId.Raiden);
        AddExecutor(ExecutorType.Summon, CardId.KeeperOfDragonicMagic);
        AddExecutor(ExecutorType.Activate, CardId.KeeperOfDragonicMagic, KeeperOfDragonicMagiceff);
        AddExecutor(ExecutorType.MonsterSet, CardId.ShaddollSquamata);
        AddExecutor(ExecutorType.MonsterSet, CardId.GlowUpBulb);
        AddExecutor(ExecutorType.Summon, CardId.Lumina, Luminasummon);
        AddExecutor(ExecutorType.MonsterSet, CardId.ShaddollHedgehog);
        AddExecutor(ExecutorType.MonsterSet, CardId.ShaddollDragon);
        AddExecutor(ExecutorType.Summon, CardId.FairyTailSnow, FairyTailSnowsummon);
        AddExecutor(ExecutorType.Activate, CardId.FairyTailSnow, FairyTailSnoweff);
        AddExecutor(ExecutorType.Activate, CardId.Lumina, Luminaeff);
        //activate
        AddExecutor(ExecutorType.Activate, CardId.GlowUpBulb, GlowUpBulbeff);
        AddExecutor(ExecutorType.Activate, CardId.TG_WonderMagician, TG_WonderMagicianeff);
        AddExecutor(ExecutorType.Activate, CardId.CoralDragon, CoralDragoneff);
        AddExecutor(ExecutorType.Activate, CardId.RedWyvern, RedWyverneff);
        AddExecutor(ExecutorType.Activate, CardId.CrystalWingSynchroDragon, CrystalWingSynchroDragoneff);
        AddExecutor(ExecutorType.Activate, CardId.BlackRoseMoonlightDragon);
        AddExecutor(ExecutorType.Activate, CardId.Sdulldeat, Sdulldeateff);
        AddExecutor(ExecutorType.Activate, CardId.Michael, Michaeleff);
        AddExecutor(ExecutorType.Activate, CardId.ScarlightRedDragon, ScarlightRedDragoneff);
        //Sp Summon

        AddExecutor(ExecutorType.Activate, CardId.CrystronNeedlefiber, CrystronNeedlefibereff);
        AddExecutor(ExecutorType.SpSummon, CardId.UltimateConductorTytanno, UltimateConductorTytannosp);
        AddExecutor(ExecutorType.Activate, CardId.UltimateConductorTytanno, UltimateConductorTytannoeff);
        AddExecutor(ExecutorType.Activate, CardId.DoubleEvolutionPill, DoubleEvolutionPilleff);
        //extra
        AddExecutor(ExecutorType.SpSummon, CardId.CrystalWingSynchroDragon);
        AddExecutor(ExecutorType.Activate, CardId.CrystalWingSynchroDragon, CrystalWingSynchroDragoneff);
        AddExecutor(ExecutorType.SpSummon, CardId.ScarlightRedDragon, ScarlightRedDragonsp);
        AddExecutor(ExecutorType.Activate, CardId.ScarlightRedDragon, ScarlightRedDragoneff);
        AddExecutor(ExecutorType.SpSummon, CardId.Michael, Michaelsp);
        AddExecutor(ExecutorType.Activate, CardId.Michael, Michaeleff);
        AddExecutor(ExecutorType.SpSummon, CardId.RedWyvern, RedWyvernsp);
        AddExecutor(ExecutorType.Activate, CardId.RedWyvern, RedWyverneff);
        AddExecutor(ExecutorType.SpSummon, CardId.MinervaTheExalte);
        AddExecutor(ExecutorType.Activate, CardId.MinervaTheExalte, MinervaTheExaltedEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.CrystronNeedlefiber, CrystronNeedlefibersp);
        //Kaiju
        AddExecutor(ExecutorType.SpSummon, CardId.GamecieltheSeaTurtleKaiju, GamecieltheSeaTurtleKaijusp);
        AddExecutor(ExecutorType.SpSummon, CardId.RadiantheMultidimensionalKaiju, RadiantheMultidimensionalKaijusp);
        AddExecutor(ExecutorType.SpSummon, CardId.DogorantheMadFlameKaiju, DogorantheMadFlameKaijusp);
        //Reborn
        AddExecutor(ExecutorType.Activate, CardId.MonsterReborn, Reborneff);
        //activate chain
        AddExecutor(ExecutorType.Activate, CardId.OvertexCoatls, OvertexCoatlseff);
        AddExecutor(ExecutorType.Activate, CardId.ShaddollCore, ShaddollCoreeff);
        AddExecutor(ExecutorType.Activate, CardId.ShaddollBeast, ShaddollBeasteff);
        AddExecutor(ExecutorType.Activate, CardId.ShaddollFalco, ShaddollFalcoeff);
        AddExecutor(ExecutorType.Activate, CardId.ShaddollDragon, ShaddollDragoneff);
        AddExecutor(ExecutorType.Activate, CardId.ShaddollHedgehog, ShaddollHedgehogeff);
        AddExecutor(ExecutorType.Activate, CardId.ShaddollSquamata, ShaddollSquamataeff);
        AddExecutor(ExecutorType.Activate, CardId.GiantRex);
        AddExecutor(ExecutorType.Activate, CardId.ElShaddollConstruct, ElShaddollConstructeff);
        AddExecutor(ExecutorType.Activate, CardId.ElShaddollGrysra, ElShaddollGrysraeff);
        AddExecutor(ExecutorType.Activate, CardId.ElShaddollShekhinaga, ElShaddollShekhinagaeff);
        AddExecutor(ExecutorType.Activate, CardId.ElShaddollWinda);
        //spellset
        AddExecutor(ExecutorType.SpellSet, CardId.ThatGrassLooksgreener, SpellSetZone);
        AddExecutor(ExecutorType.SpellSet, SpellSetZone);
        //trapset
        AddExecutor(ExecutorType.SpellSet, CardId.LostWind);
        AddExecutor(ExecutorType.SpellSet, CardId.SinisterShadowGames);
        AddExecutor(ExecutorType.SpellSet, CardId.ShaddollCore);
        AddExecutor(ExecutorType.SpellSet, CardId.infiniteTransience, SetIsFieldEmpty);
        //trap activate
        AddExecutor(ExecutorType.Activate, CardId.LostWind, LostWindeff);
        AddExecutor(ExecutorType.Activate, CardId.SinisterShadowGames, SinisterShadowGameseff);

        AddExecutor(ExecutorType.Repos, MonsterRepos);
    }
}
