namespace WindBot.Game.AI.Decks;

[Deck("Phantasm", "AI_Phantasm")]
public partial class PhantasmExecutor : DefaultExecutor
{
    public PhantasmExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        //counter
        AddExecutor(ExecutorType.GoToBattlePhase, GoToBattlePhase);
        AddExecutor(ExecutorType.Activate, CardId.StarlightRoad, PreventFeatherDustereff);
        AddExecutor(ExecutorType.Activate, CardId.TheHugeRevolutionIsOver, PreventFeatherDustereff);
        AddExecutor(ExecutorType.Activate, _CardId.GhostBelle, DefaultGhostBelleAndHauntedMansion);
        AddExecutor(ExecutorType.Activate, _CardId.CalledByTheGrave, DefaultCalledByTheGrave);
        AddExecutor(ExecutorType.Activate, _CardId.EffectVeiler, DefaultEffectVeiler);
        AddExecutor(ExecutorType.Activate, _CardId.InfiniteImpermanence, DefaultInfiniteImpermanence);
        AddExecutor(ExecutorType.Activate, _CardId.AshBlossom, DefaultAshBlossomAndJoyousSpring);
        AddExecutor(ExecutorType.Activate, _CardId.GhostOgreAndSnowRabbit, DefaultGhostOgreAndSnowRabbit);

        //trap activate
        AddExecutor(ExecutorType.Activate, CardId.SeaStealthAttack, SeaStealthAttackeff);
        AddExecutor(ExecutorType.Activate, CardId.PhantasmSprialBattle, PhantasmSprialBattleeff);
        AddExecutor(ExecutorType.Activate, CardId.PhantasmSpiralPower, PhantasmSpiralPowereff);
        AddExecutor(ExecutorType.Activate, CardId.DrowningMirrorForce, DrowningMirrorForceeff);
        AddExecutor(ExecutorType.Activate, CardId.GozenMatch, GozenMatcheff);
        AddExecutor(ExecutorType.Activate, CardId.SkillDrain, SkillDraineff);
        AddExecutor(ExecutorType.Activate, CardId.Metaverse, Metaverseeff);
        //sp
        AddExecutor(ExecutorType.SpSummon, CardId.BorrelswordDragon, BorrelswordDragonsp);
        AddExecutor(ExecutorType.Activate, CardId.BorrelswordDragon, BorrelswordDragoneff);
        AddExecutor(ExecutorType.SpSummon, CardId.MissusRadiant, MissusRadiantsp);
        AddExecutor(ExecutorType.Activate, CardId.MissusRadiant, MissusRadianteff);
        AddExecutor(ExecutorType.Activate, CardId.Linkuriboh, Linkuriboheff);
        AddExecutor(ExecutorType.SpSummon, CardId.Linkuriboh, Linkuribohsp);
        //first
        AddExecutor(ExecutorType.Activate, CardId.HarpieFeatherDuster, DefaultHarpiesFeatherDusterFirst);
        AddExecutor(ExecutorType.Activate, CardId.FossilDig, FossilDigeff);
        AddExecutor(ExecutorType.Activate, CardId.Terraforming, Terraformingeff);
        AddExecutor(ExecutorType.Activate, CardId.PotOfDuality, PotOfDualityeff);
        AddExecutor(ExecutorType.Activate, CardId.PotOfDesires, PotOfDesireseff);
        AddExecutor(ExecutorType.Activate, CardId.PacifisThePhantasmCity, PacifisThePhantasmCityeff);
        //summon
        AddExecutor(ExecutorType.Summon, CardId.MegalosmasherX, MegalosmasherXsummon);
        //sp
        AddExecutor(ExecutorType.SpSummon, CardId.EaterOfMillions, EaterOfMillionssp);
        AddExecutor(ExecutorType.Activate, CardId.EaterOfMillions, EaterOfMillionseff);
        //other

        AddExecutor(ExecutorType.Activate, CardId.Scapegoat, DefaultScapegoat);
        AddExecutor(ExecutorType.SpellSet, CardId.SeaStealthAttack, NoSetAlreadyDone);
        AddExecutor(ExecutorType.SpellSet, CardId.StarlightRoad, StarlightRoadset);
        AddExecutor(ExecutorType.SpellSet, CardId.TheHugeRevolutionIsOver, TheHugeRevolutionIsOverset);
        AddExecutor(ExecutorType.SpellSet, CardId.DrowningMirrorForce);
        AddExecutor(ExecutorType.SpellSet, CardId.InfiniteImpermanence, InfiniteImpermanenceset);
        AddExecutor(ExecutorType.SpellSet, CardId.Scapegoat, NoSetAlreadyDone);
        AddExecutor(ExecutorType.SpellSet, CardId.GozenMatch, NoSetAlreadyDone);
        AddExecutor(ExecutorType.SpellSet, CardId.SkillDrain, NoSetAlreadyDone);
        AddExecutor(ExecutorType.SpellSet, CardId.Metaverse);
        AddExecutor(ExecutorType.SpellSet, SpellSeteff);
        AddExecutor(ExecutorType.Activate, CardId.CardOfDemise, CardOfDemiseeff);
        AddExecutor(ExecutorType.Repos, MonsterRepos);
    }
}
