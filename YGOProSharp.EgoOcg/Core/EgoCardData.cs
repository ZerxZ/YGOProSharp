using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace YGOProSharp.EgoOcg.Core;

/// <summary>
/// EgoOcg 统一卡片静态数据模型：同时兼容经典 YGOPro <see cref="OcgCardData"/> 与 EDOPro 64 位种族及可变 SetCodes。
/// </summary>
public sealed class EgoCardData
{
    public uint Code { get; init; }
    public uint Alias { get; init; }
    public ushort[] SetCodes { get; init; } = [];
    public uint Type { get; init; }
    public uint Level { get; init; }
    public uint Attribute { get; init; }
    public EgoRace Race { get; init; }
    public int Attack { get; init; }
    public int Defense { get; init; }
    public uint LScale { get; init; }
    public uint RScale { get; init; }
    public uint LinkMarker { get; init; }
    public uint RuleCode { get; init; }

    /// <summary>
    /// 原始卡密（异画卡返回 Alias）。
    /// </summary>
    public uint OriginalCode => Alias != 0 ? Alias : Code;

    /// <summary>
    /// 规则卡密（优先 RuleCode）。
    /// </summary>
    public uint DuelCode => RuleCode != 0 ? RuleCode : OriginalCode;

    public bool IsSetCode(uint targetSetCode)
    {
        uint setType = targetSetCode & 0x0FFFU;
        uint setSubType = targetSetCode & 0xF000U;
        for (int i = 0; i < SetCodes.Length; i++)
        {
            ushort sc = SetCodes[i];
            if (sc != 0 && (sc & 0x0FFFU) == setType && (sc & setSubType) == setSubType)
                return true;
        }
        return false;
    }

    public static EgoCardData FromOcgCardData(in OcgCardData source)
    {
        List<ushort> setCodes = new(4);
        unsafe
        {
            fixed (ushort* ptr = source.SetCode)
            {
                for (int i = 0; i < OcgCoreConstants.SetCodeCount; i++)
                {
                    if (ptr[i] == 0)
                        break;
                    setCodes.Add(ptr[i]);
                }
            }
        }

        return new EgoCardData
        {
            Code = source.Code,
            Alias = source.Alias,
            SetCodes = setCodes.ToArray(),
            Type = source.Type,
            Level = source.Level,
            Attribute = source.Attribute,
            Race = (EgoRace)source.Race,
            Attack = source.Attack,
            Defense = source.Defense,
            LScale = source.LScale,
            RScale = source.RScale,
            LinkMarker = source.LinkMarker,
            RuleCode = source.RuleCode
        };
    }

    public OcgCardData ToOcgCardData()
    {
        OcgCardData result = new()
        {
            Code = Code,
            Alias = Alias,
            Type = Type,
            Level = Level,
            Attribute = Attribute,
            Race = (uint)((ulong)Race & 0xFFFFFFFFUL),
            Attack = Attack,
            Defense = Defense,
            LScale = LScale,
            RScale = RScale,
            LinkMarker = LinkMarker,
            RuleCode = RuleCode
        };

        unsafe
        {
            int count = Math.Min(SetCodes.Length, OcgCoreConstants.SetCodeCount);
            for (int i = 0; i < count; i++)
                result.SetCode[i] = SetCodes[i];
        }

        return result;
    }

    public static EgoCardData CreateSimpleMonster(
        uint code,
        int attack,
        int defense,
        uint level = 4,
        CardAttribute attribute = CardAttribute.Light,
        EgoRace race = EgoRace.Warrior,
        bool isEffect = false,
        ushort[]? setCodes = null)
    {
        uint type = (uint)CardType.Monster | (isEffect ? (uint)CardType.Effect : (uint)CardType.Normal);
        return new EgoCardData
        {
            Code = code,
            Type = type,
            Level = level,
            Attribute = (uint)attribute,
            Race = race,
            Attack = attack,
            Defense = defense,
            SetCodes = setCodes ?? []
        };
    }

    public static EgoCardData CreateSimpleSpell(uint code, CardType subtype = 0, ushort[]? setCodes = null)
    {
        return new EgoCardData
        {
            Code = code,
            Type = (uint)CardType.Spell | (uint)subtype,
            SetCodes = setCodes ?? []
        };
    }

    public static EgoCardData CreateFallback(uint code) => new()
    {
        Code = code,
        Type = (uint)(CardType.Monster | CardType.Normal),
        Level = 4,
        Attack = 1000,
        Defense = 1000
    };

    public static EgoCardData CreateSimpleTrap(uint code, CardType subtype = 0, ushort[]? setCodes = null)
    {
        return new EgoCardData
        {
            Code = code,
            Type = (uint)CardType.Trap | (uint)subtype,
            SetCodes = setCodes ?? []
        };
    }
}
