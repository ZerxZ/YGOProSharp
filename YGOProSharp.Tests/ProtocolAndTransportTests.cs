namespace YGOProSharp.Tests;

public sealed class ProtocolAndTransportTests
{
    [Fact]
    public void PacketFramerHandlesSplitAndStickyPackets()
    {
        PacketFramer framer = new();
        byte[] first = framer.Frame([1, 2, 3]);
        byte[] second = framer.Frame([4, 5]);

        framer.Append(first.AsSpan(0, 1));
        AssertFalse(framer.TryReadPacket(out _));

        framer.Append(first.AsSpan(1));
        AssertTrue(framer.TryReadPacket(out byte[] firstPacket));
        AssertSequenceEqual(new byte[] { 1, 2, 3 }, firstPacket);

        byte[] sticky = [.. second, .. framer.Frame([6])];
        framer.Append(sticky);

        AssertTrue(framer.TryReadPacket(out byte[] secondPacket));
        AssertSequenceEqual(new byte[] { 4, 5 }, secondPacket);

        AssertTrue(framer.TryReadPacket(out byte[] thirdPacket));
        AssertSequenceEqual(new byte[] { 6 }, thirdPacket);
    }

    [Fact]
    public void PacketFramerRejectsOversizePackets()
    {
        PacketFramer framer = new(maxPacketLength: 4);
        Span<byte> header = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(header, 5);

        framer.Append(header);

        AssertThrows<InvalidDataException>(() => framer.TryReadPacket(out _));
    }

    [Fact]
    public async Task YgoClientWebSocketRoundTripsBothFramingModesAsync()
    {
        await VerifyYgoClientWebSocketModeAsync(WebSocketFramingMode.LengthPrefixed);
        await VerifyYgoClientWebSocketModeAsync(WebSocketFramingMode.MessagePerPacket);
    }

    [Fact]
    public async Task InMemoryNetworkTransportRoundTripsAndPropagatesDisconnectAsync()
    {
        // 1. 验证 connected:false -> Connect() 触发两端 Connected 事件与缓冲派发
        (InMemoryNetworkTransport clientTransport, InMemoryNetworkTransport serverTransport) =
            InMemoryNetworkTransport.CreatePair(connected: false);

        bool clientConnected = false;
        bool serverConnected = false;
        bool serverDisconnected = false;

        YGOClient client = new(clientTransport);
        YGOClient server = new(serverTransport);
        client.Connected += () => clientConnected = true;
        server.Connected += () => serverConnected = true;
        server.Disconnected += _ => serverDisconnected = true;

        List<byte[]> serverReceived = new();
        List<byte[]> clientReceived = new();
        server.PacketReceivedRaw += p => serverReceived.Add(p.ToArray());
        client.PacketReceivedRaw += p => clientReceived.Add(p.ToArray());

        clientTransport.Connect();
        client.Update();
        server.Update();

        AssertTrue(clientConnected);
        AssertTrue(serverConnected);

        client.Send(CtosMessage.HsReady);
        await client.SendAsync(new byte[] { (byte)CtosMessage.HandResult, 2, 0, 0, 0 });
        server.Update();

        AssertEqual(2, serverReceived.Count);
        AssertSequenceEqual(new byte[] { (byte)CtosMessage.HsReady }, serverReceived[0]);
        AssertSequenceEqual(new byte[] { (byte)CtosMessage.HandResult, 2, 0, 0, 0 }, serverReceived[1]);

        server.Send(new byte[] { (byte)StocMessage.SelectHand });
        client.Update();

        AssertEqual(1, clientReceived.Count);
        AssertSequenceEqual(new byte[] { (byte)StocMessage.SelectHand }, clientReceived[0]);

        // 2. 验证一端 Close 后对端同步断开
        client.Close();
        server.Update();
        AssertTrue(serverDisconnected);
        AssertFalse(server.IsConnected);

        // 3. 验证 YGOClient.CreateInMemoryPair 便捷工厂
        (YGOClient pairClient, YGOClient pairServer) = YGOClient.CreateInMemoryPair();
        byte[]? receivedFromPair = null;
        pairServer.PacketReceivedRaw += p => receivedFromPair = p.ToArray();
        pairClient.Send(CtosMessage.Surrender);
        pairServer.Update();
        AssertTrue(receivedFromPair is not null);
        AssertSequenceEqual(new byte[] { (byte)CtosMessage.Surrender }, receivedFromPair!);
        pairClient.Close();
    }
}
