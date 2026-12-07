namespace YGOProSharp.NativeApi.Kcg;

/// <summary>
/// 托管侧 KCG（knight00/ocgcore-KCG）卡片数据模型（支持有符号负数等级 <see cref="Level"/>、64 位种族、可变长字段数组与 <see cref="Ot"/>）。
/// </summary>
public sealed class KcgCardData
{
    public uint Code { get; init; }
    public uint Alias { get; init; }
    public ushort[] SetCodes { get; init; } = [];
    public KcgCardType Type { get; init; }

    /// <summary>
    /// KCG 有符号等级/阶级/连接值（支持黑暗同调等负数等级）。
    /// </summary>
    public int Level { get; init; }

    public KcgAttribute Attribute { get; init; }
    public KcgRace Race { get; init; }
    public int Attack { get; init; }
    public int Defense { get; init; }
    public uint LScale { get; init; }
    public uint RScale { get; init; }
    public uint LinkMarker { get; init; }

    /// <summary>
    /// KCG 扩展字段：卡片规则归属标识 (<c>OCG_CardData.ot</c>)。
    /// </summary>
    public uint Ot { get; init; }

    /// <summary>
    /// 将经典 CDB 的 64 位压缩 setcode（最多 4 段 16 位字段）展开为 KCG 字段数组。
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
