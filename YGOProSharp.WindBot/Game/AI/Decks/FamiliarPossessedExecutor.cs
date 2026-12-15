namespace WindBot.Game.AI.Decks;

[Deck("FamiliarPossessed", "AI_FamiliarPossessed")]
public partial class FamiliarPossessedExecutor : DefaultExecutor
{
    public FamiliarPossessedExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        // do first
        AddExecutor(ExecutorType.Activate, CardId.PotofExtravagance, PotofExtravaganceActivate);
        // burn if enemy's LP is below 800
        AddExecutor(ExecutorType.SpSummon, CardId.GagagaCowboy, GagagaCowboySummon);
        AddExecutor(ExecutorType.Activate, CardId.GagagaCowboy);
        //Sticker
        AddExecutor(ExecutorType.Activate, CardId.MacroCosmos, MacroCosmoseff);
        //counter
        AddExecutor(ExecutorType.Activate, CardId.AshBlossomAndJoyousSpring, DefaultAshBlossomAndJoyousSpring);
        AddExecutor(ExecutorType.Activate, CardId.MaxxC, DefaultMaxxC);
        AddExecutor(ExecutorType.Activate, CardId.SolemnWarning, DefaultSolemnWarning);
        AddExecutor(ExecutorType.Activate, CardId.SolemStrike, DefaultSolemnStrike);
        AddExecutor(ExecutorType.Activate, CardId.ImperialOrder, ImperialOrderfirst);
        AddExecutor(ExecutorType.Activate, CardId.ImperialOrder, ImperialOrdereff);
        AddExecutor(ExecutorType.Activate, CardId.SolemnJudgment, DefaultSolemnJudgment);
        AddExecutor(ExecutorType.Activate, CardId.SkillDrain, SkillDrainEffect);
        AddExecutor(ExecutorType.Activate, CardId.Mistake, DefaultUniqueTrap);
        AddExecutor(ExecutorType.Activate, CardId.Awakening);
        AddExecutor(ExecutorType.Activate, CardId.Unpossessed, UnpossessedEffect);
        //first do
        AddExecutor(ExecutorType.Activate, CardId.HarpieFeatherDuster, DefaultHarpiesFeatherDusterFirst);
        AddExecutor(ExecutorType.Activate, CardId.PotOfDesires, PotOfDesireseff);
        //sp
        AddExecutor(ExecutorType.Activate, CardId.Linkuriboh, Linkuriboheff);
        AddExecutor(ExecutorType.SpSummon, CardId.Linkuriboh, Linkuribohsp);
        AddExecutor(ExecutorType.SpSummon, CardId.KnightmareCerberus, Knightmaresp);
        AddExecutor(ExecutorType.SpSummon, CardId.KnightmarePhoenix, Knightmaresp);
        AddExecutor(ExecutorType.SpSummon, CardId.AussaP, AussaPsp);
        AddExecutor(ExecutorType.Activate, CardId.AussaP, AussaPeff);
        AddExecutor(ExecutorType.SpSummon, CardId.EriaP, EriaPsp);
        AddExecutor(ExecutorType.Activate, CardId.EriaP, EriaPeff);
        AddExecutor(ExecutorType.SpSummon, CardId.WynnP, WynnPsp);
        AddExecutor(ExecutorType.Activate, CardId.WynnP, WynnPeff);
        AddExecutor(ExecutorType.SpSummon, CardId.HiitaP, HiitaPsp);
        AddExecutor(ExecutorType.Activate, CardId.HiitaP, HiitaPeff);
        AddExecutor(ExecutorType.SpSummon, CardId.LynaP, LynaPsp);
        AddExecutor(ExecutorType.Activate, CardId.LynaP, LynaPeff);

        AddExecutor(ExecutorType.SpSummon, CardId.Linkuriboh, Linkuribohsp);
        AddExecutor(ExecutorType.SpSummon, CardId.LinkSpider);
        AddExecutor(ExecutorType.SpSummon, CardId.BorreloadDragon, BorreloadDragonsp);
        AddExecutor(ExecutorType.Activate, CardId.BorreloadDragon, BorreloadDragoneff);
        AddExecutor(ExecutorType.SpSummon, CardId.BirrelswordDragon, BirrelswordDragonsp);
        AddExecutor(ExecutorType.Activate, CardId.BirrelswordDragon, BirrelswordDragoneff);
        // normal summon
        AddExecutor(ExecutorType.Summon, CardId.InspectBoarder, InspectBoardersummon);
        AddExecutor(ExecutorType.Summon, CardId.GrenMajuDaEizo, GrenMajuDaEizosummon);
        AddExecutor(ExecutorType.SpSummon, CardId.BorreloadDragon, BorreloadDragonspsecond);

        AddExecutor(ExecutorType.Summon, CardId.Aussa, FamiliarPossessedsummon);
        AddExecutor(ExecutorType.Summon, CardId.Eria, FamiliarPossessedsummon);
        AddExecutor(ExecutorType.Summon, CardId.Wynn, FamiliarPossessedsummon);
        AddExecutor(ExecutorType.Summon, CardId.Hiita, FamiliarPossessedsummon);
        AddExecutor(ExecutorType.Summon, CardId.Lyna, FamiliarPossessedsummon);

        AddExecutor(ExecutorType.Activate, CardId.MetalSnake, MetalSnakesp);
        AddExecutor(ExecutorType.Activate, CardId.MetalSnake, MetalSnakeeff);
        //spell
        AddExecutor(ExecutorType.Activate, CardId.Crackdown, Crackdowneff);
        AddExecutor(ExecutorType.Activate, CardId.Scapegoat, DefaultScapegoat);
        AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
        //set
        AddExecutor(ExecutorType.SpellSet, SpellSet);
    }
}
