using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;

namespace YGOProSharp.Tests;

public sealed class ClassicSelectionPromptTests
{
    [Fact]
    public void SumUsesClassicSingleValueFlagAndMinimalOvershootBounds()
    {
        Assert.Equal(new SelectSumCandidate(1, 70000), SelectSumCandidate.FromPackedOpParam(1, 0x80000000U | 70000U));
        Assert.True(SelectSumSolver.MatchesTarget([new(1, 1, 8), new(2, 2)], 5, SelectSumMode.MinimalOvershoot));
        Assert.False(SelectSumSolver.MatchesTarget([new(1, 5), new(2, 1)], 5, SelectSumMode.MinimalOvershoot));
        Assert.False(SelectSumSolver.MatchesTarget([new(1, 1, 2), new(2, 2)], 5, SelectSumMode.MinimalOvershoot));
    }

    private static byte[] Packet(GameMessage kind)
    {
        using var duel = new EgoDuel(new EgoDuelOptions { Profile = EgoApiProfile.Classic });
        var own = duel.AddCard(1001, 0, 0, CardLocation.Hand, 0, CardPosition.FaceDownDefence);
        var hidden = duel.AddCard(1002, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceDownDefence);
        if (kind == GameMessage.SelectSum)
        {
            // 必选值可为 3 或 4，第一项过大，第二项是带 31 位单值标记的 4。
            return [(byte)kind, 0, 0, 8, 0, 0, 0, 1, 1, 1,
                0xeb, 3, 0, 0, 0, (byte)CardLocation.MonsterZone, 0, 3, 0, 4, 0, 2,
                0xe9, 3, 0, 0, 0, (byte)CardLocation.Hand, 0, 9, 0, 0, 0,
                0xea, 3, 0, 0, 1, (byte)CardLocation.MonsterZone, 0, 4, 0, 0, 0x80];
        }
        if (kind == GameMessage.SelectChain)
        {
            var first = duel.CreateEffect(own);
            first.Description = 123;
            var second = duel.CreateEffect(hidden);
            second.Type = EgoEffectType.TriggerForced;
            second.Description = 456;
            duel.Messages.WriteSelectChain(new EgoChainPrompt(0, [first, second], EgoChainContinuation.IdleMainPhase,
                HintTimingSelf: 1, HintTimingOpponent: 4, SpecialCount: 1));
        }
        else if (kind == GameMessage.SelectUnselect)
            duel.Messages.WriteSelectUnselectCard(0, true, false, 1, 2, [own], [hidden]);
        else
            duel.Messages.WriteSelectCard(0, true, 1, 2, [own, hidden]);
        return duel.Messages.DrainRawBytes();
    }

    [Theory]
    [InlineData(GameMessage.SelectChain)]
    [InlineData(GameMessage.SelectCard)]
    [InlineData(GameMessage.SelectUnselect)]
    [InlineData(GameMessage.SelectSum)]
    public void ReadsExactlyOneBodyAndRejectsAllTruncatedPrefixes(GameMessage kind)
    {
        byte[] raw = Packet(kind);
        Assert.Equal((byte)kind, raw[0]);
        for (int length = 1; length < raw.Length; ++length)
        {
            using var partial = new BinaryReader(new MemoryStream(raw, 1, length - 1));
            Assert.False(kind switch
            {
                GameMessage.SelectChain => ClassicChainPrompt.TryRead(partial, out _),
                GameMessage.SelectSum => ClassicSumPrompt.TryRead(partial, out _),
                _ => ClassicCardPrompt.TryRead(partial, kind == GameMessage.SelectUnselect, out _)
            });
        }

        using var reader = new BinaryReader(new MemoryStream([.. raw[1..], 0xab]));
        if (kind == GameMessage.SelectChain)
        {
            Assert.True(ClassicChainPrompt.TryRead(reader, out var chain));
            Assert.Equal(1, chain.SpecialCount);
            Assert.Equal(5, chain.Hint1 | chain.Hint2);
            Assert.Equal(456, chain.Effects[1].Description);
            Assert.True(chain.Effects[1].Forced);
        }
        else if (kind == GameMessage.SelectSum)
        {
            Assert.True(ClassicSumPrompt.TryRead(reader, out var sum));
            Assert.Equal(new SelectSumCandidate(1003, 3, 4), Assert.Single(sum.Mandatory).Values);
            Assert.Equal(new SelectSumCandidate(1002, 4), sum.Cards[1].Values);
            Assert.Throws<ArgumentException>(() => sum.EncodeResponse([1, 1]));
        }
        else
        {
            bool stepwise = kind == GameMessage.SelectUnselect;
            Assert.True(ClassicCardPrompt.TryRead(reader, stepwise, out var cards));
            Assert.Equal(stepwise, cards.Finishable);
            Assert.Equal(!stepwise, cards.Cancelable);
            Assert.Equal(1001, cards.Cards[0].Code);
            Assert.Equal(1002, stepwise ? Assert.Single(cards.Selected).Code : cards.Cards[1].Code);
        }
        Assert.Equal(0xab, reader.ReadByte());
    }

    [Theory]
    [InlineData(GameMessage.SelectChain)]
    [InlineData(GameMessage.SelectCard)]
    [InlineData(GameMessage.SelectUnselect)]
    [InlineData(GameMessage.SelectSum)]
    public void RoomMasksHiddenEntriesWithoutChangingWireIndices(GameMessage kind)
    {
        var (client, server) = InMemoryNetworkTransport.CreatePair(connected: true);
        using var session = AgentDuelSession.CreateManual("test", client, EmptyNamedCardRepository.Instance);
        var connection = new YGOClient(server);
        var game = new Game(new CoreServer());
        game.CurPlayers[0] = new Player(game, connection);
        game.CurPlayers[1] = new Player(game, new YGOClient());
        var analyser = new GameAnalyser(game);
        server.BeginSend([(byte)StocMessage.JoinGame, 0, 0, 0, 0, 0, 0, 5]);
        server.BeginSend([(byte)StocMessage.GameMsg, (byte)GameMessage.Start, 0, 5,
            0x40, 0x1f, 0, 0, 0x40, 0x1f, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0]);
        byte[] body = [.. Packet(kind)[1..], 0xab];
        var reader = new SequenceReader<byte>(new ReadOnlySequence<byte>(body));
        Assert.Equal(1, analyser.Analyse(kind, ref reader, body));
        Assert.Equal(1, reader.Remaining);

        var prompt = session.GetObservation().PendingPrompt!;
        Assert.Equal(1001, prompt.Choices[0].CardCode);
        Assert.False(prompt.Choices[1].CardCode > 0);
        Assert.DoesNotContain("1002", prompt.Choices[1].Label);
        Assert.False(prompt.Choices[1].EffectDescription > 0);
        var responses = new List<byte[]>();
        server.DataReceived += data => { if (data[0] == (byte)CtosMessage.Response) responses.Add(data[1..]); };
        server.BeginReceive();
        Assert.True(session.SubmitAction(1, expectedPromptId: prompt.PromptId).Success);
        byte[] expected = kind switch
        {
            GameMessage.SelectChain => [1, 0, 0, 0],
            GameMessage.SelectSum => [2, 0, 1],
            _ => [1, 1]
        };
        Assert.Equal(expected, Assert.Single(responses));
    }

    [Theory]
    [InlineData(GameMessage.SelectChain)]
    [InlineData(GameMessage.SelectCard)]
    [InlineData(GameMessage.SelectUnselect)]
    [InlineData(GameMessage.SelectSum)]
    public void DamagedPromptInvalidatesPreviouslySubmittedResponse(GameMessage kind)
    {
        var (client, server) = InMemoryNetworkTransport.CreatePair(connected: true);
        using var session = AgentDuelSession.CreateManual("test", client, EmptyNamedCardRepository.Instance);
        server.BeginSend([(byte)StocMessage.JoinGame, 0, 0, 0, 0, 0, 0, 5]);
        server.BeginSend([(byte)StocMessage.SelectTp]);
        var old = session.GetObservation().PendingPrompt!;
        Assert.True(session.SubmitAction(0, expectedPromptId: old.PromptId).Success);
        server.BeginSend([(byte)StocMessage.GameMsg, .. Packet(kind)[..^1]]);
        Assert.NotNull(session.GetObservation().LastError);
        server.BeginSend([(byte)StocMessage.GameMsg, (byte)GameMessage.Retry]);
        Assert.Null(session.GetObservation().PendingPrompt);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AutomaticallyAnsweredChainSupersedesBothOpenAndSubmittedPrompts(bool submitted)
    {
        var (client, server) = InMemoryNetworkTransport.CreatePair(connected: true);
        using var session = AgentDuelSession.CreateManual("test", client, EmptyNamedCardRepository.Instance);
        server.BeginSend([(byte)StocMessage.JoinGame, 0, 0, 0, 0, 0, 0, 5]);
        server.BeginSend([(byte)StocMessage.SelectTp]);
        var old = session.GetObservation().PendingPrompt!;
        if (submitted)
            Assert.True(session.SubmitAction(0, expectedPromptId: old.PromptId).Success);

        // 只有一个必发候选时，自动应答 0。后续重试不能恢复上一轮先后手选择。
        server.BeginSend([(byte)StocMessage.GameMsg, (byte)GameMessage.SelectChain,
            0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 1, 0xe9, 3, 0, 0, 0, (byte)CardLocation.Hand, 0, 0, 123, 0, 0, 0]);
        Assert.Null(session.GetObservation().PendingPrompt);
        server.BeginSend([(byte)StocMessage.GameMsg, (byte)GameMessage.Retry]);
        Assert.Null(session.GetObservation().PendingPrompt);
        Assert.False(session.SubmitAction(0, expectedPromptId: old.PromptId).Success);
    }
}
