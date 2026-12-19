using Xunit;
using YGOProSharp.Contracts.Cards;
using YGOProSharp.Contracts.Decks;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Data.Scripts;
using YGOProSharp.Engines.Managed;
using YGOProSharp.RoomServer.Duel;
using YGOProSharp.RoomServer.Lobby;
using YGOProSharp.RoomServer.Topology;

namespace YGOProSharp.RoomServer.Tests;

/// <summary>
/// M4 RoomServer 核心验证：RoomLobby 与单局 DuelInstance 物理隔离、Bo3 Match 换边校验、
/// PromptTicketGate 过期/越席/重放/非法选项拦截，以及 2v2 Tag 战争迷雾盘面投影。
/// </summary>
public sealed class RoomLobbyAndDuelLifecycleTests
{
    private static readonly CardCatalogSnapshot SampleCatalog = new(
    [
        new CardDefinition { Code = 91008001, Type = 0x11, Attribute = 0x10, Race = 0x2UL, Level = 4, Attack = 2000, Defense = 1200, Name = "Starlight Lancer" },
        new CardDefinition { Code = 91008002, Type = 0x11, Attribute = 0x20, Race = 0x1UL, Level = 4, Attack = 1400, Defense = 1000, Name = "Iron Guard" },
        new CardDefinition { Code = 91008003, Type = 0x11, Attribute = 0x04, Race = 0x40UL, Level = 4, Attack = 1600, Defense = 1600, Name = "Side Tech" },
    ]);

    [Fact]
    public void MatchModeLobby_TracksScoresEnforcesSideDeckPoolAndIsolatesPerGameDuelInstance()
    {
        var lobby = new RoomLobby("room-match-1", RoomMatchMode.Match1v1, DuelCoreKind.EgoManaged);
        Assert.True(lobby.TryOccupySeat(0, "Alice"));
        Assert.True(lobby.TryOccupySeat(1, "Bob"));

        var deckA = new DeckList(
            Id: "deck-a",
            Name: "Deck A",
            Main: Enumerable.Repeat(91008001u, 10).ToArray(),
            Extra: [],
            Side: [91008003u]);
        var deckB = new DeckList(
            Id: "deck-b",
            Name: "Deck B",
            Main: Enumerable.Repeat(91008002u, 10).ToArray(),
            Extra: [],
            Side: [91008003u]);

        Assert.True(lobby.TrySetReady(0, deckA, ready: true));
        Assert.True(lobby.TrySetReady(1, deckB, ready: true));
        Assert.True(lobby.AllSeatsReady());

        // Game 1
        lobby.BeginDuel(SampleCatalog);
        Assert.Equal(RoomLifecyclePhase.InDuel, lobby.Phase);

        var factory = new ManagedDuelEngineFactory(DuelWireFormat.ModernTlv);
        var scripts = new CompositeScriptProvider(new Dictionary<string, string>());
        var opts = new DuelEngineOptions { CoreKind = DuelCoreKind.EgoManaged, Seed = Xoshiro256Seed.FromSingleSeed(8001UL), StartHand = 3 };

        PromptTicket game1Ticket;
        using (var game1 = new DuelInstance("d1", factory, opts, SampleCatalog, scripts, lobby.Topology, lobby.CollectSeatDecks()))
        {
            DuelAdvanceBatch startBatch = game1.Start();
            Assert.NotNull(startBatch.ActivePrompt);
            game1Ticket = startBatch.ActivePrompt!.Issued.Ticket;
        }

        // Game 1 结束 -> 进入 SideDecking，比分 [1, 0]
        RoomLifecyclePhase afterG1 = lobby.RecordGameResult(winnerTeamSide: 0);
        Assert.Equal(RoomLifecyclePhase.SideDecking, afterG1);
        Assert.Equal([1, 0], lobby.ScoreSnapshot);
        Assert.False(lobby.AllSeatsReady());

        // 换边时企图塞入原卡池外的非法卡 -> 必须拒绝
        var forgedDeck = new DeckList(
            Id: "deck-forged",
            Name: "Forged",
            Main: Enumerable.Repeat(91008003u, 10).ToArray(),
            Extra: [],
            Side: [91008001u]);
        Assert.False(lobby.TrySetReady(0, forgedDeck, ready: true));

        // 合法 1 换 1 换边（Main 9x8001+1x8003, Side 1x8001）-> 放行
        var legalSidedDeck = new DeckList(
            Id: "deck-a-g2",
            Name: "Deck A G2",
            Main: [.. Enumerable.Repeat(91008001u, 9), 91008003u],
            Extra: [],
            Side: [91008001u]);
        Assert.True(lobby.TrySetReady(0, legalSidedDeck, ready: true));
        Assert.True(lobby.TrySetReady(1, deckB, ready: true));

        // Game 2 全新 DuelInstance：Game 1 的旧票据与旧 duelId 一律被拒绝
        lobby.BeginDuel(SampleCatalog);
        using (var game2 = new DuelInstance("d2", factory, opts, SampleCatalog, scripts, lobby.Topology, lobby.CollectSeatDecks()))
        {
            DuelAdvanceBatch g2Start = game2.Start();
            Assert.NotNull(g2Start.ActivePrompt);
            Assert.NotEqual(game1Ticket.SessionId, g2Start.ActivePrompt!.Issued.Ticket.SessionId);

            DuelAnswerOutcome staleRaw = game2.TrySubmitRawAnswer(game1Ticket, BitConverter.GetBytes(7));
            Assert.False(staleRaw.Accepted);
            Assert.Equal("stale_prompt", staleRaw.ErrorCode);

            DuelAnswerOutcome staleDuelId = game2.TrySubmitOptionAnswer("d1", 0, "p1", ["ep"]);
            Assert.False(staleDuelId.Accepted);
            Assert.Equal("stale_prompt", staleDuelId.ErrorCode);
        }

        RoomLifecyclePhase afterG2 = lobby.RecordGameResult(winnerTeamSide: 0);
        Assert.Equal(RoomLifecyclePhase.Completed, afterG2);
        Assert.Equal([2, 0], lobby.ScoreSnapshot);
    }

    [Fact]
    public void PromptTicketGate_RejectsWrongSeatExpiredAndInvalidOptionIdsWithoutCorruptingPrompt()
    {
        var topology = new SeatTopology(RoomMatchMode.Single1v1);
        var factory = new ManagedDuelEngineFactory(DuelWireFormat.ModernTlv);
        var scripts = new CompositeScriptProvider(new Dictionary<string, string>());
        var deck = new DeckList("d", "Gate Deck", Enumerable.Repeat(91008001u, 10).ToArray(), [], []);
        var opts = new DuelEngineOptions { CoreKind = DuelCoreKind.EgoManaged, Seed = Xoshiro256Seed.FromSingleSeed(8002UL), StartHand = 3 };

        using var duel = new DuelInstance("d-gate", factory, opts, SampleCatalog, scripts, topology, [deck, deck], promptTimeout: TimeSpan.FromSeconds(30));
        DuelAdvanceBatch start = duel.Start();
        Assert.NotNull(start.ActivePrompt);
        ProjectedPromptDto p0 = duel.GetPromptForSeat(0)!;
        Assert.NotNull(p0);
        Assert.Null(duel.GetPromptForSeat(1)); // 非当前执子席位绝不获得票据

        // 1. 越席代答拒绝
        DuelAnswerOutcome wrongSeat = duel.TrySubmitOptionAnswer("d-gate", seatIndex: 1, p0.Ticket, ["ep"]);
        Assert.False(wrongSeat.Accepted);
        Assert.Equal("stale_prompt", wrongSeat.ErrorCode);

        // 2. 非法 optionId 拒绝且不消耗当前有效票据
        DuelAnswerOutcome badOption = duel.TrySubmitOptionAnswer("d-gate", seatIndex: 0, p0.Ticket, ["forged_option"]);
        Assert.False(badOption.Accepted);
        Assert.Equal("invalid_option_id", badOption.ErrorCode);
        Assert.NotNull(duel.GetPromptForSeat(0));

        // 3. 超时过期票据拒绝
        DuelAnswerOutcome expired = duel.TrySubmitOptionAnswer("d-gate", seatIndex: 0, p0.Ticket, ["ep"], nowUtc: DateTimeOffset.UtcNow.AddMinutes(5));
        Assert.False(expired.Accepted);
        Assert.Equal("stale_prompt", expired.ErrorCode);

        // 4. 在新局上验证合法应答只能消费一次，重复提交立即拒绝 stale_prompt
        using var duel2 = new DuelInstance("d-gate-2", factory, opts, SampleCatalog, scripts, new SeatTopology(RoomMatchMode.Single1v1), [deck, deck]);
        duel2.Start();
        ProjectedPromptDto firstPrompt = duel2.GetPromptForSeat(0)!;
        DuelAnswerOutcome ok = duel2.TrySubmitOptionAnswer("d-gate-2", seatIndex: 0, firstPrompt.Ticket, ["ep"]);
        Assert.True(ok.Accepted);

        DuelAnswerOutcome replay = duel2.TrySubmitOptionAnswer("d-gate-2", seatIndex: 0, firstPrompt.Ticket, ["ep"]);
        Assert.False(replay.Accepted);
        Assert.Equal("stale_prompt", replay.ErrorCode);
    }

    [Fact]
    public void BoardProjection_HidesFaceDownFieldCodesFromOpponentAndSpectatorIn2v2Tag()
    {
        var topology = new SeatTopology(RoomMatchMode.Tag2v2);
        var factory = new ManagedDuelEngineFactory(DuelWireFormat.ModernTlv);
        var scripts = new CompositeScriptProvider(new Dictionary<string, string>());
        var deck = new DeckList("d", "Gate Deck", Enumerable.Repeat(91008001u, 10).ToArray(), [], []);
        var opts = new DuelEngineOptions
        {
            CoreKind = DuelCoreKind.EgoManaged,
            Seed = Xoshiro256Seed.FromSingleSeed(8003UL),
            StartHand = 3,
            IsTagDuel = true,
        };

        using var duel = new DuelInstance("d-tag-fog", factory, opts, SampleCatalog, scripts, topology, [deck, deck, deck, deck]);
        duel.Start();

        // Seat 0 为 A 队首发执子者，应获得主阶段询问；Seat 1（A 队非执子搭档）、Seat 2/3（B 队）均不得获得询问
        ProjectedPromptDto? seat0Prompt = duel.GetPromptForSeat(0);
        Assert.NotNull(seat0Prompt);
        Assert.Null(duel.GetPromptForSeat(1));
        Assert.Null(duel.GetPromptForSeat(2));
        Assert.Null(duel.GetPromptForSeat(3));

        // Seat 0 选择“里侧守备放置”怪兽
        ProjectedPromptOptionDto setOption = seat0Prompt!.Options.First(o => o.Label.Contains("里侧守备放置", StringComparison.Ordinal));
        DuelAnswerOutcome setRes = duel.TrySubmitOptionAnswer("d-tag-fog", 0, seat0Prompt.Ticket, [setOption.Id]);
        Assert.True(setRes.Accepted);

        // 若弹出选格提示则选怪兽区 1
        ProjectedPromptDto? placePrompt = duel.GetPromptForSeat(0);
        if (placePrompt is { Kind: "place" })
        {
            DuelAnswerOutcome placeRes = duel.TrySubmitOptionAnswer("d-tag-fog", 0, placePrompt.Ticket, [placePrompt.Options[0].Id]);
            Assert.True(placeRes.Accepted);
        }

        ProjectedBoardDto seat0View = duel.ProjectBoardForSeat(0);
        ProjectedBoardDto seat1TeammateView = duel.ProjectBoardForSeat(1);
        ProjectedBoardDto seat2OppView = duel.ProjectBoardForSeat(2);
        ProjectedBoardDto spectatorView = duel.ProjectBoardForSpectator();

        ProjectedFieldCardDto ownCard = Assert.Single(seat0View.Sides[0].Field);
        Assert.False(ownCard.FaceUp);
        Assert.Equal(91008001u, ownCard.Code); // 己方执子者可见己方里侧场上卡

        ProjectedFieldCardDto teammateCard = Assert.Single(seat1TeammateView.Sides[0].Field);
        Assert.False(teammateCard.FaceUp);
        Assert.Equal(91008001u, teammateCard.Code); // 2v2 队友可见己方场上暗牌

        ProjectedFieldCardDto oppCard = Assert.Single(seat2OppView.Sides[0].Field);
        Assert.False(oppCard.FaceUp);
        Assert.Null(oppCard.Code); // 对手严禁透视里侧卡密

        ProjectedFieldCardDto specCard = Assert.Single(spectatorView.Sides[0].Field);
        Assert.False(specCard.FaceUp);
        Assert.Null(specCard.Code); // 观战者严禁透视里侧卡密
    }
}
