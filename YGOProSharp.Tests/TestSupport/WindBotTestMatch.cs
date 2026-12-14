using WindBot;
using WindBot.Game;
using ClientCard = WindBot.Game.ClientCard;
using WindBot.Game.AI;
using WindBot.Game.AI.Polyglot;

namespace YGOProSharp.Tests.TestSupport;

internal sealed class WindBotTestMatch : IDisposable
{
    // 有意记录调用次数和预选队列，避免只检查最终响应而漏掉试执行。
    internal sealed class TestExecutor(GameAI ai, Duel duel) : Executor(ai, duel)
    {
        public int Chains { get; private set; }
        public int Selections { get; private set; }
        public override void OnSelectChain(IList<ClientCard> cards) => Chains++;
        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            Selections++;
            return null!;
        }
    }

    private sealed class Provider : IDeckExecutorProvider
    {
        public string Kind => "test";
        public TestExecutor Instance { get; private set; } = null!;
        public IReadOnlyList<ExternalDeckDescriptor> GetRegisteredDecks() => [new("probe", "probe", Kind)];
        public bool TryCreateExecutor(string deckName, GameAI ai, Duel duel, out Executor executor,
            out ExternalDeckDescriptor matchedDescriptor)
        {
            matchedDescriptor = GetRegisteredDecks()[0];
            executor = Instance = new TestExecutor(ai, duel);
            return true;
        }
    }

    private readonly Provider _provider = new();
    private readonly WindBotService _service;
    public WindBotDirectClient Bot { get; }
    public TestExecutor Legacy => _provider.Instance;

    public WindBotTestMatch(WindBotPlayer? strategy, Action<BotSuggestion>? preview = null, bool tag = false,
        YdkDeckData? deck = null, string executor = "probe")
    {
        deck ??= new("probe", [1001, 1002], [], [], []);
        var repository = TestNamedRepository(deck.Main.Concat(deck.Extra).Concat(deck.Side).Distinct()
            .Select(code => TestNamedCard(code, attack: code == 1001 ? 1300 : 2100)).ToArray());
        _service = new(new WindBotRuntimeOptions
        {
            CardRepository = repository,
            ExecutorProviders = executor == "probe" ? [_provider] : []
        });
        Bot = _service.CreateDirectClient(new WindBotInfo
        {
            Deck = executor, Chat = false, DeckData = deck,
            Strategy = strategy, StrategyPreview = preview
        });
        Bot.Start();
        Bot.FeedStocPacket(StocMessage.JoinGame, [0, 0, 0, 0, 0, tag ? (byte)2 : (byte)0, 5]);
        Feed([(byte)GameMessage.Start, 0, 5, 0x40, 0x1f, 0, 0, 0x40, 0x1f, 0, 0,
            (byte)deck.Main.Count, 0, (byte)deck.Extra.Count, 0, 2, 0, 0, 0]);
        Bot.DrainCtosPackets();
    }

    public void Feed(byte[] message) => Bot.FeedStocPacket(StocMessage.GameMsg, message);

    public byte[] Ask(byte[] message)
    {
        Feed(message);
        var packet = Assert.Single(Bot.DrainCtosPackets());
        Assert.Equal((byte)CtosMessage.Response, packet[0]);
        return packet[1..];
    }

    public void Dispose()
    {
        Bot.Dispose();
        _service.Dispose();
    }
}
