namespace YGOProSharp.Tests;

public sealed class ClassicIdlePromptTests
{
    // 独立于生产编码器构造 Classic 消息体。每个组的数量都不同，便于发现错位。
    private static byte[] Body()
    {
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        writer.Write((byte)1);
        for (byte group = 0; group < 6; ++group)
        {
            writer.Write((byte)(group + 1));
            for (byte i = 0; i <= group; ++i)
            {
                writer.Write(group == 5 && i == 0 ? 0x800003e9u : 1001u);
                writer.Write((byte)1);
                writer.Write((byte)CardLocation.Hand);
                writer.Write(i);
                if (group == 5)
                    writer.Write(0x12345678);
            }
        }
        writer.Write(new byte[] { 1, 0, 1 });
        return buffer.ToArray();
    }

    [Fact]
    public void FullAndSummaryReadersStopAtSameBoundaryAndPreserveWireChoices()
    {
        byte[] bytes = [.. Body(), 0xab];
        var core = new CoreMessageReader(bytes);
        using var reader = new BinaryReader(new MemoryStream(bytes));
        Assert.True(ClassicIdlePrompt.TryRead(reader, out var options, out var cards));

        Assert.Equal(new ClassicIdleOptions(1, 1, 2, 3, 4, 5, 6, true, false, true), options);
        Assert.Equal(options, ClassicIdlePrompt.ReadSummary(core));
        Assert.Equal(0xab, core.ReadByte());
        Assert.Equal(0xab, reader.ReadByte());
        Assert.Equal(21, cards.Length);
        int cursor = 0;
        for (int group = 0; group < 6; ++group)
        {
            for (int index = 0; index <= group; ++index)
            {
                var card = cards[cursor++];
                Assert.Equal(new ClassicIdleCard((ClassicIdleCommand)group, index, 1001, 1,
                    CardLocation.Hand, (byte)index, group == 5 ? 0x12345678 : 0, group == 5 && index == 0), card);
                Assert.Equal((index << 16) | group, card.Response);
                Assert.True(options.Allows(card.Response));
            }
            Assert.False(options.Allows(((group + 1) << 16) | group));
        }
        Assert.True(options.Allows(6));
        Assert.False(options.Allows(7));
        Assert.True(options.Allows(8));
        Assert.False(options.Allows(9));
        Assert.False(options.Allows((1 << 16) | 6));
        Assert.False(options.Allows((1 << 16) | 8));
        Assert.False(options.Allows(-1));
    }

    [Fact]
    public void BothReadersRejectEveryTruncatedPrefix()
    {
        byte[] body = Body();
        for (int size = 0; size < body.Length; ++size)
        {
            var core = new CoreMessageReader(body.AsMemory(0, size));
            using var reader = new BinaryReader(new MemoryStream(body, 0, size));
            Assert.Throws<EndOfStreamException>(() => ClassicIdlePrompt.ReadSummary(core));
            Assert.False(ClassicIdlePrompt.TryRead(reader, out _, out var cards));
            Assert.Empty(cards);
        }
    }
}
