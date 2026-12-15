namespace WindBot.Game.AI.Decks;

[Deck("BlueEyesMaxDragon", "AI_BlueEyesMaxDragon")]
public partial class BlueEyesMaxDragonExecutor : DefaultExecutor
{
    public BlueEyesMaxDragonExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        //counter
        AddExecutor(ExecutorType.Activate, CardId.AshBlossom, DefaultAshBlossomAndJoyousSpring);
        AddExecutor(ExecutorType.Activate, CardId.MaxxC, MaxxCeff);
        AddExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence, DefaultInfiniteImpermanence);
        AddExecutor(ExecutorType.Activate, CardId.CalledByTheGrave, CalledByTheGraveeff);
        //first
        AddExecutor(ExecutorType.Activate, CardId.UpstartGoblin);
        AddExecutor(ExecutorType.Activate, CardId.BlueEyesAlternativeWhiteDragon, BlueEyesAlternativeWhiteDragoneff);
        AddExecutor(ExecutorType.Activate, CardId.CreatureSwap, CreatureSwapeff);
        AddExecutor(ExecutorType.Activate, CardId.TheMelodyOfAwakeningDragon, TheMelodyOfAwakeningDragoneff);
        //summon
        AddExecutor(ExecutorType.Summon, CardId.ManguOfTheTenTousandHands);
        AddExecutor(ExecutorType.Activate, CardId.ManguOfTheTenTousandHands, TenTousandHandseff);
        AddExecutor(ExecutorType.Activate, DeviritualCheck);
        //ritual summon
        AddExecutor(ExecutorType.Activate, CardId.AdvancedRitualArt);
        AddExecutor(ExecutorType.Activate, CardId.ChaosForm, ChaosFormeff);
        //sp summon
        AddExecutor(ExecutorType.SpSummon, CardId.MissusRadiant, MissusRadiantsp);
        AddExecutor(ExecutorType.Activate, CardId.MissusRadiant, MissusRadianteff);
        AddExecutor(ExecutorType.Activate, CardId.Linkuriboh, Linkuriboheff);
        AddExecutor(ExecutorType.SpSummon, CardId.Linkuriboh, Linkuribohsp);
        AddExecutor(ExecutorType.SpSummon, CardId.LinkSpider);
        AddExecutor(ExecutorType.SpSummon, CardId.BirrelswordDragon, BirrelswordDragonsp);
        AddExecutor(ExecutorType.Activate, CardId.BirrelswordDragon, BirrelswordDragoneff);
        //set
        AddExecutor(ExecutorType.Activate, CardId.TheMelodyOfAwakeningDragon, TheMelodyOfAwakeningDragoneffsecond);
        AddExecutor(ExecutorType.SpellSet, SpellSet);
        AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
        //
        AddExecutor(ExecutorType.Activate, CardId.RecklessGreed, RecklessGreedeff);

        AddExecutor(ExecutorType.Activate, CardId.Scapegoat, Scapegoateff);
    }
}
