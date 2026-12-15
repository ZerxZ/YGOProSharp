namespace WindBot.Game.AI.Decks;

[Deck("Enneacraft", "AI_Enneacraft")]
internal partial class EnneacraftExecutor : DefaultExecutor
{
    public EnneacraftExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        AddExecutor(ExecutorType.Activate, CardId.MaxxC, DefaultMaxxC);

        foreach (int id in Level9Ids)
            AddExecutor(ExecutorType.Activate, id, Level9ReactiveEffect);
        foreach (int id in Level1Ids)
            AddExecutor(ExecutorType.Activate, id, Level1ReactiveEffect);
        foreach (int id in Level9Ids)
            AddExecutor(ExecutorType.Activate, id, Level9PendulumEffect);

        AddExecutor(ExecutorType.Activate, CardId.Reset, ResetGraveEffect);
        AddExecutor(ExecutorType.Activate, CardId.Reverth, ReverthGraveEffect);

        foreach (int id in Level1Ids)
            AddExecutor(ExecutorType.Activate, id, Level1PendulumSearch);
        foreach (int id in MonsterIds)
            AddExecutor(ExecutorType.Activate, id, RoutePendulumPlacement);

        AddExecutor(ExecutorType.Activate, CardId.Release, ReleaseEffect);
        AddExecutor(ExecutorType.Activate, CardId.Reset, ResetMainEffect);
        AddExecutor(ExecutorType.Activate, CardId.Enneapolis, EnneapolisPostFlipEffect);
        AddExecutor(ExecutorType.Activate, CardId.Enneapolis, EnneapolisMainEffect);
        AddExecutor(ExecutorType.Activate, CardId.Reverth, ReverthMainEffect);

        foreach (int id in MonsterIds)
            AddExecutor(ExecutorType.Activate, id, HandSpecialSetEffect);

        AddExecutor(ExecutorType.Repos, OwnTurnFlip);
        AddExecutor(ExecutorType.MonsterSet, FallbackMonsterSet);

        foreach (int id in MonsterIds)
            AddExecutor(ExecutorType.Activate, id, FinalPendulumPlacement);
    }
}
