using System.Net;
using System.Net.Sockets;

namespace WindBot.Game;

/// <summary>固定客户端创建时的地址与协议设置。外部传输通道优先于 TCP 和 WebSocket。</summary>
internal sealed class ClientEndpoint(WindBotInfo info)
{
    private readonly string _host = info.Host;
    private readonly int _port = info.Port;
    private readonly bool _useWebSocket = info.UseWebSocket;
    private readonly bool _secure = info.WebSocketUseWss;
    private readonly string _path = info.WebSocketPath;
    private readonly WebSocketFramingMode _framing = info.WebSocketFramingMode;
    private readonly short _version = (short)info.Version;
    private readonly bool _extended = info.ExtendedJoinGame;
    internal string RoomInfo { get; } = info.HostInfo;

    internal byte[] JoinPacket(bool inMemory) => JoinGamePacket.Create(_version, RoomInfo, inMemory || _extended);

    internal readonly record struct Target(INetworkTransport Transport, string Host, Action<YGOClient> Connect);

    // 先解析目标，等执行器和收包处理器就绪后再连接。
    internal Target Resolve(INetworkTransport supplied)
    {
        if (supplied != null)
            return new(supplied, string.IsNullOrWhiteSpace(_host) ? "127.0.0.1" : _host, null);

        string host = _host?.Trim();
        if (string.IsNullOrEmpty(host))
            throw new InvalidOperationException("WindBot 服务器地址不能为空。");

        if (WebSocketUri(host) is { } uri)
            return new(new WebSocketNetworkClient(_framing), uri.Host, client => client.Connect(uri));

        if (!IPAddress.TryParse(host, out var address))
        {
            var addresses = Dns.GetHostAddresses(host);
            address = addresses.FirstOrDefault(ip => ip.AddressFamily == AddressFamily.InterNetwork)
                ?? addresses.FirstOrDefault()
                ?? throw new InvalidOperationException($"无法解析 WindBot 服务器地址 {host}。");
        }
        return new(new NetworkClient(), host, client => client.Connect(address, _port));
    }

    private Uri WebSocketUri(string host)
    {
        if (host.StartsWith("ws://", StringComparison.OrdinalIgnoreCase)
            || host.StartsWith("wss://", StringComparison.OrdinalIgnoreCase))
        {
            if (!Uri.TryCreate(host, UriKind.Absolute, out var uri))
                throw new InvalidOperationException("WindBot WebSocket 地址无效。");
            return uri;
        }

        if (!_useWebSocket)
            return null;

        var builder = new UriBuilder
        {
            Scheme = _secure ? Uri.UriSchemeWss : Uri.UriSchemeWs,
            Host = host,
            Port = _port > 0 ? _port : (_secure ? 443 : 80),
            Path = string.IsNullOrWhiteSpace(_path) ? "/" : _path.Trim()
        };
        return builder.Uri;
    }
}
