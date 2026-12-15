namespace WindBot.Game;

public partial class ClientCard
{
    public int Id { get; private set; }
    public NamedCard Data { get; private set; }
    public string Name { get; private set; }

    public int Position { get; set; }
    public int Sequence { get; set; }
    public CardLocation Location { get; set; }
    public CardLocation LastLocation { get; set; }
    public int Alias { get; private set; }
    public int Level { get; private set; }
    public int Rank { get; private set; }
    public int Type { get; private set; }
    public int Attribute { get; private set; }
    public int Race { get; private set; }
    public int Attack { get; private set; }
    internal bool HasAttack { get; private set; }
    internal bool HasDefense { get; private set; }
    public int Defense { get; private set; }
    public int LScale { get; private set; }
    public int RScale { get; private set; }
    public int LinkCount { get; private set; }
    public int LinkMarker { get; private set; }
    public int BaseAttack { get; private set; }
    public int BaseDefense { get; private set; }
    public int RealPower { get; set; }
    public int Owner { get; internal set; }
    /// <summary>双打时根据执牌座位和可见移动推断的队友来源。Owner 仍表示阵营。</summary>
    public bool IsTeammateCard { get; internal set; }

    private int _controller;
    public int Controller
    {
        get => _controller;
        set
        {
            if (_controller == value)
                return;
            _controller = value;
            if (_materials != null)
                foreach (var material in _materials)
                    material.Controller = value;
        }
    }

    public int Disabled { get; private set; }
    public int ProcCompleted { get; private set; }
    public int SelectSeq { get; set; }
    public int OpParam1 { get; set; }
    public int OpParam2 { get; set; }

    public List<ClientCard> EquipCards { get; set; } = [];
    public ClientCard EquipTarget;
    public List<ClientCard> OwnTargets { get; set; } = [];
    public List<ClientCard> TargetCards { get; set; } = [];

    public bool CanDirectAttack { get; set; }
    public bool Attacked { get; set; }
    public bool IsLastAttacker { get; set; }
    public bool IsSpecialSummoned { get; set; }

    public int[] ActionIndex { get; set; } = new int[16];
    public IDictionary<int, int> ActionActivateIndex { get; private set; } = new Dictionary<int, int>();

    public ClientCard(int id, CardLocation loc, int sequence)
        : this(id, loc, sequence, 0)
    {
    }

    public ClientCard(int id, CardLocation loc, int sequence, int position)
    {
        SetId(id);
        Owner = -1;
        Sequence = sequence;
        Position = position;
        Location = loc;
    }

    public void SetId(int id)
    {
        if (Id == id && id != 0)
            return;

        // 洗切会复用槽位中的对象。换卡或隐藏身份时不能沿用前一张卡的查询数据。
        // 区域、控制者和双方关联由移动事件维护。
        if (Id != 0 || id == 0)
        {
            Type = Level = Rank = Attribute = Race = 0;
            Attack = Defense = BaseAttack = BaseDefense = RealPower = 0;
            HasAttack = HasDefense = false;
            LinkCount = LinkMarker = LScale = RScale = 0;
            Disabled = ProcCompleted = 0;
        }
        Id = id;
        Data = id == 0 ? null : CardDatabase.Get(id);
        Name = Data?.Name;
        Alias = Data?.Alias ?? 0;
    }

    public bool HasType(CardType type) => (Type & (int)type) != 0;

    public bool HasPosition(CardPosition position) => (Position & (int)position) != 0;

    public bool HasAttribute(CardAttribute attribute) => (Attribute & (int)attribute) != 0;

    public bool HasRace(CardRace race) => (Race & (int)race) != 0;

    public bool HasSetcode(int setcode) => Data?.HasSetcode(setcode) == true;

    public bool IsMonster() => HasType(CardType.Monster);

    public bool IsTuner() => HasType(CardType.Tuner);

    public bool IsSpell() => HasType(CardType.Spell);

    public bool IsTrap() => HasType(CardType.Trap);

    public bool IsExtraCard() => HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link);

    public bool IsFaceup() => HasPosition(CardPosition.FaceUp);

    public bool IsFacedown() => HasPosition(CardPosition.FaceDown);

    public bool IsAttack() => HasPosition(CardPosition.Attack);

    public bool IsDefense() => HasPosition(CardPosition.Defence);

    public bool IsDisabled() => Disabled != 0;

    public bool IsCanRevive() => ProcCompleted != 0 || !(IsExtraCard() || HasType(CardType.Ritual) || HasType(CardType.SpSummon));

    public bool IsCode(int id) => Id == id || Alias != 0 && Alias == id;

    public bool IsCode(IList<int> ids) => ids.Contains(Id) || Alias != 0 && ids.Contains(Alias);

    public bool IsCode(params int[] ids) => IsCode((IList<int>)ids);

    public bool IsOriginalCode(int id) => Id == id || Alias == id && NamedCard.IsAltartAlias(Id, Alias);

    public bool IsOnField() =>
        Location is CardLocation.MonsterZone or CardLocation.SpellZone or CardLocation.PendulumZone or CardLocation.FieldZone;

    public bool HasXyzMaterial() => Overlays.Count > 0;

    public bool HasXyzMaterial(int count) => Overlays.Count >= count;

    public bool HasXyzMaterial(int count, int cardid) => Overlays.Count >= count && Overlays.Contains(cardid);

    public int GetDefensePower() => IsAttack() ? Attack : Defense;

    /// <summary>数据库中的原始卡号，包含异画及规则同名。</summary>
    public int GetOriginCode() => Data is { Alias: > 0 } ? Data.Alias : Id;

    /// <summary>只合并异画，保留规则同名卡自己的卡号。</summary>
    public int GetNonAltartCode() => NamedCard.IsAltartAlias(Id, Alias) ? Alias : Id;

    public bool Equals(ClientCard card) => ReferenceEquals(this, card);
}
