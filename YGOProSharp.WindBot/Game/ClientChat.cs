namespace WindBot.Game;

/// <summary>只向创建本队列的连接发送聊天。使用单调时钟，避免系统校时影响冷却。</summary>
internal sealed class ClientChat(YGOClient connection, int interval, int capacity)
{
    private readonly Queue<string> _messages = new();
    private long _next;

    internal int Count
    {
        get { lock (_messages) return _messages.Count; }
    }

    internal void Send(string message)
    {
        if (string.IsNullOrEmpty(message))
            return;

        lock (_messages)
        {
            long now = Environment.TickCount64;
            if (_messages.Count > 0 || now < _next)
            {
                if (_messages.Count == capacity)
                    _messages.Dequeue();
                _messages.Enqueue(message);
                return;
            }
            _next = now + interval;
        }
        SendImmediate(message);
    }

    internal void Delay(int milliseconds)
    {
        if (milliseconds > 0)
            lock (_messages)
                _next = Math.Max(_next, Environment.TickCount64 + milliseconds);
    }

    internal void Clear()
    {
        lock (_messages)
        {
            _messages.Clear();
            _next = 0;
        }
    }

    internal bool Flush()
    {
        string message;
        lock (_messages)
        {
            long now = Environment.TickCount64;
            if (now < _next || !_messages.TryDequeue(out message))
                return false;
            _next = now + interval;
        }

        // 内存直连可能同步回调宿主，不能在队列锁内发送。
        SendImmediate(message);
        return true;
    }

    internal void SendImmediate(string message)
    {
        if (string.IsNullOrEmpty(message))
            return;
        using var packet = GamePacketFactory.Create(CtosMessage.Chat);
        packet.WriteUnicodeAutoLength(message, 255);
        connection.Send(packet);
    }
}
