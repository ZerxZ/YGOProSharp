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
    [InlineData(false, "ExampleOldSchool.lua")]
    [InlineData(true, "ExampleOldSchool.ers")]
    public void OldSchoolUsesDoubleSummonToTributeForLethal(bool managed, string script) =>
        Assert.All(new[] { "OldSchool", script }, executor => CheckDoubleSummon(managed, executor));

    private static void CheckDoubleSummon(bool managed, string executor)
    {
        var result = Play(managed, executor, 2500, false, OldSchool.AlexandriteDragon, OldSchool.Frostosaurus,
            OldSchool.DoubleSummon, OldSchool.Fissure, OldSchool.Fissure, OldSchool.SwordsOfRevealingLight);
        Assert.Equal("Defeat", result.DuelResult);
        Assert.Contains(result.OpponentSide.MonsterZone, card => card.Code == OldSchool.Frostosaurus);
    }

    [Fact]
    public void OldSchoolKeepsTwoAttackersInsteadOfTradingThemForOne()
    {
        var result = Play(managed: true, "OldSchool", 3900, false, OldSchool.AlexandriteDragon, OldSchool.Frostosaurus,
            OldSchool.DoubleSummon, OldSchool.GeneWarpedWarwolf, OldSchool.Fissure, OldSchool.SwordsOfRevealingLight);
        Assert.Equal("Defeat", result.DuelResult);
        Assert.Contains(result.OpponentSide.MonsterZone, card => card.Code == OldSchool.AlexandriteDragon);
        Assert.Contains(result.OpponentSide.MonsterZone, card => card.Code == OldSchool.GeneWarpedWarwolf);
    }

    [Fact]
    public void BurnTakesLethalWithoutSelfDamageAgainstOneMonster()
    {
        var result = Play(managed: true, "Burn", 400, true, Burn.TremendousFire, Burn.ThunderShort,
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
        var partner = Challenger("OldSchool", OldSchool.AlexandriteDragon, OldSchool.LusterDragon,
            OldSchool.InsectKnight, OldSchool.ArchfiendSoldier, OldSchool.LusterDragon, OldSchool.InsectKnight);
        partner.Name = "OldSchool2";
        VerifySingleRemoval(partner);
        VerifyTagBattle(partner);
    }

    private static void VerifySingleRemoval(WindBotInfo rival)
    {
        var lead = Challenger("OldSchool", OldSchool.DoubleSummon, OldSchool.LusterDragon,
            OldSchool.InsectKnight, OldSchool.DarkHole, OldSchool.Fissure, OldSchool.GeneWarpedWarwolf);
        lead.Hand = 2;
        var events = CompareSeats(rival, lead);
        // 对手只剩一只紫翠玉龙。用地割可以留下己方的下级一起直攻。
        Assert.Contains(new PublicEvent(3, GameMessage.Chaining, 0, OldSchool.Fissure), events);
        Assert.DoesNotContain(new PublicEvent(3, GameMessage.Chaining, 0, OldSchool.DarkHole), events);
        Assert.Equal(2, events.Count(e => e is { Turn: 3, Kind: GameMessage.Damage, Player: 1 }));
    }

    private static void VerifyTagBattle(WindBotInfo partner)
    {
        var removal = Challenger("OldSchool", OldSchool.DarkHole, OldSchool.Fissure, OldSchool.GeneWarpedWarwolf,
            OldSchool.LusterDragon, OldSchool.InsectKnight, OldSchool.Frostosaurus);
        var defender = BurnStarter();
        defender.Name = "Burn2";
        defender.DeckData = FixedOrder("Burn", Burn.ReflectBounder, Burn.LavaGolem, Burn.LavaGolem,
            Burn.LavaGolem, Burn.ThunderShort, Burn.ThunderShort);
        // 先让解场手出牌。第四回合换人后，反射伤害先结算，之后才是战斗伤害和自毁效果。
        var reflected = CompareSeats(removal, partner, BurnStarter(withTrap: true), defender);
        Assert.Equal(2, reflected.Count(e => e == new PublicEvent(4, GameMessage.Chaining, 0, Burn.ReflectBounder)));
        Assert.Equal([2000, 300, 300, 2000], reflected.Where(e => e is { Turn: 4, Kind: GameMessage.Damage })
            .Select(e => e.Value));
        Assert.Equal(new PublicEvent(5, GameMessage.Win, 0, 1), reflected[^1]);

        // 互换座位。第四回合用地割，放弃需要解放队友怪兽的上级召唤，改召下级一起直攻。
        var events = CompareSeats(partner, removal, BurnStarter(withTrap: true), defender);
        Assert.Contains(new PublicEvent(4, GameMessage.TagSwap, 1, 0), events);
        Assert.Contains(new PublicEvent(2, GameMessage.Summoning, 1, OldSchool.AlexandriteDragon), events);
        Assert.Contains(new PublicEvent(2, GameMessage.Chaining, 0, Burn.MagicCylinder), events);
        Assert.Contains(new PublicEvent(4, GameMessage.Chaining, 1, OldSchool.Fissure), events);
        Assert.DoesNotContain(new PublicEvent(4, GameMessage.Chaining, 1, OldSchool.DarkHole), events);
        Assert.Contains(new PublicEvent(4, GameMessage.Summoning, 1, OldSchool.GeneWarpedWarwolf), events);
        Assert.Equal(2, events.Count(e => e is { Turn: 4, Kind: GameMessage.Damage, Player: 0, Value: 2000 }));
        Assert.Equal(new PublicEvent(6, GameMessage.Win, 1, 1), events[^1]);

        // 对手先击破低攻怪，留下两只同名同攻的怪兽。换人后用槌击解场，保留队友的直攻机会。
        var pair = Challenger("OldSchool", OldSchool.AlexandriteDragon, OldSchool.LusterDragon,
            OldSchool.DoubleSummon, OldSchool.InsectKnight, OldSchool.ArchfiendSoldier, OldSchool.InsectKnight);
        var hammer = Challenger("OldSchool", OldSchool.HammerShot, OldSchool.GeneWarpedWarwolf,
            OldSchool.LusterDragon, OldSchool.InsectKnight, OldSchool.ArchfiendSoldier, OldSchool.Frostosaurus);
        hammer.Name = "Hammer";
        var tied = CompareSeats(pair, hammer, BurnStarter(withTrap: true), partner);
        Assert.Contains(new PublicEvent(2, GameMessage.Summoning, 1, OldSchool.AlexandriteDragon), tied);
        Assert.Contains(new PublicEvent(3, GameMessage.Summoning, 0, OldSchool.AlexandriteDragon), tied);
        Assert.Contains(new PublicEvent(4, GameMessage.Chaining, 1, OldSchool.HammerShot), tied);
        Assert.Equal(2, tied.Count(e => e is { Turn: 4, Kind: GameMessage.Damage, Player: 0, Value: 2000 }));
    }

    [Fact]
    [Trait("Requires", "CardAssets")]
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

    [Fact]
    public void YubelSearchLeadsToContactFusionAndSurvivesLavaGolem() =>
        Assert.All(new[] { Yubel.TERRAFORMING, Yubel.SPIRIT_GATES }, VerifyYubelSearch);

    private static void VerifyYubelSearch(int search)
    {
        const int ash = 14558127, maxxC = 23434538;
        bool terraforming = search == Yubel.TERRAFORMING;
        var yubel = terraforming
            ? Challenger("Yubel", search, ash, ash, maxxC, maxxC, ash)
            : Challenger("Yubel", search, ash, ash, ash, Yubel.ABOMINABLE_CHAMBER, Yubel.FIENDSMITHS_PARADISE);
        int phantomTurn = terraforming ? 2 : 4;
        var events = Compare(yubel, BurnStarter(), finalTurn: phantomTurn + 2);
        Assert.Contains(new PublicEvent(2, GameMessage.Chaining, 1, search), events);
        Assert.Contains(new PublicEvent(2, GameMessage.SpSummoning, 1, Yubel.NECROQUIP), events);
        Assert.Contains(new PublicEvent(phantomTurn, GameMessage.SpSummoning, 1, Yubel.PHANTOM_OF_YUBEL), events);
        Assert.Contains(new PublicEvent(phantomTurn + 1, GameMessage.SpSummoning, 1, Burn.LavaGolem), events);
        if (terraforming)
        {
            Assert.Contains(new PublicEvent(2, GameMessage.SpSummoning, 1, Yubel.YUBEL_TERROR_INCARNATE), events);
            Assert.Equal(new PublicEvent(1, GameMessage.Chaining, 1, maxxC), events[1]);
            Assert.Contains(new PublicEvent(3, GameMessage.Chaining, 1, Yubel.FIENDSMITHS_REQUIEM), events);
        }
    }
}
