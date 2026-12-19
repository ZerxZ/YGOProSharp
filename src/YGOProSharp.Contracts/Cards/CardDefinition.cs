namespace YGOProSharp.Contracts.Cards;

/// <summary>
/// 覆盖传统 YGO、EDO、KCG 与托管 Ego 四核的超集不可变卡片定义。
/// Level 使用有符号 int32 支持暗同调负数等级；Race 使用 uint64 支持扩展种族位；SetCodes 使用变长数组避免截断。
/// </summary>
public sealed record CardDefinition
{
    public const int UnknownStatValue = -2;

    public required uint Code { get; init; }
    public uint Alias { get; init; }
    public IReadOnlyList<ushort> SetCodes { get; init; } = [];
    public uint Type { get; init; }
    public int Attack { get; init; }
    public int Defense { get; init; }
    public int Level { get; init; }
    public uint LinkMarker { get; init; }
    public uint LeftScale { get; init; }
    public uint RightScale { get; init; }
    public ulong Race { get; init; }
    public uint Attribute { get; init; }
    public uint Category { get; init; }
    public uint Ot { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public IReadOnlyList<string> EffectTexts { get; init; } = [];

    /// <summary>返回规则同名判定所用的基准卡号（优先 Alias，否则 Code）。</summary>
    public uint CanonicalCode => Alias != 0 ? Alias : Code;

    /// <summary>检查当前卡片是否属于目标字段（支持 12 位主字段与 4 位子字段匹配）。</summary>
    public bool MatchesSetCode(ushort targetSetCode)
    {
        if (targetSetCode == 0)
        {
            return false;
        }

        ushort targetBase = (ushort)(targetSetCode & 0x0FFFu);
        ushort targetSub = (ushort)(targetSetCode & 0xF000u);
        for (int i = 0; i < SetCodes.Count; i++)
        {
            ushort current = SetCodes[i];
            if ((current & 0x0FFFu) != targetBase)
            {
                continue;
            }

            if (targetSub == 0 || (current & 0xF000u) == targetSub)
            {
                return true;
            }
        }

        return false;
    }
}
