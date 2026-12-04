using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core.Cards;

namespace YGOProSharp.Core;

/// <summary>
/// 64 位 <c>MSG_ANNOUNCE_CARD</c> 宣言卡名过滤器的逆波兰（RPN）指令集，
/// 兼容标准 YGOPro 与 EDOPro 扩展位运算/取值/别名/衍生物指令。
/// </summary>
public enum CardDeclareOpcode : ulong
{
    Add = 0x40000000UL,
    Sub = 0x40000001UL,
    Mul = 0x40000002UL,
    Div = 0x40000003UL,
    And = 0x40000004UL,
    Or = 0x40000005UL,
    Neg = 0x40000006UL,
    Not = 0x40000007UL,
    Band = 0x40000008UL,
    Bor = 0x40000009UL,
    Bnot = 0x4000000AUL,
    Bxor = 0x4000000BUL,
    Lshift = 0x4000000CUL,
    Rshift = 0x4000000DUL,
    AllowAliases = 0x4000000EUL,
    AllowTokens = 0x4000000FUL,
    IsCode = 0x40000100UL,
    IsSetCard = 0x40000101UL,
    IsType = 0x40000102UL,
    IsRace = 0x40000103UL,
    IsAttribute = 0x40000104UL,
    GetCode = 0x40000105UL,
    GetSetCard = 0x40000106UL,
    GetType = 0x40000107UL,
    GetRace = 0x40000108UL,
    GetAttribute = 0x40000109UL
}

/// <summary>
/// 64 位卡名宣言 RPN 虚拟机：供 <c>Core</c>、<c>EgoOcg</c> 与 <c>AgentBridge</c> 精确筛选合法可宣言卡密，
/// 防止恶意或异常指令流导致栈溢出或除零崩溃。
/// </summary>
public static class CardDeclarableEvaluator
{
    private const int MaxStackDepth = 64;

    public static bool IsCardDeclarable(Card card, ReadOnlySpan<ulong> opcodes)
    {
        ArgumentNullException.ThrowIfNull(card);

        bool allowAliases = false;
        bool allowTokens = false;
        Span<long> stack = stackalloc long[MaxStackDepth];
        int sp = 0;

        for (int i = 0; i < opcodes.Length; i++)
        {
            ulong op = opcodes[i];
            switch ((CardDeclareOpcode)op)
            {
                case CardDeclareOpcode.AllowAliases:
                    allowAliases = true;
                    break;
                case CardDeclareOpcode.AllowTokens:
                    allowTokens = true;
                    break;
                case CardDeclareOpcode.Add:
                    if (sp < 2) return false;
                    stack[sp - 2] = unchecked(stack[sp - 2] + stack[sp - 1]);
                    sp--;
                    break;
                case CardDeclareOpcode.Sub:
                    if (sp < 2) return false;
                    stack[sp - 2] = unchecked(stack[sp - 2] - stack[sp - 1]);
                    sp--;
                    break;
                case CardDeclareOpcode.Mul:
                    if (sp < 2) return false;
                    stack[sp - 2] = unchecked(stack[sp - 2] * stack[sp - 1]);
                    sp--;
                    break;
                case CardDeclareOpcode.Div:
                    if (sp < 2 || stack[sp - 1] == 0) return false;
                    stack[sp - 2] = stack[sp - 2] / stack[sp - 1];
                    sp--;
                    break;
                case CardDeclareOpcode.And:
                    if (sp < 2) return false;
                    stack[sp - 2] = (stack[sp - 2] != 0 && stack[sp - 1] != 0) ? 1L : 0L;
                    sp--;
                    break;
                case CardDeclareOpcode.Or:
                    if (sp < 2) return false;
                    stack[sp - 2] = (stack[sp - 2] != 0 || stack[sp - 1] != 0) ? 1L : 0L;
                    sp--;
                    break;
                case CardDeclareOpcode.Neg:
                    if (sp < 1) return false;
                    stack[sp - 1] = unchecked(-stack[sp - 1]);
                    break;
                case CardDeclareOpcode.Not:
                    if (sp < 1) return false;
                    stack[sp - 1] = stack[sp - 1] == 0 ? 1L : 0L;
                    break;
                case CardDeclareOpcode.Band:
                    if (sp < 2) return false;
                    stack[sp - 2] &= stack[sp - 1];
                    sp--;
                    break;
                case CardDeclareOpcode.Bor:
                    if (sp < 2) return false;
                    stack[sp - 2] |= stack[sp - 1];
                    sp--;
                    break;
                case CardDeclareOpcode.Bnot:
                    if (sp < 1) return false;
                    stack[sp - 1] = ~stack[sp - 1];
                    break;
                case CardDeclareOpcode.Bxor:
                    if (sp < 2) return false;
                    stack[sp - 2] ^= stack[sp - 1];
                    sp--;
                    break;
                case CardDeclareOpcode.Lshift:
                    if (sp < 2) return false;
                    stack[sp - 2] = stack[sp - 2] << (int)(stack[sp - 1] & 63);
                    sp--;
                    break;
                case CardDeclareOpcode.Rshift:
                    if (sp < 2) return false;
                    stack[sp - 2] = (long)((ulong)stack[sp - 2] >> (int)(stack[sp - 1] & 63));
                    sp--;
                    break;
                case CardDeclareOpcode.IsCode:
                    if (sp < 1) return false;
                    stack[sp - 1] = card.Id == stack[sp - 1] ? 1L : 0L;
                    break;
                case CardDeclareOpcode.IsSetCard:
                    if (sp < 1) return false;
                    stack[sp - 1] = MatchesSetCode(card.Setcode, (uint)stack[sp - 1]) ? 1L : 0L;
                    break;
                case CardDeclareOpcode.IsType:
                    if (sp < 1) return false;
                    stack[sp - 1] = (((uint)card.Type & (ulong)stack[sp - 1]) != 0) ? 1L : 0L;
                    break;
                case CardDeclareOpcode.IsRace:
                    if (sp < 1) return false;
                    stack[sp - 1] = (((uint)card.Race & (ulong)stack[sp - 1]) != 0) ? 1L : 0L;
                    break;
                case CardDeclareOpcode.IsAttribute:
                    if (sp < 1) return false;
                    stack[sp - 1] = (((uint)card.Attribute & (ulong)stack[sp - 1]) != 0) ? 1L : 0L;
                    break;
                case CardDeclareOpcode.GetCode:
                    if (sp >= MaxStackDepth) return false;
                    stack[sp++] = card.Id;
                    break;
                case CardDeclareOpcode.GetSetCard:
                    if (sp >= MaxStackDepth) return false;
                    stack[sp++] = card.Setcode;
                    break;
                case CardDeclareOpcode.GetType:
                    if (sp >= MaxStackDepth) return false;
                    stack[sp++] = (uint)card.Type;
                    break;
                case CardDeclareOpcode.GetRace:
                    if (sp >= MaxStackDepth) return false;
                    stack[sp++] = (uint)card.Race;
                    break;
                case CardDeclareOpcode.GetAttribute:
                    if (sp >= MaxStackDepth) return false;
                    stack[sp++] = (uint)card.Attribute;
                    break;
                default:
                    if (sp >= MaxStackDepth) return false;
                    stack[sp++] = unchecked((long)op);
                    break;
            }
        }

        if (!allowTokens && card.HasType(CardType.Token))
            return false;
        if (!allowAliases && card.Alias != 0)
            return false;

        if (sp == 0)
            return true;

        return stack[sp - 1] != 0;
    }

    public static IReadOnlyList<Card> FilterDeclarable(IEnumerable<Card> cards, ReadOnlySpan<ulong> opcodes)
    {
        ArgumentNullException.ThrowIfNull(cards);
        List<Card> result = [];
        foreach (Card card in cards)
        {
            if (IsCardDeclarable(card, opcodes))
                result.Add(card);
        }
        return result;
    }

    /// <summary>
    /// 12-bit 基字段 + 4-bit 子字段掩码匹配（遍历打包在 64-bit <c>setcode</c> 中的最多 4 个 16-bit 字段）。
    /// </summary>
    public static bool MatchesSetCode(long packedSetCode, uint targetSetCode)
    {
        uint baseCode = targetSetCode & 0x0FFFU;
        uint subMask = targetSetCode & 0xF000U;
        ulong value = unchecked((ulong)packedSetCode);
        for (int shift = 0; shift < 64; shift += 16)
        {
            uint entry = (uint)((value >> shift) & 0xFFFFUL);
            if (entry == 0)
                continue;
            if ((entry & 0x0FFFU) == baseCode && (entry & subMask) == subMask)
                return true;
        }
        return false;
    }
}
