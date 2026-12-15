using YGOProSharp.Mcp.Tools;

namespace YGOProSharp.Tests;

public sealed class AgentTurnLifecycleTests
{
    private static readonly byte[] Join = [(byte)StocMessage.JoinGame, 0, 0, 0, 0, 0, 0, 5];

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
}
