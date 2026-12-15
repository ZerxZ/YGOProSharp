namespace WindBot.Game.AI.Decks;

[Deck("ChainBurn", "AI_ChainBurn")]
public partial class ChainBurnExecutor : DefaultExecutor
{
    public ChainBurnExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        //first add
        AddExecutor(ExecutorType.Activate, CardId.PotOfDesires);
        AddExecutor(ExecutorType.Activate, CardId.PotOfDuality, PotOfDualityeff);
        //normal summon
        AddExecutor(ExecutorType.Summon, CardId.MichionTimelord, MichionTimelordsummon);
        AddExecutor(ExecutorType.Summon, CardId.SandaionTheTimelord, SandaionTheTimelord_summon);
        AddExecutor(ExecutorType.Summon, CardId.Mathematician);
        AddExecutor(ExecutorType.Activate, CardId.Mathematician, Mathematicianeff);
        AddExecutor(ExecutorType.MonsterSet, CardId.DiceJar);
        AddExecutor(ExecutorType.Activate, CardId.DiceJar);
        AddExecutor(ExecutorType.Summon, CardId.CardcarD);
        AddExecutor(ExecutorType.Summon, CardId.AbouluteKingBackJack, AbouluteKingBackJacksummon);
        AddExecutor(ExecutorType.MonsterSet, CardId.AbouluteKingBackJack);

        AddExecutor(ExecutorType.Activate, CardId.MichionTimelord);
        AddExecutor(ExecutorType.Activate, CardId.SandaionTheTimelord, SandaionTheTimelordeff);
        // Set traps
        AddExecutor(ExecutorType.SpellSet, CardId.Waboku);
        AddExecutor(ExecutorType.SpellSet, CardId.ThreateningRoar);
        AddExecutor(ExecutorType.SpellSet, CardId.BlazingMirrorForce);
        AddExecutor(ExecutorType.SpellSet, CardId.OjamaTrio, OjamaTrioset);
        AddExecutor(ExecutorType.SpellSet, BrunSpellSet);
        //afer set
        AddExecutor(ExecutorType.Activate, CardId.CardcarD);
        AddExecutor(ExecutorType.Activate, CardId.CardOfDemise, CardOfDemiseeff);
        //activate trap
        AddExecutor(ExecutorType.Activate, CardId.BalanceOfJudgment, BalanceOfJudgmenteff);
        AddExecutor(ExecutorType.Activate, CardId.AccuulatedFortune);
        //battle
        AddExecutor(ExecutorType.Activate, CardId.BlazingMirrorForce, BlazingMirrorForceeff);
        AddExecutor(ExecutorType.Activate, CardId.MagicCylinder, MagicCylindereff);
        AddExecutor(ExecutorType.Activate, CardId.ThreateningRoar, ThreateningRoareff);
        AddExecutor(ExecutorType.Activate, CardId.Waboku, Wabokueff);
        AddExecutor(ExecutorType.Activate, CardId.BattleFader, BattleFadereff);
        AddExecutor(ExecutorType.Activate, CardId.RingOfDestruction, Ring_act);
        //chain
        AddExecutor(ExecutorType.Activate, CardId.JustDesserts, JustDessertseff);
        AddExecutor(ExecutorType.Activate, CardId.Ceasefire, Ceasefireeff);
        AddExecutor(ExecutorType.Activate, CardId.SecretBlast, SecretBlasteff);
        AddExecutor(ExecutorType.Activate, CardId.SectetBarrel, SectetBarreleff);
        AddExecutor(ExecutorType.Activate, CardId.RecklessGreed, RecklessGreedeff);
        AddExecutor(ExecutorType.Activate, CardId.OjamaTrio, OjamaTrioeff);
        AddExecutor(ExecutorType.Activate, CardId.AbouluteKingBackJack, AbouluteKingBackJackeff);
        AddExecutor(ExecutorType.Activate, CardId.ChainStrike, ChainStrikeeff);
        //sp
        AddExecutor(ExecutorType.SpSummon, CardId.Linkuriboh);
        AddExecutor(ExecutorType.Activate, CardId.Linkuriboh, Linkuriboheff);
        AddExecutor(ExecutorType.Repos, MonsterRepos);
    }
}
