namespace WindBot.Game.AI.Decks;

[Deck("Elfnote", "AI_Elfnote")]
public partial class ElfnoteExecutor : DefaultExecutor
{
    public ElfnoteExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        AddExecutor(ExecutorType.Activate, _CardId.EffectVeiler, EffectVeilerActivate);
        AddExecutor(ExecutorType.Activate, _CardId.AshBlossom, AshBlossomActivate);
        AddExecutor(ExecutorType.Activate, CardId.BaronneDeFleur, BaronneNegateActivate);
        AddExecutor(ExecutorType.Activate, CardId.CrystalWing, CrystalWingActivate);
        AddExecutor(ExecutorType.Activate, CardId.FormulaAthleteLightning, FormulaAthleteActivate);
        AddExecutor(ExecutorType.Activate, CardId.GreatRighteousThief, GreatRighteousThiefNegateActivate);
        AddExecutor(ExecutorType.Activate, CardId.AccelSynchroStardust, AccelStardustActivate);
        AddExecutor(ExecutorType.Activate, CardId.StardustDragon, StardustDragonActivate);
        AddExecutor(ExecutorType.Activate, CardId.PSYFramelordOmega, PSYOmegaActivate);
        AddExecutor(ExecutorType.Activate, CardId.ChaosAngel, ChaosAngelActivate);
        AddExecutor(ExecutorType.Activate, CardId.RedField, RedFieldActivate);
        AddExecutor(ExecutorType.Activate, CardId.White10, White10Activate);
        AddExecutor(ExecutorType.Activate, CardId.White7, White7Activate);
        AddExecutor(ExecutorType.Activate, CardId.BaronneDeFleur, BaronneDestroyActivate);

        AddExecutor(ExecutorType.Activate, _CardId.MaxxC, MaxxCActivate);
        AddExecutor(ExecutorType.Activate, _CardId.MulcharmyFuwalos, MulcharmyFuwalosActivate);
        AddExecutor(ExecutorType.Activate, _CardId.MulcharmyPurulia, MulcharmyPuruliaActivate);
        AddExecutor(ExecutorType.Activate, _CardId.LockBird, LockBirdActivate);

        // Tribute opponent monsters before our own Activate / SpSummon, so they cannot negate the combo.
        AddExecutor(ExecutorType.Summon, CardId.GreatRighteousThief, GreatRighteousThiefSummon);

        AddExecutor(ExecutorType.Activate, CardId.InnocentArt, InnocentArtActivate);
        AddExecutor(ExecutorType.Activate, CardId.JailGodGate, JailGodGateActivate);
        AddExecutor(ExecutorType.Activate, CardId.MixedHellGod, MixedHellGodActivate);
        // NS chicken first so a later hand-SS 6-star can be +3 synchro'd if the opponent targets it.
        AddExecutor(ExecutorType.Summon, CardId.JailChicken, JailChickenSummonForWhite10Dodge);
        AddExecutor(ExecutorType.SpSummon, CardId.ElvenotesRed, ElvenotesRedSpSummon);
        AddExecutor(ExecutorType.Activate, CardId.ElvenotesRed, ElvenotesRedActivate);
        AddExecutor(ExecutorType.SpSummon, CardId.ElvenotesBlue, ElvenotesBlueSpSummon);
        AddExecutor(ExecutorType.Activate, CardId.ElvenotesBlue, ElvenotesBlueActivate);
        AddExecutor(ExecutorType.Activate, CardId.GreenField, GreenFieldActivateFromHand);
        AddExecutor(ExecutorType.SpSummon, CardId.ElvenotesYellow, ElvenotesYellowSpSummon);
        AddExecutor(ExecutorType.Activate, CardId.ElvenotesYellow, ElvenotesYellowActivate);
        AddExecutor(ExecutorType.Activate, CardId.ElvenotesWind, ElvenotesWindActivate);
        AddExecutor(ExecutorType.Activate, CardId.MediusTheInnocent, MediusActivate);
        AddExecutor(ExecutorType.Activate, CardId.WhitePendulum, WhitePendulumActivate);
        // Same-window triggers: White P draw → Chicken GY search → White P recycle
        // → Black Rose ① → Wind GY recycle (Wind last so a negate hits Wind, not Black Rose).
        AddExecutor(ExecutorType.Activate, CardId.WhitePendulum, WhitePendulumDrawActivate);
        AddExecutor(ExecutorType.Activate, CardId.JailChicken, JailChickenGySearchActivate);
        AddExecutor(ExecutorType.Activate, CardId.WhitePendulum, WhitePendulumRecycleActivate);
        AddExecutor(ExecutorType.Activate, CardId.BlackRoseDragon, BlackRoseActivate);
        AddExecutor(ExecutorType.Activate, CardId.ElvenotesWind, ElvenotesWindGyRecycleActivate);

        // Going-second wipe before White 7. Turn 1 still skips Black Rose and makes White 7.
        AddExecutor(ExecutorType.SpSummon, CardId.BlackRoseDragon, BlackRoseSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.White7, White7SpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.SuperLibrarian, SuperLibrarianSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.AccelSynchroStardust, AccelStardustSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.CrystalWing, CrystalWingSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.White10, White10SpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.BaronneDeFleur, BaronneSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.FormulaAthleteLightning, FormulaAthleteSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.PSYFramelordOmega, PSYOmegaSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.AncientFishDragon, AncientFishSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.ThousandSpearDragon, ThousandSpearSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.AssaultBlackwing, AssaultBlackwingSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.HelldiveBomber, HelldiveBomberSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.ChaosAngel, ChaosAngelSpSummon);

        AddExecutor(ExecutorType.Summon, CardId.MediusTheInnocent, MediusSummon);
        AddExecutor(ExecutorType.Summon, CardId.JailChicken, JailChickenSummon);
        AddExecutor(ExecutorType.Summon, _CardId.EffectVeiler, EffectVeilerSummon);

        AddExecutor(ExecutorType.Activate, CardId.GreenField, GreenFieldActivate);
        AddExecutor(ExecutorType.Activate, CardId.JailChicken, JailChickenActivate);
        AddExecutor(ExecutorType.Activate, CardId.ThousandSpearDragon, ThousandSpearActivate);
        AddExecutor(ExecutorType.Activate, CardId.HelldiveBomber, HelldiveBomberActivate);
        AddExecutor(ExecutorType.Activate, CardId.AncientFishDragon, AncientFishActivate);
        AddExecutor(ExecutorType.Activate, CardId.GreatRighteousThief, GreatRighteousThiefBattleActivate);
        AddExecutor(ExecutorType.Activate, CardId.SuperLibrarian, SuperLibrarianActivate);

        AddExecutor(ExecutorType.Repos, ElfnoteMonsterRepos);
        AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
        AddExecutor(ExecutorType.SpellSet, SpellSetCheck);
    }
}
