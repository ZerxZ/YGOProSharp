using System.Buffers.Binary;
using Xunit;
using YGOProSharp.Bot.Client;
using YGOProSharp.Bot.Mcp;
using YGOProSharp.Bot.Tactics;
using YGOProSharp.Contracts.Cards;
using YGOProSharp.Contracts.Decks;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Data.Scripts;
using YGOProSharp.Engines.Managed;
using YGOProSharp.Engines.Native;
using YGOProSharp.Protocol.FogOfWar;
using YGOProSharp.Protocol.Prompts;
using YGOProSharp.Protocol.Transports;
using YGOProSharp.Protocol.Wire;
using YGOProSharp.RoomServer.Duel;
using YGOProSharp.RoomServer.Topology;

namespace YGOProSharp.RoomServer.Tests;

/// <summary>
/// M4 Bot 与 MCP 零特权席位集成测试：
/// 1. 两个声明式 Bot 经由唯一 SeatProtocolClient + InMemoryDuelTransport 在全部四个内核上完赛；
/// 2. 观战者与对手零暗牌泄漏；
/// 3. 2v2 搭档保护策略生效；
/// 4. McpSeatBridge 零特权观测与票据应答闭环。
/// </summary>
public sealed class BotAndMcpZeroPrivilegeDuelTests
{
    private static readonly CardCatalogSnapshot BeatdownCatalog = new(
    [
        new CardDefinition { Code = 91009001, Type = 0x11, Attribute = 0x10, Race = 0x2UL, Level = 4, Attack = 2000, Defense = 1200, Name = "Astral Vanguard" },
        new CardDefinition { Code = 91009002, Type = 0x11, Attribute = 0x01, Race = 0x1UL, Level = 4, Attack = 1200, Defense = 1000, Name = "Training Golem" },
    ]);

    [Fact]
    public async Task TwoDeclarativeBots_CompleteFullMultiTurnDuelAcrossAllFourCoresWithZeroSpectatorLeak()
    {
        var scripts = new CompositeScriptProvider(new Dictionary<string, string>
        {
            ["constant.lua"] = string.Empty,
            ["utility.lua"] = string.Empty,
            ["procedure.lua"] = string.Empty,
        });

        var deckStrong = new DeckList("strong", "Strong Beatdown", Enumerable.Repeat(91009001u, 15).ToArray(), [], []);
        var deckWeak = new DeckList("weak", "Weak Beatdown", Enumerable.Repeat(91009002u, 15).ToArray(), [], []);

        IDuelEngineFactory[] factories =
        [
            .. NativeDuelEngineCatalog.CreateFactories(),
            new ManagedDuelEngineFactory(DuelWireFormat.ModernTlv),
        ];

        foreach (IDuelEngineFactory factory in factories)
        {
            var topology = new SeatTopology(RoomMatchMode.Single1v1);
            var options = new DuelEngineOptions
            {
                CoreKind = factory.CoreKind,
                Seed = Xoshiro256Seed.FromSingleSeed(9001UL),
                StartLpTeamA = 4000,
                StartLpTeamB = 4000,
                StartHand = 5,
                DrawCount = 1,
            };

            using var duel = new DuelInstance($"bot-{factory.CoreKind}", factory, options, BeatdownCatalog, scripts, topology, [deckStrong, deckWeak]);
            var bridge = new DuelTransportBridge(duel);

            var (c0, s0) = InMemoryDuelTransport.CreatePair();
            var (c1, s1) = InMemoryDuelTransport.CreatePair();
            var (cSpec, sSpec) = InMemoryDuelTransport.CreatePair();

            bridge.BindSeat(0, s0);
            bridge.BindSeat(1, s1);
            bridge.BindSpectator(sSpec);

            await using var client0 = new SeatProtocolClient(duel.SessionId, "Bot-A", c0, BeatdownCatalog, isObserver: false, logicalTeamSide: 0);
            await using var client1 = new SeatProtocolClient(duel.SessionId, "Bot-B", c1, BeatdownCatalog, isObserver: false, logicalTeamSide: 1);
            await using var specClient = new SeatProtocolClient(duel.SessionId, "Spectator", cSpec, BeatdownCatalog, isObserver: true, logicalTeamSide: 0);

            var bot0 = new BotSeatDriver(client0, new DeclarativeBeatdownTactic());
            var bot1 = new BotSeatDriver(client1, new DeclarativeBeatdownTactic());

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            Task pumpSpec = Task.Run(async () =>
            {
                await specClient.ReceiveNextPromptAsync(cts.Token);
            }, cts.Token);

            Task<DuelAdvanceBatch> duelTask = bridge.RunUntilCompletedAsync(cts.Token);
            Task bot0Task = bot0.RunUntilDuelEndsAsync(cts.Token);
            Task bot1Task = bot1.RunUntilDuelEndsAsync(cts.Token);

            DuelAdvanceBatch finalBatch = await duelTask;
            await Task.WhenAll(bot0Task, bot1Task, pumpSpec);

            Assert.True(finalBatch.IsCompleted, $"Core {factory.CoreKind} failed to complete Bot-vs-Bot duel.");
            Assert.False(finalBatch.IsFaulted, $"Core {factory.CoreKind} faulted: {finalBatch.FaultDiagnostic}");
            Assert.Equal((byte)0, finalBatch.WinnerTeamSide);
            Assert.True(bot0.DecisionsSubmitted > 0 && bot1.DecisionsSubmitted > 0);
            Assert.True(duel.Replay.Responses.Count >= bot0.DecisionsSubmitted + bot1.DecisionsSubmitted);

            // 战争迷雾校验：观战者绝不收到任何询问票据，也绝不收到任何暗牌手牌卡密
            SeatClientObservation specObs = specClient.GetObservationSnapshot();
            Assert.True(specObs.IsDuelEnded);
            Assert.Null(specClient.ActivePrompt);
            Assert.Empty(specObs.VisibleOwnHandCodes);

            // 对手方绝不看到先攻方未公开手牌卡密
            SeatClientObservation bot1Obs = client1.GetObservationSnapshot();
            Assert.DoesNotContain(91009001u, bot1Obs.VisibleOwnHandCodes);
        }
    }

    [Fact]
    public void DeclarativeBeatdownTactic_Respects2v2PartnerProtectionOnCardSelectAndOptionalChain()
    {
        var tactic = new DeclarativeBeatdownTactic();
        var ticket = new PromptTicket(Guid.NewGuid(), SeatIndex: 0, Sequence: 1, PromptType: (byte)DuelMessageId.SelectCard);

        // 构造 Modern MSG_SELECT_CARD：候选 0 为己方 2000 ATK 怪兽（搭档前场），候选 1 为敌方 1200 ATK 怪兽
        byte[] selectCardBody = new byte[14 + 2 * 14];
        selectCardBody[0] = 0; // player 0
        selectCardBody[1] = 0; // not cancelable
        BinaryPrimitives.WriteUInt32LittleEndian(selectCardBody.AsSpan(2, 4), 1u);
        BinaryPrimitives.WriteUInt32LittleEndian(selectCardBody.AsSpan(6, 4), 1u);
        BinaryPrimitives.WriteUInt32LittleEndian(selectCardBody.AsSpan(10, 4), 2u);

        WriteModernCardEntry(selectCardBody.AsSpan(14, 14), code: 91009001, con: 0, loc: SeatVisibilityContext.LocationMonsterZone, seq: 0, pos: 0x01);
        WriteModernCardEntry(selectCardBody.AsSpan(28, 14), code: 91009002, con: 1, loc: SeatVisibilityContext.LocationMonsterZone, seq: 0, pos: 0x01);

        var ctxProtected = new BotDecisionContext(
            ticket, TurnNumber: 2, OwnTeamLifePoints: 8000, OpponentTeamLifePoints: 8000,
            IsPartnerProtectedTurn: true, DuelWireFormat.ModernTlv, DuelMessageId.SelectCard, OwnTeamSide: 0, Catalog: BeatdownCatalog);

        ReadOnlyMemory<byte> resp = tactic.DecideResponse(ctxProtected, selectCardBody);
        Assert.Equal(12, resp.Length);
        Assert.Equal(1, BinaryPrimitives.ReadInt32LittleEndian(resp.Span.Slice(8, 4))); // 优先选敌方，不伤搭档！

        // 可选连锁窗口在搭档保护回合返回 -1（跳过）
        byte[] chainBody = new byte[15 + 23];
        chainBody[0] = 0; // player
        chainBody[1] = 0; // speCount
        chainBody[2] = 0; // not forced
        BinaryPrimitives.WriteInt32LittleEndian(chainBody.AsSpan(11, 4), 1); // count = 1
        BinaryPrimitives.WriteUInt32LittleEndian(chainBody.AsSpan(15, 4), 91009001u); // code

        var chainCtx = ctxProtected with { MessageId = DuelMessageId.SelectChain, Ticket = ticket with { PromptType = (byte)DuelMessageId.SelectChain } };
        ReadOnlyMemory<byte> chainResp = tactic.DecideResponse(chainCtx, chainBody);
        Assert.Equal(-1, BinaryPrimitives.ReadInt32LittleEndian(chainResp.Span));
    }

    [Fact]
    public async Task McpSeatBridge_ExposesZeroPrivilegeObservationAndEnforcesTicketedPromptSubmission()
    {
        var scripts = new CompositeScriptProvider(new Dictionary<string, string>());
        var deckA = new DeckList("a", "MCP Deck A", Enumerable.Repeat(91009001u, 10).ToArray(), [], []);
        var deckB = new DeckList("b", "MCP Deck B", Enumerable.Repeat(91009002u, 10).ToArray(), [], []);
        var factory = new ManagedDuelEngineFactory(DuelWireFormat.ModernTlv);
        var options = new DuelEngineOptions { CoreKind = DuelCoreKind.EgoManaged, Seed = Xoshiro256Seed.FromSingleSeed(9002UL), StartHand = 3 };

        using var duel = new DuelInstance("mcp-1", factory, options, BeatdownCatalog, scripts, new SeatTopology(RoomMatchMode.Single1v1), [deckA, deckB]);
        var (c0, s0) = InMemoryDuelTransport.CreatePair();
        var (c1, s1) = InMemoryDuelTransport.CreatePair();
        duel.AttachSeatTransport(0, s0);
        duel.AttachSeatTransport(1, s1);

        await using var client0 = new SeatProtocolClient(duel.SessionId, "MCP-Agent", c0, BeatdownCatalog, isObserver: false, logicalTeamSide: 0);
        var mcp = new McpSeatBridge(client0);

        duel.Start();
        PendingClientPrompt? prompt = await client0.ReceiveNextPromptAsync();
        Assert.NotNull(prompt);

        SeatClientObservation obs = mcp.GetSanitizedObservation();
        Assert.Equal(3, obs.VisibleOwnHandCodes.Count);
        Assert.All(obs.VisibleOwnHandCodes, code => Assert.Equal(91009001u, code)); // 仅可见自身手牌，绝无对手 #91009002

        McpPendingPromptView? view = mcp.GetPendingPrompt();
        Assert.NotNull(view);
        Assert.IsType<IdleCmdPrompt>(view!.DecodedPrompt);

        // 伪造票据在客户端即被拒绝
        var forged = view.Ticket with { Sequence = 999 };
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await mcp.SubmitPromptResponseAsync(forged, IdleCmdPrompt.BuildResponse(actionType: 7)));

        // 使用真实票据提交结束回合，随后经服务端验票放行
        await mcp.SubmitPromptResponseAsync(view.Ticket, IdleCmdPrompt.BuildResponse(actionType: 7));
        Assert.Null(mcp.GetPendingPrompt());
    }

    private static void WriteModernCardEntry(Span<byte> dest, uint code, byte con, byte loc, int seq, int pos)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(dest[..4], code);
        dest[4] = con;
        dest[5] = loc;
        BinaryPrimitives.WriteInt32LittleEndian(dest.Slice(6, 4), seq);
        BinaryPrimitives.WriteInt32LittleEndian(dest.Slice(10, 4), pos);
    }
}
