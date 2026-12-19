namespace WindBot.Game.AI.Decks;

[Deck("MalissOCG", "AI_MalissOCG")]
public partial class MalissOCGExecutor : DefaultExecutor
{
    public MalissOCGExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        AddExecutor(ExecutorType.Repos, MonsterRepos);
        AddExecutor(ExecutorType.GoToBattlePhase, GoToBattlePhase);
        AddExecutor(ExecutorType.Activate, CardId.Dimension_Shifter, Effect_Enemy_Turn);
        AddExecutor(ExecutorType.Activate, CardId.Mulcharmy_Fuwalos, Effect_Enemy_Turn);
        AddExecutor(ExecutorType.Activate, CardId.MaxxG, Effect_Enemy_Turn);
        AddExecutor(ExecutorType.Activate, CardId.Infinite_Impermanence, Effect_Infinite_Impermanence);
        AddExecutor(ExecutorType.Activate, CardId.AshBlossom, DefaultAshBlossomAndJoyousSpring);
        AddExecutor(ExecutorType.Activate, CardId.Dominus_Impulse, Effect_Enemy_Chain);
        AddExecutor(ExecutorType.Activate, CardId.CalledbytheGrave, DefaultCalledByTheGrave);
        AddExecutor(ExecutorType.Activate, CardId.Maliss_White_Rabbit, Effect_White_Rabbit);
        AddExecutor(ExecutorType.Activate, CardId.Haggard_Lizardose, Effect_Haggard_Lizardose);
        AddExecutor(ExecutorType.Activate, CardId.Splash_Mage);
        AddExecutor(ExecutorType.Activate, CardId.Cyberse_Wicckid);
        AddExecutor(ExecutorType.Activate, CardId.Cyberse_Desavewurm);
        AddExecutor(ExecutorType.Activate, CardId.Transcode_Talker);
        AddExecutor(ExecutorType.Activate, CardId.Mereologic_Aggregator, Effect_Mereologic_Aggregator);
        AddExecutor(ExecutorType.Activate, CardId.Firewall_Darkfluid_Neo, Effect_Firewall_Darkfluid_Neo);
        AddExecutor(ExecutorType.Activate, CardId.Allied_Code_Talker_Ignister, Effect_Allied_Code_Talker_Ignister);
        AddExecutor(ExecutorType.Activate, CardId.Maliss_White_Binder, Effect_Maliss_Link);
        AddExecutor(ExecutorType.Activate, CardId.Maliss_Red_Ransom, Effect_Maliss_Link);
        AddExecutor(ExecutorType.Activate, CardId.Maliss_Hearts_Crypter, Effect_Maliss_Hearts_Crypter);
        AddExecutor(ExecutorType.Activate, CardId.Link_Decoder);

        AddExecutor(ExecutorType.Summon, CardId.Maliss_Dormouse, Summon_Maliss_Dormouse);
        AddExecutor(ExecutorType.Summon, CardId.Maliss_White_Rabbit, Summon_Maliss_White_Rabbit);
        AddExecutor(ExecutorType.Summon, CardId.Maliss_Chessy_Cat, Summon_Maliss_Chessy_Cat);
        AddExecutor(ExecutorType.Summon, CardId.Backup_Ignister, Summon_Backup_Ignister);

        AddExecutor(ExecutorType.Activate, CardId.Maliss_Dormouse, Effect_Maliss_Dormouse);

        AddExecutor(ExecutorType.SpSummon, CardId.Maliss_Red_Ransom, SP_Maliss_Red_Ransom);
        AddExecutor(ExecutorType.SpellSet, SpellSet_Maliss);
        AddExecutor(ExecutorType.Activate, CardId.Maliss_Chessy_Cat, Effect_Maliss_Chessy_Cat);

        AddExecutor(ExecutorType.SpSummon, CardId.Splash_Mage, SP_Splash_Mage);
        AddExecutor(ExecutorType.SpSummon, CardId.Haggard_Lizardose, SP_Haggard_Lizardose);
        AddExecutor(ExecutorType.SpSummon, CardId.Link_Decoder, SP_Link_Decoder);

        AddExecutor(ExecutorType.SpSummon, CardId.Cyberse_Wicckid, SP_Cyberse_Wicckid);

        AddExecutor(ExecutorType.Activate, CardId.Maliss_in_Underground, Effect_Remove);
        AddExecutor(ExecutorType.Activate, CardId.Gold_Sarcophagus, Effect_Remove);

        AddExecutor(ExecutorType.Activate, CardId.Maliss_TB_11, Effect_Maliss_TB_11);
        AddExecutor(ExecutorType.Activate, CardId.Maliss_MTP_07, Effect_Maliss_MTP_07);

        AddExecutor(ExecutorType.Activate, CardId.Maliss_March_Hare, Effect_Maliss_March_Hare);
        AddExecutor(ExecutorType.Activate, CardId.Backup_Ignister);
        AddExecutor(ExecutorType.Activate, CardId.Wizard_Ignister, Effect_Wizard_Ignister);

        AddExecutor(ExecutorType.Activate, CardId.Maliss_in_the_Mirror, Effect_Maliss_in_the_Mirror);

        AddExecutor(ExecutorType.SpSummon, CardId.Maliss_Hearts_Crypter, SP_Maliss_Hearts_Crypter);
        AddExecutor(ExecutorType.SpSummon, CardId.Maliss_White_Binder, SP_Maliss_White_Binder);
        AddExecutor(ExecutorType.Activate, CardId.Maliss_GWC_06, Effect_Maliss_GWC_06);
        AddExecutor(ExecutorType.SpSummon, CardId.Firewall_Darkfluid_Neo, SP_Firewall_Darkfluid_Neo);
        AddExecutor(ExecutorType.SpSummon, CardId.Allied_Code_Talker_Ignister, SP_Allied_Code_Talker_Ignister);
        AddExecutor(ExecutorType.SpellSet, CardId.Maliss_in_the_Mirror);
        AddExecutor(ExecutorType.SpSummon, CardId.Transcode_Talker, SP_Transcode_Talker);
        AddExecutor(ExecutorType.SpellSet, SpellSet);
    }
}
