namespace WindBot.Game.AI.Decks;

[Deck("RadiantTyphoon", "AI_RadiantTyphoon")]
internal partial class RadiantTyphoonExecutor : DefaultExecutor
{
    public RadiantTyphoonExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        // Ecclesia's graveyard effect is a high-priority Main Phase resource
        // conversion. Its two targets are selected from the server candidates
        // in SelectActivationCard, where the two target requests can be told apart.
        AddExecutor(ExecutorType.Activate, CardId.EcclesiaAndTheDarkDragon, EcclesiaActivate);
        AddExecutor(ExecutorType.Activate, CardId.GaruraWingsOfResonantLife, GaruraActivate);
        AddExecutor(ExecutorType.Activate, CardId.AlbionTheBrandedDragon, AlbionActivate);

        // An empty field with Gallant Thief in hand and an opponent monster is
        // a committed summon line. Its summon has priority over every voluntary
        // main-phase activation.
        AddExecutor(ExecutorType.Summon, CardId.TheWorldsGreatestGallantThief, GallantThiefSummon);

        // Free or low-cost chain interaction.
        AddExecutor(ExecutorType.Activate, CardId.CalledByTheGrave, DefaultCalledByTheGrave);
        // Once the two-card breakthrough line is complete, Droplet must win
        // the next response check so later optional triggers do not insert a
        // third card before the planned cost payment.
        AddExecutor(ExecutorType.Activate, CardId.ForbiddenDroplet, TwoCardDropletBreakthroughActivate);
        AddExecutor(ExecutorType.Activate, CardId.RadiantTyphoonVaruroonTheVibrantVortex, VibrantVortexActivate);
        AddExecutor(ExecutorType.Activate, CardId.RadiantTyphoonMandate, MandateActivate);
        AddExecutor(ExecutorType.Activate, CardId.TotemBird, TotemBirdActivate);
        AddExecutor(ExecutorType.Activate, CardId.TheFallenTheVirtuous, TheFallenNegationDodgeActivate);
        AddExecutor(ExecutorType.Activate, CardId.RadiantTyphoonFonixTheGreatFlame, FonixActivate);
        AddExecutor(ExecutorType.Activate, CardId.SPLittleKnight, SPLittleKnightActivate);
        AddExecutor(ExecutorType.Activate, CardId.AshBlossomJoyousSpring, DefaultAshBlossomAndJoyousSpring);
        AddExecutor(ExecutorType.Activate, CardId.InfiniteImpermanence, DefaultInfiniteImpermanence);
        AddExecutor(ExecutorType.Activate, CardId.MaxxC, MaxxCActivate);
        AddExecutor(ExecutorType.Activate, CardId.MulcharmyFuwalos, MulcharmyFuwalosActivate);
        AddExecutor(ExecutorType.Activate, CardId.DrollLockBird, DrollLockBirdActivate);
        AddExecutor(ExecutorType.Activate, CardId.ShiinaTwinTempestsOfCelestialThunder, ShiinaActivate);

        // Quick-play interaction and board breakers.
        AddExecutor(ExecutorType.Activate, CardId.MysticalSpaceTyphoon, MysticalSpaceTyphoonActivate);
        AddExecutor(ExecutorType.Activate, CardId.ForbiddenDroplet, ForbiddenDropletActivate);
        AddExecutor(ExecutorType.Activate, CardId.SuperPolymerization, SuperPolymerizationActivate);
        AddExecutor(ExecutorType.Activate, CardId.TheFallenTheVirtuous, TheFallenTheVirtuousActivate);
        AddExecutor(ExecutorType.Activate, CardId.TheWorldsGreatestGallantThief, GallantThiefActivate);

        // Radiant Typhoon triggers. Vortex and Fonix are intentionally near the
        // top so hand special-summon triggers win during the opponent's turn.
        AddExecutor(ExecutorType.Activate, CardId.RadiantTyphoonVaruroonTheMarineEidolon, SeaSpiritActivate);
        AddExecutor(ExecutorType.Activate, CardId.RadiantTyphoonKrosea, KroseaActivate);
        AddExecutor(ExecutorType.Activate, CardId.RadiantTyphoonMeghala, MeghalaActivate);
        AddExecutor(ExecutorType.Activate, CardId.RadiantTyphoonSwen, SwenActivate);
        AddExecutor(ExecutorType.Activate, CardId.RadiantTyphoonDachs, DachsActivate);

        // Under a face-up Mandate, put a Radiant quick-play into the
        // opponent's chain before considering a new main-phase line.
        AddExecutor(ExecutorType.Activate, CardId.RadiantTyphoonChant, RadiantQuickPlayMandateChainActivate);
        AddExecutor(ExecutorType.Activate, CardId.RadiantTyphoonVision, RadiantQuickPlayMandateChainActivate);
        AddExecutor(ExecutorType.Activate, CardId.RadiantTyphoonAscendance, RadiantQuickPlayMandateChainActivate);

        // When at least two usable non-Meghala Radiant Typhoon monsters are
        // already on the field, prioritize the archetype Extra Deck summon
        // before starting another main-deck line.
        AddExecutor(ExecutorType.SpSummon, CardId.Greatfly, GreatflyPrioritySummon);
        AddExecutor(ExecutorType.SpSummon, CardId.RadiantTyphoonVaruroonTheMarineEidolon, SeaSpiritSummon);

        // When MST is missing against backrow, use an archetype quick-play before
        // spending the normal summon on a monster search.
        AddExecutor(ExecutorType.Activate, CardId.RadiantTyphoonChant, RadiantQuickPlayMstStarterActivate);
        AddExecutor(ExecutorType.Activate, CardId.RadiantTyphoonVision, RadiantQuickPlayMstStarterActivate);
        AddExecutor(ExecutorType.Activate, CardId.RadiantTyphoonAscendance, RadiantQuickPlayMstStarterActivate);

        // After the Marine line has completed, use the remaining normal summon
        // on a Radiant Typhoon monster that is not yet on the field. Meghala is
        // checked first, so it wins when several normal summons are legal.
        AddExecutor(ExecutorType.Summon, CardId.RadiantTyphoonMeghala, PostExpansionNormalSummon);
        AddExecutor(ExecutorType.Summon, CardId.RadiantTyphoonSwen, PostExpansionNormalSummon);
        AddExecutor(ExecutorType.Summon, CardId.RadiantTyphoonDachs, PostExpansionNormalSummon);
        AddExecutor(ExecutorType.Summon, CardId.RadiantTyphoonKrosea, PostExpansionNormalSummon);

        // Main-deck engine. Meghala takes priority over Swen, while Swen takes
        // priority over Dachs. Summon triggers should resolve before material use.
        AddExecutor(ExecutorType.SpSummon, CardId.RadiantTyphoonMeghala, SmallRadiantSpecialSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.RadiantTyphoonSwen, SmallRadiantSpecialSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.RadiantTyphoonDachs, SmallRadiantSpecialSummon);
        AddExecutor(ExecutorType.Summon, CardId.RadiantTyphoonSwen, SmallRadiantNormalSummon);
        AddExecutor(ExecutorType.Summon, CardId.RadiantTyphoonDachs, SmallRadiantNormalSummon);
        AddExecutor(ExecutorType.Summon, CardId.RadiantTyphoonMeghala, SmallRadiantNormalSummon);
        AddExecutor(ExecutorType.Summon, CardId.RadiantTyphoonKrosea, KroseaNormalSummon);

        AddExecutor(ExecutorType.Activate, CardId.RadiantTyphoonChant, RadiantQuickPlayActivate);
        AddExecutor(ExecutorType.Activate, CardId.RadiantTyphoonVision, RadiantQuickPlayActivate);
        AddExecutor(ExecutorType.Activate, CardId.RadiantTyphoonAscendance, RadiantQuickPlayActivate);

        // Extra deck. Establish the archetype Link before generic conversions.
        AddExecutor(ExecutorType.SpSummon, CardId.TotemBird, TotemBirdSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.PhantomFortressEnterblathnir, EnterblathnirSummon);
        AddExecutor(ExecutorType.Activate, CardId.PhantomFortressEnterblathnir, EnterblathnirActivate);
        AddExecutor(ExecutorType.SpSummon, CardId.SPLittleKnight, SPLittleKnightSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.HraesvelgrTheDesperateDoomEagle, HraesvelgrSummon);
        AddExecutor(ExecutorType.Activate, CardId.HraesvelgrTheDesperateDoomEagle, HraesvelgrActivate);
        AddExecutor(ExecutorType.SpSummon, CardId.WynnTheWindCharmerVerdant, WynnSummon);
        AddExecutor(ExecutorType.Activate, CardId.WynnTheWindCharmerVerdant, WynnActivate);
        AddExecutor(ExecutorType.Activate, CardId.Greatfly, GreatflyActivate);
        AddExecutor(ExecutorType.SpSummon, CardId.SuperStarslayerTYPHONSkyCrisis, TyphonSummon);
        AddExecutor(ExecutorType.Activate, CardId.SuperStarslayerTYPHONSkyCrisis, TyphonActivate);
        AddExecutor(ExecutorType.Activate, CardId.MudragonOfTheSwamp, MudragonActivate);
        AddExecutor(ExecutorType.Activate, CardId.FavoriteHEROFlameWingman, FavoriteHEROFlameWingmanActivate);
        AddExecutor(ExecutorType.Activate, CardId.FavoriteHEROShiningFlareWingman, FavoriteHEROShiningFlareWingmanActivate);

        AddExecutor(ExecutorType.Repos, RadiantMonsterRepos);
        AddExecutor(ExecutorType.SpellSet, RadiantSpellSet);
    }
}
