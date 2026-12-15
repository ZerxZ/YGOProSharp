namespace WindBot.Game.AI.Decks;

[Deck("Trickstar", "AI_Trickstar")]
public partial class TrickstarExecutor : DefaultExecutor
{
    public TrickstarExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        // counter
        AddExecutor(ExecutorType.Activate, CardId.MG, G_act);
        AddExecutor(ExecutorType.Activate, CardId.Strike, DefaultSolemnStrike);
        AddExecutor(ExecutorType.Activate, CardId.Warn, DefaultSolemnWarning);
        AddExecutor(ExecutorType.Activate, CardId.Awaken, Awaken_ss);
        AddExecutor(ExecutorType.Activate, CardId.Urara, Hand_act_eff);
        AddExecutor(ExecutorType.Activate, CardId.Ghost, Hand_act_eff);
        AddExecutor(ExecutorType.Activate, CardId.Ring, Ring_act);
        AddExecutor(ExecutorType.Activate, CardId.Abyss, Abyss_eff);
        AddExecutor(ExecutorType.Activate, CardId.Exterio, Exterio_counter);
        AddExecutor(ExecutorType.Activate, CardId.Cardian);
        AddExecutor(ExecutorType.Activate, CardId.GraveCall, GraveCall_eff);

        AddExecutor(ExecutorType.Activate, CardId.DarkHole, DarkHole_eff);

        // spell clean
        AddExecutor(ExecutorType.Activate, field_activate);
        AddExecutor(ExecutorType.Activate, CardId.Stage, Stage_Lock);
        AddExecutor(ExecutorType.Activate, CardId.Feather, Feather_Act);
        AddExecutor(ExecutorType.Activate, CardId.Stage, Stage_act);
        AddExecutor(ExecutorType.Activate, CardId.Galaxy, GalaxyCyclone);
        AddExecutor(ExecutorType.Activate, CardId.TG, TG_eff);

        AddExecutor(ExecutorType.Activate, CardId.Tuner, Tuner_eff);
        AddExecutor(ExecutorType.SpellSet, Five_Rainbow);

        // ex ss
        AddExecutor(ExecutorType.SpSummon, CardId.Borrel, Borrel_ss);
        AddExecutor(ExecutorType.SpSummon, CardId.Missus, Missus_ss);
        AddExecutor(ExecutorType.SpSummon, CardId.Phoneix, Phoneix_ss);
        AddExecutor(ExecutorType.SpSummon, CardId.Snake, Snake_ss);
        AddExecutor(ExecutorType.SpSummon, CardId.Crystal, Crystal_ss);
        AddExecutor(ExecutorType.SpSummon, CardId.SafeDra, Safedragon_ss);
        AddExecutor(ExecutorType.Activate, CardId.SafeDra, DefaultCompulsoryEvacuationDevice);
        AddExecutor(ExecutorType.Activate, CardId.Linkuri, Linkuri_eff);
        AddExecutor(ExecutorType.SpSummon, CardId.Linkuri, Linkuri_ss);
        AddExecutor(ExecutorType.SpSummon, CardId.Unicorn, Unicorn_ss);
        AddExecutor(ExecutorType.SpSummon, CardId.Linkspi);

        // ex_monster act
        AddExecutor(ExecutorType.Activate, CardId.Beelze);
        AddExecutor(ExecutorType.Activate, CardId.Missus, Missus_eff);
        AddExecutor(ExecutorType.Activate, CardId.Crystal, Crystal_eff);
        AddExecutor(ExecutorType.Activate, CardId.Phoneix, Phoneix_eff);
        AddExecutor(ExecutorType.Activate, CardId.Unicorn, Unicorn_eff);
        AddExecutor(ExecutorType.Activate, CardId.Snake, Snake_eff);
        AddExecutor(ExecutorType.Activate, CardId.Borrel, Borrel_eff);

        // normal act
        AddExecutor(ExecutorType.Activate, CardId.Trans);
        AddExecutor(ExecutorType.SpSummon, CardId.BF, BF_pos);
        AddExecutor(ExecutorType.Activate, CardId.BF, BF_pos);
        AddExecutor(ExecutorType.Activate, CardId.Sheep, Sheep_Act);
        AddExecutor(ExecutorType.Activate, CardId.Eater, Eater_eff);
        AddExecutor(ExecutorType.Activate, CardId.LockBird, LockBird_act);

        // ts
        AddExecutor(ExecutorType.Activate, CardId.Pink, Pink_eff);
        AddExecutor(ExecutorType.Activate, CardId.Re, Reincarnation);
        AddExecutor(ExecutorType.Activate, CardId.Red, Red_ss);
        AddExecutor(ExecutorType.Activate, CardId.Yellow, Yellow_eff);
        AddExecutor(ExecutorType.Activate, CardId.White, White_eff);
        AddExecutor(ExecutorType.Activate, CardId.Crown, Crown_eff);
        AddExecutor(ExecutorType.Summon, CardId.Yellow, Yellow_sum);
        AddExecutor(ExecutorType.Summon, CardId.Red, Red_sum);
        AddExecutor(ExecutorType.Summon, CardId.Pink, Pink_sum);

        // normal
        AddExecutor(ExecutorType.SpSummon, CardId.Eater, Eater_ss);
        AddExecutor(ExecutorType.Summon, CardId.Tuner, Tuner_ns);
        AddExecutor(ExecutorType.Summon, CardId.Urara, Tuner_ns);
        AddExecutor(ExecutorType.Summon, CardId.Ghost, Tuner_ns);
        AddExecutor(ExecutorType.Activate, CardId.Pot, Pot_Act);
        AddExecutor(ExecutorType.Repos, MonsterRepos);
        AddExecutor(ExecutorType.SummonOrSet, CardId.Red);
        AddExecutor(ExecutorType.SummonOrSet, CardId.Pink);
        AddExecutor(ExecutorType.SpellSet, SpellSet);
    }
}
