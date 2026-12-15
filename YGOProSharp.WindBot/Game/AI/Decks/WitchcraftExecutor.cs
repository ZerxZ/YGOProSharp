namespace WindBot.Game.AI.Decks;

[Deck("Witchcraft", "AI_Witchcraft")]
internal partial class WitchcraftExecutor : DefaultExecutor
{
    public WitchcraftExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        // do first
        AddExecutor(ExecutorType.Activate, CardId.PotofExtravagance, PotofExtravaganceActivate);
        AddExecutor(ExecutorType.SpellSet, SpellSetForFiveRainbow);

        // clear
        AddExecutor(ExecutorType.Activate, CardId.DarkRulerNoMore, DarkRulerNoMoreActivate);
        AddExecutor(ExecutorType.Activate, _CardId.LightningStorm, LightningStormActivate);
        AddExecutor(ExecutorType.Activate, CardId.RelinquishedAnima);

        // counter & quick effect
        AddExecutor(ExecutorType.Activate, CardId.Schmietta, DeckSSWitchcraft);
        AddExecutor(ExecutorType.Activate, CardId.Pittore, DeckSSWitchcraft);
        AddExecutor(ExecutorType.Activate, CardId.Potterie, DeckSSWitchcraft);
        AddExecutor(ExecutorType.Activate, CardId.Genni, DeckSSWitchcraft);
        AddExecutor(ExecutorType.Activate, CardId.PSYGamma, PSYGammaActivate);
        AddExecutor(ExecutorType.Activate, _CardId.MaxxC, MaxxCActivate);
        AddExecutor(ExecutorType.Activate, CardId.GolemAruru, GolemAruruActivate);
        AddExecutor(ExecutorType.Activate, CardId.BorreloadSavageDragon, BorreloadSavageDragonActivate);
        AddExecutor(ExecutorType.Activate, _CardId.InfiniteImpermanence, InfiniteImpermanenceActivate);
        AddExecutor(ExecutorType.Activate, _CardId.AshBlossom, AshBlossom_JoyousSpringActivate);
        AddExecutor(ExecutorType.Activate, _CardId.CalledByTheGrave, CalledbytheGraveActivate);
        AddExecutor(ExecutorType.Activate, _CardId.CrossoutDesignator, CrossoutDesignatorActivate);
        AddExecutor(ExecutorType.Activate, CardId.MagicianRightHand, SpellsActivate);
        AddExecutor(ExecutorType.Activate, CardId.MagiciansLeftHand, SpellsActivate);
        AddExecutor(ExecutorType.Activate, CardId.Unveiling, UnveilingActivate);
        AddExecutor(ExecutorType.Activate, CardId.Draping, DrapingActivate);
        AddExecutor(ExecutorType.Activate, CardId.PSYOmega, PSYOmegaActivate);
        AddExecutor(ExecutorType.Activate, CardId.DracoBerserkeroftheTenyi, DracoBerserkeroftheTenyiActivate);
        AddExecutor(ExecutorType.Activate, CardId.MadameVerre, MadameVerreActivate);
        AddExecutor(ExecutorType.Activate, CardId.Haine, HaineActivate);
        AddExecutor(ExecutorType.Activate, CardId.SalamangreatAlmiraj, SalamangreatAlmirajActivate);

        // PSY auto
        AddExecutor(ExecutorType.Activate, CardId.PSYLambda);
        AddExecutor(ExecutorType.SpSummon, CardId.PSYLambda, PSYLambdaSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.PSYOmega, Lv8Summon);
        AddExecutor(ExecutorType.SpSummon, CardId.BorreloadSavageDragon, BorreloadSavageDragonSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.DracoBerserkeroftheTenyi, Lv8Summon);
        AddExecutor(ExecutorType.SpSummon, CardId.BorreloadSavageDragon, Lv8Summon);

        // auto
        AddExecutor(ExecutorType.Activate, CardId.WitchcrafterBystreet, WitchcraftRecycle);
        AddExecutor(ExecutorType.Activate, WitchcraftRecycle);
        AddExecutor(ExecutorType.Activate, CardId.MetalfoesFusion);
        AddExecutor(ExecutorType.Activate, CardId.TGWonderMagician);
        AddExecutor(ExecutorType.Activate, CardId.KnightmareUnicorn, KnightmareUnicornActivate);
        AddExecutor(ExecutorType.Activate, CardId.KnightmarePhoenix, KnightmarePhoenixActivate);
        AddExecutor(ExecutorType.Activate, CardId.CrystronHalqifibrax, CrystronHalqifibraxActivate);

        // activate with counter
        AddExecutor(ExecutorType.Activate, CardId.ThatGrassLooksGreener, SpellsActivatewithCounter);
        AddExecutor(ExecutorType.Activate, CardId.Reasoning, SpellsActivatewithCounter);

        // witchcraft summon
        AddExecutor(ExecutorType.Activate, CardId.Masterpiece, MasterpieceActivate);
        AddExecutor(ExecutorType.Activate, CardId.Patronus, PatronusActivate);
        AddExecutor(ExecutorType.Activate, CardId.MagiciansRestage, MagiciansRestageActivate);
        AddExecutor(ExecutorType.Activate, CardId.Holiday, HolidayActivate);

        // summon
        AddExecutor(ExecutorType.Summon, CardId.Schmietta, WitchcraftSummon);
        AddExecutor(ExecutorType.Summon, CardId.Pittore, WitchcraftSummon);
        AddExecutor(ExecutorType.Summon, CardId.Potterie, WitchcraftSummon);
        AddExecutor(ExecutorType.Summon, CardId.Genni, WitchcraftSummon);
        AddExecutor(ExecutorType.Activate, CardId.Creation, CreationActivate);

        // witchcraft resources
        AddExecutor(ExecutorType.Activate, CardId.Pittore, PittoreActivate);
        AddExecutor(ExecutorType.Activate, CardId.Schmietta, SchmiettaActivate);
        AddExecutor(ExecutorType.Activate, CardId.Genni, GenniActivate);
        AddExecutor(ExecutorType.Activate, CardId.Potterie, PotterieActivate);

        // extra calling
        AddExecutor(ExecutorType.SpSummon, CardId.KnightmarePhoenix, KnightmarePhoenixSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.RelinquishedAnima, RelinquishedAnimaSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.CrystronHalqifibrax, CrystronHalqifibraxSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.BorrelswordDragon, BorrelswordDragonSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.KnightmareUnicorn, KnightmareUnicornSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.SalamangreatAlmiraj, SalamangreatAlmirajSummon);
        AddExecutor(ExecutorType.Summon, SummonForLink);

        // activate spells normally
        AddExecutor(ExecutorType.Activate, CardId.ThatGrassLooksGreener, SpellsActivateNoCost);
        AddExecutor(ExecutorType.Activate, CardId.Reasoning, SpellsActivateNoCost);
        AddExecutor(ExecutorType.Activate, CardId.MagicianRightHand, SpellsActivateNoCost);
        AddExecutor(ExecutorType.Activate, CardId.MagiciansLeftHand, SpellsActivateNoCost);

        //AddExecutor(ExecutorType.SummonOrSet);

        // rest
        AddExecutor(ExecutorType.Summon, WitchcraftSummonForRecycle);
        AddExecutor(ExecutorType.Repos, MonsterRepos);
        AddExecutor(ExecutorType.Activate, CardId.WitchcrafterBystreet, WitchcrafterBystreetActivate);
        AddExecutor(ExecutorType.Activate, CardId.Scroll, ScrollActivate);
        AddExecutor(ExecutorType.SpellSet, SpellSet);
    }
}
