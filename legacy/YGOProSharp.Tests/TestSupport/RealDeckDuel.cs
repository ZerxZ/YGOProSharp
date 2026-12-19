using WindBot;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.SinglePlayer;
using OldSchool = WindBot.Game.AI.Decks.OldSchoolExecutor.CardId;

namespace YGOProSharp.Tests.TestSupport;

/// <summary>用同一套实卡和脚本在 Classic 接口上对战。只比较公开事件，忽略提示和选格等交互细节。</summary>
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
        var actual = CompareSeats(challenger, starter);
        Assert.Equal(new PublicEvent(finalTurn, GameMessage.Win, 1, 1), actual[^1]);
        return actual;
    }

    internal static IReadOnlyList<PublicEvent> CompareSeats(params WindBotInfo[] seats)
    {
        Assert.True(seats.Length is 2 or 4);
        List<PublicEvent> reference;
        using (var native = new NativeOcgRuntime())
            reference = Run(native, seats);
        using var managed = new EgoOcgRuntime();
        var actual = Run(managed, seats);
        Assert.Equal(reference, actual);
        return actual;
    }

    private static List<PublicEvent> Run(IOcgRuntime runtime, WindBotInfo[] seats) =>
        Run(LoadAssets(runtime, seats.Select(s => s.DeckData).ToArray()), seats, runtime.GetType().Name);

    internal static List<PublicEvent> Run(LocalDuelResources resources, WindBotInfo[] seats, string label)
    {
        int logStart = TestLog.Provider.Records.Count;
        bool tag = seats.Length == 4;
        var options = new ServerOptions
        {
            EnableNetworkListener = false,
            Game = new GameOptions { Mode = tag ? 2 : 0, NoCheckDeck = true, NoShuffleDeck = true, GameTimer = 0, StartLp = 8000 }
        };
        using var host = new YGOProSharpServerHost(resources.DuelFactory, resources.Cards, options);
        using var bots = new WindBotService(new WindBotRuntimeOptions
        {
            CardRepository = resources.BotOptions.CardRepository, Random = new Random(Seed)
        });
        host.StartEmbedded();
        int turn = 0, retries = 0;
        var events = new List<PublicEvent>();
        var acted = new bool[seats.Length];
        var chain = new Dictionary<byte, PublicEvent>();
        PublicEvent? solving = null, friendly = null;
        int destroyed = 0;
        string match = $"{label} {string.Join(" / ", seats.Select(s => s.Name))}";

        // 每席只计重试和是否收到过行动询问。公开事件从同一席读取，避免重复计数。
        void Observe(byte[] packet, int seat)
        {
            if (packet.Length < 2 || packet[0] != (byte)StocMessage.GameMsg)
                return;
            var kind = (GameMessage)packet[1];
            if (kind == GameMessage.Retry)
                retries++;
            if (kind == GameMessage.SelectIdleCmd)
                acted[seat] = true;
            if (seat != 0)
                return;
            switch (kind)
            {
                case GameMessage.NewTurn:
                    events.Add(new(++turn, kind, packet[2], 0));
                    break;
                case GameMessage.TagSwap:
                    events.Add(new(turn, kind, packet[2], 0));
                    break;
                case GameMessage.Summoning:
                case GameMessage.SpSummoning:
                case GameMessage.FlipSummoning:
                case GameMessage.Chaining:
                    int cardCode = BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(2));
                    // 发动代价可能让卡片换区，连锁比较发动时的控制者。
                    int player = kind == GameMessage.Chaining ? packet[10] : packet[6];
                    events.Add(new(turn, kind, player, cardCode));
                    if (tag && kind == GameMessage.Chaining)
                        chain[packet[17]] = events[^1];
                    break;
                case GameMessage.ChainSolving when tag:
                    // 只检查本组卡表中的解场效果。战斗破坏、代价与强制自毁均不属于误伤。
                    var link = chain[packet[2]];
                    solving = link.Value is OldSchool.DarkHole or OldSchool.HeavyStorm or OldSchool.HammerShot
                        or OldSchool.Raigeki or OldSchool.Fissure or OldSchool.MirrorForce ? link : null;
                    break;
                case GameMessage.ChainSolved when tag:
                case GameMessage.ChainEnd when tag:
                    solving = null;
                    if (kind == GameMessage.ChainEnd)
                        chain.Clear();
                    break;
                case GameMessage.Move when solving is { } source &&
                    (CardLocation)packet[7] is CardLocation.MonsterZone or CardLocation.SpellZone:
                    const EgoReason effectDestroy = EgoReason.Effect | EgoReason.Destroy;
                    var reason = (EgoReason)BinaryPrimitives.ReadUInt32LittleEndian(packet.AsSpan(14));
                    if ((reason & effectDestroy) == effectDestroy)
                    {
                        destroyed++;
                        if (packet[6] == source.Player)
                            friendly ??= source;
                    }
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
        var clients = new List<WindBot.Game.GameClient>();
        try
        {
            foreach (var info in seats)
            {
                int seat = clients.Count;
                var transport = host.CreateLocalTransport();
                transport.DataReceived += packet => Observe(packet, seat);
                var client = bots.CreateLocalClient(info, transport, (int)options.ClientVersion);
                clients.Add(client);
                // 逐一完成入座，固定队友和先后手。
                client.Tick();
                host.Tick();
                client.Tick();
            }
            for (int tick = 0; tick < 1500 && events.LastOrDefault().Kind != GameMessage.Win; tick++)
            {
                foreach (var client in clients)
                    client.Tick();
                host.Tick();
            }
        }
        finally
        {
            foreach (var client in clients)
                client.Dispose();
        }
        string removal = tag ? $"，双打效果破坏 {destroyed}" : "";
        TestContext.Current.TestOutputHelper?.WriteLine($"{match}  回合 {turn}，事件 {events.Count}，重试 {retries}{removal}");
        Assert.DoesNotContain(TestLog.Provider.Records.Skip(logStart), log => log.Level >= LogLevel.Error);
        Assert.True(friendly is null, $"{match} 破坏己方场上的卡，发动记录 {friendly}。");
        Assert.True(retries == 0, $"{match} 收到 {retries} 次重试。");
        Assert.True(events.LastOrDefault().Kind == GameMessage.Win,
            $"{match} 未在 1500 步内结束，最后事件为 {events.LastOrDefault()}。");
        if (tag)
            Assert.All(acted, Assert.True);
        return events;
    }
}
