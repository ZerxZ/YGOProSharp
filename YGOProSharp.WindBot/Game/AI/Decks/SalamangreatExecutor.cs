namespace WindBot.Game.AI.Decks;

[Deck("Salamangreat", "AI_Salamangreat")]
internal partial class SalamangreatExecutor : DefaultExecutor
{
    public SalamangreatExecutor(GameAI ai, Duel duel) : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        AddExecutor(ExecutorType.Activate, CardId.HarpieFeatherDuster);
        AddExecutor(ExecutorType.Activate, CardId.MaxxC, G_activate);
        AddExecutor(ExecutorType.Activate, CardId.CalledByTheGrave, Called_activate);
        AddExecutor(ExecutorType.Activate, CardId.AshBlossom, Hand_act_eff);
        AddExecutor(ExecutorType.Activate, CardId.EffectVeiler, DefaultBreakthroughSkill);
        AddExecutor(ExecutorType.Activate, CardId.Impermanence, Impermanence_activate);
        AddExecutor(ExecutorType.Activate, CardId.SalamangreatRoar, SolemnJudgment_activate);
        AddExecutor(ExecutorType.Activate, CardId.SolemnStrike, SolemnStrike_activate);
        AddExecutor(ExecutorType.Activate, CardId.SolemnJudgment, SolemnJudgment_activate);
        AddExecutor(ExecutorType.Activate, CardId.Sanctuary, Sanctuary_activate);

        AddExecutor(ExecutorType.Activate, CardId.Charmer, Charmer_activate);
        AddExecutor(ExecutorType.Activate, CardId.SunlightWolf, Wolf_activate);
        AddExecutor(ExecutorType.Activate, CardId.LadyDebug, Fadydebug_activate);
        AddExecutor(ExecutorType.Activate, CardId.Foxy, Foxy_activate);
        AddExecutor(ExecutorType.Activate, CardId.Falco, Falco_activate);
        AddExecutor(ExecutorType.Activate, CardId.Circle, Circle_activate);
        AddExecutor(ExecutorType.Activate, CardId.Borrelsword, Borrelsword_eff);
        AddExecutor(ExecutorType.Activate, CardId.Gazelle, Gazelle_activate);
        AddExecutor(ExecutorType.Activate, CardId.Spinny, Spinny_activate);
        AddExecutor(ExecutorType.Activate, CardId.MirageStallio, Stallio_activate);
        AddExecutor(ExecutorType.Activate, CardId.Veilynx);

        AddExecutor(ExecutorType.Activate, CardId.JackJaguar, JackJaguar_activate);
        AddExecutor(ExecutorType.Summon, CardId.LadyDebug);
        AddExecutor(ExecutorType.Summon, CardId.Foxy);
        AddExecutor(ExecutorType.Summon, CardId.Spinny);
        AddExecutor(ExecutorType.Summon, CardId.JackJaguar);
        AddExecutor(ExecutorType.Summon, CardId.Gazelle);
        AddExecutor(ExecutorType.Summon, CardId.Fowl);
        AddExecutor(ExecutorType.Activate, CardId.Spinny, Spinny_activate);
        AddExecutor(ExecutorType.Activate, CardId.HeatLeo, DefaultMysticalSpaceTyphoon);

        AddExecutor(ExecutorType.SpSummon, CardId.Borrelsword, Borrelsword_ss);
        AddExecutor(ExecutorType.SpSummon, CardId.Veilynx, Veilynx_summon);
        AddExecutor(ExecutorType.SpSummon, CardId.MirageStallio, Stallio_summon);
        AddExecutor(ExecutorType.Activate, CardId.MirageStallio, Stallio_activate);
        AddExecutor(ExecutorType.SpSummon, CardId.Charmer, Charmer_summon);
        AddExecutor(ExecutorType.SpSummon, CardId.SunlightWolf, SunlightWolf_summon);
        AddExecutor(ExecutorType.SpSummon, CardId.HeatLeo, HeatLeo_summon);

        AddExecutor(ExecutorType.SpSummon, CardId.TornadoDragon);
        AddExecutor(ExecutorType.Activate, CardId.TornadoDragon, DefaultMysticalSpaceTyphoon);

        AddExecutor(ExecutorType.Activate, CardId.SalamangreatRage, Rage_activate);
        AddExecutor(ExecutorType.Activate, CardId.Fowl, Fowl_activate);
        AddExecutor(ExecutorType.Activate, CardId.SunlightWolf, Wolf_activate);
        AddExecutor(ExecutorType.Activate, CardId.Gazelle, Gazelle_activate);
        AddExecutor(ExecutorType.Activate, CardId.FoolishBurial, FoolishBurial_activate);

        AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
        AddExecutor(ExecutorType.SpellSet, SpellSet);
    }
}
