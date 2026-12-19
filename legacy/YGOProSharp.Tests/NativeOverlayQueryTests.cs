using YGOProSharp.NativeApi.Edo;
using YGOProSharp.NativeApi.Kcg;

namespace YGOProSharp.Tests;

public sealed class NativeOverlayQueryTests
{
    // 固定测试局仅加载内嵌脚本。重复向同一怪兽格添加的两张卡由原生调试接口变为素材。
    private const string Setup = """
        assert(Debug.AddCard(100011,0,0,4,2,1))
        assert(Debug.AddCard(100012,0,0,4,2,1))
        assert(Debug.AddCard(100013,0,0,4,2,1))
        """;

    [Fact]
    public void EdoMaterialUsesTheHostZoneAndOverlayIndex()
    {
        using var native = EdoDuelSession.Create(new EdoDuelOptions
        {
            EnableLuaHardening = false, ScriptReader = _ => null,
            CardReader = code => new EdoCardData { Code = code, Type = EdoCardType.Monster | EdoCardType.Normal }
        });
        Assert.True(native.LoadScript("overlay_test.lua", Setup));
        Check((loc, flags, seq) => native.QueryCard(new EdoQueryInfo
        {
            Flags = (EdoQueryFlags)flags, Location = (EdoLocation)loc, Sequence = 2, OverlaySequence = seq
        }));
    }

    [Fact]
    public void KcgMaterialUsesTheHostZoneAndOverlayIndex()
    {
        using var native = KcgDuelSession.Create(new KcgDuelOptions
        {
            EnableLuaHardening = false, ScriptReader = _ => null,
            CardReader = code => new KcgCardData { Code = code, Type = KcgCardType.Monster | KcgCardType.Normal }
        });
        Assert.True(native.LoadScript("overlay_test.lua", Setup));
        Check((loc, flags, seq) => native.QueryCard(new KcgQueryInfo
        {
            Flags = (KcgQueryFlags)flags, Location = (KcgLocation)loc, Sequence = 2, OverlaySequence = seq
        }));
    }

    private static void Check(Func<uint, uint, uint, byte[]> query)
    {
        var host = query(4, 0x10000, 0);
        Assert.Equal(2u, BinaryPrimitives.ReadUInt32LittleEndian(host.AsSpan(6)));
        for (uint i = 0; i < 2; i++)
        {
            var code = BinaryPrimitives.ReadUInt32LittleEndian(host.AsSpan(10 + 4 * (int)i));
            Assert.Equal(100012u + i, code);
            var material = query(0x84, 1, i);
            Assert.Equal(23, material.Length);
            Assert.Equal(code, BinaryPrimitives.ReadUInt32LittleEndian(material.AsSpan(6)));
            Assert.Equal(0x100000u, BinaryPrimitives.ReadUInt32LittleEndian(material.AsSpan(12)));
            Assert.Equal(0x80000000u, BinaryPrimitives.ReadUInt32LittleEndian(material.AsSpan(19)));
            var detail = query(0x84, 3, i);
            Assert.Equal(i, BinaryPrimitives.ReadUInt32LittleEndian(detail.AsSpan(16)));
        }
        // 旧库仅能恢复卡密与序号。专用重编任务要求能取得动态字段。
        try
        {
            var fields = query(0x84, 1 | 8, 1);
            Assert.Equal(33, fields.Length);
            Assert.Equal(100013u, BinaryPrimitives.ReadUInt32LittleEndian(fields.AsSpan(6)));
            Assert.Equal(17u, BinaryPrimitives.ReadUInt32LittleEndian(fields.AsSpan(16)));
        }
        catch (NotSupportedException) when (Environment.GetEnvironmentVariable("YGO_REQUIRE_OVERLAY_FIELDS") != "1")
        {
            Assert.Throws<NotSupportedException>(() => query(0x84, 8, 0));
        }
        Assert.Empty(query(0x84, 1, 2));
        Assert.Empty(query(0x84, 1, uint.MaxValue));
    }
}
