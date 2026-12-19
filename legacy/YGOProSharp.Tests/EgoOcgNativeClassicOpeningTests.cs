using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;

namespace YGOProSharp.Tests;

/// <summary>按玩家决策点对齐经典内核与托管内核，允许两边的 process 批次划分不同。</summary>
public sealed class EgoOcgNativeClassicOpeningTests
{
    private readonly record struct Frame(GameMessage Id, string Body)
    {
        public override string ToString() => $"{Id}({Body})";
    }

    private sealed class Cards : ICardDataProvider, IScriptProvider
    {
        public bool TryGetCardData(uint code, out OcgCardData data)
        {
            data = EgoCardData.CreateSimpleMonster(code, 1000, 1000).ToOcgCardData();
            return true;
        }

        public bool TryGetScript(string scriptName, out byte[] script)
        {
            script = [];
            return false;
        }
    }

    [Theory]
    [InlineData(EgoIdleCommand.ShuffleHand)]
    [InlineData(EgoIdleCommand.Summon)]
    [InlineData(EgoIdleCommand.MonsterSet)]
    public void ClassicMessagesMatchNativeAcrossPlayerDecisions(EgoIdleCommand opening)
    {
        string file = OperatingSystem.IsWindows() ? "ocgcore.dll" :
            OperatingSystem.IsMacOS() ? "libocgcore.dylib" : "libocgcore.so";
        Assert.SkipUnless(File.Exists(Path.Combine(AppContext.BaseDirectory, file)) ||
            File.Exists(Path.Combine(AppContext.BaseDirectory, "runtimes", RuntimeInformation.RuntimeIdentifier, "native", file)),
            $"当前平台未部署 {file}。");

        Cards cards = new();
        OcgRuntimeOptions options = new(".", ".", "", cards, cards);
        using NativeOcgRuntime nativeRuntime = new();
        using EgoOcgRuntime egoRuntime = new(() => null);
        nativeRuntime.Initialize(options);
        egoRuntime.Initialize(options);
        uint[] seeds = [1, 2, 3, 4, 5, 6, 7, 8];
        using IDuelSession native = nativeRuntime.DuelFactory.Create(seeds);
        using EgoDuelSession ego = Assert.IsType<EgoDuelSession>(egoRuntime.Create(seeds));
        List<Frame> expected = [];
        List<string> differences = [];
        native.SetAnalyzer((GameMessage message, ref SequenceReader<byte> reader, ReadOnlyMemory<byte> body) =>
        {
            int length = BodyLength(message, body.Span);
            expected.Add(new Frame(message, Convert.ToHexString(body.Span[..length])));
            reader.Advance(length);
            if (message == GameMessage.SelectChain)
            {
                Assert.Equal(0, body.Span[1]);
                native.SetResponse(-1);
            }
            if (message is not (GameMessage.SelectIdleCmd or GameMessage.SelectPlace))
                return 0;
            Assert.True(reader.End);
            return 1;
        });
        foreach (IDuelSession session in new IDuelSession[] { native, ego })
        {
            session.InitPlayers(8000, 5, 1);
            for (int player = 0; player < 2; player++)
                for (int i = 1; i <= 12; i++)
                    session.AddCard(98500000 + 100 * player + i, player, CardLocation.Deck);
            session.Start(5 << 16);
        }

        Compare("开局", GameMessage.SelectIdleCmd);
        Respond(opening);
        if (opening == EgoIdleCommand.ShuffleHand)
            Compare("洗手牌", GameMessage.SelectIdleCmd);
        else
        {
            Compare("选格", GameMessage.SelectPlace);
            byte[] selection = EgoResponseDecoder.EncodePlaceSelection(new EgoSelectedZone(0, CardLocation.MonsterZone, 2));
            native.SetResponse(selection);
            ego.SetResponse(selection);
            Compare("入场", GameMessage.SelectIdleCmd);
        }
        Respond(EgoIdleCommand.ToEndPhase);
        Compare("对方回合", GameMessage.SelectIdleCmd);
        Respond(EgoIdleCommand.ToEndPhase);
        Compare("己方下回合", GameMessage.SelectIdleCmd);
        if (opening != EgoIdleCommand.ShuffleHand)
        {
            Respond(EgoIdleCommand.Reposition);
            Compare(opening == EgoIdleCommand.MonsterSet ? "反转召唤" : "转为守备", GameMessage.SelectIdleCmd);
        }
        Assert.True(differences.Count == 0, string.Join(Environment.NewLine, differences));

        void Respond(EgoIdleCommand command)
        {
            int response = EgoResponseDecoder.EncodeIdleCommand(command);
            native.SetResponse(response);
            ego.SetResponse(response);
        }

        void Compare(string step, GameMessage prompt)
        {
            expected.Clear();
            Assert.Equal(1, native.Process());
            List<Frame> actual = ReadClassic(ego);
            if (!expected.SequenceEqual(actual))
                differences.Add($"{step}\n原生 {string.Join(" ", expected)}\n托管 {string.Join(" ", actual)}");
            Assert.True(expected.LastOrDefault().Id == prompt && actual.LastOrDefault().Id == prompt,
                $"{step} 应等待 {prompt}\n{string.Join(Environment.NewLine, differences)}");
            CompareField(step, native, ego, differences);
        }
    }

    private static void CompareField(string step, IDuelSession native, IDuelSession ego, List<string> differences)
    {
        byte[] left = new byte[1024], right = new byte[1024];
        CheckQuery("场面", native.QueryFieldInfo(left), ego.QueryFieldInfo(right));
        const int flags = (int)(Query.Code | Query.Position);
        for (int p = 0; p < 2; p++)
            foreach (var location in new[] { CardLocation.Hand, CardLocation.MonsterZone })
                CheckQuery($"{p} {location}", native.QueryFieldCard(p, location, left, flags),
                    ego.QueryFieldCard(p, location, right, flags));

        void CheckQuery(string name, int leftCount, int rightCount)
        {
            if (!left.AsSpan(0, leftCount).SequenceEqual(right.AsSpan(0, rightCount)))
                differences.Add($"{step} {name}\n原生 {Convert.ToHexString(left, 0, leftCount)}\n托管 {Convert.ToHexString(right, 0, rightCount)}");
        }
    }

    private static List<Frame> ReadClassic(EgoDuelSession session)
    {
        List<Frame> messages = [];
        for (int batch = 0; batch < 100; batch++)
        {
            uint result = session.ProcessClassic();
            ReadOnlySpan<byte> raw = session.GetMessageBytes();
            Assert.Equal(result & EgoDuelSession.ProcessorLengthMask, (uint)raw.Length);
            Assert.Empty(session.GetMessageBytes());
            while (!raw.IsEmpty)
            {
                GameMessage message = (GameMessage)raw[0];
                int length = BodyLength(message, raw[1..]);
                messages.Add(new Frame(message, Convert.ToHexString(raw.Slice(1, length))));
                raw = raw[(1 + length)..];
            }
            if ((result & ~EgoDuelSession.ProcessorLengthMask) == 0)
                continue;
            Assert.Equal(EgoDuelSession.ProcessorWaiting, result & ~EgoDuelSession.ProcessorLengthMask);
            if (session.Duel.CurrentPrompt is not EgoChainPrompt chain)
                return messages;
            Assert.Empty(chain.Candidates);
            session.SetResponse(-1);
        }
        throw new InvalidOperationException("经典内核未在 100 批消息内进入玩家决策。");
    }

    private static int BodyLength(GameMessage message, ReadOnlySpan<byte> body) => message switch
    {
        GameMessage.Draw or GameMessage.ShuffleHand => 2 + body[1] * 4,
        GameMessage.NewTurn => 1,
        GameMessage.NewPhase => 2,
        GameMessage.Hint or GameMessage.SelectPlace or GameMessage.SelectPosition => 6,
        GameMessage.SelectChain => 11 + body[1] * 14,
        GameMessage.Summoning or GameMessage.Set or GameMessage.FlipSummoning => 8,
        GameMessage.PosChange => 9,
        GameMessage.Summoned or GameMessage.FlipSummoned => 0,
        GameMessage.Move => 16,
        GameMessage.SelectIdleCmd => IdleSize(body),
        _ => throw new InvalidOperationException($"未预期消息 {message}({Convert.ToHexString(body)})")
    };

    private static int IdleSize(ReadOnlySpan<byte> body)
    {
        int offset = 1;
        for (int i = 0; i < 5; i++)
            offset += 1 + 7 * body[offset];
        return offset + 1 + 11 * body[offset] + 3;
    }
}
