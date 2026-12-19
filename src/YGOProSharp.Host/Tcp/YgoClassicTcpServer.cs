using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using YGOProSharp.Contracts.Decks;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Contracts.Logging;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Host.Services;
using YGOProSharp.Protocol.ClassicTcp;
using YGOProSharp.Protocol.Framing;

namespace YGOProSharp.Host.Tcp;

/// <summary>
/// 经典 YGOPro / MDPro3 / KoishiPro 二进制 TCP 联机服务（默认监听 127.0.0.1:7911）。
/// 与 Web 大厅共享 HostRoomDirectory、CardCatalogStore 与官方/DIY 脚本库，支持 MDPro3 直接输入房号（如 1001）或 AI# 开房对弈。
/// </summary>
public sealed class YgoClassicTcpServer(
    HostRoomDirectory roomDirectory,
    CardCatalogStore catalogStore,
    HostScriptCatalog scriptCatalog,
    HostRoomSessionHub webHub,
    IConfiguration configuration,
    IHostEnvironment environment) : BackgroundService
{
    private readonly ILogger _logger = AppLog.CreateLogger<YgoClassicTcpServer>();
    private readonly ConcurrentDictionary<string, YgoClassicTcpRoomBridge> _bridges = new(StringComparer.Ordinal);
    private TcpListener? _listener;

    public int ListeningPort { get; private set; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        int port = ResolvePort();
        if (port < 0)
        {
            return;
        }

        _listener = new TcpListener(IPAddress.Loopback, port);
        try
        {
            _listener.Start();
            ListeningPort = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _logger.LogInformation("YGOPro / MDPro3 Classic TCP server listening on 127.0.0.1:{Port}.", ListeningPort);
        }
        catch (SocketException ex)
        {
            _logger.LogWarning("Could not bind YGOPro Classic TCP port {Port}: {Error}", port, ex.Message);
            return;
        }

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                TcpClient client = await _listener.AcceptTcpClientAsync(stoppingToken).ConfigureAwait(false);
                _ = HandleClientLoopAsync(client, stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _listener.Stop();
            foreach (YgoClassicTcpRoomBridge bridge in _bridges.Values)
            {
                bridge.Dispose();
            }

            _bridges.Clear();
        }
    }

    private async Task HandleClientLoopAsync(TcpClient tcpClient, CancellationToken ct)
    {
        tcpClient.NoDelay = true;
        await using var peer = new ClassicTcpPeer(tcpClient, tcpClient.GetStream());
        YgoClassicTcpRoomBridge? joinedBridge = null;
        var rxBuffer = new List<byte>(4096);
        byte[] readChunk = new byte[4096];

        try
        {
            while (!ct.IsCancellationRequested)
            {
                int n = await peer.Stream.ReadAsync(readChunk, ct).ConfigureAwait(false);
                if (n == 0) break;

                for (int i = 0; i < n; i++) rxBuffer.Add(readChunk[i]);

                while (rxBuffer.Count >= 2)
                {
                    byte[] snap = rxBuffer.ToArray();
                    if (!PacketFramer.TryReadFrame(snap, out byte packetId, out ReadOnlySpan<byte> body, out int consumed))
                    {
                        break;
                    }

                    rxBuffer.RemoveRange(0, consumed);
                    var ctos = (CtosMessage)packetId;

                    if (joinedBridge is null)
                    {
                        if (ctos == CtosMessage.PlayerInfo && YgoClassicTcpPackets.TryDecodePlayerInfo(body, out string name))
                        {
                            peer.Name = name;
                            continue;
                        }

                        if (ctos == CtosMessage.JoinGame && YgoClassicTcpPackets.TryDecodeJoinGame(body, out ClassicJoinGameRequest req))
                        {
                            DeckList botDeck = HostRoomSessionHelpers.BuildStarterDeck(catalogStore.Current, "tcp-bot", "EgoBot Starter");
                            YgoClassicTcpRoomBridge? existingForSeatCheck = null;
                            if (!string.IsNullOrWhiteSpace(req.Password))
                            {
                                _bridges.TryGetValue(req.Password.Trim(), out existingForSeatCheck);
                            }

                            var (lobby, assignedSeat, isNew, wantsBot) = roomDirectory.ResolveOrCreateTcpRoom(
                                req.Password,
                                peer.Name,
                                seat => existingForSeatCheck?.IsSeatClaimedByTcp(seat) == true,
                                botDeck);

                            joinedBridge = _bridges.GetOrAdd(
                                lobby.RoomId,
                                _ => new YgoClassicTcpRoomBridge(lobby, catalogStore, scriptCatalog, webHub));

                            await joinedBridge.AttachPeerAsync(peer, assignedSeat, isNew, wantsBot, ct).ConfigureAwait(false);
                            _logger.LogInformation("MDPro3 client '{Name}' joined room #{RoomId} (Seat={Seat}, New={IsNew}).",
                                peer.Name, lobby.RoomId, assignedSeat?.ToString() ?? "Observer", isNew);
                        }

                        continue;
                    }

                    await joinedBridge.HandlePacketAsync(peer, ctos, body.ToArray(), ct).ConfigureAwait(false);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException or InvalidDataException)
        {
        }
        finally
        {
            if (joinedBridge is not null)
            {
                await joinedBridge.DetachPeerAsync(peer).ConfigureAwait(false);
            }
        }
    }

    private int ResolvePort()
    {
        string? raw = configuration["YgoTcpPort"] ?? Environment.GetEnvironmentVariable("YGOPROSHARP_TCP_PORT");
        if (int.TryParse(raw, out int configured))
        {
            return configured;
        }

        // 测试环境（Development / TestServer）默认关闭真实端口占用，避免多测试并发冲突；Production 默认监听 7911
        return environment.IsProduction() ? 7911 : -1;
    }
}
