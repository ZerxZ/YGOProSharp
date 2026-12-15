namespace WindBot.Game.AI.Decks;

[Deck("Neko", "AI_Neko")]
public partial class NekoExecutor : DefaultExecutor
{
    public NekoExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        AddExecutor(ExecutorType.Repos, MonsterRepos);
        AddExecutor(ExecutorType.Activate, CardId.Meteorite, EffectMeteorite);
        AddExecutor(ExecutorType.Activate, CardId.EffectVeiler, DefaultEffectVeiler);
        AddExecutor(ExecutorType.Activate, CardId.Infinite_Impermanence, EffectInfiniteImpermanence);
        AddExecutor(ExecutorType.Activate, CardId.AshBlossom, DefaultAshBlossomAndJoyousSpring);
        AddExecutor(ExecutorType.Activate, CardId.Dominus_Purge, DefaultAshBlossomAndJoyousSpring);
        AddExecutor(ExecutorType.Activate, CardId.CalledbytheGrave, DefaultCalledByTheGrave);
        AddExecutor(ExecutorType.Activate, CardId.Mulcharmy_Purulia, DefaultMaxxC);
        AddExecutor(ExecutorType.Activate, CardId.Mulcharmy_Fuwalos, DefaultMaxxC);
        AddExecutor(ExecutorType.Activate, CardId.MaxxG, DefaultMaxxC);
        AddExecutor(ExecutorType.Activate, CardId.Herald_of_the_Arc_Light, DefaultAshBlossomAndJoyousSpring);
        AddExecutor(ExecutorType.GoToBattlePhase, GoToBattlePhase);
        AddExecutor(ExecutorType.Activate, CardId.Neko_Cake, Activate2);
        AddExecutor(ExecutorType.Activate, CardId.Neko_Cookie, Activate2);
        AddExecutor(ExecutorType.Activate, CardId.Neko_Lollipop, Activate2);
        AddExecutor(ExecutorType.SpSummon, CardId.Gravity_Controller);
        AddExecutor(ExecutorType.SpSummon, CardId.LinkSpider);
        AddExecutor(ExecutorType.SpSummon, CardId.Neko_Link, SpNekoLinkII);
        AddExecutor(ExecutorType.Activate, CardId.Obedience_Schooled, ActivateObedienceSchooled);
        AddExecutor(ExecutorType.Activate, CardId.One_for_One, Summon);
        AddExecutor(ExecutorType.Activate, CardId.Neko_Sycro_Cake, Activate);
        AddExecutor(ExecutorType.Activate, CardId.Neko_Sycro_Cookie, Activate);
        AddExecutor(ExecutorType.Activate, CardId.Neko_Sycro_Lollipop, Activate);
        AddExecutor(ExecutorType.Activate, CardId.Linkuriboh, ActivateLinkuriboh);
        AddExecutor(ExecutorType.Activate, CardId.Shamisen_Samsara_Sorrowcat, ActivateShamisenSamsaraSorrowcat);
        AddExecutor(ExecutorType.Activate, CardId.Neko_Link, ActivateNekoLink);
        AddExecutor(ExecutorType.Activate, CardId.Neko_Field, ActivateNekoField);
        AddExecutor(ExecutorType.SpSummon, CardId.Herald_of_the_Arc_Light, SPHeraldoftheArcLight);
        AddExecutor(ExecutorType.Activate, CardId.Neko_Quick, ActivateNekoQuick);
        AddExecutor(ExecutorType.SpSummon, CardId.Shamisen_Samsara_Sorrowcat, SPShamisenSamsaraSorrowcat);
        AddExecutor(ExecutorType.SpSummon, CardId.Neko_Sycro_Cake, SPNekoSycroCake);
        AddExecutor(ExecutorType.SpSummon, CardId.Neko_Sycro_Lollipop, SPNekoSycroLollipop);
        AddExecutor(ExecutorType.SpSummon, CardId.Neko_Sycro_Cookie, SPNekoSycroCookie);
        AddExecutor(ExecutorType.Activate, CardId.Neko_Marshmallow, ActivateNekoMarshmallowII);
        AddExecutor(ExecutorType.Summon, CardId.Neko_Cake, Summon);
        AddExecutor(ExecutorType.Summon, CardId.Neko_Cookie, Summon);
        AddExecutor(ExecutorType.Summon, CardId.Neko_Lollipop, Summon);
        AddExecutor(ExecutorType.Activate, CardId.Neko_Marshmallow, ActivateNekoMarshmallow);
        AddExecutor(ExecutorType.SpSummon, CardId.Neko_Cake, SpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.Neko_Cookie, SpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.Neko_Lollipop, SpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.Neko_Link, SpNekoLink);
        AddExecutor(ExecutorType.SpellSet, CardId.Neko_Quick);
        AddExecutor(ExecutorType.SpellSet, CardId.Infinite_Impermanence);
        AddExecutor(ExecutorType.SpellSet, CardId.Dominus_Purge);
        AddExecutor(ExecutorType.SpellSet, CardId.CalledbytheGrave);
        AddExecutor(ExecutorType.SpSummon, CardId.Linkuriboh, SPLinkuriboh);
        AddExecutor(ExecutorType.Activate, CardId.Neko_Field_II, ActivateNekoFieldII);
        AddExecutor(ExecutorType.SpSummon, CardId.Neko_Sycro_Cake, SPSycro);
        AddExecutor(ExecutorType.SpSummon, CardId.Neko_Sycro_Lollipop, SPSycro);
        AddExecutor(ExecutorType.SpSummon, CardId.Neko_Sycro_Cookie, SPSycro);
    }
}
