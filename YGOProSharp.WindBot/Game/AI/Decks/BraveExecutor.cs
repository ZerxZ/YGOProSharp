namespace WindBot.Game.AI.Decks;

[Deck("Brave", "AI_Brave")]
internal partial class BraveExecutor : DefaultExecutor
{
    public BraveExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        AddExecutor(ExecutorType.Activate, CardId.WanderingGryphonRider, WanderingGryphonRiderCounter);
        AddExecutor(ExecutorType.Activate, CardId.AshBlossomJoyousSpring, DefaultAshBlossomAndJoyousSpring);
        AddExecutor(ExecutorType.Activate, CardId.CalledByTheGrave, DefaultCalledByTheGrave);
        AddExecutor(ExecutorType.Activate, CardId.CrossoutDesignator, CrossoutDesignatorEffect);
        AddExecutor(ExecutorType.Activate, CardId.EffectVeiler, DefaultEffectVeiler);
        AddExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence, DefaultInfiniteImpermanence);
        AddExecutor(ExecutorType.Activate, CardId.BorreloadSavageDragon, BorreloadSavageDragonEffect);
        AddExecutor(ExecutorType.Activate, CardId.BaronessDeFleur, BaronessDeFleurEffect);
        AddExecutor(ExecutorType.Activate, CardId.SolemnStrike, DefaultSolemnStrike);

        AddExecutor(ExecutorType.Activate, CardId.MaxxC, DefaultMaxxC);
        AddExecutor(ExecutorType.Activate, CardId.HarpiesFeatherDuster);

        AddExecutor(ExecutorType.Activate, CardId.ThunderDragonColossus);

        AddExecutor(ExecutorType.Activate, CardId.DracobackTheDragonSteed, DracobackTheDragonSteedBounce);

        AddExecutor(ExecutorType.Activate, CardId.DestinyHeroDestroyPhoenixEnforcer, DestinyHeroDestroyPhoenixEnforcerEffect);

        AddExecutor(ExecutorType.Activate, CardId.RiteofAramesia, RiteofAramesiaEffect);
        AddExecutor(ExecutorType.Activate, CardId.AquamancerOfTheSanctuary, AquamancerOfTheSanctuarySearchEffect);
        AddExecutor(ExecutorType.Activate, CardId.JourneyOfDestiny, JourneyOfDestinyActivate);
        AddExecutor(ExecutorType.Activate, CardId.WanderingGryphonRider, WanderingGryphonRiderSummon);

        AddExecutor(ExecutorType.Activate, CardId.FoolishBurial, FoolishBurialFirst);

        AddExecutor(ExecutorType.Summon, CardId.Sangan);

        AddExecutor(ExecutorType.Summon, CardId.MechaPhantomBeastOLion);
        AddExecutor(ExecutorType.Activate, CardId.MechaPhantomBeastOLion, MechaPhantomBeastOLionEffect);
        AddExecutor(ExecutorType.Summon, CardId.JetSynchron);

        AddExecutor(ExecutorType.Activate, CardId.JourneyOfDestiny, JourneyOfDestinyEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.SalamangreatAlmiraj, SalamangreatAlmirajSummonFirst);

        AddExecutor(ExecutorType.SpSummon, CardId.CrusadiaArboria, CrusadiaArboriaSummon);

        AddExecutor(ExecutorType.SpSummon, CardId.CrystronHalqifibrax, CrystronNeedlefiberSummon);
        AddExecutor(ExecutorType.Activate, CardId.CrystronHalqifibrax, CrystronNeedlefiberEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.MechaPhantomBeastAuroradon, MechaPhantomBeastAuroradonSummon);
        AddExecutor(ExecutorType.Activate, CardId.MechaPhantomBeastAuroradon, MechaPhantomBeastAuroradonEffect);

        AddExecutor(ExecutorType.Activate, CardId.AquamancerOfTheSanctuary, AquamancerOfTheSanctuarySummonEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.TGHyperLibrarian, TGHyperLibrarianSummon);
        AddExecutor(ExecutorType.Activate, CardId.TGHyperLibrarian);

        AddExecutor(ExecutorType.SpSummon, CardId.CupidPitch, CupidPitchSummon);
        AddExecutor(ExecutorType.Activate, CardId.CupidPitch, CupidPitchEffect);

        AddExecutor(ExecutorType.Activate, CardId.JetSynchron, JetSynchronEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.SalamangreatAlmiraj, SalamangreatAlmirajSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.LinkSpider, LinkSpiderSummon);

        AddExecutor(ExecutorType.Activate, CardId.DracobackTheDragonSteed, DracobackTheDragonSteedEquip);

        AddExecutor(ExecutorType.SpSummon, CardId.BorreloadSavageDragon, BorreloadSavageDragonSummon);

        AddExecutor(ExecutorType.Activate, CardId.NemesesCorridor);
        AddExecutor(ExecutorType.SpSummon, CardId.ThunderDragonColossus);

        AddExecutor(ExecutorType.Summon, CardId.CrusadiaArboria, SummonForMaterial);
        AddExecutor(ExecutorType.Summon, CardId.AshBlossomJoyousSpring, SummonForMaterial);
        AddExecutor(ExecutorType.Summon, CardId.EffectVeiler, SummonForMaterial);
        AddExecutor(ExecutorType.Summon, CardId.AquamancerOfTheSanctuary, SummonForMaterial);
        AddExecutor(ExecutorType.Summon, CardId.MaxxC, SummonForMaterial);

        AddExecutor(ExecutorType.Activate, CardId.FoolishBurial, FoolishBurialEffect);
        AddExecutor(ExecutorType.Activate, CardId.MonsterReborn, MonsterRebornEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.BaronessDeFleur, BaronessDeFleurSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.VirtualWorldKyubiShenshen, VirtualWorldKyubiShenshenSummon);
        AddExecutor(ExecutorType.Activate, CardId.VirtualWorldKyubiShenshen, VirtualWorldKyubiShenshenEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.CoralDragon);
        AddExecutor(ExecutorType.Activate, CardId.CoralDragon, CoralDragonEffect);
        AddExecutor(ExecutorType.Activate, CardId.TGWonderMagician, TGWonderMagicianEffect);

        AddExecutor(ExecutorType.Activate, CardId.FusionDestiny, FusionDestinyEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.PredaplantVerteAnaconda, PredaplantVerteAnacondaSummon);
        AddExecutor(ExecutorType.Activate, CardId.PredaplantVerteAnaconda, PredaplantVerteAnacondaEffect);

        AddExecutor(ExecutorType.Summon, CardId.NemesesCorridor, SummonForMaterial);
        AddExecutor(ExecutorType.Summon, CardId.DestinyHeroCelestial, SummonForMaterial);

        AddExecutor(ExecutorType.Activate, CardId.DestinyHeroDasher, DestinyHeroDasherEffect);
        AddExecutor(ExecutorType.Activate, CardId.DestinyHeroCelestial, DestinyHeroCelestialEffect);

        AddExecutor(ExecutorType.Repos, MonsterRepos);

        AddExecutor(ExecutorType.SpellSet, CardId.InfiniteImpermanence, TrapSet);
        AddExecutor(ExecutorType.SpellSet, CardId.SolemnStrike, TrapSet);
        AddExecutor(ExecutorType.SpellSet, CardId.CrossoutDesignator, TrapSet);

        AddExecutor(ExecutorType.MonsterSet, CardId.Sangan);
        AddExecutor(ExecutorType.SpellSet, SetForCelestial);
    }
}
