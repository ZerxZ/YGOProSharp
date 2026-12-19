namespace WindBot.Game.AI.Decks;

[Deck("GrenMajuThunderBoarder", "AI_GrenMajuThunderBoarder")]
public partial class GrenMajuThunderBoarderExecutor : DefaultExecutor
{
    public GrenMajuThunderBoarderExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        AddExecutor(ExecutorType.GoToBattlePhase, GoToBattlePhase);
        AddExecutor(ExecutorType.Activate, CardId.EvenlyMatched, EvenlyMatchedeff);
        //Sticker
        AddExecutor(ExecutorType.Activate, CardId.MacroCosmos, MacroCosmoseff);
        AddExecutor(ExecutorType.Activate, CardId.AntiSpellFragrance, AntiSpellFragranceeff);
        //counter
        AddExecutor(ExecutorType.Activate, CardId.AshBlossomAndJoyousSpring, DefaultAshBlossomAndJoyousSpring);
        AddExecutor(ExecutorType.Activate, CardId.MaxxC, DefaultMaxxC);
        AddExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence, DefaultInfiniteImpermanence);
        AddExecutor(ExecutorType.Activate, CardId.SolemnWarning, DefaultSolemnWarning);
        AddExecutor(ExecutorType.Activate, CardId.SolemStrike, DefaultSolemnStrike);
        AddExecutor(ExecutorType.Activate, CardId.ImperialOrder, ImperialOrderfirst);
        AddExecutor(ExecutorType.Activate, CardId.HeavyStormDuster, HeavyStormDustereff);
        AddExecutor(ExecutorType.Activate, CardId.UnendingNightmare, UnendingNightmareeff);
        AddExecutor(ExecutorType.Activate, CardId.DarkBribe, DarkBribeeff);
        AddExecutor(ExecutorType.Activate, CardId.ImperialOrder, ImperialOrdereff);
        AddExecutor(ExecutorType.Activate, CardId.ThunderKingRaiOh, ThunderKingRaiOheff);
        AddExecutor(ExecutorType.Activate, CardId.SolemnJudgment, DefaultSolemnJudgment);
        AddExecutor(ExecutorType.Activate, CardId.DrowningMirrorForce, DrowningMirrorForceeff);
        //first do
        AddExecutor(ExecutorType.Activate, CardId.UpstartGoblin, UpstartGoblineff);
        AddExecutor(ExecutorType.Activate, CardId.HarpieFeatherDuster, DefaultHarpiesFeatherDusterFirst);
        AddExecutor(ExecutorType.Activate, CardId.PotOfDuality, PotOfDualityeff);
        AddExecutor(ExecutorType.Activate, CardId.PotOfDesires, PotOfDesireseff);
        AddExecutor(ExecutorType.Activate, CardId.CardOfDemise, CardOfDemiseeff);
        //sp
        AddExecutor(ExecutorType.Activate, CardId.Linkuriboh, Linkuriboheff);
        AddExecutor(ExecutorType.SpSummon, CardId.Linkuriboh, Linkuribohsp);
        AddExecutor(ExecutorType.SpSummon, CardId.KnightmareCerberus, Knightmaresp);
        AddExecutor(ExecutorType.SpSummon, CardId.KnightmarePhoenix, Knightmaresp);
        AddExecutor(ExecutorType.SpSummon, CardId.MissusRadiant, MissusRadiantsp);
        AddExecutor(ExecutorType.Activate, CardId.MissusRadiant, MissusRadianteff);

        AddExecutor(ExecutorType.SpSummon, CardId.Linkuriboh, Linkuribohsp);
        AddExecutor(ExecutorType.SpSummon, CardId.LinkSpider);
        AddExecutor(ExecutorType.SpSummon, CardId.BorreloadDragon, BorreloadDragonsp);
        AddExecutor(ExecutorType.Activate, CardId.BorreloadDragon, BorreloadDragoneff);
        AddExecutor(ExecutorType.Activate, CardId.EaterOfMillions, EaterOfMillionseff);
        AddExecutor(ExecutorType.Activate, CardId.WakingTheDragon, WakingTheDragoneff);
        // normal summon
        AddExecutor(ExecutorType.Summon, CardId.InspectBoarder, InspectBoardersummon);
        AddExecutor(ExecutorType.Summon, CardId.GrenMajuDaEizo, GrenMajuDaEizosummon);
        AddExecutor(ExecutorType.Summon, CardId.ThunderKingRaiOh, ThunderKingRaiOhsummon);
        AddExecutor(ExecutorType.SpSummon, CardId.BorreloadDragon, BorreloadDragonspsecond);
        AddExecutor(ExecutorType.SpSummon, CardId.EaterOfMillions, EaterOfMillionssp);

        AddExecutor(ExecutorType.Activate, CardId.MetalSnake, MetalSnakesp);
        AddExecutor(ExecutorType.Activate, CardId.MetalSnake, MetalSnakeeff);
        //spell
        AddExecutor(ExecutorType.Activate, CardId.Crackdown, Crackdowneff);
        AddExecutor(ExecutorType.Activate, CardId.MoonMirrorShield, MoonMirrorShieldeff);
        AddExecutor(ExecutorType.Activate, CardId.Scapegoat, DefaultScapegoat);
        AddExecutor(ExecutorType.Activate, CardId.PhatomKnightsSword, PhatomKnightsSwordeff);
        AddExecutor(ExecutorType.Repos, MonsterRepos);
        //set
        AddExecutor(ExecutorType.SpellSet, SpellSet);
    }
}
