namespace WindBot.Game.AI.Decks;

[Deck("ST1732", "AI_ST1732")]
public partial class ST1732Executor : DefaultExecutor
{
    private bool BalancerLordUsed;

    public ST1732Executor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        AddExecutor(ExecutorType.Activate, CardId.CosmicCyclone, DefaultCosmicCyclone);
        AddExecutor(ExecutorType.Activate, CardId.MysticalSpaceTyphoon, DefaultMysticalSpaceTyphoon);
        AddExecutor(ExecutorType.Activate, CardId.DarkHole, DefaultDarkHole);
        AddExecutor(ExecutorType.Activate, CardId.BookOfMoon, DefaultBookOfMoon);

        AddExecutor(ExecutorType.Activate, CardId.CynetUniverse, CynetUniverseEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.Linkslayer);
        AddExecutor(ExecutorType.Activate, CardId.Linkslayer, LinkslayerEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.LinkSpider);
        AddExecutor(ExecutorType.Activate, CardId.LinkSpider);

        AddExecutor(ExecutorType.Activate, CardId.MindControl, MindControlEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.Backlinker);
        AddExecutor(ExecutorType.Activate, CardId.Backlinker, BacklinkerEffect);

        AddExecutor(ExecutorType.Activate, CardId.BootStagguard, BootStagguardEffect);

        AddExecutor(ExecutorType.Activate, CardId.MonsterReborn, MonsterRebornEffect);
        AddExecutor(ExecutorType.Activate, CardId.MoonMirrorShield, MoonMirrorShieldEffect);

        AddExecutor(ExecutorType.Activate, CardId.CynetBackdoor, CynetBackdoorEffect);
        AddExecutor(ExecutorType.Activate, CardId.RecodedAlive);

        AddExecutor(ExecutorType.Summon, CardId.BalancerLord, BalancerLordSummon);

        AddExecutor(ExecutorType.Summon, CardId.ROMCloudia, ROMCloudiaSummon);
        AddExecutor(ExecutorType.Activate, CardId.ROMCloudia, ROMCloudiaEffect);

        AddExecutor(ExecutorType.Summon, CardId.Draconnet, DraconnetSummon);
        AddExecutor(ExecutorType.Activate, CardId.Draconnet, DraconnetEffect);

        AddExecutor(ExecutorType.Summon, CardId.Kleinant);
        AddExecutor(ExecutorType.Activate, CardId.Kleinant, KleinantEffect);

        AddExecutor(ExecutorType.Summon, CardId.RAMClouder);
        AddExecutor(ExecutorType.Activate, CardId.RAMClouder, RAMClouderEffect);

        AddExecutor(ExecutorType.SummonOrSet, CardId.DotScaper);
        AddExecutor(ExecutorType.Activate, CardId.DotScaper, DotScaperEffect);

        AddExecutor(ExecutorType.Summon, CardId.BalancerLord);
        AddExecutor(ExecutorType.Summon, CardId.ROMCloudia);
        AddExecutor(ExecutorType.Summon, CardId.Draconnet);
        AddExecutor(ExecutorType.SummonOrSet, CardId.Backlinker);
        AddExecutor(ExecutorType.SummonOrSet, CardId.Digitron);
        AddExecutor(ExecutorType.SummonOrSet, CardId.Bitron);

        AddExecutor(ExecutorType.Activate, CardId.BalancerLord, BalancerLordEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.DecodeTalker, LinkSummon);
        AddExecutor(ExecutorType.Activate, CardId.DecodeTalker);

        AddExecutor(ExecutorType.SpSummon, CardId.TriGateWizard, LinkSummon);
        AddExecutor(ExecutorType.Activate, CardId.TriGateWizard);

        AddExecutor(ExecutorType.SpSummon, CardId.EncodeTalker, LinkSummon);
        AddExecutor(ExecutorType.Activate, CardId.EncodeTalker);

        AddExecutor(ExecutorType.SpSummon, CardId.Honeybot, LinkSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.BinarySorceress, LinkSummon);
        AddExecutor(ExecutorType.Activate, CardId.BinarySorceress);

        AddExecutor(ExecutorType.SpellSet, CardId.CynetBackdoor, DefaultSpellSet);
        AddExecutor(ExecutorType.SpellSet, CardId.RecodedAlive, DefaultSpellSet);

        AddExecutor(ExecutorType.SpellSet, CardId.SolemnStrike, DefaultSpellSet);
        AddExecutor(ExecutorType.SpellSet, CardId.CompulsoryEvacuationDevice, DefaultSpellSet);
        AddExecutor(ExecutorType.SpellSet, CardId.DimensionalBarrier, DefaultSpellSet);
        AddExecutor(ExecutorType.SpellSet, CardId.TorrentialTribute, DefaultSpellSet);
        AddExecutor(ExecutorType.SpellSet, CardId.MirrorForce, DefaultSpellSet);
        AddExecutor(ExecutorType.SpellSet, CardId.BottomlessTrapHole, DefaultSpellSet);
        AddExecutor(ExecutorType.SpellSet, CardId.BookOfMoon, DefaultSpellSet);
        AddExecutor(ExecutorType.SpellSet, CardId.CosmicCyclone, DefaultSpellSet);
        AddExecutor(ExecutorType.SpellSet, CardId.MysticalSpaceTyphoon, DefaultSpellSet);

        AddExecutor(ExecutorType.Activate, CardId.SolemnStrike, DefaultSolemnStrike);
        AddExecutor(ExecutorType.Activate, CardId.CompulsoryEvacuationDevice, DefaultCompulsoryEvacuationDevice);
        AddExecutor(ExecutorType.Activate, CardId.DimensionalBarrier, DefaultDimensionalBarrier);
        AddExecutor(ExecutorType.Activate, CardId.TorrentialTribute, DefaultTorrentialTribute);
        AddExecutor(ExecutorType.Activate, CardId.MirrorForce, DefaultUniqueTrap);
        AddExecutor(ExecutorType.Activate, CardId.BottomlessTrapHole, DefaultBottomlessTrapHole);

        AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
    }
}
