using WindBot;
using WindBot.Game.AI.Lua;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.SinglePlayer;
using static YGOProSharp.Tests.TestSupport.RealDeckDuel;
using Cyber = WindBot.Game.AI.Decks.CyberDragonExecutor.CardId;
using Yubel = WindBot.Game.AI.Decks.YubelExecutor.CardId;
using Burn = WindBot.Game.AI.Decks.BurnExecutor.CardId;
using OldSchool = WindBot.Game.AI.Decks.OldSchoolExecutor.CardId;

namespace YGOProSharp.Tests;

public sealed partial class WindBotRealDeckTests
{
    [Theory]
    [InlineData(true, "OldSchool")]
    [InlineData(false, "OldSchool")]
    [InlineData(true, "ExampleOldSchool.lua")]
    [InlineData(false, "ExampleOldSchool.lua")]
    [InlineData(true, "ExampleOldSchool.ers")]
    [InlineData(false, "ExampleOldSchool.ers")]
    public void OldSchoolUsesDoubleSummonToTributeForLethal(bool managed, string executor)
    {
        var result = Play(managed, executor, 2500, false, OldSchool.AlexandriteDragon, OldSchool.Frostosaurus,
            OldSchool.DoubleSummon, OldSchool.Fissure, OldSchool.Fissure, OldSchool.SwordsOfRevealingLight);
        Assert.Equal("Defeat", result.DuelResult);
        Assert.Contains(result.OpponentSide.MonsterZone, card => card.Code == OldSchool.Frostosaurus);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OldSchoolKeepsTwoAttackersInsteadOfTradingThemForOne(bool managed)
    {
        var result = Play(managed, "OldSchool", 3900, false, OldSchool.AlexandriteDragon, OldSchool.Frostosaurus,
            OldSchool.DoubleSummon, OldSchool.GeneWarpedWarwolf, OldSchool.Fissure, OldSchool.SwordsOfRevealingLight);
        Assert.Equal("Defeat", result.DuelResult);
        Assert.Contains(result.OpponentSide.MonsterZone, card => card.Code == OldSchool.AlexandriteDragon);
        Assert.Contains(result.OpponentSide.MonsterZone, card => card.Code == OldSchool.GeneWarpedWarwolf);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BurnTakesLethalWithoutSelfDamageAgainstOneMonster(bool managed)
    {
        var result = Play(managed, "Burn", 400, true, Burn.TremendousFire, Burn.ThunderShort,
            Burn.LavaGolem, Burn.LavaGolem, Burn.LavaGolem, Burn.SwordsOfRevealingLight);
        Assert.Equal("Defeat", result.DuelResult);
        Assert.Equal(400, result.OpponentSide.LifePoints);
    }

    private static AgentObservation Play(bool managed, string executor, int lp, bool summon, params int[] opening)
    {
        using IOcgRuntime runtime = managed ? new EgoOcgRuntime() : new NativeOcgRuntime();
        var player = FixedOrder("OldSchool", OldSchool.LusterDragon, OldSchool.InsectKnight, OldSchool.ArchfiendSoldier,
            OldSchool.GeneWarpedWarwolf, OldSchool.Frostosaurus);
        bool scripted = executor.StartsWith("ExampleOldSchool.", StringComparison.Ordinal);
        var deck = FixedOrder(scripted ? "OldSchool" : executor, opening);
        var resources = LoadAssets(runtime, player, deck);
        if (scripted)
        {
            bool ers = executor.EndsWith(".ers", StringComparison.Ordinal);
            Assert.SkipUnless(!ers || NLuaRuntime.Instance.IsEraScriptAvailable, "本机未提供 EraScript 编译器。");
            string script = ers ? """
                deck("ExampleOldSchool")
                    add_rule_group("OldSchoolSummonPlan")
                    add_rule_group("OldSchoolMonsters")
                deck_end()
                """ : File.ReadAllText(Path.Combine(FindRepositoryRoot(), "YGOProSharp.WindBot", "Decks", "Lua", executor));
            resources = resources with
            {
                BotOptions = new WindBotRuntimeOptions
                {
                    CardRepository = resources.BotOptions.CardRepository,
                    LuaRuntime = NLuaRuntime.Instance,
                    LuaScriptProvider = new InMemoryLuaDeckScriptProvider().Add(executor, script),
                    ThrowOnLuaScriptError = true
                }
            };
        }
        var bot = new WindBotInfo { Deck = executor, DeckData = deck, Hand = 1, Chat = false };
        using var duel = LocalDuel.Create(resources,
            new GameOptions { NoCheckDeck = true, NoShuffleDeck = true, StartLp = lp });
        duel.Start(player, bot);
        for (int i = 0; i < 300 && !duel.IsEnded && duel.View.TurnCount < 3; i++)
        {
            var view = duel.Tick();
            Assert.DoesNotContain(view.OpponentSide.Hand, card => card.Code != 0);
            if (view.PendingPrompt is not { } prompt)
                continue;
            int pick = prompt.PromptType == "rock_paper_scissors" ? 1 : 0;
            if (prompt.PromptType == "select_idle_cmd")
            {
                pick = prompt.Choices.First(c => c.Kind == (summon ? "summon" : "to_end_phase")).ActionIndex;
                summon = false;
            }
            var result = duel.SubmitAction(prompt.PromptId, pick);
            Assert.True(result.Success, result.Message);
        }
        Assert.Equal(2, duel.View.TurnCount);
        return duel.View;
    }

    // 固定猜拳结果。Burn 选择先攻，挑战者在第二回合开始展开。
    private static WindBotInfo Challenger(string name, params int[] opening) => new()
    {
        Name = name, Deck = "AI_" + name, Hand = 1, Chat = false,
        DeckData = FixedOrder(name, opening),
        Strategy = name == "Yubel" ? YubelStrategy.Create() : null
    };

    private static WindBotInfo BurnStarter(bool withTrap = false) => new()
    {
        Name = "Burn", Deck = "AI_Burn", Hand = 2, Chat = false,
        DeckData = withTrap
            ? FixedOrder("Burn", Burn.MagicCylinder, Burn.TremendousFire, Burn.TremendousFire,
                Burn.DarkRoomofNightmare, Burn.ThunderShort, Burn.TremendousFire)
            : FixedOrder("Burn", Burn.TremendousFire, Burn.TremendousFire, Burn.TremendousFire,
                Burn.LavaGolem, Burn.LavaGolem, Burn.LavaGolem, Burn.ThunderShort, Burn.ThunderShort)
    };

    [Fact]
    public void FullDeckDuelFinishesWithBattleTrapAndNoRetries()
    {
        var old = Challenger("OldSchool", OldSchool.AlexandriteDragon, OldSchool.GeneWarpedWarwolf,
            OldSchool.DoubleSummon, OldSchool.Fissure, OldSchool.Fissure, OldSchool.LusterDragon);
        var events = Compare(old, BurnStarter(withTrap: true), finalTurn: 4);
        var chains = events.Where(e => e.Kind == GameMessage.Chaining).Select(e => e.Value).ToList();
        var damage = events.Where(e => e.Kind == GameMessage.Damage).ToList();
        Assert.Contains(Burn.MagicCylinder, chains);
        Assert.Equal(5, chains.Count(code => code == Burn.DarkRoomofNightmare)); // 首次发动和四次诱发
        Assert.Equal([1, 1, 2, 3], damage.Where(e => e.Player == 1 && e.Value == 300).Select(e => e.Turn));
        // 第二回合被无效的攻击者在第四回合也能正常攻击。
        Assert.Equal([1900, 2000, 2000], damage.Where(e => e.Turn == 4 && e.Player == 0).Select(e => e.Value).Order());
    }

    [Fact]
    public void BlueEyesAlternativeKeepsItsPrintedCodeAfterRevealingWhiteDragon()
    {
        const int white = 89631139, alternative = 38517737, silver = 87025064, returnLords = 6853254;
        var blue = Challenger("BlueEyes", white, alternative, silver, silver, returnLords, returnLords, white, white);
        var events = Compare(blue, BurnStarter(), finalTurn: 6);
        Assert.Contains(new PublicEvent(2, GameMessage.SpSummoning, 1, alternative), events);
        Assert.Equal([2, 4, 6], events.Where(e => e is { Kind: GameMessage.Damage, Player: 0, Value: 3000 }).Select(e => e.Turn));
    }

    [Fact]
    public void PowerBondChoosesCyberEndForLethalWithThreeHandMaterials()
    {
        var cyber = Challenger("CyberDragon", Cyber.CyberDragon, Cyber.CyberDragon, Cyber.CyberDragon,
            Cyber.PowerBond, Cyber.CyberLaserDragon, Cyber.CyberBarrierDragon);
        var events = Compare(cyber, BurnStarter(), finalTurn: 2);
        Assert.Contains(new PublicEvent(2, GameMessage.Chaining, 1, Cyber.PowerBond), events);
        Assert.Contains(new PublicEvent(2, GameMessage.SpSummoning, 1, Cyber.CyberEndDragon), events);
        Assert.Contains(new PublicEvent(2, GameMessage.Damage, 0, 8000), events);
    }

    [Fact]
    public void CyberTwinFusesFromHandAndAttacksTwice()
    {
        var cyber = Challenger("CyberDragon", Cyber.CyberDragon, Cyber.CyberDragon, Cyber.Polymerization,
            Cyber.CyberLaserDragon, Cyber.CyberBarrierDragon, Cyber.EvolutionBurst, Cyber.EvolutionBurst);
        var events = Compare(cyber, BurnStarter(), finalTurn: 4);
        Assert.Contains(new PublicEvent(2, GameMessage.Chaining, 1, Cyber.Polymerization), events);
        Assert.Contains(new PublicEvent(2, GameMessage.SpSummoning, 1, Cyber.CyberTwinDragon), events);
        Assert.Equal([2800, 2800], events.Where(e => e is { Turn: 2, Kind: GameMessage.Damage, Player: 0 }).Select(e => e.Value));
    }

    [Theory]
    [InlineData(Yubel.TERRAFORMING, true)]
    [InlineData(Yubel.TERRAFORMING, false)]
    [InlineData(Yubel.SPIRIT_GATES, false)]
    public void YubelSearchLeadsToContactFusionAndSurvivesLavaGolem(int search, bool withMaxxC)
    {
        const int ash = 14558127, maxxC = 23434538;
        var yubel = withMaxxC
            ? Challenger("Yubel", search, ash, ash, maxxC, maxxC, ash)
            : Challenger("Yubel", search, ash, ash, ash, Yubel.ABOMINABLE_CHAMBER, Yubel.FIENDSMITHS_PARADISE);
        int phantomTurn = search == Yubel.SPIRIT_GATES ? 4 : 2;
        var events = Compare(yubel, BurnStarter(), finalTurn: phantomTurn + 2);
        Assert.Contains(new PublicEvent(2, GameMessage.Chaining, 1, search), events);
        Assert.Contains(new PublicEvent(2, GameMessage.SpSummoning, 1, Yubel.NECROQUIP), events);
        Assert.Contains(new PublicEvent(phantomTurn, GameMessage.SpSummoning, 1, Yubel.PHANTOM_OF_YUBEL), events);
        Assert.Contains(new PublicEvent(phantomTurn + 1, GameMessage.SpSummoning, 1, Burn.LavaGolem), events);
        if (search == Yubel.TERRAFORMING)
            Assert.Contains(new PublicEvent(2, GameMessage.SpSummoning, 1, Yubel.YUBEL_TERROR_INCARNATE), events);
        if (withMaxxC)
        {
            Assert.Equal(new PublicEvent(1, GameMessage.Chaining, 1, maxxC), events[1]);
            Assert.Contains(new PublicEvent(3, GameMessage.Chaining, 1, Yubel.FIENDSMITHS_REQUIEM), events);
        }
    }
}
