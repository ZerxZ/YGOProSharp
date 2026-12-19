namespace WindBot.Game.AI.Decks;

[Deck("ThunderDragon", "AI_ThunderDragon")]
internal partial class ThunderDragonExecutor : DefaultExecutor
{
    public ThunderDragonExecutor(GameAI ai, Duel duel)
      : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        AddExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence, Impermanence_activate);
        AddExecutor(ExecutorType.Activate, CardId.G, GEffect);
        AddExecutor(ExecutorType.Activate, CardId.BowoftheGoddess);
        AddExecutor(ExecutorType.Activate, CardId.UnderworldGoddessoftheClosedWorld);
        AddExecutor(ExecutorType.Activate, CardId.AshBlossom, AshBlossomEffect);
        AddExecutor(ExecutorType.Activate, CardId.TheBystialLubellion, TheBystialLubellionEffect);
        AddExecutor(ExecutorType.Activate, CardId.CalledbytheGrave, CalledbytheGraveEffect);
        AddExecutor(ExecutorType.Activate, CardId.AccesscodeTalker, AccesscodeTalkerEffect);
        AddExecutor(ExecutorType.Activate, CardId.BrandedRegained, BrandedRegainedEffect);
        AddExecutor(ExecutorType.Activate, CardId.UnionCarrier, UnionCarrierEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.TheBystialLubellion, TheBystialLubellionSummon);
        AddExecutor(ExecutorType.Activate, CardId.GoldSarcophagus, GoldSarcophagusEffect);
        AddExecutor(ExecutorType.Activate, CardId.NormalThunderDragon, NormalThunderDragonEffect);
        AddExecutor(ExecutorType.Activate, CardId.ThunderDragonmatrix, ThunderDragonmatrixEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.StrikerDragon, StrikerDragonSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.ThunderDragonColossus, ThunderDragonColossusSummon_2);
        AddExecutor(ExecutorType.SpSummon, CardId.CrossSheep, CrossSheepSummon);
        AddExecutor(ExecutorType.Activate, CardId.CrossSheep, CrossSheepEffect);
        AddExecutor(ExecutorType.Activate, CardId.TheChaosCreator);
        AddExecutor(ExecutorType.Activate, CardId.ThunderDragonTitan, ThunderDragonTitanEffect);
        AddExecutor(ExecutorType.Activate, CardId.ThunderDragonColossus, ThunderDragonColossusEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.ThunderDragonColossus, ThunderDragonColossusSummon);
        AddExecutor(ExecutorType.Summon, CardId.AloofLupine, AloofLupineSummon);
        AddExecutor(ExecutorType.Activate, CardId.AloofLupine, AloofLupineEffect);
        AddExecutor(ExecutorType.Summon, CardId.BatterymanSolar, BatterymanSolarSummon);
        AddExecutor(ExecutorType.Activate, CardId.BatterymanSolar, BatterymanSolarEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.WhiteDragonWyverburster, WhiteDragonWyverbursterSummon);
        AddExecutor(ExecutorType.Activate, CardId.WhiteDragonWyverburster);
        AddExecutor(ExecutorType.SpSummon, CardId.BlackDragonCollapserpent, BlackDragonCollapserpentSummon);
        AddExecutor(ExecutorType.Activate, CardId.BlackDragonCollapserpent);
        AddExecutor(ExecutorType.SpSummon, CardId.UnionCarrier, UnionCarrierSummon);
        AddExecutor(ExecutorType.Activate, CardId.AllureofDarkness, AllureofDarknessEffect);
        AddExecutor(ExecutorType.Activate, CardId.ThunderDragonhawk, ThunderDragonhawkEffect);
        AddExecutor(ExecutorType.Activate, CardId.ChaosSpace, ChaosSpaceEffect);
        AddExecutor(ExecutorType.Activate, CardId.BystialMagnamhut, BystialMagnamhutEffect);
        AddExecutor(ExecutorType.Activate, CardId.BystialDruiswurm, BystialDruiswurmEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.ThunderDragonlord, ThunderDragonlordSummon);
        AddExecutor(ExecutorType.Activate, CardId.PredaplantVerteAnaconda, PredaplantVerteAnacondaEffect);
        AddExecutor(ExecutorType.MonsterSet, CardId.ThunderDragonmatrix, ThunderDragonmatrixSet);
        AddExecutor(ExecutorType.Activate, CardId.ThunderDragonFusion, ThunderDragonFusionEffect);
        AddExecutor(ExecutorType.Activate, CardId.ThunderDragondark, ThunderDragondarkEffect);
        AddExecutor(ExecutorType.Activate, CardId.ThunderDragonroar, ThunderDragonroarEffect);
        AddExecutor(ExecutorType.Activate, CardId.ThunderDragonlord, ThunderDragonlordEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.TheChaosCreator, TheChaosCreatorSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.UnderworldGoddessoftheClosedWorld, UnderworldGoddessoftheClosedWorldSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.BowoftheGoddess, BowoftheGoddessSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.UnionCarrier, UnionCarrierSummon_2);
        AddExecutor(ExecutorType.Activate, CardId.IP, IPEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.IP, IPSummon);
        AddExecutor(ExecutorType.Activate, CardId.KnightmareUnicorn, KnightmareUnicornEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.KnightmareUnicorn, KnightmareUnicornSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.AccesscodeTalker, BowoftheGoddessSummon);
        AddExecutor(ExecutorType.Activate, CardId.MekkKnightCrusadiaAvramax, MekkKnightCrusadiaAvramaxEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.MekkKnightCrusadiaAvramax, MekkKnightCrusadiaAvramaxSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.PredaplantVerteAnaconda, PredaplantVerteAnacondaSummon);
        AddExecutor(ExecutorType.Activate, CardId.Linkuriboh);
        AddExecutor(ExecutorType.SpSummon, CardId.Linkuriboh);
        AddExecutor(ExecutorType.SpSummon, CardId.AbyssDweller);
        AddExecutor(ExecutorType.Activate, CardId.AbyssDweller, GEffect);
        AddExecutor(ExecutorType.Activate, CardId.ChaosSpace, ChaosSpaceEffect_2);
        AddExecutor(ExecutorType.Activate, CardId.ThunderDragonmatrix, ThunderDragonmatrixEffect_2);
        AddExecutor(ExecutorType.Summon, CardId.ThunderDragonmatrix, ThunderDragonmatrixSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.BlackDragonCollapserpent, BlackDragonCollapserpentSummon_2);
        AddExecutor(ExecutorType.Summon, CardId.ThunderDragonroar, DefaultSummon);
        AddExecutor(ExecutorType.Summon, CardId.ThunderDragondark, DefaultSummon);
        AddExecutor(ExecutorType.Summon, CardId.NormalThunderDragon, DefaultSummon);
        AddExecutor(ExecutorType.Summon, CardId.DragonBusterDestructionSword, ThunderDragonmatrixSummon);
        AddExecutor(ExecutorType.Summon, CardId.AloofLupine, DefaultSummon);
        AddExecutor(ExecutorType.Summon, CardId.AshBlossom, DefaultSummon);
        AddExecutor(ExecutorType.Summon, CardId.G, DefaultSummon);
        AddExecutor(ExecutorType.Activate, CardId.ThunderDragondark, ThunderDragondarkEffect_2);
        AddExecutor(ExecutorType.SpellSet, SpellSet);
        AddExecutor(ExecutorType.Activate, CardId.AllureofDarkness, AllureofDarknessEffect_2);
        AddExecutor(ExecutorType.Activate, CardId.UnionCarrier, UnionCarrierEffect_2);
        AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);

    }
}
