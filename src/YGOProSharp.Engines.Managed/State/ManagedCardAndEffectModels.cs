using YGOProSharp.Contracts.Cards;

namespace YGOProSharp.Engines.Managed.State;

/// <summary>卡片坐标快照（用于移动前快照与连锁取对象关联性重检）。</summary>
public readonly record struct ManagedCardLocation(byte Controller, byte Location, int Sequence, byte Position);

/// <summary>纯托管核单卡实例（Layer 1: State，严禁持有 Lua 引用）。</summary>
public sealed class ManagedCardInstance(int instanceId, CardDefinition data, byte owner)
{
    public int InstanceId { get; } = instanceId;
    public CardDefinition Data { get; } = data;
    public byte Owner { get; } = owner;

    public byte Controller { get; internal set; } = owner;
    public byte Location { get; internal set; }
    public int Sequence { get; internal set; }
    public byte Position { get; internal set; }

    public byte PreviousController { get; internal set; }
    public byte PreviousLocation { get; internal set; }
    public int PreviousSequence { get; internal set; }
    public byte PreviousPosition { get; internal set; }

    public uint FieldId { get; internal set; }
    public uint TurnId { get; internal set; }
    public int TurnSummoned { get; internal set; }
    public uint CurrentReason { get; internal set; }
    public uint StatusFlags { get; internal set; }
    public bool IsPubliclyRevealed { get; internal set; }
    public bool AttackedThisTurn { get; internal set; }
    public bool PositionChangedThisTurn { get; internal set; }
    public bool ScriptInitialized { get; internal set; }

    public ManagedCardInstance? EquipTarget { get; internal set; }
    public ManagedCardInstance? OverlayHost { get; internal set; }
    public List<ManagedCardInstance> EquippedCards { get; } = [];
    public List<ManagedCardInstance> OverlayMaterials { get; } = [];
    public List<ManagedEffectInstance> Effects { get; } = [];
    public Dictionary<ushort, int> Counters { get; } = [];

    /// <summary>原印刷卡密（Query.Code 永远输出此值）。</summary>
    public uint PrintedCode => Data.Code;

    /// <summary>当前生效卡名（Query.Alias 输出此值，受 EFFECT_CHANGE_CODE 影响）。</summary>
    public uint EffectiveCode
    {
        get
        {
            for (int i = Effects.Count - 1; i >= 0; i--)
            {
                ManagedEffectInstance eff = Effects[i];
                if (eff.EffectCode == OcgConstants.EffectChangeCode && eff.NumericValue > 0 && IsEffectActiveOnCard(eff))
                {
                    return (uint)eff.NumericValue;
                }
            }

            return Data.Alias != 0 ? Data.Alias : Data.Code;
        }
    }

    public int CurrentAttack
    {
        get
        {
            int atk = Math.Max(0, Data.Attack);
            for (int i = 0; i < Effects.Count; i++)
            {
                ManagedEffectInstance eff = Effects[i];
                if (!IsEffectActiveOnCard(eff))
                {
                    continue;
                }

                if (eff.EffectCode == OcgConstants.EffectUpdateAttack)
                {
                    atk += eff.NumericValue;
                }
                else if (eff.EffectCode is OcgConstants.EffectSetAttack or OcgConstants.EffectSetAttackFinal)
                {
                    atk = eff.NumericValue;
                }
            }

            return Math.Max(0, atk);
        }
    }

    public int CurrentDefense
    {
        get
        {
            if ((Data.Type & OcgConstants.TypeLink) != 0)
            {
                return 0;
            }

            int def = Math.Max(0, Data.Defense);
            for (int i = 0; i < Effects.Count; i++)
            {
                ManagedEffectInstance eff = Effects[i];
                if (!IsEffectActiveOnCard(eff))
                {
                    continue;
                }

                if (eff.EffectCode == OcgConstants.EffectUpdateDefense)
                {
                    def += eff.NumericValue;
                }
                else if (eff.EffectCode == OcgConstants.EffectSetDefense)
                {
                    def = eff.NumericValue;
                }
            }

            return Math.Max(0, def);
        }
    }

    public bool IsFaceUp => (Position & OcgConstants.PosFaceUp) != 0;
    public bool IsFaceDown => (Position & OcgConstants.PosFaceDown) != 0;
    public bool IsMonster => (Data.Type & OcgConstants.TypeMonster) != 0;
    public bool IsSpell => (Data.Type & OcgConstants.TypeSpell) != 0;
    public bool IsTrap => (Data.Type & OcgConstants.TypeTrap) != 0;
    public bool IsOnField => (Location & OcgConstants.LocationOnField) != 0;

    public ManagedCardLocation SnapshotLocation() => new(Controller, Location, Sequence, Position);

    private bool IsEffectActiveOnCard(ManagedEffectInstance eff) =>
        (eff.EffectType & OcgConstants.EffectTypeSingle) != 0
        && (eff.Range == 0 || (eff.Range & Location) != 0);
}

/// <summary>纯托管核效果定义（Layer 1: State，所有脚本回调以不透明整数句柄保存）。</summary>
public sealed class ManagedEffectInstance(int effectId, ManagedCardInstance ownerCard)
{
    public int EffectId { get; } = effectId;
    public ManagedCardInstance OwnerCard { get; } = ownerCard;
    public ManagedCardInstance HandlerCard { get; internal set; } = ownerCard;

    public uint EffectType { get; internal set; }
    public uint EffectCode { get; internal set; }
    public byte Range { get; internal set; }
    public ulong Description { get; internal set; }
    public ulong Category { get; internal set; }
    public ulong Property { get; internal set; }
    public int NumericValue { get; internal set; }
    public int CountLimit { get; internal set; }
    public uint CountLimitCode { get; internal set; }
    public int UsedCountThisTurn { get; internal set; }
    public uint ResetFlags { get; internal set; }
    public int ResetPhaseRemaining { get; internal set; }
    public bool IsForced { get; internal set; }

    // 指向 Layer 3 脚本表的不透明回调句柄（0 表示未设置）
    public int ConditionCallbackId { get; internal set; }
    public int CostCallbackId { get; internal set; }
    public int TargetCallbackId { get; internal set; }
    public int OperationCallbackId { get; internal set; }

    /// <summary>Ego 专属宿主技能钩子标识（例如 "charge"），仅允许在 Rules 非无效结算完成后记账。</summary>
    public string? EgoPostResolveHookId { get; internal set; }
}

/// <summary>单条连锁记录，记录取对象及对象注册时的 FieldId 以便结算时校验关联性。</summary>
public sealed class ManagedChainLink(
    int chainNumber,
    ManagedEffectInstance effect,
    byte triggeringPlayer,
    ManagedCardLocation triggeringLocation)
{
    public int ChainNumber { get; } = chainNumber;
    public ManagedEffectInstance Effect { get; } = effect;
    public byte TriggeringPlayer { get; } = triggeringPlayer;
    public ManagedCardLocation TriggeringLocation { get; } = triggeringLocation;
    public bool IsChainedCommitted { get; internal set; }
    public bool IsNegated { get; internal set; }
    public bool IsDisabled { get; internal set; }

    /// <summary>取对象卡片及其入链时的 FieldId 快照；若结算时卡离场或 FieldId 变化则失去关联。</summary>
    public List<(ManagedCardInstance Card, uint SnapshotFieldId)> Targets { get; } = [];

    public bool IsTargetStillRelated(ManagedCardInstance card)
    {
        for (int i = 0; i < Targets.Count; i++)
        {
            if (ReferenceEquals(Targets[i].Card, card) && card.FieldId == Targets[i].SnapshotFieldId)
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>每队纯盘面区域状态（支持 7 格怪兽区与 8 格魔陷区）。</summary>
public sealed class ManagedPlayerState(byte teamSide, int startLp)
{
    public byte TeamSide { get; } = teamSide;
    public int LifePoints { get; internal set; } = startLp;
    public int NormalSummonsRemaining { get; internal set; } = 1;
    public int SkillEnergy { get; internal set; }

    public List<ManagedCardInstance> Deck { get; } = [];
    public List<ManagedCardInstance> Hand { get; } = [];
    public ManagedCardInstance?[] MonsterZones { get; } = new ManagedCardInstance?[7];
    public ManagedCardInstance?[] SpellZones { get; } = new ManagedCardInstance?[8];
    public List<ManagedCardInstance> Grave { get; } = [];
    public List<ManagedCardInstance> Removed { get; } = [];
    public List<ManagedCardInstance> Extra { get; } = [];

    public int FindFirstFreeMainMonsterZone()
    {
        for (int i = 0; i < 5; i++)
        {
            if (MonsterZones[i] is null)
            {
                return i;
            }
        }

        return -1;
    }

    public int FindFirstFreeSpellZone()
    {
        for (int i = 0; i < 5; i++)
        {
            if (SpellZones[i] is null)
            {
                return i;
            }
        }

        return -1;
    }

    public uint GetOccupiedMonsterMask()
    {
        uint mask = 0;
        for (int i = 0; i < 5; i++)
        {
            if (MonsterZones[i] is not null)
            {
                mask |= 1u << i;
            }
        }

        return mask;
    }

    public uint GetOccupiedSpellMask()
    {
        uint mask = 0;
        for (int i = 0; i < 5; i++)
        {
            if (SpellZones[i] is not null)
            {
                mask |= 1u << i;
            }
        }

        return mask;
    }

    public IEnumerable<ManagedCardInstance> EnumerateLocation(byte location)
    {
        if ((location & OcgConstants.LocationDeck) != 0)
        {
            foreach (ManagedCardInstance c in Deck) yield return c;
        }

        if ((location & OcgConstants.LocationHand) != 0)
        {
            foreach (ManagedCardInstance c in Hand) yield return c;
        }

        if ((location & OcgConstants.LocationMonsterZone) != 0)
        {
            for (int i = 0; i < MonsterZones.Length; i++)
            {
                if (MonsterZones[i] is ManagedCardInstance m) yield return m;
            }
        }

        if ((location & OcgConstants.LocationSpellZone) != 0)
        {
            for (int i = 0; i < SpellZones.Length; i++)
            {
                if (SpellZones[i] is ManagedCardInstance s) yield return s;
            }
        }

        if ((location & OcgConstants.LocationGrave) != 0)
        {
            foreach (ManagedCardInstance c in Grave) yield return c;
        }

        if ((location & OcgConstants.LocationRemoved) != 0)
        {
            foreach (ManagedCardInstance c in Removed) yield return c;
        }

        if ((location & OcgConstants.LocationExtra) != 0)
        {
            foreach (ManagedCardInstance c in Extra) yield return c;
        }
    }
}
