namespace WindBot.Game.AI.Decks;

[Deck("TimeThief", "AI_Timethief")]
public partial class TimeThiefExecutor : DefaultExecutor
{
    public TimeThiefExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        // executors
        //Spell activate
        AddExecutor(ExecutorType.Activate, Spells.PotofExtravagance, PotofExtravaganceActivate);
        AddExecutor(ExecutorType.Activate, Spells.Raigeki, DefaultDarkHole);
        AddExecutor(ExecutorType.Activate, Spells.FoolishBurial, FoolishBurialTarget);
        AddExecutor(ExecutorType.Activate, Spells.TimeThiefStartup, TimeThiefStartupEffect);
        AddExecutor(ExecutorType.Activate, Spells.TimeThiefHack, TimeThiefHackEffect);
        AddExecutor(ExecutorType.Activate, Spells.HarpieFeatherDuster, DefaultHarpiesFeatherDusterFirst);
        AddExecutor(ExecutorType.Activate, Spells.PotOfDesires, PotOfDesireseff);
        // trap executors set
        AddExecutor(ExecutorType.SpellSet, Traps.PhantomKnightsShade, DefaultSpellSet);
        AddExecutor(ExecutorType.SpellSet, Traps.TimeThiefRetrograte, DefaultSpellSet);
        AddExecutor(ExecutorType.SpellSet, Traps.TimeThiefFlyBack, DefaultSpellSet);
        AddExecutor(ExecutorType.SpellSet, Traps.SolemnWarning, DefaultSpellSet);
        AddExecutor(ExecutorType.SpellSet, Traps.SolemStrike, DefaultSpellSet);
        AddExecutor(ExecutorType.SpellSet, Traps.SolemnJudgment, DefaultSpellSet);
        AddExecutor(ExecutorType.SpellSet, Traps.Crackdown, DefaultSpellSet);
        //normal summons
        AddExecutor(ExecutorType.Summon, Monsters.TimeThiefRegulator);
        AddExecutor(ExecutorType.SpSummon, Monsters.PhotonTrasher, SummonToDef);
        AddExecutor(ExecutorType.Summon, Monsters.TimeThiefWinder);
        AddExecutor(ExecutorType.Summon, Monsters.TimeThiefBezelShip);
        AddExecutor(ExecutorType.Summon, Monsters.PerformTrickClown);
        AddExecutor(ExecutorType.Summon, Monsters.TimeThiefCronocorder);
        AddExecutor(ExecutorType.Summon, Monsters.ThunderKingRaiOh, ThunderKingRaiOhsummon);
        //xyz summons
        AddExecutor(ExecutorType.SpSummon, XYZs.GagagaCowboy, GagagaCowboySummon);
        AddExecutor(ExecutorType.SpSummon, XYZs.EvilswarmExcitonKnight, DefaultEvilswarmExcitonKnightSummon);
        AddExecutor(ExecutorType.SpSummon, XYZs.DarkRebellionXyzDragon, DarkRebellionXyzDragonSummon);
        AddExecutor(ExecutorType.SpSummon, XYZs.Number39Utopia, DefaultNumberS39UtopiaTheLightningSummon);
        AddExecutor(ExecutorType.SpSummon, XYZs.NumberS39UtopiatheLightning);
        AddExecutor(ExecutorType.SpSummon, XYZs.NumberS39UtopiaOne);
        AddExecutor(ExecutorType.SpSummon, XYZs.TimeThiefPerpetua, TimeThiefPerpetuaSummon);
        AddExecutor(ExecutorType.SpSummon, XYZs.TimeThiefRedoer, TimeThiefRedoerSummon);
        AddExecutor(ExecutorType.SpSummon, XYZs.TimeThiefPerpetua);
        //activate trap
        AddExecutor(ExecutorType.Activate, Traps.PhantomKnightsShade);
        AddExecutor(ExecutorType.Activate, Traps.TimeThiefRetrograte, RetrograteEffect);
        AddExecutor(ExecutorType.Activate, Traps.TimeThiefFlyBack, TimeThiefFlyBackEffect);
        AddExecutor(ExecutorType.Activate, Traps.SolemnWarning, DefaultSolemnWarning);
        AddExecutor(ExecutorType.Activate, Traps.SolemStrike, DefaultSolemnStrike);
        AddExecutor(ExecutorType.Activate, Traps.SolemnJudgment, DefaultSolemnJudgment);
        AddExecutor(ExecutorType.Activate, Traps.Crackdown, Crackdowneff);
        //xyz effects
        AddExecutor(ExecutorType.Activate, XYZs.TimeThiefRedoer, RedoerEffect);
        AddExecutor(ExecutorType.Activate, XYZs.TimeThiefPerpetua, PerpetuaEffect);
        AddExecutor(ExecutorType.Activate, XYZs.EvilswarmExcitonKnight, DefaultEvilswarmExcitonKnightEffect);
        AddExecutor(ExecutorType.Activate, XYZs.GagagaCowboy);
        AddExecutor(ExecutorType.Activate, XYZs.NumberS39UtopiatheLightning, DefaultNumberS39UtopiaTheLightningEffect);
        AddExecutor(ExecutorType.Activate, XYZs.DarkRebellionXyzDragon, DarkRebellionXyzDragonEffect);

        //monster effects
        AddExecutor(ExecutorType.Activate, Monsters.TimeThiefRegulator, RegulatorEffect);
        AddExecutor(ExecutorType.Activate, Monsters.TimeThiefWinder, TimeThiefWinderEffect);
        AddExecutor(ExecutorType.Activate, Monsters.TimeThiefCronocorder, TimeThiefCronocorderEffect);
        AddExecutor(ExecutorType.Activate, Monsters.PerformTrickClown, TrickClownEffect);
        AddExecutor(ExecutorType.Activate, Monsters.TimeThiefBezelShip, TimeThiefBezelShipEffect);
        AddExecutor(ExecutorType.Activate, Monsters.ThunderKingRaiOh, ThunderKingRaiOheff);
        AddExecutor(ExecutorType.Activate, Monsters.AshBlossomAndJoyousSpring, DefaultAshBlossomAndJoyousSpring);
        AddExecutor(ExecutorType.Activate, Monsters.MaxxC, DefaultMaxxC);
    }
}
