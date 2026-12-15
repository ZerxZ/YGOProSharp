namespace WindBot.Game.AI.Decks;

[Deck("BE2025", "AI_BE2025")]
internal partial class BE2025Executor : DefaultExecutor
{
    public BE2025Executor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        // ===== Generic counters =====
        AddExecutor(ExecutorType.Activate, _CardId.MaxxC, MaxxCActivate);
        AddExecutor(ExecutorType.Activate, CardId.MulcharmyFuwalos, MaxxCActivate);
        AddExecutor(ExecutorType.Activate, CardId.StardustSifrDivineDragon, StardustEff);
        AddExecutor(ExecutorType.Activate, CardId.BlueEyesUltimateSpiritDragon, UltimateSpiritEff);
        AddExecutor(ExecutorType.Activate, CardId.NeoBlueEyesUltimateDragon, DontSelfNG);
        AddExecutor(ExecutorType.Activate, CardId.CosmicBlazar, DontSelfNG);
        AddExecutor(ExecutorType.Activate, CardId.DragonMasterMagia, MagiaEff);
        AddExecutor(ExecutorType.Activate, CardId.MajestyOfTheWhiteDragons, MajestyEff);
        AddExecutor(ExecutorType.Activate, CardId.EffectVeiler, DefaultEffectVeiler);
        AddExecutor(ExecutorType.Activate, _CardId.AshBlossom, AshBlossomActivate);
        AddExecutor(ExecutorType.Activate, _CardId.CalledByTheGrave, CalledbytheGraveActivate);
        AddExecutor(ExecutorType.Activate, _CardId.CrossoutDesignator, CrossoutDesignatorActivate);
        AddExecutor(ExecutorType.Activate, _CardId.InfiniteImpermanence, InfiniteImpermanenceActivate);

        AddExecutor(ExecutorType.Summon, CardId.MaidenOfWhite, EmergencyMaidenNS);
        AddExecutor(ExecutorType.Activate, CardId.MaidenOfWhite, MaidenGY);
        AddExecutor(ExecutorType.Activate, CardId.DeepEyes, DeepEyes);
        AddExecutor(ExecutorType.Activate, CardId.Wishes, WishesEff);
        AddExecutor(ExecutorType.SpSummon, CardId.BlueEyesSpiritDragon, BlueEyesSpiritDragonSummon);
        AddExecutor(ExecutorType.Activate, CardId.MausoleumOfWhite, FieldSpellFromHandOnly);
        AddExecutor(ExecutorType.Activate, CardId.MausoleumOfWhite, MausoleumOfWhiteEff);
        AddExecutor(ExecutorType.Activate, CardId.MaidenOfWhite, MaidenSearch);
        AddExecutor(ExecutorType.Summon, CardId.SageWithEyesOfBlue, SageWithEyesOfBlueSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.SpiritWithEyesOfBlue, SpSpiritWithEyesOfBlue);
        AddExecutor(ExecutorType.Summon, CardId.KaibamanTheLegend, KaibamanTheLegendSummon);
        AddExecutor(ExecutorType.Activate, CardId.KaibamanTheLegend, KaibamanTheLegend);
        AddExecutor(ExecutorType.Activate, CardId.SpiritWithEyesOfBlue, SpiritWithEyesOfBluEffect);
        AddExecutor(ExecutorType.Activate, CardId.TrueLight, TrueLightEff);
        AddExecutor(ExecutorType.Activate, CardId.UltimateFusion, UltimateFusionEff);

        AddExecutor(ExecutorType.Activate, CardId.BlueEyesSpiritDragon, BlueEyesSpiritDragonEffect);
        AddExecutor(ExecutorType.Activate, CardId.CrimsonDragon, CrimsonDragonEffect);

        AddExecutor(ExecutorType.Activate, CardId.RoarOfTheBlueEyedDragons, RoarOfTheBlueEyedDragonsEff);
        AddExecutor(ExecutorType.Activate, CardId.SynchroRumble, SynchroRumbleEff);

        AddExecutor(ExecutorType.Activate, CardId.MaidenOfWhite, MaidenRebornEff);

        AddExecutor(ExecutorType.Activate, CardId.SageWithEyesOfBlue, SageWithEyesOfBlueEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.BlueEyesSpiritDragon, BlueEyesSpiritDragonSummon);
        AddExecutor(ExecutorType.Activate, CardId.BlueEyesJetDragon, JetEff);

        // if we don't have other things to do...
        AddExecutor(ExecutorType.Repos, Repos);
        AddExecutor(ExecutorType.Activate, CardId.SageWithEyesOfBlue, SageWithEyesOfBlueEffectInHand);
        AddExecutor(ExecutorType.Summon, CardId.EffectVeiler, Nscount); //no option
        AddExecutor(ExecutorType.Activate, CardId.Gogo, GogoEff); //no option
        AddExecutor(ExecutorType.SpellSet, SpellSetCheck);
    }
}
