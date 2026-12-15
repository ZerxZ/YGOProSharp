namespace WindBot.Game.AI.Decks;

[Deck("Rank8", "AI_Rank8")]
internal partial class Rank8Executor : DefaultExecutor
{
    public Rank8Executor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        // ─── 清场前特殊召唤机界骑士 ────────────────────────────────
        AddExecutor(ExecutorType.SpSummon, CardId.MekkKnightPurpleNightfall, MekkKnightSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.MekkKnightIndigoEclipse, MekkKnightSpSummon);

        // ─── 全场清除 ─────────────────────────────────────────────
        AddExecutor(ExecutorType.Activate, CardId.HarpiesFeatherDuster, HarpiesFeatherDusterEffect);
        AddExecutor(ExecutorType.Activate, CardId.HeavyStorm, HeavyStormEffect);
        AddExecutor(ExecutorType.Activate, CardId.Raigeki, DefaultRaigeki);

        // ─── 召唤兽 梅尔卡巴 效果 ────────────────────────────────
        AddExecutor(ExecutorType.Activate, CardId.InvokedMechaba, InvokedMechabaEffect);

        // ─── 场地与荷鲁斯引擎 ─────────────────────────────────────
        AddExecutor(ExecutorType.Activate, CardId.MagicalMeltdown, MagicalMeltdownEffect);
        AddExecutor(ExecutorType.Activate, CardId.KingsSarcophagus, KingsSarcophagusActivate);
        AddExecutor(ExecutorType.Activate, CardId.WallsOfTheImperialTomb, WallsOfTheImperialTombEffect);

        // ─── 搜索场地魔法 ─────────────────────────────────────────
        AddExecutor(ExecutorType.Activate, CardId.Terraforming, TerraformingEffect);

        // ─── 墓地准备 ─────────────────────────────────────────────
        AddExecutor(ExecutorType.Activate, CardId.FoolishBurial, FoolishBurialEffect);

        // ─── 抽牌 ────────────────────────────────────────────────
        AddExecutor(ExecutorType.Activate, CardId.TradeIn, TradeInEffect);

        // ─── 死者苏生 ──────────────────────────────────────────
        AddExecutor(ExecutorType.Activate, CardId.MonsterReborn, MonsterRebornEffect);

        // ─── 荷鲁斯怪兽效果 ───────────────────────────────────────
        AddExecutor(ExecutorType.Activate, CardId.ImsetyGloryOfHorus, ImsetyEffect);
        AddExecutor(ExecutorType.Activate, CardId.HapiGuidanceOfHorus, HapiEffect);
        AddExecutor(ExecutorType.Activate, CardId.DuamutefBlessingOfHorus);
        AddExecutor(ExecutorType.Activate, CardId.QebehsenuefProtectionOfHorus);

        // ─── 机界骑士效果 ─────────────────────────────────────────
        AddExecutor(ExecutorType.Activate, CardId.MekkKnightPurpleNightfall, MekkKnightPurpleNightfallEffect);
        AddExecutor(ExecutorType.Activate, CardId.MekkKnightIndigoEclipse, MekkKnightIndigoEclipseEffect);

        // ─── 普通召唤 ────────────────────────────────────────────
        AddExecutor(ExecutorType.Summon, CardId.AleisterTheInvoker, AleisterSummon);
        AddExecutor(ExecutorType.Activate, CardId.AleisterTheInvoker, AleisterEffect);
        AddExecutor(ExecutorType.Activate, CardId.NemesesCorridor, NemesesCorridorEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.ThunderDragonColossus);
        AddExecutor(ExecutorType.Activate, CardId.ThunderDragonColossus);

        // 先把阿莱斯特变成光属性连接怪兽。
        AddExecutor(ExecutorType.SpSummon, CardId.ArtemisTheMagistusMoonMaiden, ArtemisSummon);

        // 用暂时不发动的魔法制造机界骑士的召唤纵列。
        AddExecutor(ExecutorType.SpellSet, MekkKnightSetupSpellSet);

        // ─── 召唤魔术（融合梅尔卡巴）─────────────────────────────
        AddExecutor(ExecutorType.Activate, CardId.Invocation, InvocationEffect);

        // 阿莱斯特相关动作均已完成后，王之棺才开始丢手堆墓。
        AddExecutor(ExecutorType.Activate, CardId.KingsSarcophagus, KingsSarcophagusEffect);

        // ─── 特殊召唤：荷鲁斯怪兽（王之棺触发）────────────────
        AddExecutor(ExecutorType.SpSummon, CardId.ImsetyGloryOfHorus, HorusMonsterSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.HapiGuidanceOfHorus, HorusMonsterSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.DuamutefBlessingOfHorus, HorusMonsterSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.QebehsenuefProtectionOfHorus, HorusMonsterSpSummon);

        // 阿宙斯候选只会在超量怪兽已经进行过战斗后出现。
        AddExecutor(ExecutorType.SpSummon, CardId.DivineArsenalAAZEUSSkyThunder, ZeusSummon);
        AddExecutor(ExecutorType.Activate, CardId.DivineArsenalAAZEUSSkyThunder, ZeusEffect);

        // ─── XYZ 召唤（额外卡组）────────────────────────────────
        // 密涅瓦：用两只 Level 4 堆墓，补充荷鲁斯墓地资源
        AddExecutor(ExecutorType.SpSummon, CardId.MinervaTheExaltedLightsworn, MinervaSummon);
        AddExecutor(ExecutorType.Activate, CardId.MinervaTheExaltedLightsworn, MinervaEffect);

        // No.38：压制场上发动的魔法效果
        AddExecutor(ExecutorType.SpSummon, CardId.Number38HopeHarbingerDragonTitanicGalaxy, Number38Summon);
        AddExecutor(ExecutorType.Activate, CardId.Number38HopeHarbingerDragonTitanicGalaxy, Number38Effect);

        // 炎王神永炎大鹏：超量召唤时破坏场上其他怪兽
        AddExecutor(ExecutorType.SpSummon, CardId.GarunixEternityHyangOfTheFireKings, GarunixSummon);
        AddExecutor(ExecutorType.Activate, CardId.GarunixEternityHyangOfTheFireKings, GarunixEffect);

        // 真血公 吸血鬼：双方各挖4张，SS怪兽
        AddExecutor(ExecutorType.SpSummon, CardId.TheZombieVampire, ZombieVampireSummon);
        AddExecutor(ExecutorType.Activate, CardId.TheZombieVampire, ZombieVampireEffect);

        // 宵星之机神 丁吉尔苏：不取对象送墓1张牌
        AddExecutor(ExecutorType.SpSummon, CardId.DingirsuTheOrcustOfTheEveningStar, DingirsuSummon);
        AddExecutor(ExecutorType.Activate, CardId.DingirsuTheOrcustOfTheEveningStar, DingirsuEffect);

        // 希望皇霍普（为电光皇做铺垫）
        AddExecutor(ExecutorType.SpSummon, CardId.Number39Utopia, Number39UtopiaSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.NumberS39UtopiaTheLightning);
        AddExecutor(ExecutorType.Activate, CardId.NumberS39UtopiaTheLightning, DefaultNumberS39UtopiaTheLightningEffect);

        // S:P小夜骑士
        AddExecutor(ExecutorType.SpSummon, CardId.SPLittleKnight, SPLittleKnightSummon);
        AddExecutor(ExecutorType.Activate, CardId.SPLittleKnight, SPLittleKnightEffect);

        // ─── 调整攻守站位 ─────────────────────────────────────────
        AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
    }
}
