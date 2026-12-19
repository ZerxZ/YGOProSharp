using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.EgoOcg.Core;

// 内部和经典流使用 32 位操作码。EDO/KCG 将操作码移到高 32 位，常数保留原始位宽。
[EgoLuaConstantGroup("DeclareOpcode", "OPCODE_")]
internal enum EgoDeclareOpcode : ulong
{
    Add = 0x40000000, Sub, Mul, Div, And, Or, Neg, Not, Band, Bor,
    Bnot = 0x40000010, Bxor, Lshift, Rshift, AllowAliases, AllowTokens,
    Iscode = 0x40000100, Issetcard, Istype, Israce, Isattribute,
    Getcode, Getsetcard, Gettype, Getrace, Getattribute
}

internal static class EgoDeclaration
{
    public const uint DefaultTypes = (uint)(CardType.Monster | CardType.Spell | CardType.Trap);

    public static ulong Normalize(ulong value) =>
        (uint)value == 0 && Enum.IsDefined((EgoDeclareOpcode)(value >> 32)) ? value >> 32 : value;

    public static ulong WireValue(ulong value, bool modern) =>
        modern && Enum.IsDefined((EgoDeclareOpcode)value) ? value << 32 : value;

    // 预先验证逆波兰表达式的栈深度，收到响应时再从卡片数据库读取并判断。两次共享同一套操作码语义。
    public static bool Matches(IReadOnlyList<ulong> filter, EgoCardData? data = null)
    {
        if (filter.Count is 0 or > byte.MaxValue)
            return false;
        Span<long> stack = stackalloc long[filter.Count];
        int depth = 0;
        bool allowAliases = false, allowTokens = false;
        foreach (ulong value in filter)
        {
            var op = (EgoDeclareOpcode)value;
            switch (op)
            {
                case EgoDeclareOpcode.AllowAliases: allowAliases = true; continue;
                case EgoDeclareOpcode.AllowTokens: allowTokens = true; continue;
                case >= EgoDeclareOpcode.Add and <= EgoDeclareOpcode.Or:
                case EgoDeclareOpcode.Band or EgoDeclareOpcode.Bor or EgoDeclareOpcode.Bxor
                    or EgoDeclareOpcode.Lshift or EgoDeclareOpcode.Rshift:
                    if (depth < 2) return false;
                    long b = stack[--depth], a = stack[depth - 1];
                    if (data is null) continue;
                    if (op == EgoDeclareOpcode.Div && (b == 0 || a == long.MinValue && b == -1))
                        return false;
                    stack[depth - 1] = op switch
                    {
                        EgoDeclareOpcode.Add => a + b,
                        EgoDeclareOpcode.Sub => a - b,
                        EgoDeclareOpcode.Mul => a * b,
                        EgoDeclareOpcode.Div => a / b,
                        EgoDeclareOpcode.And => a != 0 && b != 0 ? 1 : 0,
                        EgoDeclareOpcode.Or => a != 0 || b != 0 ? 1 : 0,
                        EgoDeclareOpcode.Band => a & b,
                        EgoDeclareOpcode.Bor => a | b,
                        EgoDeclareOpcode.Bxor => a ^ b,
                        EgoDeclareOpcode.Lshift => a << (int)b,
                        _ => a >> (int)b
                    };
                    break;
                case EgoDeclareOpcode.Neg or EgoDeclareOpcode.Not or EgoDeclareOpcode.Bnot:
                case >= EgoDeclareOpcode.Iscode and <= EgoDeclareOpcode.Isattribute:
                    if (depth == 0) return false;
                    if (data is null) continue;
                    long item = stack[depth - 1];
                    stack[depth - 1] = op switch
                    {
                        EgoDeclareOpcode.Neg => -item,
                        EgoDeclareOpcode.Not => item == 0 ? 1 : 0,
                        EgoDeclareOpcode.Bnot => ~item,
                        EgoDeclareOpcode.Iscode => data.Code == (uint)item ? 1 : 0,
                        EgoDeclareOpcode.Issetcard => data.SetCodes.Any(c =>
                            (c & 0xFFF) == (item & 0xFFF) && (c & item & 0xF000) == (item & 0xF000)) ? 1 : 0,
                        EgoDeclareOpcode.Istype => (data.Type & item) != 0 ? 1 : 0,
                        EgoDeclareOpcode.Israce => ((ulong)data.Race & (ulong)item) != 0 ? 1 : 0,
                        _ => (data.Attribute & item) != 0 ? 1 : 0
                    };
                    break;
                default:
                    stack[depth++] = op switch
                    {
                        EgoDeclareOpcode.Getcode => data?.Code ?? 0,
                        EgoDeclareOpcode.Getsetcard => data?.SetCodes.FirstOrDefault() ?? 0,
                        EgoDeclareOpcode.Gettype => data?.Type ?? 0,
                        EgoDeclareOpcode.Getrace => (long)(data?.Race ?? 0),
                        EgoDeclareOpcode.Getattribute => data?.Attribute ?? 0,
                        _ => unchecked((long)value)
                    };
                    break;
            }
        }
        if (depth != 1 || data is null)
            return depth == 1;
        if (stack[0] == 0 || data.Code == 0)
            return false;
        return data.Code is 78734254 or 13857930 ||
            ((allowAliases || data.Alias == 0) && (allowTokens || (data.Type & (uint)CardType.Token) == 0));
    }
}
