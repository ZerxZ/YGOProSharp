using WindBot;
using WindBot.Game.AI.Lua;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.SinglePlayer;
using Burn = WindBot.Game.AI.Decks.BurnExecutor.CardId;
using OldSchool = WindBot.Game.AI.Decks.OldSchoolExecutor.CardId;

namespace YGOProSharp.Tests;

public sealed class WindBotRealDeckTests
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

    private static LocalDuelResources LoadAssets(IOcgRuntime runtime)
    {
        var root = FindRepositoryRoot();
        string assets = Environment.GetEnvironmentVariable("YGO_TEST_ASSETS")
            ?? Path.Combine(root, "YGOProSharp.Cli", "bin", "Release", "net10.0");
        var db = Path.Combine(assets, "cards.cdb");
        Assert.SkipUnless(File.Exists(db), $"缺少 {db}，可通过 YGO_TEST_ASSETS 指定实卡资源目录。");
        string[] scripts = ["constant.lua", "utility.lua", $"c{OldSchool.DoubleSummon}.lua", $"c{Burn.ThunderShort}.lua",
            $"c{Burn.MagicCylinder}.lua", $"c{Burn.TremendousFire}.lua", $"c{Burn.DarkRoomofNightmare}.lua"];
        foreach (string script in scripts)
            Assert.SkipUnless(File.Exists(Path.Combine(assets, "script", script)), $"实卡资源缺少 script/{script}。");
        var manager = new SqliteCardDatabaseManager();
        var cards = manager.LoadCards([db]);
        var names = manager.LoadNamedCards(db);
        runtime.Initialize(new OcgRuntimeOptions(assets, "script", "cards.cdb",
            new RepositoryCardDataProvider(cards), new FileScriptProvider(assets, "script")));

        return new(runtime.DuelFactory, cards, names);
    }

    // 仅调整内置卡组顺序。每张起手卡都从原卡组扣除，防止意外多放一张。
    private static YdkDeckData FixedOrder(string name, params int[] first)
    {
        var path = Path.Combine(FindRepositoryRoot(), "YGOProSharp.WindBot", "Decks", $"AI_{name}.ydk");
        var deck = YdkSerializer.LoadFile(path);
        var remaining = deck.Main.ToList();
        foreach (int code in first)
            Assert.True(remaining.Remove(code), $"{name} 缺少 {code}");
        return deck with { Main = [.. first, .. remaining] };
    }

    private static AgentObservation Play(bool managed, string executor, int lp, bool summon, params int[] opening)
    {
        using IOcgRuntime runtime = managed ? new EgoOcgRuntime() : new NativeOcgRuntime();
        var resources = LoadAssets(runtime);
        var player = FixedOrder("OldSchool", OldSchool.LusterDragon, OldSchool.InsectKnight, OldSchool.ArchfiendSoldier,
            OldSchool.GeneWarpedWarwolf, OldSchool.Frostosaurus);
        var deckName = executor;
        if (executor.StartsWith("ExampleOldSchool.", StringComparison.Ordinal))
        {
            deckName = "OldSchool";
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
        var bot = new WindBotInfo { Deck = executor, DeckData = FixedOrder(deckName, opening), Hand = 1, Chat = false };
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FullDeckDuelFinishesWithBattleTrapAndNoRetries(bool managed)
    {
        using IOcgRuntime runtime = managed ? new EgoOcgRuntime() : new NativeOcgRuntime();
        var resources = LoadAssets(runtime);
        var options = new ServerOptions
        {
            EnableNetworkListener = false,
            Game = new GameOptions { NoCheckDeck = true, NoShuffleDeck = true, GameTimer = 0, StartLp = 8000 }
        };
        using var host = new YGOProSharpServerHost(resources.DuelFactory, resources.Cards, options);
        using var bots = new WindBotService(resources.BotOptions);
        host.StartEmbedded();
        // 两席各自只统计重试，公开连锁和伤害从一个席位取一次，避免重复计数。
        using var first = host.CreateLocalTransport();
        using var second = host.CreateLocalTransport();
        int turns = 0, retries = 0, reason = -1, winner = -1;
        var chains = new List<int>();
        var damage = new List<(int Turn, int Side, int Amount)>();
        first.DataReceived += CountRetry;
        second.DataReceived += CountRetry;
        void CountRetry(byte[] packet)
        {
            if (packet.Length >= 2 && packet[0] == (byte)StocMessage.GameMsg && packet[1] == (byte)GameMessage.Retry)
                retries++;
        }
        first.DataReceived += packet =>
        {
            if (packet.Length < 2 || packet[0] != (byte)StocMessage.GameMsg)
                return;
            switch ((GameMessage)packet[1])
            {
                case GameMessage.NewTurn:
                    turns++;
                    break;
                case GameMessage.Damage:
                    damage.Add((turns, packet[2], BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(3))));
                    break;
                case GameMessage.Win:
                    winner = packet[2];
                    reason = packet[3];
                    break;
                case GameMessage.Chaining:
                    chains.Add(BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(2)));
                    break;
            }
        };
        using var old = bots.CreateLocalClient(new WindBotInfo
        {
            Name = "OldSchool", Hand = 1, Chat = false, Deck = "OldSchool",
            DeckData = FixedOrder("OldSchool", OldSchool.AlexandriteDragon, OldSchool.GeneWarpedWarwolf,
                OldSchool.DoubleSummon, OldSchool.Fissure, OldSchool.Fissure, OldSchool.LusterDragon)
        }, first, (int)options.ClientVersion);
        old.Tick();
        host.Tick();
        old.Tick();
        using var burn = bots.CreateLocalClient(new WindBotInfo
        {
            Name = "Burn", Hand = 2, Chat = false, Deck = "Burn",
            DeckData = FixedOrder("Burn", Burn.MagicCylinder, Burn.TremendousFire, Burn.TremendousFire,
                Burn.DarkRoomofNightmare, Burn.ThunderShort, Burn.TremendousFire)
        }, second, (int)options.ClientVersion);
        for (int i = 0; i < 1500 && reason < 0; ++i)
        {
            old.Tick();
            burn.Tick();
            host.Tick();
        }
        // Burn 先攻。火炎地狱同时伤害双方，魔法筒只伤害攻击方，两种情况都要追加 300 点。
        Assert.Contains(Burn.MagicCylinder, chains);
        Assert.Equal(5, chains.Count(code => code == Burn.DarkRoomofNightmare)); // 首次发动和四次诱发
        Assert.Equal([1, 1, 2, 3], damage.Where(d => d.Side == 1 && d.Amount == 300).Select(d => d.Turn));
        // 第二回合被无效的攻击者在第四回合也能正常攻击。
        Assert.Equal([1900, 2000, 2000], damage.Where(d => d.Turn == 4 && d.Side == 0).Select(d => d.Amount).Order());
        Assert.Equal(4, turns);
        Assert.Equal(1, winner);
        Assert.Equal(1, reason);
        Assert.Equal(0, retries);
    }
}
