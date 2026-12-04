namespace YGOProSharp.NativeApi.Edo;

/// <summary>
/// 托管侧 EDOPro 卡片数据模型（64 位种族 + 可变长度字段数组）。
/// </summary>
public sealed class EdoCardData
{
    public uint Code { get; init; }
    public uint Alias { get; init; }
    public ushort[] SetCodes { get; init; } = [];
    public EdoCardType Type { get; init; }
    public uint Level { get; init; }
    public EdoAttribute Attribute { get; init; }
    public EdoRace Race { get; init; }
    public int Attack { get; init; }
    public int Defense { get; init; }
    public uint LScale { get; init; }
    public uint RScale { get; init; }
    public uint LinkMarker { get; init; }

    /// <summary>
    /// 将经典 CDB 的 64 位压缩 setcode（最多 4 段 16 位字段）展开为 EDO 字段数组。
    /// </summary>
    public static ushort[] UnpackSetCodes(ulong packedSetCode)
    {
        if (packedSetCode == 0)
            return [];

        List<ushort> result = new(4);
        ulong value = packedSetCode;
        while (value != 0)
        {
            ushort part = (ushort)(value & 0xFFFF);
            if (part != 0)
                result.Add(part);
            value >>= 16;
        }
        return result.ToArray();
    }
}
