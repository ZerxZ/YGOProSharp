using System.Net.Sockets;
using YGOProSharp.Bot.Client;
using YGOProSharp.Bot.Tactics;
using YGOProSharp.Contracts.Cards;
using YGOProSharp.Contracts.Decks;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Engines.Managed;
using YGOProSharp.Engines.Native;
using YGOProSharp.Host.Services;
using YGOProSharp.Protocol.ClassicTcp;
using YGOProSharp.Protocol.FogOfWar;
using YGOProSharp.Protocol.Framing;
using YGOProSharp.Protocol.Transports;
using YGOProSharp.Protocol.Wire;
using YGOProSharp.RoomServer.Duel;
using YGOProSharp.RoomServer.Lobby;
using YGOProSharp.RoomServer.Topology;

namespace YGOProSharp.Host.Tcp;

/// <summary>单个已连接的经典 YGOPro / MDPro3 TCP 客户端会话。</summary>
internal sealed class ClassicTcpPeer(TcpClient tcpClient, NetworkStream stream) : IAsyncDisposable
{
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private int _disposed;

    public string Name { get; set; } = "Duelist";
    public int? SeatIndex { get; set; }
    public bool IsObserver => SeatIndex is null;
    public PromptTicket? ActivePromptTicket { get; set; }
    public DeckList? LastUploadedDeck { get; set; }
    public NetworkStream Stream => stream;

    public async ValueTask SendPacketAsync(byte[] packet, CancellationToken ct = default)
    {
        if (Volatile.Read(ref _disposed) != 0) return;
        await _sendLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (Volatile.Read(ref _disposed) == 0)
            {
                await stream.WriteAsync(packet, ct).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            try { stream.Dispose(); } catch { }
            try { tcpClient.Dispose(); } catch { }
            _sendLock.Dispose();
        }

        return ValueTask.CompletedTask;
    }
}

/// <summary>
/// 经典 YGOPro / MDPro3 TCP 房间与 DuelInstance 实时桥接器。
/// 复用了全仓唯一 RoomLobby、DuelInstance、PromptTicketGate、SeatViewProjector 与 DeclarativeBeatdownTactic，
/// 确保 MDPro3 联机、Web 大厅与声明式 Bot 共享同一套房间目录与规则真源。
/// </summary>
internal sealed class YgoClassicTcpRoomBridge(
    RoomLobby lobby,
    CardCatalogStore catalogStore,
    IDuelScriptProvider scriptProvider,
    HostRoomSessionHub webHub) : IDisposable
{
    private const uint ExtraDeckTypeMask = 0x4802040u; // Fusion | Synchro | Xyz | Link
    private const uint ClassicRefreshFlags = 0xF81FFFu;

    private readonly Lock _gate = new();
    private readonly List<ClassicTcpPeer> _peers = [];
    private readonly Dictionary<int, ClassicTcpPeer> _seatPeers = [];
    private ClassicTcpPeer? _hostPeer;
    private DuelInstance? _activeDuel;
    private CancellationTokenSource? _duelCts;
    private int _gameCounter;

    public RoomLobby Lobby => lobby;

    public bool IsSeatClaimedByTcp(int seatIndex)
    {
        lock (_gate) return _seatPeers.ContainsKey(seatIndex);
    }

    public async Task AttachPeerAsync(ClassicTcpPeer peer, int? assignedSeat, bool isNewRoom, bool wantsBot, CancellationToken ct)
    {
        bool isHost;
        List<byte[]> initPackets = [];
        List<(ClassicTcpPeer Target, byte[] Packet)> broadcastPackets = [];

        lock (_gate)
        {
            _peers.Add(peer);
            peer.SeatIndex = assignedSeat;
            if (assignedSeat is int seat)
            {
                _seatPeers[seat] = peer;
                _hostPeer ??= peer;
            }

            isHost = ReferenceEquals(_hostPeer, peer);
            byte modeByte = lobby.Topology.Mode switch
            {
                RoomMatchMode.Match1v1 => 1,
                RoomMatchMode.Tag2v2 => 2,
                _ => 0,
            };
            int startLp = lobby.Topology.IsTag ? 16000 : 8000;

            initPackets.Add(YgoClassicTcpPackets.EncodeJoinGame(
                lfListHash: 0, region: 2, mode: modeByte, masterRule: 5,
                noCheckDeck: true, noShuffleDeck: false,
                startLp: startLp, startHand: 5, drawCount: 1, timeLimit: 240));
            initPackets.Add(YgoClassicTcpPackets.EncodeTypeChange(
                assignedSeat is int s ? (byte)s : ClassicPlayerType.Observer, isHost));

            for (int i = 0; i < lobby.Seats.Count; i++)
            {
                if (lobby.Seats[i] is RoomSeatSlot slot)
                {
                    initPackets.Add(YgoClassicTcpPackets.EncodePlayerEnter(slot.PlayerName, (byte)i));
                    if (slot.IsReady)
                    {
                        initPackets.Add(YgoClassicTcpPackets.EncodePlayerChange((byte)i, ClassicPlayerChange.Ready));
                    }
                }
            }

            short watchCount = (short)_peers.Count(p => p.IsObserver);
            if (watchCount > 0)
            {
                initPackets.Add(YgoClassicTcpPackets.EncodeWatchChange(watchCount));
            }

            string welcome = wantsBot
                ? $"已加入 YGOProSharp v2 房间 #{lobby.RoomId}（已自动配置 EgoBot 对手，选好卡组点击准备后开始即可开战！）"
                : $"已加入 YGOProSharp v2 房间 #{lobby.RoomId}（引擎：{lobby.CoreKind}）。";
            initPackets.Add(YgoClassicTcpPackets.EncodeSystemChat(welcome));

            if (assignedSeat is int joinedSeat)
            {
                byte[] enterPkt = YgoClassicTcpPackets.EncodePlayerEnter(peer.Name, (byte)joinedSeat);
                foreach (ClassicTcpPeer other in _peers)
                {
                    if (!ReferenceEquals(other, peer)) broadcastPackets.Add((other, enterPkt));
                }
            }
            else
            {
                byte[] watchPkt = YgoClassicTcpPackets.EncodeWatchChange(watchCount);
                foreach (ClassicTcpPeer other in _peers)
                {
                    if (!ReferenceEquals(other, peer)) broadcastPackets.Add((other, watchPkt));
                }
            }
        }

        foreach (byte[] pkt in initPackets) await peer.SendPacketAsync(pkt, ct).ConfigureAwait(false);
        foreach (var (target, pkt) in broadcastPackets) await target.SendPacketAsync(pkt, ct).ConfigureAwait(false);
        await webHub.BroadcastRoomStateAsync(lobby.RoomId, $"MDPro3 玩家 {peer.Name} 已接入房间 #{lobby.RoomId}。", ct).ConfigureAwait(false);
    }

    public async Task HandlePacketAsync(ClassicTcpPeer peer, CtosMessage msg, ReadOnlyMemory<byte> body, CancellationToken ct)
    {
        switch (msg)
        {
            case CtosMessage.UpdateDeck when YgoClassicTcpPackets.TryDecodeUpdateDeck(body.Span, out ClassicDeckPayload rawDeck):
                HandleUpdateDeck(peer, rawDeck);
                break;

            case CtosMessage.HsReady:
                await HandleReadyAsync(peer, ready: true, ct).ConfigureAwait(false);
                break;

            case CtosMessage.HsNotReady:
                await HandleReadyAsync(peer, ready: false, ct).ConfigureAwait(false);
                break;

            case CtosMessage.HsStart:
                await TryStartDuelAsync(peer, ct).ConfigureAwait(false);
                break;

            case CtosMessage.Response:
                HandleDuelResponse(peer, body.Span);
                break;

            case CtosMessage.Surrender:
                await HandleSurrenderAsync(peer, ct).ConfigureAwait(false);
                break;

            case CtosMessage.Chat:
            {
                string text = YgoClassicTcpPackets.DecodeFixedUtf16(body.Span, 255);
                if (!string.IsNullOrWhiteSpace(text))
                {
                    short sender = peer.SeatIndex is int s ? (short)s : ClassicPlayerType.YellowSystemChat;
                    await BroadcastAsync(YgoClassicTcpPackets.EncodeChat(sender, text), ct).ConfigureAwait(false);
                }

                break;
            }
        }
    }

    public async Task DetachPeerAsync(ClassicTcpPeer peer)
    {
        byte[]? leaveBroadcast = null;
        lock (_gate)
        {
            _peers.Remove(peer);
            if (peer.SeatIndex is int seat && _seatPeers.TryGetValue(seat, out ClassicTcpPeer? current) && ReferenceEquals(current, peer))
            {
                _seatPeers.Remove(seat);
                if (lobby.Phase == RoomLifecyclePhase.WaitingForPlayers)
                {
                    _ = lobby.TryLeaveSeat(seat);
                    leaveBroadcast = YgoClassicTcpPackets.EncodePlayerChange((byte)seat, ClassicPlayerChange.Leave);
                }
            }

            if (ReferenceEquals(_hostPeer, peer))
            {
                _hostPeer = _seatPeers.Values.FirstOrDefault();
            }
        }

        if (leaveBroadcast is not null)
        {
            await BroadcastAsync(leaveBroadcast, CancellationToken.None).ConfigureAwait(false);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _duelCts?.Cancel();
            _duelCts?.Dispose();
            _duelCts = null;
            _activeDuel?.Dispose();
            _activeDuel = null;
        }
    }

    private void HandleUpdateDeck(ClassicTcpPeer peer, ClassicDeckPayload payload)
    {
        if (peer.SeatIndex is not int seat) return;
        CardCatalogSnapshot catalog = catalogStore.Current;
        var main = new List<uint>(payload.MainAndExtra.Length);
        var extra = new List<uint>();

        for (int i = 0; i < payload.MainAndExtra.Length; i++)
        {
            uint code = payload.MainAndExtra[i];
            if (code == 0) continue;
            CardDefinition? def = catalog.TryGetCard(code);
            if (def is not null && (def.Type & ExtraDeckTypeMask) != 0) extra.Add(code);
            else main.Add(code);
        }

        peer.LastUploadedDeck = new DeckList($"tcp-{seat}", $"{peer.Name} Deck", main, extra, payload.Side);
    }

    private async Task HandleReadyAsync(ClassicTcpPeer peer, bool ready, CancellationToken ct)
    {
        if (peer.SeatIndex is not int seat) return;
        DeckList deck = peer.LastUploadedDeck ?? HostRoomSessionHelpers.BuildStarterDeck(catalogStore.Current, $"tcp-{seat}", $"{peer.Name} Starter");

        bool accepted;
        lock (_gate) accepted = lobby.TrySetReady(seat, deck, ready);
        if (!accepted) return;

        await BroadcastAsync(YgoClassicTcpPackets.EncodePlayerChange((byte)seat, ready ? ClassicPlayerChange.Ready : ClassicPlayerChange.NotReady), ct).ConfigureAwait(false);
        await webHub.BroadcastRoomStateAsync(lobby.RoomId, $"MDPro3 玩家 {peer.Name} {(ready ? "已准备" : "取消准备")}。", ct).ConfigureAwait(false);
    }

    private async Task TryStartDuelAsync(ClassicTcpPeer requester, CancellationToken ct)
    {
        DuelInstance duel;
        DeckList[] decks;
        DuelEngineOptions options;
        List<(int Seat, ClassicTcpPeer Peer, InMemoryDuelTransport ClientEnd)> humanEnds = [];
        List<(int Seat, InMemoryDuelTransport ClientEnd)> botEnds = [];
        List<(ClassicTcpPeer Peer, InMemoryDuelTransport ClientEnd)> specEnds = [];
        CancellationTokenSource duelCts;

        lock (_gate)
        {
            if (!ReferenceEquals(_hostPeer, requester) || _activeDuel is not null || !lobby.AllSeatsReady())
            {
                return;
            }

            CardCatalogSnapshot catalog = catalogStore.Current;
            lobby.BeginDuel(catalog);
            decks = lobby.CollectSeatDecks();

            // MDPro3 客户端固定消费经典 YGOPro 线格式（DuelWireFormat.Classic）
            IDuelEngineFactory factory = lobby.CoreKind == DuelCoreKind.EgoManaged
                ? new ManagedDuelEngineFactory(DuelWireFormat.Classic)
                : NativeDuelEngineCatalog.CreateFactories().First(f => f.CoreKind == DuelCoreKind.YgoClassic);

            options = new DuelEngineOptions
            {
                CoreKind = factory.CoreKind,
                IsTagDuel = lobby.Topology.IsTag,
                Seed = Xoshiro256Seed.FromSingleSeed((ulong)Random.Shared.NextInt64(1, long.MaxValue)),
                StartLpTeamA = lobby.Topology.IsTag ? 16000 : 8000,
                StartLpTeamB = lobby.Topology.IsTag ? 16000 : 8000,
                StartHand = 5,
                DrawCount = 1,
            };

            string duelId = $"tcp-d{++_gameCounter}";
            duel = new DuelInstance(duelId, factory, options, catalog, scriptProvider, lobby.Topology, decks);
            _activeDuel = duel;
            _duelCts = new CancellationTokenSource();
            duelCts = _duelCts;

            for (int seat = 0; seat < lobby.Topology.SeatCount; seat++)
            {
                var (cEnd, sEnd) = InMemoryDuelTransport.CreatePair();
                duel.AttachSeatTransport(seat, sEnd);
                if (_seatPeers.TryGetValue(seat, out ClassicTcpPeer? human))
                {
                    humanEnds.Add((seat, human, cEnd));
                }
                else if (lobby.Seats[seat] is { IsBot: true })
                {
                    botEnds.Add((seat, cEnd));
                }
            }

            foreach (ClassicTcpPeer peer in _peers)
            {
                if (peer.IsObserver)
                {
                    var (cEnd, sEnd) = InMemoryDuelTransport.CreatePair();
                    duel.AttachSpectatorTransport(sEnd);
                    specEnds.Add((peer, cEnd));
                }
            }
        }

        // 先向全体 MDPro3 发送 STOC_DUEL_START 与按视角定制的 MSG_START
        await BroadcastAsync(YgoClassicTcpPackets.EncodeDuelStart(), ct).ConfigureAwait(false);
        short d0 = (short)decks[0].Main.Count, e0 = (short)decks[0].Extra.Count;
        short d1 = (short)decks[1].Main.Count, e1 = (short)decks[1].Extra.Count;

        foreach (var (seat, human, _) in humanEnds)
        {
            byte side = lobby.Topology.GetTeamSideForSeat(seat);
            await human.SendPacketAsync(YgoClassicTcpPackets.EncodeMsgStart(side, 5, options.StartLpTeamA, options.StartLpTeamB, d0, e0, d1, e1), ct).ConfigureAwait(false);
        }

        foreach (var (spec, _) in specEnds)
        {
            await spec.SendPacketAsync(YgoClassicTcpPackets.EncodeMsgStart(0x10, 5, options.StartLpTeamA, options.StartLpTeamB, d0, e0, d1, e1), ct).ConfigureAwait(false);
        }

        // 启动每席出站转发泵与声明式 Bot 驱动器
        foreach (var (seat, human, clientEnd) in humanEnds)
        {
            _ = PumpSeatToMdPro3Async(duel, seat, human, clientEnd, duelCts.Token);
        }

        foreach (var (spec, clientEnd) in specEnds)
        {
            _ = PumpSeatToMdPro3Async(duel, viewerSeat: null, spec, clientEnd, duelCts.Token);
        }

        foreach (var (seat, clientEnd) in botEnds)
        {
            byte team = lobby.Topology.GetTeamSideForSeat(seat);
            _ = PumpBotSeatAsync(duel, seat, team, clientEnd, duelCts.Token);
        }

        duel.Start();
        await SyncAllClassicZonesAsync(duel, humanEnds, specEnds, duelCts.Token).ConfigureAwait(false);
    }

    private void HandleDuelResponse(ClassicTcpPeer peer, ReadOnlySpan<byte> responseBytes)
    {
        DuelInstance? duel;
        PromptTicket? ticket;
        lock (_gate)
        {
            duel = _activeDuel;
            ticket = peer.ActivePromptTicket;
            peer.ActivePromptTicket = null;
        }

        if (duel is null || ticket is null || peer.SeatIndex is not int seat || ticket.Value.SeatIndex != seat)
        {
            return;
        }

        _ = duel.TrySubmitRawAnswer(ticket.Value, responseBytes, verifiedSenderSeatIndex: seat);
    }

    private async Task HandleSurrenderAsync(ClassicTcpPeer peer, CancellationToken ct)
    {
        if (peer.SeatIndex is not int seat) return;
        byte winnerTeam = (byte)(1 - lobby.Topology.GetTeamSideForSeat(seat));
        await BroadcastAsync(YgoClassicTcpPackets.EncodeGameMsg((byte)DuelMessageId.Win, [winnerTeam, 0]), ct).ConfigureAwait(false);
        await FinishDuelAsync(winnerTeam).ConfigureAwait(false);
    }

    private async Task PumpSeatToMdPro3Async(
        DuelInstance duel,
        int? viewerSeat,
        ClassicTcpPeer peer,
        InMemoryDuelTransport clientEnd,
        CancellationToken ct)
    {
        var rx = new List<byte>();
        try
        {
            await foreach (ReadOnlyMemory<byte> chunk in clientEnd.ReadFramesAsync(ct).ConfigureAwait(false))
            {
                foreach (byte b in chunk.Span) rx.Add(b);
                while (rx.Count >= 2)
                {
                    byte[] snap = rx.ToArray();
                    if (!PacketFramer.TryReadFrame(snap, out byte kindByte, out ReadOnlySpan<byte> body, out int consumed)) break;
                    rx.RemoveRange(0, consumed);

                    switch ((SeatPacketKind)kindByte)
                    {
                        case SeatPacketKind.DuelEvent when SeatWirePacketCodec.TryDecodeDuelEvent(body, out SeatDuelEventPacket ev):
                            await peer.SendPacketAsync(YgoClassicTcpPackets.EncodeGameMsg((byte)ev.MessageId, ev.SanitizedBody.Span), ct).ConfigureAwait(false);
                            if (ev.MessageId is DuelMessageId.NewPhase or DuelMessageId.Draw or DuelMessageId.Summoned or DuelMessageId.SpSummoned or DuelMessageId.ChainEnd)
                            {
                                await SendZoneRefreshesAsync(duel, viewerSeat, peer, ct).ConfigureAwait(false);
                            }

                            break;

                        case SeatPacketKind.PromptIssued when SeatWirePacketCodec.TryDecodePromptIssued(body, out SeatPromptIssuedPacket prompt):
                            await SendZoneRefreshesAsync(duel, viewerSeat, peer, ct).ConfigureAwait(false);
                            peer.ActivePromptTicket = prompt.Ticket;
                            byte team = lobby.Topology.GetTeamSideForSeat(prompt.Ticket.SeatIndex);
                            await peer.SendPacketAsync(YgoClassicTcpPackets.EncodeTimeLimit(team, 240), ct).ConfigureAwait(false);
                            await peer.SendPacketAsync(YgoClassicTcpPackets.EncodeGameMsg(prompt.Ticket.PromptType, prompt.SanitizedBody.Span), ct).ConfigureAwait(false);
                            break;

                        case SeatPacketKind.DuelEnded when SeatWirePacketCodec.TryDecodeDuelEnded(body, out SeatDuelEndedPacket ended):
                            await FinishDuelAsync(ended.WinnerTeamSide).ConfigureAwait(false);
                            return;
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            await clientEnd.DisposeAsync().ConfigureAwait(false);
        }
    }

    private async Task PumpBotSeatAsync(DuelInstance duel, int botSeat, byte teamSide, InMemoryDuelTransport clientEnd, CancellationToken ct)
    {
        await using var client = new SeatProtocolClient(duel.SessionId, $"Bot-{botSeat + 1}", clientEnd, catalogStore.Current, isObserver: false, logicalTeamSide: teamSide);
        var tactic = new DeclarativeBeatdownTactic();
        try
        {
            while (!client.IsDuelEnded && !ct.IsCancellationRequested)
            {
                PendingClientPrompt? prompt = await client.ReceiveNextPromptAsync(ct).ConfigureAwait(false);
                if (prompt is null) break;

                SeatClientObservation obs = client.GetObservationSnapshot();
                int ownLp = teamSide == 0 ? obs.Team0LifePoints : obs.Team1LifePoints;
                int oppLp = teamSide == 0 ? obs.Team1LifePoints : obs.Team0LifePoints;
                var ctx = new BotDecisionContext(
                    prompt.Ticket, obs.TurnNumber, ownLp, oppLp,
                    IsPartnerProtectedTurn: lobby.Topology.IsTag,
                    WireFormat: prompt.WireFormat, MessageId: prompt.MessageId,
                    OwnTeamSide: teamSide, Catalog: client.Catalog, Observation: obs);

                ReadOnlyMemory<byte> answer = tactic.DecideResponse(ctx, prompt.SanitizedBody.Span);
                _ = duel.TrySubmitRawAnswer(prompt.Ticket, answer.Span, verifiedSenderSeatIndex: botSeat);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task FinishDuelAsync(byte? winnerTeamSide)
    {
        bool closedHere = false;
        lock (_gate)
        {
            if (_activeDuel is not null)
            {
                closedHere = true;
                _duelCts?.Cancel();
                _duelCts?.Dispose();
                _duelCts = null;
                _activeDuel.Dispose();
                _activeDuel = null;
                if (lobby.Phase == RoomLifecyclePhase.InDuel)
                {
                    _ = lobby.RecordGameResult(winnerTeamSide);
                }
            }
        }

        if (closedHere)
        {
            await BroadcastAsync(YgoClassicTcpPackets.EncodeDuelEnd(), CancellationToken.None).ConfigureAwait(false);
            await webHub.BroadcastRoomStateAsync(lobby.RoomId, "MDPro3 对局已结束。", CancellationToken.None).ConfigureAwait(false);
        }
    }

    private static async Task SyncAllClassicZonesAsync(
        DuelInstance duel,
        List<(int Seat, ClassicTcpPeer Peer, InMemoryDuelTransport ClientEnd)> humans,
        List<(ClassicTcpPeer Peer, InMemoryDuelTransport ClientEnd)> specs,
        CancellationToken ct)
    {
        foreach (var (seat, peer, _) in humans) await SendZoneRefreshesAsync(duel, seat, peer, ct).ConfigureAwait(false);
        foreach (var (spec, _) in specs) await SendZoneRefreshesAsync(duel, null, spec, ct).ConfigureAwait(false);
    }

    private static async Task SendZoneRefreshesAsync(DuelInstance duel, int? viewerSeat, ClassicTcpPeer peer, CancellationToken ct)
    {
        ReadOnlySpan<byte> zones = [SeatVisibilityContext.LocationMonsterZone, SeatVisibilityContext.LocationSpellZone, SeatVisibilityContext.LocationHand, SeatVisibilityContext.LocationExtra];
        for (byte team = 0; team < 2; team++)
        {
            foreach (byte loc in zones)
            {
                byte[] query = duel.QuerySanitizedLocation(viewerSeat, team, loc, ClassicRefreshFlags);
                if (query.Length > 0)
                {
                    await peer.SendPacketAsync(YgoClassicTcpPackets.EncodeUpdateDataMsg(team, loc, query), ct).ConfigureAwait(false);
                }
            }
        }
    }

    private async Task BroadcastAsync(byte[] packet, CancellationToken ct)
    {
        ClassicTcpPeer[] targets;
        lock (_gate) targets = [.. _peers];
        foreach (ClassicTcpPeer p in targets) await p.SendPacketAsync(packet, ct).ConfigureAwait(false);
    }
}
