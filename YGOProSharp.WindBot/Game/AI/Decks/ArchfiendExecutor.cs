namespace WindBot.Game.AI.Decks;

[Deck("Archfiend", "AI_Archfiend")]
public partial class ArchfiendExecutor : DefaultExecutor
{
    public ArchfiendExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        AddExecutor(ExecutorType.Activate, _CardId.PotOfExtravagance, PotOfExtravaganceActivate);
        AddExecutor(ExecutorType.Activate, _CardId.MaxxC, MaxxCActivate);
        AddExecutor(ExecutorType.Activate, _CardId.AshBlossom, AshBlossomActivate);
        //AddExecutor(ExecutorType.Activate, _CardId.CalledByTheGrave, CalledbytheGraveActivate);
        AddExecutor(ExecutorType.Activate, _CardId.InfiniteImpermanence, InfiniteImpermanenceActivate);
        AddExecutor(ExecutorType.Activate, CardId.PMDR, PrimiteDrillbeamActivate);
        AddExecutor(ExecutorType.Activate, CardId.RegenSage);

        AddExecutor(ExecutorType.Activate, CardId.Usurpation, Usurpation);
        AddExecutor(ExecutorType.Activate, CardId.Strategy, StrategyActivate);
        AddExecutor(ExecutorType.Activate, CardId.Playtime, Playtime);
        AddExecutor(ExecutorType.Activate, CardId.Royal, RoyalActivate);
        AddExecutor(ExecutorType.Activate, CardId.Highness, HighnessActivate);
        AddExecutor(ExecutorType.Summon, Level4MonsterSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.RegenArch);
        AddExecutor(ExecutorType.Activate, CardId.RegenArch);
        AddExecutor(ExecutorType.SpSummon, CardId.RegenSage);
        AddExecutor(ExecutorType.Activate, CardId.Origin, OriginActivate);
        AddExecutor(ExecutorType.Activate, CardId.Makourai, MakouraiActivate);
        AddExecutor(ExecutorType.SpSummon, CardId.Origin, OriginSpSummon);

        AddExecutor(ExecutorType.Activate, CardId.Simul, Simul);
        AddExecutor(ExecutorType.SpSummon, CardId.RegenArch);
        AddExecutor(ExecutorType.SpSummon, CardId.RegenSage);
        AddExecutor(ExecutorType.Activate, CardId.PMLL, PrimiteLordlyLodeActivate);
        AddExecutor(ExecutorType.Activate, CardId.PMBeryl, PrimiteDragonEtherBerylActivate);
        AddExecutor(ExecutorType.Activate, CardId.PMLL, PrimiteLordlyLodeSpSummon);

        AddExecutor(ExecutorType.SpellSet, DefaultSpellSet);
        AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
    }
}
