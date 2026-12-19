namespace WindBot.Game.AI.Decks;

[Deck("Exosister", "AI_Exosister")]
internal partial class ExosisterExecutor : DefaultExecutor
{
    public ExosisterExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        // trigger
        AddExecutor(ExecutorType.Activate, CardId.ExosistersMagnifica, ExosistersMagnificaActivateTrigger);

        // quick effect
        AddExecutor(ExecutorType.Activate, CardId.ExosisterMikailis, ExosisterMikailisActivate);
        AddExecutor(ExecutorType.Activate, CardId.ExosistersMagnifica, ExosistersMagnificaActivateBanish);
        AddExecutor(ExecutorType.Activate, CardId.ExosisterReturnia, ExosisterReturniaActivate);
        AddExecutor(ExecutorType.Activate, CardId.ExosisterVadis, ExosisterVadisActivate);
        AddExecutor(ExecutorType.Activate, _CardId.InfiniteImpermanence, InfiniteImpermanenceActivate);
        AddExecutor(ExecutorType.Activate, CardId.StellarknightConstellarDiamond);
        AddExecutor(ExecutorType.Activate, _CardId.AshBlossom, AshBlossomActivate);
        AddExecutor(ExecutorType.Activate, _CardId.CalledByTheGrave, CalledbytheGraveActivate);
        AddExecutor(ExecutorType.Activate, DefaultExosisterTransform);
        AddExecutor(ExecutorType.Activate, CardId.ExosisterArment, ExosisterArmentActivate);

        // free chain
        AddExecutor(ExecutorType.Activate, _CardId.MaxxC, MaxxCActivate);

        // search
        AddExecutor(ExecutorType.Activate, CardId.PotofExtravagance, PotofExtravaganceActivate);

        // field effect
        AddExecutor(ExecutorType.Activate, CardId.Aratama);
        AddExecutor(ExecutorType.Activate, CardId.DonnerDaggerFurHire, DonnerDaggerFurHireActivate);
        AddExecutor(ExecutorType.Activate, CardId.ExosisterKaspitell, ExosisterKaspitellActivate);
        AddExecutor(ExecutorType.Activate, CardId.ExosisterGibrine, ExosisterGibrineActivate);
        AddExecutor(ExecutorType.Activate, CardId.ExosisterAsophiel, ExosisterAsophielActivate);

        AddExecutor(ExecutorType.Activate, CardId.ExosisterSophia, ExosisterSophiaActivate);
        AddExecutor(ExecutorType.Activate, CardId.ExosisterIrene, ExosisterIreneActivate);
        AddExecutor(ExecutorType.Activate, CardId.ExosisterStella, ExosisterStellaActivate);

        // addition monster summmon
        AddExecutor(ExecutorType.Activate, CardId.ExosisterElis, ExosisterElisActivate);
        AddExecutor(ExecutorType.Activate, CardId.Sakitama, SakitamaActivate);
        AddExecutor(ExecutorType.Activate, CardId.ExosisterPax, ExosisterPaxActivate);
        AddExecutor(ExecutorType.Activate, CardId.ExosisterStella, ExosisterStellaSecondActivate);

        // xyz summon
        AddExecutor(ExecutorType.SpSummon, CardId.StellarknightConstellarDiamond);
        AddExecutor(ExecutorType.SpSummon, CardId.DonnerDaggerFurHire, DonnerDaggerFurHireSpSummonCheck);
        AddExecutor(ExecutorType.SpSummon, CardId.ExosisterMikailis, ExosisterMikailisAdvancedSpSummonCheck);
        AddExecutor(ExecutorType.SpSummon, CardId.ExosisterKaspitell, ExosisterKaspitellAdvancedSpSummonCheck);

        AddExecutor(ExecutorType.SpSummon, CardId.ExosisterKaspitell, ExosisterKaspitellSpSummonCheck);
        AddExecutor(ExecutorType.SpSummon, CardId.ExosisterMikailis, ExosisterMikailisSpSummonCheck);
        AddExecutor(ExecutorType.SpSummon, CardId.TellarknightConstellarCaduceus, TellarknightConstellarCaduceusSpSummonCheck);

        AddExecutor(ExecutorType.SpSummon, CardId.ExosistersMagnifica, ExosistersMagnificaSpSummonCheck);

        AddExecutor(ExecutorType.SpSummon, _CardId.EvilswarmExcitonKnight, DefaultEvilswarmExcitonKnightSummon);
        AddExecutor(ExecutorType.Activate, _CardId.EvilswarmExcitonKnight, DefaultEvilswarmExcitonKnightEffect);

        // normal summon for xyz(avoiding MaxxC)
        AddExecutor(ExecutorType.Summon, CardId.ExosisterStella, ExosisterAvoidMaxxCSummonCheck);
        AddExecutor(ExecutorType.Summon, CardId.ExosisterSophia, ExosisterAvoidMaxxCSummonCheck);
        AddExecutor(ExecutorType.Summon, CardId.ExosisterIrene, ExosisterAvoidMaxxCSummonCheck);
        AddExecutor(ExecutorType.Summon, CardId.ExosisterElis, ExosisterAvoidMaxxCSummonCheck);

        // activate martha
        AddExecutor(ExecutorType.Activate, CardId.ExosisterMartha, ExosisterMarthaActivate);

        // normal summon for xyz
        AddExecutor(ExecutorType.Summon, CardId.ExosisterStella, ExosisterStellaSummonCheck);
        AddExecutor(ExecutorType.Summon, CardId.Aratama, AratamaSummonCheck);
        AddExecutor(ExecutorType.Summon, ExosisterForElisSummonCheck);
        AddExecutor(ExecutorType.Summon, ForSakitamaSummonCheck);
        AddExecutor(ExecutorType.Summon, CardId.ExosisterIrene, ExosisterIreneSummonCheck);
        AddExecutor(ExecutorType.Summon, Level4SummonCheck);
        AddExecutor(ExecutorType.Summon, ExosisterForArmentSummonCheck);
        AddExecutor(ExecutorType.Summon, ForDonnerSummonCheck);

        AddExecutor(ExecutorType.Activate, CardId.ExosisterPax, ExosisterPaxActivateForEndSearch);

        // other
        AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
        AddExecutor(ExecutorType.SpellSet, SpellSetCheck);
    }
}
