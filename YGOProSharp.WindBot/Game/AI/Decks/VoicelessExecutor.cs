namespace WindBot.Game.AI.Decks;

[Deck("Voiceless", "AI_Voiceless", "NotFinished")]
public partial class VoicelessExecutor : DefaultExecutor
{
    public VoicelessExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        AddExecutor(ExecutorType.Activate, CardId.AshBlossom, DefaultAshBlossomAndJoyousSpring);
        AddExecutor(ExecutorType.Activate, CardId.EffectVeiler, DefaultBreakthroughSkill);
        AddExecutor(ExecutorType.Activate, CardId.InfiniteImperm, DefaultBreakthroughSkill);
        AddExecutor(ExecutorType.Activate, CardId.SolemnStrike, DefaultSolemnStrike);
        AddExecutor(ExecutorType.Activate, CardId.Droll);
        AddExecutor(ExecutorType.Activate, CardId.CalledBy, CalledByEffect);
        AddExecutor(ExecutorType.Activate, CardId.Sauravis);
        AddExecutor(ExecutorType.Activate, CardId.SPLittleKnight, SPLittleKnightActivate); //Borrowed from Louse's Labrynth Executor; hope it's ok
        AddExecutor(ExecutorType.Activate, CardId.ChaosAngel, ChaosAngelActivate);
        AddExecutor(ExecutorType.Activate, CardId.Ntss, NtssActivate);

        AddExecutor(ExecutorType.Activate, CardId.VVBarrier, BarrierFirst);
        AddExecutor(ExecutorType.Activate, CardId.Saffira, SaffEffect);
        AddExecutor(ExecutorType.Activate, CardId.Saffira, SaffiraRitual);
        AddExecutor(ExecutorType.SpSummon, CardId.VVSauravis);
        AddExecutor(ExecutorType.Activate, CardId.VVSauravis);
        AddExecutor(ExecutorType.Summon, CardId.Diviner);
        AddExecutor(ExecutorType.Activate, CardId.Diviner, DivinerEffect);
        AddExecutor(ExecutorType.Activate, CardId.VVPrayer);
        AddExecutor(ExecutorType.Activate, CardId.Trias, TriasEffect);

        AddExecutor(ExecutorType.Summon, CardId.Lo, LoSummon);
        AddExecutor(ExecutorType.Activate, CardId.Lo, LoEffect);
        AddExecutor(ExecutorType.Activate, CardId.VVSkullGuard, SkullSearch);
        AddExecutor(ExecutorType.Activate, CardId.VVSkullGuard, SkullCounter);
        AddExecutor(ExecutorType.Activate, CardId.PrePrep, PrePrepSearch);
        AddExecutor(ExecutorType.Activate, CardId.Herald, HeraldSearch);
        AddExecutor(ExecutorType.SpSummon, CardId.ChaosAngel, ChaosAngelSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.SPLittleKnight, SPLittleKnightSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.DynaMondo, DynaSummon);
        AddExecutor(ExecutorType.Activate, CardId.DynaMondo, DynaEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.UnderworldGoddess);
        AddExecutor(ExecutorType.Activate, CardId.UnderworldGoddess);
    }
}
