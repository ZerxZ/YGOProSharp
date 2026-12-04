using System.Buffers.Binary;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Formats;

namespace YGOProSharp.EgoOcg.Core;

/// <summary>
/// EgoOcg 运行时卡片实例，支持新一代命名空间键 <see cref="EgoCardKey"/> 与传统数字卡密双索引。
/// </summary>
public sealed class EgoCard
{
    public uint CardId { get; }
    public EgoCardKey CardKey { get; }
    public string? DisplayName { get; }
    public EgoCardData Data { get; }

    public int Owner { get; set; }
    public int Controller { get; set; }
    public CardLocation Location { get; set; }
    public int Sequence { get; set; }
    public CardPosition Position { get; set; }
    public EgoReason Reason { get; set; }
    public EgoCard? ReasonCard { get; set; }

    public int PreviousController { get; set; }
    public CardLocation PreviousLocation { get; set; }
    public int PreviousSequence { get; set; }
    public CardPosition PreviousPosition { get; set; }

    public EgoCardStatus Status { get; set; }
    public int TurnId { get; set; }
    public int AttackedCount { get; set; }
    public bool PositionChangedThisTurn { get; set; }
    public bool AnnouncedAttackThisTurn { get; set; }

    public EgoCard? EquipTarget { get; set; }
    public List<EgoCard> TargetCards { get; } = new();
    public List<EgoCard> XyzMaterials { get; } = new();
    public Dictionary<ushort, ushort> Counters { get; } = new();
    public List<EgoEffect> Effects { get; } = new();

    internal EgoCard(uint cardId, EgoCardData data, int owner, EgoCardKey? cardKey = null, string? displayName = null)
    {
        CardId = cardId;
        Data = data;
        CardKey = cardKey is { IsEmpty: false } k ? k : EgoCardKey.FromLegacyCode(data.Code);
        DisplayName = displayName;
        Owner = owner;
        Controller = owner;
    }

    public uint Code => Data.Code;
    public uint OriginalCode => Data.OriginalCode;

    public bool IsType(CardType type) => (Data.Type & (uint)type) != 0;
    public bool IsMonster => IsType(CardType.Monster);
    public bool IsSpell => IsType(CardType.Spell);
    public bool IsTrap => IsType(CardType.Trap);
    public bool IsFaceUp => (Position & CardPosition.FaceUp) != 0;
    public bool IsFaceDown => (Position & CardPosition.FaceDown) != 0;
    public bool IsAttackPosition => (Position & CardPosition.Attack) != 0;
    public bool IsDefensePosition => (Position & CardPosition.Defence) != 0;
    public bool IsOnField => Location == CardLocation.MonsterZone || Location == CardLocation.SpellZone;
    public bool IsExtraDeckMonster => IsType(CardType.Fusion) || IsType(CardType.Synchro) || IsType(CardType.Xyz) || IsType(CardType.Link);
    public bool IsDisabled => (Status & EgoCardStatus.Disabled) != 0 || Effects.Any(e => e.Code == EgoEffectCode.Disable && e.IsActive);

    public int BaseAttack => Data.Attack;
    public int BaseDefense => Data.Defense;

    /// <summary>
    /// 动态计算当前攻击力（基础攻击力 + 持续生效的 Set/Update 修正效果）。
    /// </summary>
    public int GetAttack()
    {
        if (!IsMonster)
            return 0;

        int atk = Data.Attack;
        for (int i = 0; i < Effects.Count; i++)
        {
            EgoEffect eff = Effects[i];
            if (!eff.IsActive)
                continue;
            if (eff.Code == EgoEffectCode.SetAttack)
                atk = eff.IntValue;
            else if (eff.Code == EgoEffectCode.UpdateAttack)
                atk += eff.IntValue;
        }
        return Math.Max(0, atk);
    }

    /// <summary>
    /// 动态计算当前守备力（Link 怪兽为 0）。
    /// </summary>
    public int GetDefense()
    {
        if (!IsMonster || IsType(CardType.Link))
            return 0;

        int def = Data.Defense;
        for (int i = 0; i < Effects.Count; i++)
        {
            EgoEffect eff = Effects[i];
            if (!eff.IsActive)
                continue;
            if (eff.Code == EgoEffectCode.SetDefense)
                def = eff.IntValue;
            else if (eff.Code == EgoEffectCode.UpdateDefense)
                def += eff.IntValue;
        }
        return Math.Max(0, def);
    }

    public uint GetLevel() => IsType(CardType.Xyz) || IsType(CardType.Link) ? 0U : Data.Level & 0xFFU;
    public uint GetRank() => IsType(CardType.Xyz) ? Data.Level & 0xFFU : 0U;
    public uint GetLink() => IsType(CardType.Link) ? Data.Level & 0xFFU : 0U;

    public uint GetInfoLocation()
    {
        return (uint)(Controller & 0xFF)
             | ((uint)((byte)Location) << 8)
             | ((uint)(Sequence & 0xFF) << 16)
             | ((uint)((byte)Position) << 24);
    }

    public void RegisterEffect(EgoEffect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        effect.Handler = this;
        Effects.Add(effect);
    }

    public void RemoveResetEffects(EgoResetFlags resetFlag)
    {
        for (int i = Effects.Count - 1; i >= 0; i--)
        {
            if ((Effects[i].Reset & resetFlag) != 0)
                Effects.RemoveAt(i);
        }
    }

    public void AddCounter(ushort counterType, ushort count)
    {
        if (count == 0)
            return;
        Counters.TryGetValue(counterType, out ushort current);
        Counters[counterType] = (ushort)Math.Min(ushort.MaxValue, current + count);
    }

    public bool RemoveCounter(ushort counterType, ushort count)
    {
        if (!Counters.TryGetValue(counterType, out ushort current) || current < count)
            return false;
        ushort remaining = (ushort)(current - count);
        if (remaining == 0)
            Counters.Remove(counterType);
        else
            Counters[counterType] = remaining;
        return true;
    }

    public ushort GetCounter(ushort counterType)
    {
        if (counterType == 0)
            return (ushort)Math.Min(ushort.MaxValue, Counters.Values.Sum(static v => (int)v));
        return Counters.TryGetValue(counterType, out ushort val) ? val : (ushort)0;
    }

    /// <summary>
    /// 按标准 ygopro-core <c>card::get_infos</c> 字节格式序列化卡片查询结果。
    /// </summary>
    public int WriteQueryInfos(Span<byte> destination, uint queryFlag)
    {
        if (destination.Length < 8)
            throw new ArgumentException("Destination buffer too small for query header.", nameof(destination));

        int offset = 8; // 前 8 字节预留 total_len + actual_flag
        uint actualFlag = queryFlag;

        static void WriteUInt32(Span<byte> dst, ref int pos, uint value)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(pos, 4), value);
            pos += 4;
        }

        static void WriteInt32(Span<byte> dst, ref int pos, int value)
        {
            BinaryPrimitives.WriteInt32LittleEndian(dst.Slice(pos, 4), value);
            pos += 4;
        }

        if ((actualFlag & (uint)Query.Code) != 0)
            WriteUInt32(destination, ref offset, Data.Code);
        if ((actualFlag & (uint)Query.Position) != 0)
            WriteUInt32(destination, ref offset, GetInfoLocation());
        if ((actualFlag & (uint)Query.Alias) != 0)
            WriteUInt32(destination, ref offset, Data.DuelCode);
        if ((actualFlag & (uint)Query.Type) != 0)
            WriteUInt32(destination, ref offset, Data.Type);
        if ((actualFlag & (uint)Query.Level) != 0)
            WriteUInt32(destination, ref offset, GetLevel());
        if ((actualFlag & (uint)Query.Rank) != 0)
            WriteUInt32(destination, ref offset, GetRank());
        if ((actualFlag & (uint)Query.Attribute) != 0)
            WriteUInt32(destination, ref offset, Data.Attribute);
        if ((actualFlag & (uint)Query.Race) != 0)
            WriteUInt32(destination, ref offset, (uint)((ulong)Data.Race & 0xFFFFFFFFUL));
        if ((actualFlag & (uint)Query.Attack) != 0)
            WriteInt32(destination, ref offset, GetAttack());
        if ((actualFlag & (uint)Query.Defence) != 0)
            WriteInt32(destination, ref offset, GetDefense());
        if ((actualFlag & (uint)Query.BaseAttack) != 0)
            WriteInt32(destination, ref offset, BaseAttack);
        if ((actualFlag & (uint)Query.BaseDefence) != 0)
            WriteInt32(destination, ref offset, BaseDefense);
        if ((actualFlag & (uint)Query.Reason) != 0)
            WriteUInt32(destination, ref offset, (uint)Reason);
        if ((actualFlag & (uint)Query.ReasonCard) != 0)
            WriteUInt32(destination, ref offset, ReasonCard?.GetInfoLocation() ?? 0U);
        if ((actualFlag & (uint)Query.EquipCard) != 0)
        {
            if (EquipTarget is not null)
                WriteUInt32(destination, ref offset, EquipTarget.GetInfoLocation());
            else
                actualFlag &= ~(uint)Query.EquipCard;
        }
        if ((actualFlag & (uint)Query.TargetCard) != 0)
        {
            WriteInt32(destination, ref offset, TargetCards.Count);
            for (int i = 0; i < TargetCards.Count; i++)
                WriteUInt32(destination, ref offset, TargetCards[i].GetInfoLocation());
        }
        if ((actualFlag & (uint)Query.OverlayCard) != 0)
        {
            WriteInt32(destination, ref offset, XyzMaterials.Count);
            for (int i = 0; i < XyzMaterials.Count; i++)
                WriteUInt32(destination, ref offset, XyzMaterials[i].Code);
        }
        if ((actualFlag & (uint)Query.Counters) != 0)
        {
            WriteInt32(destination, ref offset, Counters.Count);
            foreach (KeyValuePair<ushort, ushort> kv in Counters)
                WriteUInt32(destination, ref offset, kv.Key | ((uint)kv.Value << 16));
        }
        if ((actualFlag & (uint)Query.Owner) != 0)
            WriteInt32(destination, ref offset, Owner);
        if ((actualFlag & (uint)Query.Status) != 0)
            WriteUInt32(destination, ref offset, (uint)(Status & (EgoCardStatus.Disabled | EgoCardStatus.Forbidden | EgoCardStatus.ProcComplete)));
        if ((actualFlag & (uint)Query.LScale) != 0)
            WriteUInt32(destination, ref offset, Data.LScale);
        if ((actualFlag & (uint)Query.RScale) != 0)
            WriteUInt32(destination, ref offset, Data.RScale);
        if ((actualFlag & (uint)Query.Link) != 0)
        {
            WriteUInt32(destination, ref offset, GetLink());
            WriteUInt32(destination, ref offset, Data.LinkMarker);
        }

        BinaryPrimitives.WriteInt32LittleEndian(destination.Slice(0, 4), offset);
        BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(4, 4), actualFlag);
        return offset;
    }
}
