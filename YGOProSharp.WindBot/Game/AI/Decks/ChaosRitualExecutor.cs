namespace WindBot.Game.AI.Decks;

[Deck("ChaosRitual", "AI_ChaosRitual")]
internal partial class ChaosRitualExecutor : DefaultExecutor
{
    public ChaosRitualExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        // The main route is to establish a ritual spell and a ritual
        // monster before spending the normal summon on a value monster.
        AddExecutor(ExecutorType.Summon, CardId.TheWorldsGreatestGallantThief,
            GallantThiefSummon);
        AddExecutor(ExecutorType.Summon, CardId.CelticMystic,
            CelticMysticSummon);
        // Alba Lenatus can only use our White Dragon and opposing Dragons.
        // When that exact material route is available, use it before the
        // other optional Extra Deck routes.
        AddExecutor(ExecutorType.SpSummon, CardId.AlbaLenatusTheAbyssDragon,
            AlbaLenatusSpecialSummon);
        // Spatial Trunade is a non-targeting field reset and has priority
        // over Ecclesia's optional special summon.
        AddExecutor(ExecutorType.Activate, CardId.SpatialTrunade,
            SpatialTrunadeActivate);
        // These Synchro routes are preferred whenever the server reports
        // that their own summon requirements are currently legal.
        AddExecutor(ExecutorType.SpSummon, CardId.ChaosAngel,
            PriorityExtraDeckSpecialSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.RedNovaDragonBurningSoul,
            PriorityExtraDeckSpecialSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.StardustDragonVictimSanctuary,
            StardustDragonSpecialSummon);
        AddExecutor(ExecutorType.Activate, CardId.StardustDragonVictimSanctuary,
            StardustDragonActivate);
        // Optional effects of the remaining Extra Deck monsters. The
        // server has already verified the exact timing and legal targets;
        // these callbacks only decide whether the effect is worth taking.
        AddExecutor(ExecutorType.Activate, CardId.TitanikladTheAshDragon,
            TitanikladActivate);
        AddExecutor(ExecutorType.Activate, CardId.AlbionTheBrandedDragon,
            AlbionActivate);
        AddExecutor(ExecutorType.Activate, CardId.RedNovaDragonBurningSoul,
            RedNovaDragonActivate);
        AddExecutor(ExecutorType.Activate, CardId.PsychicEndPunisher,
            PsychicEndPunisherActivate);
        AddExecutor(ExecutorType.Activate, CardId.ChaosAngel,
            ChaosAngelActivate);
        AddExecutor(ExecutorType.SpSummon, CardId.TheCrimsonKing,
            CrimsonKingSpecialSummon);
        AddExecutor(ExecutorType.Activate, CardId.TheCrimsonKing,
            CrimsonKingActivate);
        AddExecutor(ExecutorType.Activate, CardId.EnigmasterPackbit,
            EnigmasterPackbitActivate);
        AddExecutor(ExecutorType.Activate, CardId.EcclesiaAndTheDarkDragon,
            EcclesiaAndTheDarkDragonActivate);
        AddExecutor(ExecutorType.Activate, CardId.WindPegasusIgnister,
            WindPegasusIgnisterActivate);
        AddExecutor(ExecutorType.Activate, CardId.GoldenCloudBeastMalong,
            GoldenCloudBeastMalongActivate);
        AddExecutor(ExecutorType.Activate, CardId.HeraldOfTheArcLight,
            HeraldOfTheArcLightActivate);
        AddExecutor(ExecutorType.SpSummon, CardId.IncredibleEcclesiaTheVirtuous,
            EcclesiaSpecialSummon);

        // Hand traps and effects which can interrupt without consuming the
        // ritual engine.
        AddExecutor(ExecutorType.Activate, CardId.MaxxC, MaxxCActivate);
        AddExecutor(ExecutorType.Activate, CardId.MulcharmyPurulia, PuruliaActivate);
        AddExecutor(ExecutorType.Activate, CardId.AshBlossomJoyousSpring,
            AshBlossomActivate);
        AddExecutor(ExecutorType.Activate, CardId.DrollLockBird, DrollLockBirdActivate);
        AddExecutor(ExecutorType.Activate, CardId.TheWorldsGreatestGallantThief,
            GallantThiefActivate);

        // Fydraulis is a hand response to an opponent field monster effect.
        AddExecutor(ExecutorType.Activate, CardId.FydraulisHarmonia,
            FydraulisHarmoniaActivate);
        AddExecutor(ExecutorType.Activate, CardId.BlackSkullDragonTheArchfiendDragonOfUnity,
            BlackSkullDragonFieldActivate);
        // Psychic End Punisher should be accepted as a Synchro summon
        // before the lower-priority hand discard effect of Black Chaos.
        AddExecutor(ExecutorType.SpSummon, CardId.PsychicEndPunisher,
            PsychicEndPunisherSpecialSummon);
        // Celtic Mystic's draw-three effect is intentionally checked
        // before Black Chaos's hand discard effect. Its normal summon is
        // also protected by ShouldSummonCelticMysticFirst().
        AddExecutor(ExecutorType.Activate, CardId.CelticMystic,
            CelticMysticSearchActivate);
        // Keep Black Chaos's field effect after Griffoh so only the
        // requested hand-effect priority is changed.
        AddExecutor(ExecutorType.Activate, CardId.BlackChaos,
            BlackChaosHandActivate);
        AddExecutor(ExecutorType.Activate, CardId.Griffoh, GriffohActivate);
        AddExecutor(ExecutorType.Activate, CardId.BlackChaos,
            BlackChaosFieldActivate);
        AddExecutor(ExecutorType.Activate, CardId.BlackLusterSoldierSoldierOfLightAndDarkness,
            BlackLusterSoldierActivate);

        // Ritual monsters and secondary resources.
        AddExecutor(ExecutorType.Activate, CardId.IncredibleEcclesiaTheVirtuous,
            EcclesiaActivate);
        // Ecclesia's field/grave effects are preferred before the White
        // Dragon route; her hand special summon has its own earlier
        // executor and is intentionally not moved by this ordering.
        AddExecutor(ExecutorType.Activate, CardId.FallenOfTheWhiteDragon,
            FallenOfTheWhiteDragonActivate);
        // A legal Graveyard effect of Light and Darkness Ritual must be
        // considered before Magician of Dark Chaos can retrieve it. This
        // matters after Celtic Mystic has entered the Graveyard and made
        // the Ritual's second recovery card legal. Only the Graveyard
        // route is moved; the hand/field Ritual route keeps its old order.
        AddExecutor(ExecutorType.Activate, CardId.LightAndDarknessRitual,
            LightAndDarknessRitualGraveActivate);
        AddExecutor(ExecutorType.Activate, CardId.MagicianOfDarkChaosBlackChaos,
            MagicianOfDarkChaosActivate);
        AddExecutor(ExecutorType.Activate, CardId.TheFallenTheVirtuous,
            TheFallenTheVirtuousActivate);
        AddExecutor(ExecutorType.Activate, CardId.SpellShatteringSword,
            SpellShatteringSwordActivate);
        // The hand special summon of Black Skull Dragon deliberately comes
        // after Spell Shattering Sword, so it is not spent too early.
        AddExecutor(ExecutorType.Activate, CardId.BlackSkullDragonTheArchfiendDragonOfUnity,
            BlackSkullDragonHandActivate);
        // Black Chaos's own special-summon procedure is deliberately later
        // than the Black Skull Dragon route.
        AddExecutor(ExecutorType.SpSummon, CardId.BlackChaos,
            BlackChaosSpecialSummon);
        // Search and draw engine.
        AddExecutor(ExecutorType.Activate, CardId.RaggedRecordsOfRites,
            RaggedRecordsOfRitesActivate);
        AddExecutor(ExecutorType.Activate, CardId.MindShuffle, MindShuffleActivate);
        AddExecutor(ExecutorType.Activate, CardId.CrimsonCall, CrimsonCallActivate);
        // Hand and Spell/Trap Zone effects retain their existing priority.
        AddExecutor(ExecutorType.Activate, CardId.LightAndDarknessRitual,
            LightAndDarknessRitualActivate);

        AddExecutor(ExecutorType.Activate, CardId.SkullArchfiendOfChaos,
            SkullArchfiendOfChaosActivate);
        // The tribute effect that Special Summons a Ritual Monster must
        // remain later than Light and Darkness Ritual. It is intentionally
        // separate from Celtic Mystic's earlier draw-three effect.
        AddExecutor(ExecutorType.Activate, CardId.CelticMystic,
            CelticMysticRitualSpecialSummonActivate);

        AddExecutor(ExecutorType.SpellSet, ChaosSpellSet);
        AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
    }
}
