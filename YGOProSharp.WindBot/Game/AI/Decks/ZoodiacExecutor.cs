namespace WindBot.Game.AI.Decks;

[Deck("Zoodiac", "AI_Zoodiac")]
internal partial class ZoodiacExecutor : DefaultExecutor
{
    public ZoodiacExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        // Quick spells
        AddExecutor(ExecutorType.Activate, CardId.HarpiesFeatherDuster);
        AddExecutor(ExecutorType.Activate, CardId.InterruptedKaijuSlumber, DefaultInterruptedKaijuSlumber);
        AddExecutor(ExecutorType.Activate, CardId.DarkHole, DefaultDarkHole);

        AddExecutor(ExecutorType.SpSummon, CardId.GamecieltheSeaTurtleKaiju, DefaultKaijuSpsummon);
        AddExecutor(ExecutorType.SpSummon, CardId.KumongoustheStickyStringKaiju, DefaultKaijuSpsummon);
        AddExecutor(ExecutorType.SpSummon, CardId.GadarlatheMysteryDustKaiju, DefaultKaijuSpsummon);
        AddExecutor(ExecutorType.SpSummon, CardId.RadiantheMultidimensionalKaiju, DefaultKaijuSpsummon);
        AddExecutor(ExecutorType.SpSummon, CardId.JizukirutheStarDestroyingKaiju, DefaultKaijuSpsummon);

        AddExecutor(ExecutorType.Activate, CardId.Terraforming);
        AddExecutor(ExecutorType.Activate, CardId.MagicalMeltdown);
        AddExecutor(ExecutorType.Activate, CardId.FireFormationTenki, FireFormationTenkiEffect);
        AddExecutor(ExecutorType.Activate, CardId.ZoodiacBarrage, ZoodiacBarrageEffect);
        AddExecutor(ExecutorType.Activate, CardId.DaigustoEmeral, DaigustoEmeralEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.PhotonThrasher, PhotonThrasherSummon);

        AddExecutor(ExecutorType.SpSummon, CardId.Number39Utopia, DefaultNumberS39UtopiaTheLightningSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.NumberS39UtopiatheLightning);
        AddExecutor(ExecutorType.Activate, CardId.NumberS39UtopiatheLightning, DefaultNumberS39UtopiaTheLightningEffect);

        AddExecutor(ExecutorType.Activate, CardId.InvokedMechaba, DefaultTrap);

        AddExecutor(ExecutorType.Activate, RatpierMaterialEffect);

        AddExecutor(ExecutorType.Activate, CardId.Drident, DridentEffect);
        AddExecutor(ExecutorType.Activate, CardId.Broadbull, BroadbullEffect);
        AddExecutor(ExecutorType.Activate, CardId.Tigermortar, TigermortarEffect);
        AddExecutor(ExecutorType.Activate, CardId.Chakanine, ChakanineEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.Chakanine, ChakanineSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.Tigermortar, TigermortarSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.Broadbull, BroadbullSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.Drident, DridentSummon);

        AddExecutor(ExecutorType.Summon, CardId.Ratpier);
        AddExecutor(ExecutorType.Activate, CardId.Ratpier, RatpierEffect);
        AddExecutor(ExecutorType.Summon, CardId.Thoroughblade);
        AddExecutor(ExecutorType.Activate, CardId.Thoroughblade, RatpierEffect);
        AddExecutor(ExecutorType.Summon, CardId.AleisterTheInvoker);
        AddExecutor(ExecutorType.Activate, CardId.AleisterTheInvoker, AleisterTheInvokerEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.DaigustoEmeral, DaigustoEmeralSummon);

        AddExecutor(ExecutorType.SpSummon, CardId.Broadbull, BroadbullXYZSummon);

        AddExecutor(ExecutorType.Activate, CardId.MonsterReborn, MonsterRebornEffect);

        AddExecutor(ExecutorType.SpSummon, CardId.PhotonThrasher);
        AddExecutor(ExecutorType.Summon, CardId.Whiptail);

        AddExecutor(ExecutorType.Activate, CardId.Invocation, InvocationEffect);

        AddExecutor(ExecutorType.Activate, CardId.Whiptail, WhiptailEffect);

        AddExecutor(ExecutorType.Activate, CardId.ZoodiacCombo, ZoodiacComboEffect);

        AddExecutor(ExecutorType.SpellSet, CardId.ZoodiacCombo);

        AddExecutor(ExecutorType.Repos, MonsterRepos);
    }
}
