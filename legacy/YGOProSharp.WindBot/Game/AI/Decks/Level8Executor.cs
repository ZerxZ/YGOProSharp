namespace WindBot.Game.AI.Decks;

[Deck("Level VIII", "AI_Level8")]
internal partial class Level8Executor : DefaultExecutor
{
    public Level8Executor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        AddExecutor(ExecutorType.Activate, CardId.CalledbyTheGrave, DefaultCalledByTheGrave);
        AddExecutor(ExecutorType.Activate, CardId.Raigeki);
        AddExecutor(ExecutorType.Activate, CardId.HarpiesFeatherDuster);

        AddExecutor(ExecutorType.Repos, CardId.Number41BagooskaTheTerriblyTiredTapir, MonsterRepos);

        AddExecutor(ExecutorType.Activate, CardId.CrystalWingSynchroDragon, CrystalWingSynchroDragonEffect);
        AddExecutor(ExecutorType.Activate, CardId.BorreloadSavageDragon, BorreloadSavageDragonEffect);
        AddExecutor(ExecutorType.Activate, CardId.ScrapGolem, ScrapGolemEffect);

        // empty field
        AddExecutor(ExecutorType.Activate, CardId.UnexpectedDai, UnexpectedDaiFirst);
        AddExecutor(ExecutorType.SpSummon, CardId.PhotonThrasher, PhotonThrasherSummonFirst);
        AddExecutor(ExecutorType.Activate, CardId.UnexpectedDai);
        AddExecutor(ExecutorType.SpSummon, CardId.PhotonThrasher);

        AddExecutor(ExecutorType.Activate, CardId.ReinforcementofTheArmy, ReinforcementofTheArmyEffect);
        AddExecutor(ExecutorType.Activate, CardId.FoolishBurial, FoolishBurialEffect);
        AddExecutor(ExecutorType.Activate, CardId.MonsterReborn, DefaultCallOfTheHaunted);

        // scrap combo
        AddExecutor(ExecutorType.Summon, CardId.ScrapRecycler, ScrapRecyclerSummonFirst);
        AddExecutor(ExecutorType.Activate, CardId.ScrapRecycler, ScrapRecyclerEffect);
        AddExecutor(ExecutorType.Activate, CardId.MechaPhantomBeastOLion, MechaPhantomBeastOLionEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.ScrapWyvern, ScrapWyvernSummon);
        AddExecutor(ExecutorType.Activate, CardId.ScrapWyvern, ScrapWyvernEffect);

        AddExecutor(ExecutorType.Activate, CardId.JetSynchron, JetSynchronEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.CrystronNeedlefiber, CrystronNeedlefiberSummon);
        AddExecutor(ExecutorType.Activate, CardId.CrystronNeedlefiber, CrystronNeedlefiberEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.MekkKnightCrusadiaAstram, MekkKnightCrusadiaAstramSummon);
        AddExecutor(ExecutorType.Activate, CardId.MekkKnightCrusadiaAstram, MekkKnightCrusadiaAstramEffect);

        AddExecutor(ExecutorType.Activate, CardId.ChargeofTheLightBrigade);

        // other summon
        AddExecutor(ExecutorType.Summon, CardId.Goblindbergh, GoblindberghSummonFirst);
        AddExecutor(ExecutorType.Activate, CardId.Goblindbergh, GoblindberghEffect);
        AddExecutor(ExecutorType.Summon, CardId.MaskedChameleon, MaskedChameleonSummonFirst);
        AddExecutor(ExecutorType.Activate, CardId.MaskedChameleon, MaskedChameleonEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.WhiteRoseDragon);
        AddExecutor(ExecutorType.Summon, CardId.WhiteRoseDragon, WhiteRoseDragonSummonFirst);
        AddExecutor(ExecutorType.Activate, CardId.WhiteRoseDragon, WhiteRoseDragonEffect);

        AddExecutor(ExecutorType.Summon, CardId.RaidenHandofTheLightsworn, L4TunerSummonFirst);
        AddExecutor(ExecutorType.Summon, CardId.ScrapBeast, L4TunerSummonFirst);
        AddExecutor(ExecutorType.Summon, CardId.AngelTrumpeter, L4TunerSummonFirst);
        AddExecutor(ExecutorType.Summon, CardId.MaskedChameleon, L4TunerSummonFirst);

        AddExecutor(ExecutorType.Summon, CardId.PerformageTrickClown, L4NonTunerSummonFirst);
        AddExecutor(ExecutorType.Summon, CardId.Goblindbergh, L4NonTunerSummonFirst);
        AddExecutor(ExecutorType.Summon, CardId.WorldCarrotweightChampion, L4NonTunerSummonFirst);
        AddExecutor(ExecutorType.Summon, CardId.WhiteRoseDragon, L4NonTunerSummonFirst);

        AddExecutor(ExecutorType.Summon, CardId.RedRoseDragon, OtherTunerSummonFirst);
        AddExecutor(ExecutorType.Summon, CardId.JetSynchron, OtherTunerSummonFirst);
        AddExecutor(ExecutorType.Summon, CardId.MechaPhantomBeastOLion, OtherTunerSummonFirst);

        AddExecutor(ExecutorType.Summon, CardId.RaidenHandofTheLightsworn);
        AddExecutor(ExecutorType.Summon, CardId.Goblindbergh);
        AddExecutor(ExecutorType.Summon, CardId.ScrapBeast);
        AddExecutor(ExecutorType.Summon, CardId.PerformageTrickClown);
        AddExecutor(ExecutorType.Summon, CardId.AngelTrumpeter);
        AddExecutor(ExecutorType.Summon, CardId.WorldCarrotweightChampion);
        AddExecutor(ExecutorType.Summon, CardId.MaskedChameleon);
        AddExecutor(ExecutorType.Summon, CardId.WhiteRoseDragon);

        AddExecutor(ExecutorType.Summon, CardId.RedRoseDragon);
        AddExecutor(ExecutorType.Summon, CardId.JetSynchron);
        AddExecutor(ExecutorType.Summon, CardId.MechaPhantomBeastOLion);

        AddExecutor(ExecutorType.Summon, CardId.ScrapRecycler);

        AddExecutor(ExecutorType.Activate, CardId.RedRoseDragon);
        AddExecutor(ExecutorType.Activate, CardId.RaidenHandofTheLightsworn);
        AddExecutor(ExecutorType.Activate, CardId.PerformageTrickClown, PerformageTrickClownEffect);

        AddExecutor(ExecutorType.Activate, CardId.WorldCarrotweightChampion, WorldCarrotweightChampionEffect);

        // extra monsters
        AddExecutor(ExecutorType.SpSummon, CardId.BorreloadSavageDragon, BorreloadSavageDragonSummon);

        AddExecutor(ExecutorType.SpSummon, CardId.ScrapDragon, ScrapDragonSummon);
        AddExecutor(ExecutorType.Activate, CardId.ScrapDragon, ScrapDragonEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.CrystalWingSynchroDragon);

        AddExecutor(ExecutorType.SpSummon, CardId.ScarlightRedDragonArchfiend, DefaultScarlightRedDragonArchfiendSummon);
        AddExecutor(ExecutorType.Activate, CardId.ScarlightRedDragonArchfiend, DefaultScarlightRedDragonArchfiendEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.PSYFramelordOmega);
        AddExecutor(ExecutorType.Activate, CardId.PSYFramelordOmega, PSYFramelordOmegaEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.WhiteAuraBihamut);
        AddExecutor(ExecutorType.Activate, CardId.WhiteAuraBihamut);

        AddExecutor(ExecutorType.SpSummon, CardId.GardenRoseMaiden);
        AddExecutor(ExecutorType.Activate, CardId.GardenRoseMaiden);

        AddExecutor(ExecutorType.SpSummon, CardId.CoralDragon);
        AddExecutor(ExecutorType.Activate, CardId.CoralDragon, CoralDragonEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.ShootingRiserDragon, ShootingRiserDragonSummon);
        AddExecutor(ExecutorType.Activate, CardId.ShootingRiserDragon, ShootingRiserDragonEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.BlackRoseMoonlightDragon);

        AddExecutor(ExecutorType.SpSummon, CardId.Number41BagooskaTheTerriblyTiredTapir, Number41BagooskaTheTerriblyTiredTapirSummon);

        AddExecutor(ExecutorType.Summon, CardId.ScrapGolem, ScrapGolemSummon);

        AddExecutor(ExecutorType.SpellSet, CardId.CalledbyTheGrave);
        AddExecutor(ExecutorType.SpellSet, CardId.SolemnStrike);
        AddExecutor(ExecutorType.Activate, CardId.SolemnStrike, DefaultSolemnStrike);
        AddExecutor(ExecutorType.Repos, MonsterRepos);
    }
}
