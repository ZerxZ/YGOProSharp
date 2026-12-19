namespace WindBot.Game.AI.Decks;

[Deck("Altergeist", "AI_Altergeist")]
public partial class AltergeistExecutor : DefaultExecutor
{
    public AltergeistExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        // negate
        AddExecutor(ExecutorType.Activate, _CardId.ChickenGame, ChickenGame);
        AddExecutor(ExecutorType.Repos, EvenlyMatched_Repos);
        AddExecutor(ExecutorType.GoToBattlePhase, EvenlyMatchedToBattle);

        AddExecutor(ExecutorType.Activate, CardId.MaxxC, G_activate);
        AddExecutor(ExecutorType.Activate, CardId.Anti_Spell, Anti_Spell_activate);
        AddExecutor(ExecutorType.Activate, CardId.PotofIndulgence, PotofIndulgence_activate);

        AddExecutor(ExecutorType.Activate, field_activate);
        AddExecutor(ExecutorType.Activate, CardId.SecretVillage, SecretVillage_activate);

        AddExecutor(ExecutorType.Activate, CardId.Hexstia, Hexstia_eff);
        AddExecutor(ExecutorType.Activate, CardId.NaturalExterio, NaturalExterio_eff);
        AddExecutor(ExecutorType.Activate, CardId.TripleBurstDragon, TripleBurstDragon_eff);
        AddExecutor(ExecutorType.Activate, CardId.ImperialOrder, ImperialOrder_activate);
        AddExecutor(ExecutorType.Activate, CardId.SolemnStrike, SolemnStrike_activate);
        AddExecutor(ExecutorType.Activate, CardId.SolemnJudgment, SolemnJudgment_activate);
        AddExecutor(ExecutorType.Activate, CardId.Protocol, Protocol_negate_better);
        AddExecutor(ExecutorType.Activate, CardId.Impermanence, Impermanence_activate);
        AddExecutor(ExecutorType.Activate, CardId.Protocol, Protocol_negate);
        AddExecutor(ExecutorType.Activate, CardId.Protocol, Protocol_activate_not_use);
        AddExecutor(ExecutorType.Activate, CardId.AB_JS, Hand_act_eff);
        AddExecutor(ExecutorType.Activate, CardId.GB_HM, Hand_act_eff);
        AddExecutor(ExecutorType.Activate, CardId.GO_SR, Hand_act_eff);

        AddExecutor(ExecutorType.Activate, CardId.GR_WC, GR_WC_activate);
        AddExecutor(ExecutorType.Activate, CardId.WakingtheDragon, WakingtheDragon_eff);

        // clear
        AddExecutor(ExecutorType.Activate, CardId.EvenlyMatched, EvenlyMatched_activate);
        AddExecutor(ExecutorType.Activate, _CardId.HarpiesFeatherDuster, Feather_activate);
        AddExecutor(ExecutorType.Activate, CardId.Storm, Storm_activate);

        AddExecutor(ExecutorType.Activate, CardId.Meluseek, Meluseek_eff);
        AddExecutor(ExecutorType.Activate, CardId.Silquitous, Silquitous_eff);

        AddExecutor(ExecutorType.Activate, CardId.Borrelsword, Borrelsword_eff);

        // spsummon
        AddExecutor(ExecutorType.Activate, CardId.Multifaker, Multifaker_handss);
        AddExecutor(ExecutorType.Activate, CardId.Manifestation, Manifestation_eff);
        AddExecutor(ExecutorType.SpSummon, CardId.Anima, Anima_ss);
        AddExecutor(ExecutorType.Activate, CardId.Anima);
        AddExecutor(ExecutorType.Activate, CardId.Needlefiber, Needlefiber_eff);

        // effect
        AddExecutor(ExecutorType.Activate, CardId.Spoofing, Spoofing_eff);
        AddExecutor(ExecutorType.Activate, CardId.Kunquery, Kunquery_eff);
        AddExecutor(ExecutorType.Activate, CardId.Multifaker, Multifaker_deckss);

        // summon
        AddExecutor(ExecutorType.SpSummon, CardId.Hexstia, Hexstia_ss);
        AddExecutor(ExecutorType.SpSummon, CardId.Linkuriboh, Linkuriboh_ss);
        AddExecutor(ExecutorType.Activate, CardId.Linkuriboh, Linkuriboh_eff);
        AddExecutor(ExecutorType.Activate, CardId.Marionetter, Marionetter_eff);
        AddExecutor(ExecutorType.Activate, CardId.OneForOne, OneForOne_activate);
        AddExecutor(ExecutorType.Summon, CardId.Meluseek, Meluseek_summon);
        AddExecutor(ExecutorType.Summon, CardId.Marionetter, Marionetter_summon);
        AddExecutor(ExecutorType.Summon, CardId.GR_WC, tuner_summon);
        AddExecutor(ExecutorType.SpSummon, CardId.Needlefiber, Needlefiber_ss);
        AddExecutor(ExecutorType.SpSummon, CardId.Borrelsword, Borrelsword_ss);
        AddExecutor(ExecutorType.SpSummon, CardId.TripleBurstDragon, TripleBurstDragon_ss);

        // normal
        AddExecutor(ExecutorType.Activate, CardId.PotofDesires, PotofDesires_activate);
        AddExecutor(ExecutorType.Summon, CardId.Silquitous, Silquitous_summon);
        AddExecutor(ExecutorType.Summon, CardId.Multifaker, Multifaker_summon);
        AddExecutor(ExecutorType.Repos, MonsterRepos);
        AddExecutor(ExecutorType.Summon, MonsterSummon);
        AddExecutor(ExecutorType.MonsterSet, MonsterSet);
        AddExecutor(ExecutorType.SpellSet, SpellSet);
    }
}
