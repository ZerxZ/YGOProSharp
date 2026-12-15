using System.Buffers.Binary;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Formats;

namespace YGOProSharp.EgoOcg.Core;

/// <summary>
/// 卡片或玩家注册的标记效果（对应 <c>Card.RegisterFlagEffect</c> / <c>Duel.RegisterFlagEffect</c>，底层直接持有并返回 <see cref="EgoEffect"/>）。
/// </summary>
public sealed class EgoFlagEffect
{
    public required uint Code { get; init; }
    public required EgoEffect Effect { get; init; }

    public EgoResetFlags Reset => Effect.Reset;
    public EgoEffectFlag Property => Effect.Property;
    public int ResetCount
    {
        get => Effect.ResetCount;
        set => Effect.ResetCount = value;
    }

    public long Label
    {
        get => Effect.Label;
        set => Effect.SetLabels([value]);
    }

    public uint Description => unchecked((uint)Effect.Description);
}

/// <summary>
/// EgoOcg 运行时卡片实例，支持新一代命名空间键 <see cref="EgoCardKey"/> 与传统数字卡密双索引。
/// </summary>
public sealed class EgoCard
{
    private static readonly Dictionary<uint, uint> SecondCodeMap = new()
    {
        [78734254U] = 17955766U, // CARD_MARINE_DOLPHIN
        [13857930U] = 17732278U, // CARD_TWINKLE_MOSS
        [1784686U] = 10000050U,  // CARD_TIMAEUS
        [11082056U] = 10000060U, // CARD_CRITIAS
        [46232525U] = 10000070U  // CARD_HERMOS
    };

    public static bool TryGetSecondCode(uint code, out uint secondCode) =>
        SecondCodeMap.TryGetValue(code, out secondCode);

    public uint CardId { get; }
    public EgoCardKey CardKey { get; }
    public string? DisplayName { get; }
    public EgoCardData Data { get; }
    internal EgoCard? RealCard { get; set; }
    internal EgoDuel? Duel { get; set; }
    public bool IsDeleted { get; internal set; }

    public int Owner { get; set; }
    public int Controller { get; set; }
    /// <summary>怪兽进入场上时的基准控制者（坏兽/熔岩魔神等直接特召到对手场上时为对手玩家，心变到期后归还至该基准控制者）。</summary>
    public int FieldBaseController { get; set; }
    public CardLocation Location { get; set; }
    public int Sequence { get; set; }
    public CardPosition Position { get; set; }
    public EgoReason Reason { get; set; }
    public EgoCard? ReasonCard { get; set; }
    public EgoEffect? ReasonEffect { get; set; }
    public int ReasonPlayer { get; set; }

    public int PreviousController { get; set; }
    public CardLocation PreviousLocation { get; set; }
    public int PreviousSequence { get; set; }
    public CardPosition PreviousPosition { get; set; }
    public bool IsInPendulumZone { get; set; }
    public bool PreviousInPendulumZone { get; set; }
    public uint PreviousCodeOnField { get; set; }
    public uint PreviousCode2OnField { get; set; }
    public ushort[] PreviousSetCodesOnField { get; set; } = [];
    public uint PreviousTypeOnField { get; set; }
    public uint PreviousCardTypeOnField { get; set; }
    public uint PreviousLevelOnField { get; set; }
    public uint PreviousRankOnField { get; set; }
    public uint PreviousAttributeOnField { get; set; }
    public ulong PreviousRaceOnField { get; set; }
    public int PreviousAttackOnField { get; set; }
    public int PreviousDefenseOnField { get; set; }
    public int PreviousOverlayCountOnField { get; set; }
    public CardLocation Destination { get; set; }

    public EgoCardStatus Status { get; set; }
    public EgoSummonType SummonType { get; set; }
    public CardLocation SummonLocation { get; set; }
    public int SummonPlayer { get; set; }
    public int TurnId { get; set; }
    public int TurnCounter { get; set; }
    public int AttackedCount { get; set; }
    public bool PositionChangedThisTurn { get; set; }
    public bool AnnouncedAttackThisTurn { get; set; }
    public bool DirectAttackedThisTurn { get; set; }
    public bool IsReversedInDeck { get; set; }
    public bool ReviveLimitEnabled { get; set; }
    public uint SpSummonOnceCode { get; set; }
    public uint AddedMonsterAttributeType { get; set; }

    public EgoCard? EquipTarget { get; set; }
    public EgoCard? PreviousEquipTarget { get; set; }
    public List<EgoCard> EquipCards { get; } = [];
    public EgoCard? OverlayTarget { get; set; }
    public EgoCard? BattleTarget { get; set; }
    public List<EgoCard> AttackedCards { get; } = [];
    public List<EgoCard> BattledCards { get; } = [];
    public List<EgoCard> TargetCards { get; } = [];
    /// <summary>指向本卡的持续取对象卡列表（双向图，与 <see cref="TargetCards"/> 互为反向边）。</summary>
    public List<EgoCard> OwnerTargetCards { get; } = [];
    public List<EgoCard> XyzMaterials { get; } = [];
    /// <summary>通常召唤、同调召唤或脚本调用 <c>Card.SetMaterial(g)</c> 时登记的素材。</summary>
    public List<EgoCard> SummonMaterials { get; } = [];
    public Dictionary<ushort, ushort> Counters { get; } = [];
    public HashSet<ushort> CounterPermits { get; } = [];
    public Dictionary<ushort, int> CounterLimits { get; } = [];
    public Dictionary<EgoCard, EgoResetFlags> CardRelations { get; } = new(ReferenceEqualityComparer.Instance);
    public HashSet<EgoEffect> EffectRelations { get; } = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<EgoEffect, uint> _effectRelationGens = new(ReferenceEqualityComparer.Instance);
    internal uint RelationGeneration { get; private set; } = 1;
    public List<EgoEffect> Effects { get; } = [];
    public List<EgoFlagEffect> FlagEffects { get; } = [];
    /// <summary>每张卡独立卡背/卡套元数据（对应 EDOPro <c>Card.Cover</c> / <c>QUERY_COVER</c>）。</summary>
    public uint Cover { get; set; }

    private Dictionary<EgoAssumeProperty, ulong>? _assumeProps;
    private bool _evaluatingImmunity;
    private bool _evaluatingDisabled;

    internal EgoCard(uint cardId, EgoCardData data, int owner, EgoCardKey? cardKey = null, string? displayName = null, EgoDuel? duel = null)
    {
        CardId = cardId;
        Data = data.Clone();
        CardKey = cardKey is { IsEmpty: false } k ? k : EgoCardKey.FromLegacyCode(Data.Code);
        DisplayName = displayName;
        Owner = owner;
        Controller = owner;
        FieldBaseController = owner;
        Duel = duel;
    }

    public void SetAssumeProperty(EgoAssumeProperty prop, ulong value)
    {
        _assumeProps ??= new Dictionary<EgoAssumeProperty, ulong>(4);
        _assumeProps[prop] = value;
        Duel?.TrackAssumedCard(this);
    }

    public void UnsetAssumeProperty(EgoAssumeProperty prop) => _assumeProps?.Remove(prop);

    public void ResetAssumeProperties() => _assumeProps?.Clear();

    public bool TryGetAssumeProperty(EgoAssumeProperty prop, out ulong value)
    {
        if (_assumeProps is not null && _assumeProps.TryGetValue(prop, out value))
            return true;
        value = 0;
        return false;
    }

    public void SetCardTarget(EgoCard target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (!TargetCards.Contains(target))
            TargetCards.Add(target);
        if (!target.OwnerTargetCards.Contains(this))
            target.OwnerTargetCards.Add(this);
    }

    public bool CancelCardTarget(EgoCard target)
    {
        ArgumentNullException.ThrowIfNull(target);
        bool removed = TargetCards.Remove(target);
        target.OwnerTargetCards.Remove(this);
        return removed;
    }

    public void ClearAllCardTargets()
    {
        for (int i = 0; i < TargetCards.Count; i++)
            TargetCards[i].OwnerTargetCards.Remove(this);
        TargetCards.Clear();

        for (int i = 0; i < OwnerTargetCards.Count; i++)
            OwnerTargetCards[i].TargetCards.Remove(this);
        OwnerTargetCards.Clear();
    }

    public uint Code => GetCode();
    public uint OriginalCode => Data.OriginalCode;
    public bool IsPublic => IsFaceUp || HasActiveEffect(EgoEffectCode.Public);
    public bool IsHidden => HasActiveEffect(EgoEffectCode.DarknessHide);

    /// <summary>
    /// 获取规则上的原始卡密二元组 <c>(Code1, Code2)</c>（对齐 YGOPro <c>card::get_original_code_rule</c> 与 EDOPro <c>EFFECT_ADD_CODE</c>）。
    /// </summary>
    public (uint Code1, uint Code2) GetOriginalCodeRule()
    {
        List<EgoEffect> addEffects = GetActiveEffects(EgoEffectCode.AddCode);
        if (addEffects.Count > 0)
        {
            uint code1 = Data.RuleCode != 0 ? Data.RuleCode : Data.Code;
            uint code2 = unchecked((uint)addEffects[^1].EvaluateIntValue(this));
            return (code1, code1 != code2 ? code2 : 0U);
        }

        uint duelCode = Data.DuelCode;
        return TryGetSecondCode(duelCode, out uint second) ? (duelCode, second) : (duelCode, 0U);
    }

    public uint GetCode()
    {
        if (TryGetAssumeProperty(EgoAssumeProperty.Code, out ulong assumed))
            return unchecked((uint)assumed);

        uint code = Data.RealCode != 0 && !Data.NReal ? 0 : GetOriginalCodeRule().Code1;
        foreach (EgoEffect eff in EnumerateAppliedEffects(exactCode: EgoEffectCode.ChangeCode))
            code = unchecked((uint)eff.EvaluateIntValue(this));
        return code;
    }

    /// <summary>
    /// 获取当前生效的第二卡密（无第二卡密时返回 0，严格对齐 <c>card::get_another_code</c>）。
    /// </summary>
    public uint GetAnotherCode()
    {
        if (TryGetAssumeProperty(EgoAssumeProperty.Code, out _))
            return 0U;

        uint code1 = GetCode();
        if (HasActiveEffect(EgoEffectCode.ChangeCode))
            return TryGetSecondCode(code1, out uint sc) ? sc : 0U;

        uint code2 = GetOriginalCodeRule().Code2;
        List<EgoEffect> addEffects = GetActiveEffects(EgoEffectCode.AddCode);
        if (addEffects.Count == 0)
            return code2;
        uint otcode = unchecked((uint)addEffects[^1].EvaluateIntValue(this));
        return code1 != otcode ? otcode : 0U;
    }

    public bool IsCode(uint code)
    {
        if (TryGetAssumeProperty(EgoAssumeProperty.Code, out ulong assumed))
            return unchecked((uint)assumed) == code;

        foreach (EgoEffect eff in EnumerateAppliedEffects(exactCode: EgoEffectCode.RemoveCode))
        {
            if (unchecked((uint)eff.EvaluateIntValue(this)) == code)
                return false;
        }

        uint c1 = GetCode();
        if (c1 == code)
            return true;
        uint c2 = GetAnotherCode();
        if (c2 != 0 && c2 == code)
            return true;
        foreach (EgoEffect eff in EnumerateAppliedEffects(exactCode: EgoEffectCode.AddCode))
        {
            if (unchecked((uint)eff.EvaluateIntValue(this)) == code)
                return true;
        }
        return false;
    }

    public uint GetTypeFlags()
    {
        if (TryGetAssumeProperty(EgoAssumeProperty.Type, out ulong assumed))
            return unchecked((uint)assumed);

        // 对齐 ygopro-core card.cpp:609：位于灵摆区时视为「灵摆 + 魔法」
        if (Location == CardLocation.SpellZone && IsInPendulumZone)
            return (uint)(CardType.Pendulum | CardType.Spell);

        uint type = Data.Type;
        if (AddedMonsterAttributeType != 0)
            type |= AddedMonsterAttributeType | (uint)CardType.Monster;
        foreach (EgoEffect eff in EnumerateAppliedEffects(codeFilter: static c => c is EgoEffectCode.AddType or EgoEffectCode.RemoveType or EgoEffectCode.ChangeType))
        {
            if (eff.Code == EgoEffectCode.AddType)
                type |= unchecked((uint)eff.EvaluateIntValue(this));
            else if (eff.Code == EgoEffectCode.RemoveType)
                type &= ~unchecked((uint)eff.EvaluateIntValue(this));
            else if (eff.Code == EgoEffectCode.ChangeType)
                type = unchecked((uint)eff.EvaluateIntValue(this));
        }
        return type;
    }

    public bool IsLocation(CardLocation location)
    {
        if ((location & CardLocation.FieldZone) != 0 && Location == CardLocation.SpellZone && Sequence == EgoPlayerField.FieldSpellSlot)
            return true;
        if ((location & CardLocation.PendulumZone) != 0 && Location == CardLocation.SpellZone && IsInPendulumZone)
            return true;
        return (Location & location) != 0;
    }

    public bool IsPreviousLocation(CardLocation location)
    {
        if ((location & CardLocation.FieldZone) != 0 && PreviousLocation == CardLocation.SpellZone && PreviousSequence == EgoPlayerField.FieldSpellSlot)
            return true;
        if ((location & CardLocation.PendulumZone) != 0 && PreviousLocation == CardLocation.SpellZone && PreviousInPendulumZone)
            return true;
        return (PreviousLocation & location) != 0;
    }

    public bool IsType(CardType type) => (GetTypeFlags() & (uint)type) != 0;
    public bool IsMonster => !(Location == CardLocation.SpellZone && IsInPendulumZone) && ((Data.Type & (uint)CardType.Monster) != 0 || IsType(CardType.Monster));
    public bool IsSpell => (Data.Type & (uint)CardType.Spell) != 0 || (Location == CardLocation.SpellZone && IsInPendulumZone);
    public bool IsTrap => (Data.Type & (uint)CardType.Trap) != 0;
    public bool IsFaceUp => (Position & CardPosition.FaceUp) != 0;
    public bool IsFaceDown => (Position & CardPosition.FaceDown) != 0;
    public bool IsAttackPosition => (Position & CardPosition.Attack) != 0;
    public bool IsDefensePosition => (Position & CardPosition.Defence) != 0;
    public bool IsOnField => Location == CardLocation.MonsterZone || Location == CardLocation.SpellZone;
    public bool IsExtraDeckMonster =>
        IsType(CardType.Fusion) ||
        IsType(CardType.Synchro) ||
        IsType(CardType.Xyz) ||
        IsType(CardType.Link) ||
        (Duel is not null && (Duel.Flags & EgoDuelFlags.ExtraDeckRitual) != 0 && IsType(CardType.Ritual) && IsMonster);
    public bool IsStatus(EgoCardStatus status) => (Status & status) != 0;

    public bool IsDisabled
    {
        get
        {
            if (_evaluatingDisabled)
                return (Status & EgoCardStatus.Disabled) != 0;

            _evaluatingDisabled = true;
            try
            {
                foreach (EgoEffect _ in EnumerateAppliedEffects(ignoreDisableCheck: true, exactCode: EgoEffectCode.CannotDisable))
                    return false;

                if ((Status & EgoCardStatus.Disabled) != 0)
                    return true;
                foreach (EgoEffect _ in EnumerateAppliedEffects(ignoreDisableCheck: true, exactCode: EgoEffectCode.Disable))
                    return true;
                foreach (EgoEffect _ in EnumerateAppliedEffects(ignoreDisableCheck: true, exactCode: EgoEffectCode.DisableEffect))
                    return true;
                return false;
            }
            finally
            {
                _evaluatingDisabled = false;
            }
        }
    }

    public bool CanBeTargetedByEffect(EgoEffect? sourceEffect, int activatingPlayer = -1)
    {
        foreach (EgoEffect eff in EnumerateAppliedEffects(exactCode: EgoEffectCode.CannotBeEffectTarget))
        {
            if (sourceEffect is not null && Duel is not null && Duel.LuaBridge.HasScriptCallback(eff.RawValue))
            {
                int rp = activatingPlayer is 0 or 1 ? activatingPlayer : (sourceEffect.IsFieldGlobal ? sourceEffect.FieldPlayer : sourceEffect.Handler.Controller);
                if (Duel.LuaBridge.EvaluateScriptPredicate(eff.RawValue!, [eff, sourceEffect, (long)rp]))
                    return false;
            }
            else if (eff.IntValue != 0 || eff.ValueFunc is null)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// 判断本卡是否对指定效果免疫（支持 <c>EFFECT_IMMUNE_EFFECT</c> 的回调过滤与 <c>EFFECT_FLAG_IGNORE_IMMUNE</c>）。
    /// </summary>
    public bool IsImmuneToEffect(EgoEffect? sourceEffect)
    {
        if (sourceEffect is null)
            return false;
        if (sourceEffect.IsHasProperty(EgoEffectFlag.IgnoreImmune) || sourceEffect.Code == EgoEffectCode.ImmuneEffect)
            return false;
        if (_evaluatingImmunity)
            return false;

        _evaluatingImmunity = true;
        try
        {
            foreach (EgoEffect eff in EnumerateAppliedEffects(ignoreImmunityCheck: true, exactCode: EgoEffectCode.ImmuneEffect))
            {
                if (ReferenceEquals(eff, sourceEffect))
                    continue;
                if (eff.ImmuneFilter is not null)
                {
                    if (eff.ImmuneFilter(eff, sourceEffect))
                        return true;
                }
                else if (eff.IntValue != 0 || eff.ValueFunc is null)
                {
                    return true;
                }
            }
            return false;
        }
        finally
        {
            _evaluatingImmunity = false;
        }
    }

    public int BaseAttack => GetBaseAttack();
    public int BaseDefense => GetBaseDefense();

    public int GetBaseAttack()
    {
        if (!IsMonster)
            return 0;
        (int baseAtk, _) = ComputeBaseAttackAndDefense();
        return Math.Max(0, baseAtk);
    }

    public int GetBaseDefense()
    {
        if (!IsMonster || IsType(CardType.Link))
            return 0;
        (_, int baseDef) = ComputeBaseAttackAndDefense();
        return Math.Max(0, baseDef);
    }

    public uint GetAttribute()
    {
        if (TryGetAssumeProperty(EgoAssumeProperty.Attribute, out ulong assumed))
            return unchecked((uint)assumed);

        uint attr = Data.Attribute;
        foreach (EgoEffect eff in EnumerateAppliedEffects(codeFilter: static c => c is EgoEffectCode.AddAttribute or EgoEffectCode.RemoveAttribute or EgoEffectCode.ChangeAttribute))
        {
            if (eff.Code == EgoEffectCode.AddAttribute)
                attr |= unchecked((uint)eff.EvaluateIntValue(this));
            else if (eff.Code == EgoEffectCode.RemoveAttribute)
                attr &= ~unchecked((uint)eff.EvaluateIntValue(this));
            else if (eff.Code == EgoEffectCode.ChangeAttribute)
                attr = unchecked((uint)eff.EvaluateIntValue(this));
        }
        return attr;
    }

    public ulong GetRace()
    {
        if (TryGetAssumeProperty(EgoAssumeProperty.Race, out ulong assumed))
            return assumed;

        ulong race = (ulong)Data.Race;
        foreach (EgoEffect eff in EnumerateAppliedEffects(codeFilter: static c => c is EgoEffectCode.AddRace or EgoEffectCode.RemoveRace or EgoEffectCode.ChangeRace))
        {
            if (eff.Code == EgoEffectCode.AddRace)
                race |= unchecked((ulong)(uint)eff.EvaluateIntValue(this));
            else if (eff.Code == EgoEffectCode.RemoveRace)
                race &= ~unchecked((ulong)(uint)eff.EvaluateIntValue(this));
            else if (eff.Code == EgoEffectCode.ChangeRace)
                race = unchecked((ulong)(uint)eff.EvaluateIntValue(this));
        }
        return race;
    }

    public ushort[] GetEffectiveSetCodes()
    {
        List<ushort> result = [];
        bool hasChange = false;
        List<uint> removed = [];

        foreach (EgoEffect eff in EnumerateAppliedEffects(codeFilter: static c => c is EgoEffectCode.ChangeSetcode or EgoEffectCode.RemoveSetcode or EgoEffectCode.AddSetcode))
        {
            uint val = unchecked((uint)eff.EvaluateIntValue(this));
            if (eff.Code == EgoEffectCode.ChangeSetcode)
            {
                hasChange = true;
                result.Clear();
                ushort sc = (ushort)(val & 0xFFFFU);
                if (sc != 0 && !result.Contains(sc))
                    result.Add(sc);
            }
            else if (eff.Code == EgoEffectCode.RemoveSetcode)
            {
                removed.Add(val);
            }
            else if (eff.Code == EgoEffectCode.AddSetcode)
            {
                ushort sc = (ushort)(val & 0xFFFFU);
                if (sc != 0 && !result.Contains(sc))
                    result.Add(sc);
            }
        }

        if (!hasChange)
        {
            uint c1 = GetCode();
            if (c1 == Data.Code || Duel?.TryReadCardData(c1) is null)
            {
                for (int i = 0; i < Data.SetCodes.Length; i++)
                {
                    ushort sc = Data.SetCodes[i];
                    if (sc != 0 && !result.Contains(sc))
                        result.Add(sc);
                }
            }
            else if (Duel?.TryReadCardData(c1) is { } altData)
            {
                for (int i = 0; i < altData.SetCodes.Length; i++)
                {
                    ushort sc = altData.SetCodes[i];
                    if (sc != 0 && !result.Contains(sc))
                        result.Add(sc);
                }
            }

            uint c2 = GetAnotherCode();
            if (c2 != 0 && Duel?.TryReadCardData(c2) is { } secData)
            {
                for (int i = 0; i < secData.SetCodes.Length; i++)
                {
                    ushort sc = secData.SetCodes[i];
                    if (sc != 0 && !result.Contains(sc))
                        result.Add(sc);
                }
            }
        }

        if (removed.Count > 0)
        {
            result.RemoveAll(sc =>
            {
                for (int i = 0; i < removed.Count; i++)
                {
                    uint r = removed[i];
                    if ((sc & 0x0FFFU) == (r & 0x0FFFU) && (sc & (r & 0xF000U)) == (r & 0xF000U))
                        return true;
                }
                return false;
            });
        }

        return [.. result];
    }

    public ushort[] GetOriginalSetCodes()
    {
        List<ushort> result = [];
        for (int i = 0; i < Data.SetCodes.Length; i++)
        {
            if (Data.SetCodes[i] != 0 && !result.Contains(Data.SetCodes[i]))
                result.Add(Data.SetCodes[i]);
        }
        uint code2 = GetOriginalCodeRule().Code2;
        if (code2 != 0 && Duel?.TryReadCardData(code2) is { } secData)
        {
            for (int i = 0; i < secData.SetCodes.Length; i++)
            {
                if (secData.SetCodes[i] != 0 && !result.Contains(secData.SetCodes[i]))
                    result.Add(secData.SetCodes[i]);
            }
        }
        return [.. result];
    }

    public ushort[] GetPreviousSetCodes() =>
        PreviousSetCodesOnField.Length > 0 ? PreviousSetCodesOnField : GetOriginalSetCodes();

    public static bool MatchSetCodeList(ReadOnlySpan<ushort> setCodes, uint targetSetCode)
    {
        uint settype = targetSetCode & 0x0FFFU;
        uint setsubtype = targetSetCode & 0xF000U;
        for (int i = 0; i < setCodes.Length; i++)
        {
            ushort sc = setCodes[i];
            if (sc != 0 && (sc & 0x0FFFU) == settype && (sc & setsubtype) == setsubtype)
                return true;
        }
        return false;
    }

    public bool IsSetCard(uint setCode) => MatchSetCodeList(GetEffectiveSetCodes(), setCode);

    public bool IsOriginalSetCard(uint setCode) => MatchSetCodeList(GetOriginalSetCodes(), setCode);

    public bool IsPreviousSetCard(uint setCode) => MatchSetCodeList(GetPreviousSetCodes(), setCode);

    /// <summary>
    /// 动态计算当前攻击力（完整管线：假定属性 -> 原本攻防与 SwapBaseAd -> ReverseUpdate 翻转增减 -> SetAttack -> SwapAd -> SetAttackFinal -> AllowNegative）。
    /// </summary>
    public int GetAttack()
    {
        if (TryGetAssumeProperty(EgoAssumeProperty.Attack, out ulong assumed))
            return unchecked((int)assumed);
        if (!IsMonster)
            return 0;

        (int atk, _, bool allowNegative) = ComputeCurrentAttackAndDefense();
        return allowNegative ? atk : Math.Max(0, atk);
    }

    /// <summary>
    /// 动态计算当前守备力（Link 怪兽为 0；完整管线同 <see cref="GetAttack"/>）。
    /// </summary>
    public int GetDefense()
    {
        if (TryGetAssumeProperty(EgoAssumeProperty.Defense, out ulong assumed))
            return unchecked((int)assumed);
        if (!IsMonster || IsType(CardType.Link))
            return 0;

        (_, int def, bool allowNegative) = ComputeCurrentAttackAndDefense();
        return allowNegative ? def : Math.Max(0, def);
    }

    private (int BaseAtk, int BaseDef) ComputeBaseAttackAndDefense()
    {
        // 对齐官方 ygopro-core/card.cpp:get_base_atk_def()：
        // cards.cdb 中 ATK/DEF = -2 表示「?」（未知原本攻守），在场上/效果运算中原本攻守按 0 起算（Card.GetTextAttack/Defense 仍返回 -2）。
        int baseAtk = Data.Attack < 0 ? 0 : Data.Attack;
        int baseDef = IsType(CardType.Link) || Data.Defense < 0 ? 0 : Data.Defense;
        bool swapBase = false;

        foreach (EgoEffect eff in EnumerateAppliedEffects(codeFilter: static c => c is EgoEffectCode.SetBaseAttack or EgoEffectCode.SetBaseDefense or EgoEffectCode.SwapBaseAd))
        {
            switch (eff.Code)
            {
                case EgoEffectCode.SetBaseAttack:
                    baseAtk = Math.Max(0, eff.EvaluateIntValue(this));
                    break;
                case EgoEffectCode.SetBaseDefense:
                    baseDef = Math.Max(0, eff.EvaluateIntValue(this));
                    break;
                case EgoEffectCode.SwapBaseAd:
                    swapBase = !swapBase;
                    break;
            }
        }

        return swapBase ? (baseDef, baseAtk) : (baseAtk, baseDef);
    }

    private (int Atk, int Def, bool AllowNegative) ComputeCurrentAttackAndDefense()
    {
        (int atk, int def) = ComputeBaseAttackAndDefense();
        bool reverseUpdate = false;
        bool swapAd = false;
        bool allowNegative = false;
        int? finalAtk = null;
        int? finalDef = null;

        List<EgoEffect> applied = [.. EnumerateAppliedEffects(codeFilter: static c =>
            c is EgoEffectCode.ReverseUpdate or EgoEffectCode.SwapAd or EgoEffectCode.AllowNegative or
                 EgoEffectCode.SetAttack or EgoEffectCode.UpdateAttack or EgoEffectCode.SetAttackFinal or
                 EgoEffectCode.SetDefense or EgoEffectCode.UpdateDefense or EgoEffectCode.SetDefenseFinal)];
        for (int i = 0; i < applied.Count; i++)
        {
            EgoEffectCode code = applied[i].Code;
            if (code == EgoEffectCode.ReverseUpdate)
                reverseUpdate = !reverseUpdate;
            else if (code == EgoEffectCode.SwapAd)
                swapAd = !swapAd;
            else if (code == EgoEffectCode.AllowNegative)
                allowNegative = true;
        }

        int sign = reverseUpdate ? -1 : 1;
        for (int i = 0; i < applied.Count; i++)
        {
            EgoEffect eff = applied[i];
            switch (eff.Code)
            {
                case EgoEffectCode.SetAttack:
                    atk = eff.EvaluateIntValue(this);
                    break;
                case EgoEffectCode.UpdateAttack:
                    atk += sign * eff.EvaluateIntValue(this);
                    break;
                case EgoEffectCode.SetAttackFinal:
                    finalAtk = eff.EvaluateIntValue(this);
                    break;
                case EgoEffectCode.SetDefense:
                    def = eff.EvaluateIntValue(this);
                    break;
                case EgoEffectCode.UpdateDefense:
                    def += sign * eff.EvaluateIntValue(this);
                    break;
                case EgoEffectCode.SetDefenseFinal:
                    finalDef = eff.EvaluateIntValue(this);
                    break;
            }
        }

        if (swapAd && !IsType(CardType.Link))
            (atk, def) = (def, atk);

        return (finalAtk ?? atk, finalDef ?? def, allowNegative);
    }

    public uint GetLevel()
    {
        if (TryGetAssumeProperty(EgoAssumeProperty.Level, out ulong assumed))
            return unchecked((uint)assumed);
        if (IsStatus(EgoCardStatus.NoLevel) || IsType(CardType.Xyz) || IsType(CardType.Link) || !IsType(CardType.Monster))
            return 0U;

        int lv = Data.SignedLevel;
        foreach (EgoEffect eff in EnumerateAppliedEffects(codeFilter: static c => c is EgoEffectCode.ChangeLevel or EgoEffectCode.UpdateLevel))
        {
            if (eff.Code == EgoEffectCode.ChangeLevel)
                lv = eff.EvaluateIntValue(this);
            else if (eff.Code == EgoEffectCode.UpdateLevel)
                lv += eff.EvaluateIntValue(this);
        }
        return NormalizeLevel(lv);
    }

    private uint NormalizeLevel(int value)
    {
        if (value < 1 && Data.SignedLevel > 0 && !HasActiveEffect(EgoEffectCode.AllowNegative))
            return 1U;
        return unchecked((uint)value);
    }

    public uint GetOriginalLevel() =>
        IsStatus(EgoCardStatus.NoLevel) || (Data.Type & ((uint)CardType.Xyz | (uint)CardType.Link)) != 0 ? 0U : Data.Level;

    public uint GetOriginalRank() =>
        !IsStatus(EgoCardStatus.NoLevel) && (Data.Type & (uint)CardType.Xyz) != 0 ? Data.Level : 0U;

    public uint GetRank()
    {
        if (TryGetAssumeProperty(EgoAssumeProperty.Rank, out ulong assumed))
            return unchecked((uint)assumed);
        if (!IsType(CardType.Xyz) || IsStatus(EgoCardStatus.NoLevel))
            return 0U;

        int rank = Data.SignedLevel;
        foreach (EgoEffect eff in EnumerateAppliedEffects(codeFilter: static c => c is EgoEffectCode.ChangeRank or EgoEffectCode.UpdateRank))
        {
            if (eff.Code == EgoEffectCode.ChangeRank)
                rank = eff.EvaluateIntValue(this);
            else if (eff.Code == EgoEffectCode.UpdateRank)
                rank += eff.EvaluateIntValue(this);
        }
        return NormalizeLevel(rank);
    }

    public uint GetLeftScale()
    {
        int scale = (int)Data.LScale;
        foreach (EgoEffect eff in EnumerateAppliedEffects(codeFilter: static c => c is EgoEffectCode.ChangeLScale or EgoEffectCode.UpdateLScale))
        {
            if (eff.Code == EgoEffectCode.ChangeLScale)
                scale = eff.EvaluateIntValue(this);
            else if (eff.Code == EgoEffectCode.UpdateLScale)
                scale += eff.EvaluateIntValue(this);
        }
        return (uint)Math.Max(0, scale);
    }

    public uint GetRightScale()
    {
        int scale = (int)Data.RScale;
        foreach (EgoEffect eff in EnumerateAppliedEffects(codeFilter: static c => c is EgoEffectCode.ChangeRScale or EgoEffectCode.UpdateRScale))
        {
            if (eff.Code == EgoEffectCode.ChangeRScale)
                scale = eff.EvaluateIntValue(this);
            else if (eff.Code == EgoEffectCode.UpdateRScale)
                scale += eff.EvaluateIntValue(this);
        }
        return (uint)Math.Max(0, scale);
    }

    public uint GetLink()
    {
        if (TryGetAssumeProperty(EgoAssumeProperty.Link, out ulong assumed))
            return unchecked((uint)assumed);
        if (!IsType(CardType.Link))
            return 0U;

        int link = (int)(Data.Level & 0xFFU);
        int? finalLink = null;
        foreach (EgoEffect eff in EnumerateAppliedEffects(codeFilter: static c => c is EgoEffectCode.ChangeLink or EgoEffectCode.UpdateLink or EgoEffectCode.ChangeLinkFinal))
        {
            if (eff.Code == EgoEffectCode.ChangeLink)
                link = eff.EvaluateIntValue(this);
            else if (eff.Code == EgoEffectCode.UpdateLink)
                link += eff.EvaluateIntValue(this);
            else if (eff.Code == EgoEffectCode.ChangeLinkFinal)
                finalLink = eff.EvaluateIntValue(this);
        }
        return (uint)Math.Max(1, finalLink ?? link);
    }

    /// <summary>
    /// 获取连接怪兽当前生效的连接箭头位掩码（支持 <c>ASSUME_LINKMARKER</c>、动态增删改以及守备状态旋转）。
    /// </summary>
    public uint GetLinkMarker()
    {
        if (TryGetAssumeProperty(EgoAssumeProperty.LinkMarker, out ulong assumed))
            return unchecked((uint)assumed);

        uint marker = Data.LinkMarker;
        foreach (EgoEffect eff in EnumerateAppliedEffects(codeFilter: static c => c is EgoEffectCode.AddLinkMarker or EgoEffectCode.RemoveLinkMarker or EgoEffectCode.ChangeLinkMarker))
        {
            if (eff.Code == EgoEffectCode.AddLinkMarker)
                marker |= unchecked((uint)eff.EvaluateIntValue(this));
            else if (eff.Code == EgoEffectCode.RemoveLinkMarker)
                marker &= ~unchecked((uint)eff.EvaluateIntValue(this));
            else if (eff.Code == EgoEffectCode.ChangeLinkMarker)
                marker = unchecked((uint)eff.EvaluateIntValue(this));
        }

        // 若因特殊效果变成表侧守备表示，连接箭头逆时针旋转 90°（对齐 EDOPro card::get_link_marker）
        if (IsOnField && IsDefensePosition && marker != 0)
            marker = RotateLinkMarkerCounterClockwise(marker);

        return marker;
    }

    public static uint RotateLinkMarkerCounterClockwise(uint marker)
    {
        uint rotated = 0;
        if ((marker & (uint)EgoLinkMarker.Top) != 0) rotated |= (uint)EgoLinkMarker.Left;
        if ((marker & (uint)EgoLinkMarker.TopLeft) != 0) rotated |= (uint)EgoLinkMarker.BottomLeft;
        if ((marker & (uint)EgoLinkMarker.Left) != 0) rotated |= (uint)EgoLinkMarker.Bottom;
        if ((marker & (uint)EgoLinkMarker.BottomLeft) != 0) rotated |= (uint)EgoLinkMarker.BottomRight;
        if ((marker & (uint)EgoLinkMarker.Bottom) != 0) rotated |= (uint)EgoLinkMarker.Right;
        if ((marker & (uint)EgoLinkMarker.BottomRight) != 0) rotated |= (uint)EgoLinkMarker.TopRight;
        if ((marker & (uint)EgoLinkMarker.Right) != 0) rotated |= (uint)EgoLinkMarker.Top;
        if ((marker & (uint)EgoLinkMarker.TopRight) != 0) rotated |= (uint)EgoLinkMarker.TopLeft;
        return rotated;
    }

    public bool HasActiveEffect(EgoEffectCode code)
    {
        foreach (EgoEffect _ in EnumerateAppliedEffects(exactCode: code))
            return true;
        return false;
    }

    public List<EgoEffect> GetActiveEffects(EgoEffectCode code) =>
        [.. EnumerateAppliedEffects(exactCode: code)];

    public int GetEffectSum(EgoEffectCode code)
    {
        int sum = 0;
        foreach (EgoEffect eff in EnumerateAppliedEffects(exactCode: code))
            sum += eff.EvaluateIntValue(this);
        return sum;
    }

    public IEnumerable<EgoEffect> EnumerateAppliedEffects(
        bool ignoreDisableCheck = false,
        bool ignoreImmunityCheck = false,
        EgoEffectCode? exactCode = null,
        Func<EgoEffectCode, bool>? codeFilter = null)
    {
        bool selfDisabled = !ignoreDisableCheck && (Status & EgoCardStatus.Disabled) != 0;

        bool MatchesCode(EgoEffect eff)
        {
            if (exactCode.HasValue && eff.Code != exactCode.Value)
                return false;
            if (codeFilter is not null && !codeFilter(eff.Code))
                return false;
            return true;
        }

        // 1. 自身 Single 持续状态效果（严格排除 Actions/Continuous 与 FusionMaterial/SummonProc 等特殊手续效果）
        for (int i = 0; i < Effects.Count; i++)
        {
            EgoEffect eff = Effects[i];
            if (!eff.IsActive || (eff.Type & EgoEffectType.Single) == 0 || eff.IsActionType || eff.IsProcedureCode)
                continue;
            if (!MatchesCode(eff))
                continue;
            if (eff.IsEvaluatingConditionOrTarget)
                continue;
            if (selfDisabled && ReferenceEquals(eff.Owner, this) && !eff.IsHasProperty(EgoEffectFlag.CannotDisable))
                continue;
            if (eff.IsHasProperty(EgoEffectFlag.SingleRange) && !eff.IsInRange(this))
                continue;
            if (!ignoreImmunityCheck && !ReferenceEquals(eff.Owner, this) && IsImmuneToEffect(eff))
                continue;
            if (eff.Condition is not null && Duel is not null)
            {
                eff.IsEvaluatingConditionOrTarget = true;
                bool condOk;
                try
                {
                    EgoEffectContext condCtx = new()
                    {
                        Duel = Duel,
                        Effect = eff,
                        Handler = this,
                        TriggerPlayer = Controller
                    };
                    condOk = eff.Condition(condCtx);
                }
                finally
                {
                    eff.IsEvaluatingConditionOrTarget = false;
                }
                if (!condOk)
                    continue;
            }
            yield return eff;
        }

        // 2. 装备在此卡上的装备魔法/陷阱的 Equip 效果
        for (int i = 0; i < EquipCards.Count; i++)
        {
            EgoCard equip = EquipCards[i];
            if (!equip.IsFaceUp || (equip.Status & EgoCardStatus.Disabled) != 0)
                continue;
            for (int j = 0; j < equip.Effects.Count; j++)
            {
                EgoEffect eff = equip.Effects[j];
                if (!eff.IsActive || (eff.Type & EgoEffectType.Equip) == 0 || eff.IsActionType || eff.IsProcedureCode)
                    continue;
                if (!MatchesCode(eff))
                    continue;
                if (eff.IsEvaluatingConditionOrTarget)
                    continue;
                if (!ignoreImmunityCheck && IsImmuneToEffect(eff))
                    continue;
                if (eff.Condition is not null && Duel is not null)
                {
                    eff.IsEvaluatingConditionOrTarget = true;
                    bool condOk;
                    try
                    {
                        EgoEffectContext condCtx = new()
                        {
                            Duel = Duel,
                            Effect = eff,
                            Handler = equip,
                            TriggerPlayer = equip.Controller
                        };
                        condOk = eff.Condition(condCtx);
                    }
                    finally
                    {
                        eff.IsEvaluatingConditionOrTarget = false;
                    }
                    if (!condOk)
                        continue;
                }
                yield return eff;
            }
        }

        // 3. 场上其他卡与 Duel.RegisterEffect 注册的 Field 持续效果
        if (Duel is not null)
        {
            foreach (EgoEffect fieldEff in Duel.EnumerateFieldEffectsForCard(this, exactCode, codeFilter, ignoreDisableCheck))
            {
                if (!ignoreImmunityCheck && IsImmuneToEffect(fieldEff))
                    continue;
                yield return fieldEff;
            }
        }
    }

    public uint GetInfoLocation()
    {
        if (OverlayTarget is { } host)
        {
            return (uint)(host.Controller & 0xFF)
                 | ((uint)((byte)(host.Location | CardLocation.Overlay)) << 8)
                 | ((uint)(host.Sequence & 0xFF) << 16)
                 | ((uint)(Sequence & 0xFF) << 24);
        }

        return (uint)(Controller & 0xFF)
             | ((uint)((byte)Location) << 8)
             | ((uint)(Sequence & 0xFF) << 16)
             | ((uint)((byte)Position) << 24);
    }

    // 召唤素材是一次召唤的记录，与之后叠放、取除的超量素材分开维护。
    internal void SetSummonMaterials(IEnumerable<EgoCard> materials)
    {
        SummonMaterials.Clear();
        SummonMaterials.AddRange(materials);
        foreach (var material in SummonMaterials)
            material.ReasonCard = this;

        // 素材尚未离场。脚本可读取当时的等级、属性和卡名，并在回调中登记新效果。
        foreach (var check in GetActiveEffects(EgoEffectCode.MaterialCheck))
            check.EvaluateIntValue(this);
    }

    public void RegisterEffect(EgoEffect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        effect.Handler = this;
        Effects.Add(effect);
    }

    public EgoEffect RegisterFlagEffect(uint code, EgoResetFlags reset, EgoEffectFlag property, int resetCount, long label = 0, uint desc = 0)
    {
        EgoEffect eff = Duel?.CreateEffect(this) ?? new EgoEffect(0, this);
        eff.Type = EgoEffectType.Single;
        eff.Code = (EgoEffectCode)(0x10000000U | (code & 0x0FFFFFFFU));
        eff.Property = property | EgoEffectFlag.CannotDisable;
        eff.SetOfficialReset(reset, resetCount);
        eff.SetLabels([label]);
        eff.Description = desc;

        FlagEffects.Add(new EgoFlagEffect
        {
            Code = code,
            Effect = eff
        });
        return eff;
    }

    public int GetFlagEffect(uint code)
    {
        int count = 0;
        for (int i = 0; i < FlagEffects.Count; i++)
        {
            if (FlagEffects[i].Code == code)
                count++;
        }
        return count;
    }

    public void ResetFlagEffect(uint code)
    {
        for (int i = FlagEffects.Count - 1; i >= 0; i--)
        {
            if (FlagEffects[i].Code == code)
            {
                FlagEffects[i].Effect.IsActive = false;
                FlagEffects.RemoveAt(i);
            }
        }
    }

    public long? TryGetFlagEffectLabel(uint code)
    {
        for (int i = 0; i < FlagEffects.Count; i++)
        {
            if (FlagEffects[i].Code == code)
                return FlagEffects[i].Label;
        }
        return null;
    }

    public List<long> GetFlagEffectLabels(uint code)
    {
        List<long> labels = [];
        for (int i = 0; i < FlagEffects.Count; i++)
        {
            if (FlagEffects[i].Code == code)
                labels.Add(FlagEffects[i].Label);
        }
        return labels;
    }

    public long GetFlagEffectLabel(uint code) => TryGetFlagEffectLabel(code) ?? 0L;

    public bool SetFlagEffectLabel(uint code, long label)
    {
        for (int i = 0; i < FlagEffects.Count; i++)
        {
            if (FlagEffects[i].Code == code)
            {
                FlagEffects[i].Label = label;
                return true;
            }
        }
        return false;
    }

    /// <summary>按目标卡密重建印刷静态数据（对应 EDOPro <c>Card.Recreate</c>）。</summary>
    public bool Recreate(uint newCode)
    {
        if (newCode == 0)
            return false;
        EgoCardData src = Duel?.TryReadCardData(newCode) ?? new EgoCardData { Code = newCode };
        Data.CopyFrom(src);
        RealCard = null;
        return true;
    }

    internal void RemoveEffectAt(int index)
    {
        EgoEffect effect = Effects[index];
        effect.IsActive = false;
        Effects.RemoveAt(index);
        if (effect.EntityChange is not { } change)
            return;
        effect.EntityChange = null;

        // 较早施加的变更先到期时，把新基准传给后续变更。这样逆序或交错重置都不会复活已过期的数据。
        EgoCardData restored = change.Before;
        for (int i = index; i < Effects.Count; i++)
        {
            if (Effects[i].EntityChange is not { } newer)
                continue;
            Effects[i].EntityChange = newer with
            {
                Before = restored.Clone(),
                BeforeRealCard = change.BeforeRealCard,
                ReplaceEffects = newer.ReplaceEffects || (change.ReplaceEffects && newer.ApplyField is null)
            };
            if (newer.ApplyField is null)
            {
                // 后续整卡替换仍然生效，只更新它日后还原所需的快照。
                Duel?.Events.Raise(EgoEffectCode.EventEntityReset, Controller, this, reasonEffect: effect);
                return;
            }
            newer.ApplyField(restored);
        }

        uint previousPicture = Data.PicCode;
        Data.CopyFrom(restored);
        RealCard = change.BeforeRealCard;
        Duel?.LuaBridge.NotifyEntityChange(this, change.ReplaceEffects, previousPicture);
        Duel?.Events.Raise(EgoEffectCode.EventEntityReset, Controller, this, reasonEffect: effect);
    }

    public void RemoveResetEffects(EgoResetFlags resetFlag)
    {
        List<EgoEffect>? pending = null;
        for (int i = Effects.Count - 1; i >= 0; i--)
        {
            if (ShouldResetOnEvent(Effects[i].Reset, resetFlag))
                ResetOrDeferEntity(i, ref pending);
        }
        ResetPendingEffects(pending);

        for (int i = FlagEffects.Count - 1; i >= 0; i--)
        {
            if (ShouldResetOnEvent(FlagEffects[i].Reset, resetFlag))
                FlagEffects.RemoveAt(i);
        }

        if (CardRelations.Count > 0)
        {
            List<EgoCard>? toRemove = null;
            foreach (KeyValuePair<EgoCard, EgoResetFlags> kv in CardRelations)
            {
                if (ShouldResetOnEvent(kv.Value, resetFlag))
                    (toRemove ??= []).Add(kv.Key);
            }
            if (toRemove is not null)
            {
                for (int i = 0; i < toRemove.Count; i++)
                    CardRelations.Remove(toRemove[i]);
            }
        }
    }

    /// <summary>按官方 <c>card::reset(code, reset_type)</c> 规则清理卡片上满足条件的效果。</summary>
    public void ResetEffects(uint code, uint resetType)
    {
        List<EgoEffect>? pending = null;
        for (int i = Effects.Count - 1; i >= 0; i--)
        {
            EgoEffect eff = Effects[i];
            bool match = resetType switch
            {
                (uint)EgoResetFlags.Event => ShouldResetOnEvent(eff.Reset, (EgoResetFlags)code),
                (uint)EgoResetFlags.Card => eff.Owner.OriginalCode == code || eff.Owner.Code == code,
                (uint)EgoResetFlags.Code => (uint)eff.Code == code,
                (uint)EgoResetFlags.Copy => code != 0 && eff.CopyId == code,
                (uint)EgoResetFlags.Disable => (eff.Reset & EgoResetFlags.Disable) != 0,
                _ => (uint)eff.Code == code || eff.CopyId == code
            };
            if (match)
                ResetOrDeferEntity(i, ref pending);
        }
        ResetPendingEffects(pending);
    }

    // 常规效果可原地删除。只有实体还原可能替换效果列表或触发新效果，需要延后处理。
    private void ResetOrDeferEntity(int index, ref List<EgoEffect>? pending)
    {
        if (Effects[index].EntityChange is null)
            RemoveEffectAt(index);
        else
            (pending ??= []).Add(Effects[index]);
    }

    private static void ResetPendingEffects(List<EgoEffect>? pending)
    {
        if (pending is null)
            return;
        foreach (EgoEffect effect in pending)
            if (effect.IsActive)
                effect.ResetEffect();
    }

    public void CreateRelation(EgoCard other, EgoResetFlags reset)
    {
        ArgumentNullException.ThrowIfNull(other);
        CardRelations[other] = reset;
    }

    public void ReleaseRelation(EgoCard other) => CardRelations.Remove(other);

    public bool IsRelateToCard(EgoCard other) => CardRelations.ContainsKey(other);

    public void CreateEffectRelation(EgoEffect? eff)
    {
        if (eff is null)
            return;
        EffectRelations.Add(eff);
        _effectRelationGens[eff] = RelationGeneration;
    }

    public bool IsRelateToEffect(EgoEffect? eff) =>
        eff is not null && _effectRelationGens.TryGetValue(eff, out uint gen) && gen == RelationGeneration;

    internal void InvalidateEffectRelations()
    {
        unchecked { RelationGeneration++; }
        EffectRelations.Clear();
        _effectRelationGens.Clear();
    }

    public void ReleaseEffectRelation(EgoEffect eff)
    {
        EffectRelations.Remove(eff);
        _effectRelationGens.Remove(eff);
    }

    public void ClearEffectRelation()
    {
        EffectRelations.Clear();
        _effectRelationGens.Clear();
    }

    public uint GetXyzLevel(EgoCard? xyzc, uint targetLv)
    {
        if (targetLv == 0)
            return 0U;
        if (GetLevel() == targetLv)
            return targetLv;
        foreach (EgoEffect eff in EnumerateAppliedEffects(exactCode: EgoEffectCode.XyzLevel))
        {
            uint raw = unchecked((uint)eff.EvaluateIntValue(xyzc ?? this));
            uint lv1 = raw & 0xFFFFU;
            uint lv2 = (raw >> 16) & 0xFFFFU;
            if (lv1 == targetLv || lv2 == targetLv)
                return targetLv;
        }
        return 0U;
    }

    public uint GetSynchroLevel(EgoCard? sc = null)
    {
        foreach (EgoEffect eff in EnumerateAppliedEffects(exactCode: EgoEffectCode.SynchroLevel))
        {
            uint val = unchecked((uint)eff.EvaluateIntValue(sc ?? this));
            if (val != 0)
                return val;
        }
        return GetLevel();
    }

    public uint GetRitualLevel(EgoCard? rc = null)
    {
        foreach (EgoEffect eff in EnumerateAppliedEffects(exactCode: EgoEffectCode.RitualLevel))
        {
            uint val = unchecked((uint)eff.EvaluateIntValue(rc ?? this));
            if (val != 0)
                return val;
        }
        return GetLevel();
    }

    public bool TryConsumeIndestructableCount(EgoReason reason, EgoEffect? reasonEffect = null, int? reasonPlayer = null)
    {
        if (Duel is null)
            return false;

        int rp = reasonPlayer ?? Duel.Chains.ActiveContextLink?.TriggerPlayer ?? Controller;
        EgoEffect? re = reasonEffect ?? Duel.Chains.ReasonEffect;

        foreach (EgoEffect eff in EnumerateAppliedEffects(exactCode: EgoEffectCode.IndestructableCount))
        {
            int limPlayer = eff.IsFieldGlobal ? eff.FieldPlayer : eff.Handler.Controller;
            if (!Duel.Chains.CanUseEffectCountLimit(limPlayer, eff))
                continue;

            bool applies;
            if (Duel.LuaBridge.HasScriptCallback(eff.RawValue))
                applies = Duel.LuaBridge.EvaluateScriptPredicate(eff.RawValue!, [eff, re, (long)(uint)reason, (long)rp]);
            else
                applies = eff.EvaluateIntValue(this) != 0 || eff.RawValue is null;

            if (applies)
            {
                Duel.Chains.RecordEffectUsage(limPlayer, eff);
                return true;
            }
        }
        return false;
    }

    public CardLocation GetDestinationRedirect(CardLocation plannedDest, EgoReason reason)
    {
        if (IsType(CardType.Token) || (reason & EgoReason.Redirect) != 0)
            return 0;

        if (IsOnField && plannedDest is not (CardLocation.MonsterZone or CardLocation.SpellZone or CardLocation.Overlay))
        {
            CardLocation leaveDest = GetLeaveFieldDest();
            if (leaveDest != 0)
                return leaveDest;
        }

        EgoEffectCode? redirectCode = plannedDest switch
        {
            CardLocation.Hand => EgoEffectCode.ToHandRedirect,
            CardLocation.Deck or CardLocation.Extra => EgoEffectCode.ToDeckRedirect,
            CardLocation.Grave => EgoEffectCode.ToGraveRedirect,
            CardLocation.Removed => EgoEffectCode.RemoveRedirect,
            _ => null
        };

        if (redirectCode is { } code)
        {
            foreach (EgoEffect eff in EnumerateAppliedEffects(exactCode: code))
            {
                int val = eff.EvaluateIntValue(this);
                if (val != 0)
                    return (CardLocation)(val & 0xFF);
            }
        }
        return 0;
    }

    public void SetCounterLimit(ushort counterType, int limit) => CounterLimits[counterType] = limit;

    public bool IsCanHaveCounter(ushort counterType)
    {
        if (CounterLimits.TryGetValue(counterType, out int limit) && limit <= 0)
            return false;
        return CounterPermits.Count == 0 || CounterPermits.Contains(counterType);
    }

    public uint GetCardType() => GetTypeFlags() & ((uint)CardType.Monster | (uint)CardType.Spell | (uint)CardType.Trap);

    public CardLocation GetLeaveFieldDest()
    {
        foreach (EgoEffect eff in EnumerateAppliedEffects(exactCode: EgoEffectCode.LeaveFieldRedirect))
        {
            int val = eff.EvaluateIntValue(this);
            if (val != 0)
                return (CardLocation)val;
        }
        return 0;
    }

    public (int MinTributes, int MaxTributes) GetTributeRequirement() =>
        GetTributeRequirement(Duel?.Ruleset.OneTributeMinLevel ?? 5, Duel?.Ruleset.TwoTributesMinLevel ?? 7, false);

    internal (int MinTributes, int MaxTributes) GetTributeRequirement(int oneTributeLevel, int twoTributeLevel, bool isSet)
    {
        if (!IsMonster || IsExtraDeckMonster)
            return (0, 0);
        int lv = unchecked((int)GetLevel());
        int max = lv >= twoTributeLevel ? 2 : (lv >= oneTributeLevel ? 1 : 0);
        if (max == 0)
            return (0, 0);

        // 减免值的低、高 16 位分别作用于最少与最多祭品数。
        int min = max;
        var code = isSet ? EgoEffectCode.DecreaseTributeSet : EgoEffectCode.DecreaseTribute;
        foreach (EgoEffect eff in EnumerateAppliedEffects(exactCode: code))
        {
            int dec = eff.EvaluateIntValue(this);
            min = Math.Max(0, min - (dec & 0xFFFF));
            max -= dec >>> 16;
        }
        return (min, Math.Max(min, max));
    }

    public void RemoveResetEffectsOnPhase(DuelPhase phase, int turnPlayer)
    {
        uint phaseMask = (uint)phase;

        List<EgoEffect>? pending = null;
        for (int i = Effects.Count - 1; i >= 0; i--)
        {
            EgoEffect eff = Effects[i];
            if (!MatchesPhaseReset(eff.Reset, phaseMask, eff.Owner.Controller, turnPlayer))
                continue;
            eff.ResetCount--;
            if (eff.ResetCount <= 0)
                ResetOrDeferEntity(i, ref pending);
        }
        ResetPendingEffects(pending);

        for (int i = FlagEffects.Count - 1; i >= 0; i--)
        {
            EgoFlagEffect flag = FlagEffects[i];
            if (!MatchesPhaseReset(flag.Reset, phaseMask, Controller, turnPlayer))
                continue;
            flag.ResetCount--;
            if (flag.ResetCount <= 0)
            {
                flag.Effect.IsActive = false;
                FlagEffects.RemoveAt(i);
            }
        }
    }

    internal static bool ShouldResetOnEvent(EgoResetFlags effectReset, EgoResetFlags eventFlags)
    {
        if (effectReset == EgoResetFlags.None || eventFlags == EgoResetFlags.None)
            return false;

        // 屏蔽高位 Phase / SelfTurn / OppoTurn / Chain，避免与事件位混淆
        const EgoResetFlags eventBitsMask = EgoResetFlags.Disable | EgoResetFlags.TurnSet | EgoResetFlags.ToGrave |
            EgoResetFlags.Remove | EgoResetFlags.TempRemove | EgoResetFlags.ToHand | EgoResetFlags.ToDeck |
            EgoResetFlags.LeaveField | EgoResetFlags.ToField | EgoResetFlags.Control | EgoResetFlags.Overlay |
            EgoResetFlags.MsChange;

        if ((eventFlags & EgoResetFlags.Chain) != 0 && (effectReset & EgoResetFlags.Chain) != 0)
            return true;

        return (effectReset & eventFlags & eventBitsMask) != 0;
    }

    internal static bool MatchesPhaseReset(EgoResetFlags reset, uint phaseMask, int ownerPlayer, int turnPlayer)
    {
        if ((reset & EgoResetFlags.Phase) == 0)
            return false;
        if (((uint)reset & phaseMask) == 0)
            return false;
        EgoResetFlags turnMask = reset & (EgoResetFlags.SelfTurn | EgoResetFlags.OppoTurn);
        if (turnMask != 0)
        {
            EgoResetFlags activeTurnBit = turnPlayer == ownerPlayer ? EgoResetFlags.SelfTurn : EgoResetFlags.OppoTurn;
            if ((turnMask & activeTurnBit) == 0)
                return false;
        }
        return true;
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
}
