using YGOProSharp.Mcp.Tools;

namespace YGOProSharp.Tests;

public sealed class AgentTurnLifecycleTests
{
    private static readonly byte[] Join = [(byte)StocMessage.JoinGame, 0, 0, 0, 0, 0, 0, 5];

    private static List<int> CaptureResponses(InMemoryNetworkTransport server)
    {
        var responses = new List<int>();
        server.DataReceived += data =>
        {
            if (data[0] == (byte)CtosMessage.Response)
                responses.Add(BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(1)));
        };
        server.BeginReceive();
        return responses;
    }

    [Fact]
    public async Task IdleActionsUseGroupIndicesEvenForIdenticalEffects()
    {
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        using AgentDuelSession session = new("id", Guid.NewGuid(), "test", "room", "room", client,
            () => EmptyNamedCardRepository.Instance);
        server.BeginSend(Join);
        byte[] card = [0xe9, 3, 0, 0, 0, (byte)CardLocation.Hand, 0];
        byte[] effect = [0xe9, 3, 0, 0x80, 0, (byte)CardLocation.Hand, 0, 123, 0, 0, 0];
        server.BeginSend([(byte)StocMessage.GameMsg, (byte)GameMessage.SelectIdleCmd, 0,
            1, .. card, 0, 0, 0, 0, 2, .. effect, .. effect, 1, 1, 0]);
        var prompt = session.GetObservation().PendingPrompt!;
        Assert.Equal(["summon", "activate", "activate", "to_battle_phase", "to_end_phase"],
            prompt.Choices.Select(choice => choice.Kind));
        Assert.Equal(123, prompt.Choices[2].EffectDescription);
        Assert.Equal(1001, prompt.Choices[2].CardCode);

        var responses = CaptureResponses(server);
        var invalid = await session.SubmitActionAsync(5, expectedPromptId: prompt.PromptId);
        Assert.Equal("invalid_choice", invalid.StopReason);
        Assert.Empty(responses);
        var result = await session.SubmitActionAsync(2, expectedPromptId: prompt.PromptId, waitSettleMs: 20);
        Assert.True(result.Success, result.Message);
        Assert.Equal((1 << 16) | 5, Assert.Single(responses));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IdleShuffleUsesCommandEightAndRespectsEndPhaseFlag(bool canEnd)
    {
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        using AgentDuelSession session = new("id", Guid.NewGuid(), "test", "room", "room", client,
            () => EmptyNamedCardRepository.Instance);
        server.BeginSend(Join);
        server.BeginSend([(byte)StocMessage.GameMsg, (byte)GameMessage.SelectIdleCmd,
            0, 0, 0, 0, 0, 0, 0, 0, (byte)(canEnd ? 1 : 0), 1]);
        var prompt = session.GetObservation().PendingPrompt!;
        Assert.Equal(canEnd ? 2 : 1, prompt.Choices.Count);
        if (canEnd)
            Assert.Equal("to_end_phase", prompt.Choices[0].Kind);
        var shuffle = prompt.Choices[^1];
        Assert.Equal("shuffle_hand", shuffle.Kind);
        var responses = CaptureResponses(server);
        var result = await session.SubmitActionAsync(shuffle.ActionIndex, expectedPromptId: prompt.PromptId, waitSettleMs: 20);
        Assert.True(result.Success, result.Message);
        Assert.Equal(8, Assert.Single(responses));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InvalidIdlePromptCannotReusePreviousAction(bool truncated)
    {
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        using AgentDuelSession session = new("id", Guid.NewGuid(), "test", "room", "room", client,
            () => EmptyNamedCardRepository.Instance);
        server.BeginSend(Join);
        var responses = CaptureResponses(server);
        byte[] valid = [(byte)StocMessage.GameMsg, (byte)GameMessage.SelectIdleCmd,
            0, 0, 0, 0, 0, 0, 0, 0, 1, 0];
        server.BeginSend(valid);
        var previous = session.GetObservation().PendingPrompt!;
        server.BeginSend(truncated ? valid[..^1] : [(byte)StocMessage.GameMsg, (byte)GameMessage.SelectIdleCmd, .. new byte[10]]);
        var invalid = session.GetObservation();
        Assert.Null(invalid.PendingPrompt);
        Assert.NotNull(invalid.LastError);
        var result = await session.SubmitActionAsync(0, expectedPromptId: previous.PromptId);
        Assert.Equal("no_open_prompt", result.StopReason);
        Assert.Empty(responses);
        server.BeginSend(valid);
        Assert.NotEqual(previous.PromptId, session.GetObservation().PendingPrompt!.PromptId);
    }

    [Fact]
    public async Task CancelDuringAgentHandshakeReleasesTheOnlySlot()
    {
        var first = InMemoryNetworkTransport.CreatePair();
        var second = InMemoryNetworkTransport.CreatePair();
        int attempts = 0;
        using AgentSessionManager manager = new(() => ++attempts == 1 ? first.Client : second.Client,
            () => EmptyNamedCardRepository.Instance);
        using var cts = new CancellationTokenSource();
        var owner = Guid.NewGuid();
        var join = manager.CreateAndJoinSessionAsync(owner, [], 1, "test", "room", cancellationToken: cts.Token);
        Assert.Single(manager.ListOwnedSessions(owner));
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => join);
        Assert.Empty(manager.ListOwnedSessions(owner));
        Assert.False(first.Client.IsConnected);
        second.Server.BeginSend(Join);
        Assert.True((await manager.CreateAndJoinSessionAsync(owner, [], 1, "test", "room")).Ok);
    }

    [Fact]
    public async Task CancellationWhilePreparingFirstObservationClosesTheJoinedSession()
    {
        string root = Directory.CreateTempSubdirectory("agent-join-").FullName;
        try
        {
            var (client, peer) = InMemoryNetworkTransport.CreatePair();
            using var cts = new CancellationTokenSource();
            var owner = Guid.NewGuid();
            using var scope = McpCallerScope.Push(new ValidatedMcpToken(owner, Guid.NewGuid(), "test", "test",
                "player", [], 1, false, "Tester"), null);
            await using var host = new YGOProSharpServerHost(null, TestRepository(), new ServerOptions
            {
                RootPath = root, EnableNetworkListener = false
            });
            await using OperationalStore store = new(new PersistenceOptions
            {
                DbProvider = OperationalDbProvider.Sqlite,
                ConnectionString = $"Data Source={Path.Combine(root, "ops.db")};Pooling=False",
                ReplayDirectory = Path.Combine(root, "replays"),
                Argon2MemoryKb = 1024, Argon2Iterations = 1, Argon2Parallelism = 1
            });
            await store.InitializeAsync();
            using AgentSessionManager manager = new(() => client, () =>
            {
                cts.Cancel();
                return EmptyNamedCardRepository.Instance;
            });
            var tools = new DuelLobbyAndTurnTools(new McpRuntimeDependencies
            {
                ServerHost = host, Store = store, SessionManager = manager,
                NamedCardRepositoryProvider = () => EmptyNamedCardRepository.Instance,
                DiyManager = new(Path.Combine(root, "diy"), new SqliteCardDatabaseManager(), root)
            }, null!);
            peer.BeginSend(Join);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => tools.DuelJoinRoomAsync("room", ct: cts.Token));
            Assert.Empty(manager.ListOwnedSessions(owner));
            Assert.False(client.IsConnected);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task MultipleStepsReturnBothEffectsAndAdvanceObservationOnlyOnce()
    {
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        using AgentDuelSession session = new("id", Guid.NewGuid(), "test", "room", "room", client,
            () => EmptyNamedCardRepository.Instance);
        server.BeginSend(Join);
        server.BeginSend([(byte)StocMessage.GameMsg, (byte)GameMessage.LpUpdate, 0, 0x40, 0x1f, 0, 0]);
        server.BeginSend([(byte)StocMessage.SelectTp]);
        long first = session.GetObservation().PendingPrompt!.PromptId;
        int answered = 0;
        server.BeginReceive();
        server.DataReceived += data =>
        {
            if (data[0] != (byte)CtosMessage.TpResult) return;
            server.BeginSend([(byte)StocMessage.GameMsg, (byte)GameMessage.Damage, 0, 100, 0, 0, 0]);
            if (++answered < 2)
                server.BeginSend([(byte)StocMessage.SelectTp]);
        };
        var result = await session.ExecuteBatchStepsAsync([new(ActionIndex: 0), new(ActionIndex: 1)], expectedPromptId: first);
        Assert.Equal(2, result.AppliedSteps);
        Assert.Equal(2, result.NewEvents!.Count(e => e.Contains("LP -100")));
        Assert.Contains(result.BoardChanges!, e => e.Contains("8000->7800"));
        var next = session.GetObservation();
        Assert.Null(next.NewEvents);
        Assert.Null(next.BoardChanges);
    }

    [Fact]
    public async Task McpStaleBatchDoesNotSendActionOrChatToNextIdenticalQuestion()
    {
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        using AgentSessionManager manager = new(() => client, () => EmptyNamedCardRepository.Instance);
        var owner = Guid.NewGuid();
        using var scope = McpCallerScope.Push(new ValidatedMcpToken(owner, Guid.NewGuid(), "test", "test",
            "player", [], 1, false), null);
        var tools = new DuelActionAndStrategyTools(new McpRuntimeDependencies
        {
            SessionManager = manager, NamedCardRepositoryProvider = () => EmptyNamedCardRepository.Instance,
            ServerHost = null!, Store = null!, DiyManager = null!
        });
        // 等待真实握手，避免后台发送的 PlayerInfo / JoinGame 混入后面的动作断言。
        void RespondToJoin(byte[] data)
        {
            if (data[0] == (byte)CtosMessage.JoinGame)
                server.BeginSend(Join);
        }
        server.DataReceived += RespondToJoin;
        server.BeginReceive();
        var session = (await manager.CreateAndJoinSessionAsync(owner, [], 1, "test", "room")).Session!;
        server.DataReceived -= RespondToJoin;
        server.BeginSend([(byte)StocMessage.SelectTp]);
        long old = session.GetObservation().PendingPrompt!.PromptId;
        server.BeginSend([(byte)StocMessage.SelectTp]);
        long current = session.GetObservation().PendingPrompt!.PromptId;
        Assert.NotEqual(old, current);
        var sent = new List<CtosMessage>();
        server.DataReceived += data => sent.Add((CtosMessage)data[0]);
        var outcome = await tools.DuelSubmitActionAsync(session.SessionId, expectedPromptId: old,
            steps: [new(Kind: "turn_order")], chatMessage: "test");
        var result = Assert.IsType<AgentActionResult>(outcome.Payload);
        Assert.False(result.Success);
        Assert.Equal("stale_prompt", result.StopReason);
        Assert.Equal(current, result.NextPrompt!.PromptId);
        Assert.Empty(sent);
        var accepted = await tools.DuelSubmitActionAsync(session.SessionId, promptId: current, steps: [new(ActionIndex: 1)]);
        Assert.False(accepted.IsError);
        Assert.Equal([CtosMessage.TpResult], sent);
        Assert.Contains(Assert.IsType<AgentActionResult>(accepted.Payload).NewEvents!, s => s.Contains("我方决策"));
        Assert.Null(session.GetObservation().NewEvents);
    }

    [Theory]
    [InlineData("pass_chains")]
    [InlineData("simple_beatdown")]
    public async Task AutoPlayDoesNotConfirmSideDeck(string strategy)
    {
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        using AgentDuelSession session = new("id", Guid.NewGuid(), "test", "room", "room", client,
            () => EmptyNamedCardRepository.Instance);
        server.BeginSend(Join);
        server.BeginSend([(byte)StocMessage.ChangeSide]);
        long id = session.GetObservation().PendingPrompt!.PromptId;
        var result = await session.AutoPlayStepsAsync(1, strategy);
        Assert.Equal(0, result.AppliedSteps);
        Assert.Equal("decision_required:change_side", result.StopReason);
        Assert.Equal(id, result.NextPrompt!.PromptId);
    }
}
