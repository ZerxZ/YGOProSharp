namespace WindBot.Game.AI.Decks;

[Deck("Maliss", "AI_Maliss")]
public partial class MalissExecutor : DefaultExecutor
{
    public MalissExecutor(GameAI ai, Duel duel) : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        // Must Set First
        AddExecutor(ExecutorType.SpellSet, CardId.MalissC_GWC06, SpellSetCheck);
        AddExecutor(ExecutorType.SpellSet, CardId.MalissC_MTP07, SpellSetCheck);

        AddExecutor(ExecutorType.Activate, CardId.AccesscodeTalker, Accesscode_OnSummon_AtkUp);
        AddExecutor(ExecutorType.Activate, CardId.AccesscodeTalker, Accesscode_Destroy_Ignition);

        // ===== Generic counters =====
        AddExecutor(ExecutorType.Activate, _CardId.MaxxC, MaxxCActivate);
        AddExecutor(ExecutorType.Activate, _CardId.AshBlossom, AshBlossomActivate);
        AddExecutor(ExecutorType.Activate, _CardId.CalledByTheGrave, CalledbytheGraveActivate);
        AddExecutor(ExecutorType.Activate, _CardId.CrossoutDesignator, CrossoutDesignatorActivate);
        AddExecutor(ExecutorType.Activate, _CardId.InfiniteImpermanence, InfiniteImpermanenceActivate);
        AddExecutor(ExecutorType.Activate, CardId.Apollousa, DontSelfNG);
        AddExecutor(ExecutorType.Activate, CardId.DominusImpulse, DontSelfNG);
        AddExecutor(ExecutorType.Activate, CardId.AlliedCodeTalkerIgnister, Allied_NegateBanish);
        AddExecutor(ExecutorType.Activate, CardId.FirewallDragon, FirewallBounce_OnOppSummon);
        AddExecutor(ExecutorType.Activate, CardId.MalissC_MTP07, MTP07_OppTurn_RemoveEnemyOnly);
        AddExecutor(ExecutorType.Activate, CardId.MalissQ_HeartsCrypter, HC_Quick_ReturnBanished_AndBanishField);
        AddExecutor(ExecutorType.Activate, CardId.MalissC_GWC06, GWC06_OppTurn_ReviveWB_HC);
        AddExecutor(ExecutorType.Activate, CardId.SP_LITTLE_KNIGHT, ActLittleKnight);

        AddExecutor(ExecutorType.Activate, CardId.MalissQ_RedRansom, RR_SS_FromBanished);
        AddExecutor(ExecutorType.Activate, CardId.MalissQ_HeartsCrypter, HC_OnBanished_SpecialSummon);
        AddExecutor(ExecutorType.Activate, CardId.MalissInTheMirror, Mirror_Banish);

        // Plan#1
        // --- Start with Dormouse ---
        AddExecutor(ExecutorType.Summon, CardId.MalissP_Dormouse, Step1_Dormouse_NormalSummon);
        AddExecutor(ExecutorType.Summon, CardId.MalissP_WhiteRabbit, Step1_WhiteRabbit_NormalSummon);
        AddExecutor(ExecutorType.Summon, CardId.MalissP_ChessyCat, TwoCC_NormalSummon);
        AddExecutor(ExecutorType.Summon, CardId.MalissP_ChessyCat, Emergency_NormalCat);
        AddExecutor(ExecutorType.Summon, CardId.MalissP_MarchHare, NSMH);
        //AddExecutor(ExecutorType.Summon, CardId.BackupIgnister, NSBackup_L);
        AddExecutor(ExecutorType.Summon, CardId.BackupIgnister, NSBackup);
        AddExecutor(ExecutorType.Activate, CardId.MalissP_Dormouse, Dormouse_SS_FromBanished);
        AddExecutor(ExecutorType.Activate, CardId.MalissP_Dormouse, Dormouse_ForMH);
        AddExecutor(ExecutorType.Activate, CardId.MalissP_Dormouse, Dormouse_Banish_Anytime);
        AddExecutor(ExecutorType.Activate, CardId.MalissP_WhiteRabbit, Step1_WhiteRabbit_SS_FromBanished);
        AddExecutor(ExecutorType.Activate, CardId.MalissP_WhiteRabbit, Step1_WhiteRabbit_SetTrapOnSummon);
        AddExecutor(ExecutorType.Activate, CardId.MalissP_MarchHare, Step1_MH_FromHand);
        AddExecutor(ExecutorType.Activate, CardId.MalissP_MarchHare, returnFromBanish);
        AddExecutor(ExecutorType.SpSummon, CardId.Linguriboh, LinguribohMHLine);
        AddExecutor(ExecutorType.SpSummon, CardId.LinkDecoder, Step1_SSLinkDecoder);
        AddExecutor(ExecutorType.SpSummon, CardId.MalissQ_RedRansom, Step2N_LinkSummon_RedRansom);
        AddExecutor(ExecutorType.SpSummon, CardId.MalissQ_RedRansom, Step2_LinkSummon_RedRansom);
        AddExecutor(ExecutorType.Activate, CardId.MalissQ_RedRansom, Step2_RedRansom_Search);
        AddExecutor(ExecutorType.Activate, CardId.MalissP_ChessyCat, AnyDraw);
        AddExecutor(ExecutorType.SpSummon, CardId.Apollousa, Link_Apo);
        AddExecutor(ExecutorType.SpSummon, CardId.CyberseWicckid, Step2N_RRtoWicckid);
        AddExecutor(ExecutorType.SpSummon, CardId.LinkDecoder, Step_SummonLinkDecoderToWicckid);
        AddExecutor(ExecutorType.Activate, CardId.CyberseWicckid, Wicckid_SearchTuner);
        AddExecutor(ExecutorType.SpSummon, CardId.SplashMage, Step_SplashToWB);
        AddExecutor(ExecutorType.Activate, CardId.SplashMage, Step2N_SplashMage_ReviveP);
        AddExecutor(ExecutorType.Activate, CardId.BackupIgnister, Flow3_BackupIgnister_AfterMakeIt3);
        AddExecutor(ExecutorType.Activate, CardId.BackupIgnister, OneBody_Backup_SearchWizard);
        AddExecutor(ExecutorType.SpSummon, CardId.MalissQ_WhiteBinder, Step2N_LinkSummon_WB);
        AddExecutor(ExecutorType.Activate, CardId.MalissQ_WhiteBinder, WB_OnSummon_BanishGY);
        AddExecutor(ExecutorType.Activate, CardId.MalissC_GWC06, GWC06_MyTurn_Extend);
        AddExecutor(ExecutorType.Activate, CardId.MalissQ_WhiteBinder, WB_SetMalissTrap);

        // === STEP2: 2 bodies -> Splash Mage -> revive P -> Red Ransom -> search ===
        AddExecutor(ExecutorType.Activate, CardId.WizardIgnister, Step2_Fallback_Wizard_AfterSplashNegated);
        AddExecutor(ExecutorType.Activate, CardId.BackupIgnister, Step2_Fallback_Backup_AfterSplashNegated);

        AddExecutor(ExecutorType.Activate, CardId.WizardIgnister, Flow3_WizardIgnister_AfterMakeIt3);
        AddExecutor(ExecutorType.Activate, CardId.MalissQ_WhiteBinder, WB_OnBanished_SelfSS);
        AddExecutor(ExecutorType.Activate, CardId.MalissP_MarchHare, ssFromHandMH);
        AddExecutor(ExecutorType.SpSummon, CardId.MalissQ_HeartsCrypter, Step_LinkSummon_HeartsCrypter);
        AddExecutor(ExecutorType.SpSummon, CardId.AlliedCodeTalkerIgnister, Flow3_Link_Allied);
        AddExecutor(ExecutorType.Activate, CardId.AlliedCodeTalkerIgnister, Allied_OnSummonTrigger);

        // Plan#2 White Rabbit ---
        AddExecutor(ExecutorType.Activate, CardId.MalissC_MTP07, MTP07_ForMH);
        AddExecutor(ExecutorType.SpSummon, CardId.FirewallDragon, Flow3_Link_Firewall);
        AddExecutor(ExecutorType.SpSummon, CardId.MalissQ_WhiteBinder, Step_WicckidPlusOneToWB);
        AddExecutor(ExecutorType.Activate, CardId.MalissP_ChessyCat, ChessyCat_SS_FromBanished);

        AddExecutor(ExecutorType.SpSummon, CardId.CyberseWicckid, Step_RRtoWicckid);
        AddExecutor(ExecutorType.Activate, CardId.MalissInUnderground, Flow3_UnderGround_Available_SSAnyPawn);
        AddExecutor(ExecutorType.Activate, CardId.LinkDecoder, LinkDecoder_ReviveFromGY);

        // Fallback Lancea
        AddExecutor(ExecutorType.SpSummon, CardId.TranscodeTalker, SummonTranscode);
        AddExecutor(ExecutorType.Activate, CardId.TranscodeTalker, Transcode_ReviveLink3OrLower);

        // Emergency Start
        AddExecutor(ExecutorType.Activate, CardId.TERRAFORMING, Terra_GrabUnderground);
        AddExecutor(ExecutorType.Activate, CardId.GoldSarcophagus, GoldSarc_StartPiece);
        AddExecutor(ExecutorType.Activate, CardId.MalissInUnderground, Underground_ActivateStarter);

        AddExecutor(ExecutorType.SpSummon, CardId.SplashMage, Step_SplashToRR);
        AddExecutor(ExecutorType.Activate, CardId.SplashMage, Step2_SplashMage_ReviveP);

        // Fallback: Try to Start
        AddExecutor(ExecutorType.SpSummon, CardId.LinkSpider);
        AddExecutor(ExecutorType.Summon, _CardId.AshBlossom, Emergency_NS);
        AddExecutor(ExecutorType.Summon, _CardId.MaxxC, Emergency_NS);
        AddExecutor(ExecutorType.SpSummon, CardId.Linguriboh, OneBody_Link1_Linguriboh);
        AddExecutor(ExecutorType.SpSummon, CardId.SALAMANGREAT_ALMIRAJ, OneBody_Link1_Almiraj);
        AddExecutor(ExecutorType.Activate, CardId.BackupIgnister, OneBody_Backup_SS);
        AddExecutor(ExecutorType.Activate, CardId.BackupIgnister, OneBody_Backup_SearchWizard);
        AddExecutor(ExecutorType.Activate, CardId.WizardIgnister, OneBody_Wizard_SS);

        //Finisher
        AddExecutor(ExecutorType.SpSummon, CardId.AccesscodeTalker, Flow3_Link_Accesscode);

        // Turn3 or More
        AddExecutor(ExecutorType.SpSummon, CardId.Linguriboh, T3Allow);
        AddExecutor(ExecutorType.SpSummon, CardId.SALAMANGREAT_ALMIRAJ, T3Allow);
        AddExecutor(ExecutorType.SpSummon, CardId.TranscodeTalker, EmerTranscode);
        AddExecutor(ExecutorType.SpSummon, CardId.AlliedCodeTalkerIgnister, Emer_Allied);
        AddExecutor(ExecutorType.SpSummon, CardId.AlliedCodeTalkerIgnister, Emer_Allied2);

        // >>> Fallback: S:P Little Knight
        AddExecutor(ExecutorType.SpSummon, CardId.SP_LITTLE_KNIGHT, SummonLittleKnightFast);
        AddExecutor(ExecutorType.SpSummon, CardId.SP_LITTLE_KNIGHT, SPEmer);

        AddExecutor(ExecutorType.SpellSet, SpellSetCheck);
        AddExecutor(ExecutorType.Repos, MonsterRepos);

    }
}
