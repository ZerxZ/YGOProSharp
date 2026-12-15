using WindBot;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.SinglePlayer;

namespace YGOProSharp.Tests.TestSupport;

/// <summary>用同一套实卡和脚本在 Classic 接口上对战。只比较两席公开的事件，忽略提示和选格等交互细节。</summary>
internal static class RealDeckDuel
{
    private const int Seed = 42;

    // 服务端建局使用当前时钟。测试固定内核和 Bot 的随机源，检索后的洗牌也必须可重放。
    private sealed class FixedSeedFactory(IDuelFactory factory) : IDuelFactory
    {
        public IDuelSession Create(uint seed) => factory.Create(Seed);
        public IDuelSession Create(ReadOnlySpan<uint> seedSequence) => factory.Create(seedSequence);
        public IDuelSession CreateLegacy(uint seed) => factory.CreateLegacy(Seed);
    }

    internal static LocalDuelResources LoadAssets(IOcgRuntime runtime, params YdkDeckData[] decks)
    {
        var root = FindRepositoryRoot();
        string assets = Environment.GetEnvironmentVariable("YGO_TEST_ASSETS")
            ?? Path.Combine(root, "YGOProSharp.Cli", "bin", "Release", "net10.0");
        var db = Path.Combine(assets, "cards.cdb");
        Assert.SkipUnless(File.Exists(db), $"缺少 {db}，可通过 YGO_TEST_ASSETS 指定实卡资源目录。");
        void RequireScript(string file) =>
            Assert.SkipUnless(File.Exists(Path.Combine(assets, "script", file)), $"实卡资源缺少 script/{file}。");
        RequireScript("constant.lua");
        RequireScript("utility.lua");
        RequireScript("procedure.lua");
        var manager = new SqliteCardDatabaseManager();
        var cards = manager.LoadCards([db]);
        foreach (int code in decks.SelectMany(d => d.Main.Concat(d.Extra)).Distinct())
        {
            Assert.SkipUnless(cards.TryGetCard(code, out var card), $"实卡资源缺少卡号 {code}。");
            if (!card.HasType(CardType.Normal) || card.HasType(CardType.Pendulum))
            {
                // 与两个内核一致，异画卡复用原版脚本，规则同名卡仍需自己的脚本。
                int scriptCode = NamedCard.IsAltartAlias(code, card.Alias) ? card.Alias : code;
                RequireScript($"c{scriptCode}.lua");
            }
        }
        var names = manager.LoadNamedCards(db);
        runtime.Initialize(new OcgRuntimeOptions(assets, "script", "cards.cdb",
            new RepositoryCardDataProvider(cards), new FileScriptProvider(assets, "script")));

        return new(new FixedSeedFactory(runtime.DuelFactory), cards,
            new WindBotRuntimeOptions { CardRepository = names, Random = new Random(Seed) });
    }

    // 仅调整内置卡组顺序。每张起手卡都从原卡组扣除，防止意外多放一张。
    internal static YdkDeckData FixedOrder(string name, params int[] first)
    {
        var path = Path.Combine(FindRepositoryRoot(), "YGOProSharp.WindBot", "Decks", $"AI_{name}.ydk");
        var deck = YdkSerializer.LoadFile(path);
        var remaining = deck.Main.ToList();
        foreach (int code in first)
            Assert.True(remaining.Remove(code), $"{name} 缺少 {code}");
        return deck with { Main = [.. first, .. remaining] };
    }

    internal readonly record struct PublicEvent(int Turn, GameMessage Kind, int Player, int Value);

    internal static IReadOnlyList<PublicEvent> Compare(WindBotInfo challenger, WindBotInfo starter, int finalTurn)
    {
        List<PublicEvent> reference;
        using (var native = new NativeOcgRuntime())
            reference = Run(native, challenger, starter);
        using var managed = new EgoOcgRuntime();
        var actual = Run(managed, challenger, starter);
        Assert.Equal(reference, actual);
        Assert.Equal(new PublicEvent(finalTurn, GameMessage.Win, 1, 1), actual[^1]);
        return actual;
    }

    private static List<PublicEvent> Run(IOcgRuntime runtime, WindBotInfo challenger, WindBotInfo starter)
    {
        int logStart = TestLog.Provider.Records.Count;
        var resources = LoadAssets(runtime, challenger.DeckData, starter.DeckData);
        var options = new ServerOptions
        {
            EnableNetworkListener = false,
            Game = new GameOptions { NoCheckDeck = true, NoShuffleDeck = true, GameTimer = 0, StartLp = 8000 }
        };
        using var host = new YGOProSharpServerHost(resources.DuelFactory, resources.Cards, options);
        using var bots = new WindBotService(resources.BotOptions);
        host.StartEmbedded();
        using var first = host.CreateLocalTransport();
        using var second = host.CreateLocalTransport();
        int turn = 0, retries = 0;
        var events = new List<PublicEvent>();

        // 两席都检查重试，公开事件只从一席读取，避免重复计数。
        void Observe(byte[] packet, bool primary)
        {
            if (packet.Length < 2 || packet[0] != (byte)StocMessage.GameMsg)
                return;
            var kind = (GameMessage)packet[1];
            if (kind == GameMessage.Retry)
                retries++;
            if (!primary)
                return;
            switch (kind)
            {
                case GameMessage.NewTurn:
                    events.Add(new(++turn, kind, packet[2], 0));
                    break;
                case GameMessage.Summoning:
                case GameMessage.SpSummoning:
                case GameMessage.FlipSummoning:
                case GameMessage.Chaining:
                    int cardCode = BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(2));
                    // 发动代价可能让卡片换区，连锁比较发动时的控制者。
                    int player = kind == GameMessage.Chaining ? packet[10] : packet[6];
                    events.Add(new(turn, kind, player, cardCode));
                    break;
                case GameMessage.Damage:
                case GameMessage.Recover:
                case GameMessage.PayLpCost:
                    events.Add(new(turn, kind, packet[2], BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(3))));
                    break;
                case GameMessage.Win:
                    events.Add(new(turn, kind, packet[2], packet[3]));
                    break;
            }
        }
        first.DataReceived += packet => Observe(packet, true);
        second.DataReceived += packet => Observe(packet, false);
        using var left = bots.CreateLocalClient(challenger, first, (int)options.ClientVersion);
        left.Tick();
        host.Tick();
        left.Tick();
        using var right = bots.CreateLocalClient(starter, second, (int)options.ClientVersion);
        for (int tick = 0; tick < 1500 && events.LastOrDefault().Kind != GameMessage.Win; tick++)
        {
            left.Tick();
            right.Tick();
            host.Tick();
        }
        string match = $"{runtime.GetType().Name} {challenger.Name} vs {starter.Name}";
        TestContext.Current.TestOutputHelper?.WriteLine($"{match}  回合 {turn}，事件 {events.Count}，重试 {retries}");
        Assert.DoesNotContain(TestLog.Provider.Records.Skip(logStart), log => log.Level >= LogLevel.Error);
        Assert.Equal(0, retries);
        Assert.True(events.LastOrDefault().Kind == GameMessage.Win,
            $"{match} 未在 1500 步内结束，最后事件为 {events.LastOrDefault()}。");
        return events;
    }
}
