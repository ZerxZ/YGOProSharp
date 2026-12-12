using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace YGOProSharp.EgoOcg.Core;

/// <summary>
/// EgoOcg 统一卡片静态数据模型：同时兼容经典 YGOPro <see cref="OcgCardData"/> 与 EDOPro 64 位种族及可变 SetCodes。
/// </summary>
public sealed class EgoCardData
{
    public uint Code { get; set; }
    public uint Alias { get; set; }
    public ushort[] SetCodes { get; set; } = [];
    public uint Type { get; set; }
    public uint Level { get; set; }
    /// <summary>KCG 以有符号 32 位读取等级，保留与经典卡库相同的原始位。</summary>
    public int SignedLevel { get => unchecked((int)Level); set => Level = unchecked((uint)value); }
    public uint Ot { get; set; }
    public uint Attribute { get; set; }
    public EgoRace Race { get; set; }
    public int Attack { get; set; }
    public int Defense { get; set; }
    public uint LScale { get; set; }
    public uint RScale { get; set; }
    public uint LinkMarker { get; set; }
    public uint RuleCode { get; set; }
    // KCG 实体卡信息。关联的场上卡片由运行时实例单独持有，不能写回静态卡库。
    public uint PicCode { get; set; }
    public uint RealCode { get; set; }
    public uint RealAlias { get; set; }
    public uint EffCode { get; set; }
    public uint NameCode { get; set; }
    public bool NReal { get; set; }

    /// <summary>
    /// 判断卡密与别名是否属于异画关系（规则同名卡差值 &gt;= 20 或特例 5405695 不属于异画，对齐 YGOPro / EDOPro）。
    /// </summary>
    public static bool IsAltArtAlias(uint code, uint alias) =>
        code != 5405695U && code != 0U && alias != 0U && Math.Abs((long)code - (long)alias) < 20L;

    /// <summary>
    /// 卡面印刷原始卡密（仅异画卡返回 <see cref="Alias"/>；类似《传说之都 亚特兰蒂斯》的规则同名卡仍返回自身 <see cref="Code"/>）。
    /// </summary>
    public uint OriginalCode => IsAltArtAlias(Code, Alias) ? Alias : Code;

    /// <summary>
    /// 对局规则卡密（优先 <see cref="RuleCode"/>，其次 <see cref="Alias"/>，最后 <see cref="Code"/>）。
    /// </summary>
    public uint DuelCode => RuleCode != 0 ? RuleCode : (Alias != 0 ? Alias : Code);

    public EgoCardData Clone()
    {
        EgoCardData copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    internal void CopyFrom(EgoCardData source)
    {
        Code = source.Code;
        Alias = source.Alias;
        SetCodes = source.SetCodes.Length == 0 ? [] : [.. source.SetCodes];
        Type = source.Type;
        Level = source.Level;
        Attribute = source.Attribute;
        Race = source.Race;
        Ot = source.Ot;
        Attack = source.Attack;
        Defense = source.Defense;
        LScale = source.LScale;
        RScale = source.RScale;
        LinkMarker = source.LinkMarker;
        RuleCode = source.RuleCode;
        PicCode = source.PicCode;
        RealCode = source.RealCode;
        RealAlias = source.RealAlias;
        EffCode = source.EffCode;
        NameCode = source.NameCode;
        NReal = source.NReal;
    }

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
