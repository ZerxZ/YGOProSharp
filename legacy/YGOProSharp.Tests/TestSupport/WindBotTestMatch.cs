using WindBot;
using WindBot.Game;
using WindBot.Game.AI.Lua;

namespace YGOProSharp.Tests.TestSupport;

internal sealed class WindBotTestMatch : IDisposable
{
    // 通过测试用 Lua 钩子计数，验证原执行器只在真正回退时被调用。
    internal sealed class LuaProbe
    {
        public int Chains { get; private set; }
        public int Selections { get; private set; }
        public GameAI AI { get; private set; } = null!;
        public Duel Duel { get; private set; } = null!;

        public void Bind(FakeLuaContext context)
        {
            if (context.Globals.GetValueOrDefault("Self") is not LuaDeckExecutor executor)
                return;
            AI = executor.AI;
            Duel = executor.Duel;
            context.Functions[LuaDeckHookNames.OnSelectChain] = new FakeLuaFunction(_ =>
            {
                Chains++;
                return null;
            });
            context.Functions[LuaDeckHookNames.OnSelectCard] = new FakeLuaFunction(_ =>
            {
                Selections++;
                return null;
            });
        }
    }

    private readonly WindBotService _service;
    public WindBotDirectClient Bot { get; }
    public LuaProbe Legacy { get; } = new();

    public WindBotTestMatch(WindBotPlayer? strategy, Action<BotSuggestion>? preview = null, bool tag = false,
        YdkDeckData? deck = null, string executor = "probe", string? script = null,
        BotAdvisor? advisor = null, byte? seat = null, INamedCardRepository? cards = null)
    {
        deck ??= new("probe", [1001, 1002], [], [], []);
        var repository = cards ?? TestNamedRepository(deck.Main.Concat(deck.Extra).Concat(deck.Side).Distinct()
            .Select(code => TestNamedCard(code, attack: code == 1001 ? 1300 : 2100)).ToArray());
        _service = new(new WindBotRuntimeOptions
        {
            CardRepository = repository,
            LuaRuntime = script != null ? NLuaRuntime.Instance : executor == "probe" ? new FakeLuaRuntime(Legacy.Bind) : null,
            LuaScriptProvider = new InMemoryLuaDeckScriptProvider().Add(script != null ? executor : "probe.lua", script ?? "-- probe"),
            ThrowOnLuaScriptError = true
        });
        Bot = _service.CreateDirectClient(new WindBotInfo
        {
            Deck = executor, Chat = false, DeckData = deck,
            Strategy = strategy, StrategyPreview = preview, Advisor = advisor
        });
        Bot.Start();
        Bot.FeedStocPacket(StocMessage.JoinGame, [0, 0, 0, 0, 0, tag ? (byte)2 : (byte)0, 5]);
        if (seat.HasValue)
            Bot.FeedStocPacket(StocMessage.TypeChange, [seat.Value]);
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
