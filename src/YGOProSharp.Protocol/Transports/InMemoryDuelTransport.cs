using System.Threading.Channels;

namespace YGOProSharp.Protocol.Transports;

/// <summary>全双工帧传输契约，统一屏蔽 TCP、WebSocket 与同进程内存通道。</summary>
public interface IDuelTransport : IAsyncDisposable
{
    ValueTask SendFrameAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default);
    IAsyncEnumerable<ReadOnlyMemory<byte>> ReadFramesAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// 零 Socket 同进程全双工内存帧通道，供单机、内置声明式 Bot 与下游 EgoPro 嵌入式房间复用。
/// </summary>
public sealed class InMemoryDuelTransport : IDuelTransport
{
    private readonly ChannelWriter<ReadOnlyMemory<byte>> _outbound;
    private readonly ChannelReader<ReadOnlyMemory<byte>> _inbound;
    private int _disposed;

    private InMemoryDuelTransport(
        ChannelWriter<ReadOnlyMemory<byte>> outbound,
        ChannelReader<ReadOnlyMemory<byte>> inbound)
    {
        _outbound = outbound;
        _inbound = inbound;
    }

    public static (InMemoryDuelTransport ClientEnd, InMemoryDuelTransport ServerEnd) CreatePair()
    {
        var c2s = Channel.CreateUnbounded<ReadOnlyMemory<byte>>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false,
        });
        var s2c = Channel.CreateUnbounded<ReadOnlyMemory<byte>>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false,
        });

        return (
            new InMemoryDuelTransport(c2s.Writer, s2c.Reader),
            new InMemoryDuelTransport(s2c.Writer, c2s.Reader));
    }

    public ValueTask SendFrameAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        byte[] copy = frame.ToArray();
        if (!_outbound.TryWrite(copy))
        {
            throw new InvalidOperationException("Transport peer has closed the channel.");
        }

        return ValueTask.CompletedTask;
    }

    public IAsyncEnumerable<ReadOnlyMemory<byte>> ReadFramesAsync(CancellationToken cancellationToken = default) =>
        _inbound.ReadAllAsync(cancellationToken);

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _outbound.TryComplete();
        }

        return ValueTask.CompletedTask;
    }
}
