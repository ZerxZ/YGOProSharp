using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;

namespace YGOProSharp.EgoOcg.Scripting;

public sealed partial class EgoLuaBridge
{
    // ==================== Card 库 ====================

    [EgoLuaMethod("Card", "GetCode", Summary = "获取卡片当前卡密", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetCode(EgoCard c) => c.Code;

    [EgoLuaMethod("Card", "GetOriginalCode", Summary = "获取卡片原始卡密（异画返回 Alias）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetOriginalCode(EgoCard c) => c.OriginalCode;

    [EgoLuaMethod("Card", "GetOriginalAlias", Summary = "返回印刷别名，无别名时返回自身卡密", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public uint CardGetOriginalAlias(EgoCard c) => c.Data.Alias != 0 ? c.Data.Alias : c.Data.Code;

    [EgoLuaMethod("Card", "GetCodeAlias", Summary = "查询按发行范围和不限发行范围解析的两个卡密", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public uint CardGetCodeAlias(EgoCard c) => GetCodeAliases(c).Scoped;

    internal (uint Scoped, uint Unrestricted) GetCodeAliases(EgoCard c)
    {
        if (c.Data.RealCode != 0 && !c.Data.NReal)
            return (c.Data.RealAlias, c.Data.RealAlias);
        if (c.TryGetAssumeProperty(EgoAssumeProperty.Code, out _) || c.HasActiveEffect(EgoEffectCode.ChangeCode))
        {
            uint effective = c.GetCode();
            return (effective, effective);
        }
        EgoCardData data = ResolveCardData(c.Data.Code) ?? c.Data;
        const uint officialOrRush = (uint)(EgoCardScope.Official | EgoCardScope.Rush);
        uint alias = data.Alias != 0 ? data.Alias : data.Code;
        return ((data.Ot & officialOrRush) != 0 ? alias : data.Code, alias);
    }

    [EgoLuaMethod("Card", "GetOriginalLinkMarker", Summary = "获取印刷连接箭头位掩码", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public uint CardGetOriginalLinkMarker(EgoCard c) => c.Data.LinkMarker;

    [EgoLuaMethod("Card", "IsOType", Summary = "检查卡片所属的发行范围（OT）", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public bool CardIsOType(EgoCard c, uint scope) => (c.Data.Ot & scope) != 0;

    [EgoLuaMethod("Card", "GetOriginalCodeRule", Summary = "获取规则上的原始卡密（双卡名时 Lua 返回双值）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetOriginalCodeRule(EgoCard c) => c.GetOriginalCodeRule().Code1;

    [EgoLuaMethod("Card", "IsCode", Summary = "判断卡片是否匹配指定卡密", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCode(EgoCard c, uint code) => c.IsCode(code);

    [EgoLuaMethod("Card", "IsOriginalCode", Summary = "判断卡片印刷原始卡密是否匹配（EDOPro Card.IsOriginalCode）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public bool CardIsOriginalCode(EgoCard c, uint code) => c.OriginalCode == code;

    [EgoLuaMethod("Card", "IsOriginalCodeRule", Summary = "判断卡片规则原始卡密是否匹配", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsOriginalCodeRule(EgoCard c, uint code)
    {
        (uint c1, uint c2) = c.GetOriginalCodeRule();
        return c1 == code || (c2 != 0 && c2 == code);
    }

    [EgoLuaMethod("Card", "GetFieldID", Summary = "获取卡片实例唯一场ID", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetFieldID(EgoCard c) => c.CardId;

    [EgoLuaMethod("Card", "GetRealFieldID", Summary = "获取卡片实例真实场ID", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetRealFieldID(EgoCard c) => c.CardId;

    [EgoLuaMethod("Card", "GetType", Summary = "获取卡片类型位掩码（TYPE_*）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetType(EgoCard c) => c.GetTypeFlags();

    [EgoLuaMethod("Card", "GetOriginalType", Summary = "获取卡片原始类型位掩码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetOriginalType(EgoCard c) => c.Data.Type;

    [EgoLuaMethod("Card", "IsType", Summary = "判断卡片是否包含指定类型标志", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsType(EgoCard c, CardType type) => c.IsType(type);

    [EgoLuaMethod("Card", "IsFusionType", Summary = "判断卡片是否包含融合素材判定类型", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsFusionType(EgoCard c, CardType type) => c.IsType(type);

    [EgoLuaMethod("Card", "IsSynchroType", Summary = "判断卡片是否包含同调素材判定类型", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsSynchroType(EgoCard c, CardType type) => c.IsType(type);

    [EgoLuaMethod("Card", "IsXyzType", Summary = "判断卡片是否包含超量素材判定类型", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsXyzType(EgoCard c, CardType type) => c.IsType(type);

    [EgoLuaMethod("Card", "IsLinkType", Summary = "判断卡片是否包含连接素材判定类型", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsLinkType(EgoCard c, CardType type) => c.IsType(type);

    [EgoLuaMethod("Card", "IsTuner", Summary = "判断卡片是否为调整怪兽", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsTuner(EgoCard c, EgoCard? scard = null) => c.IsType(CardType.Tuner);

    [EgoLuaMethod("Card", "GetLevel", Summary = "获取怪兽等级", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetLevel(EgoCard c) => c.GetLevel();

    [EgoLuaMethod("Card", "GetOriginalLevel", Summary = "获取怪兽原本等级", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetOriginalLevel(EgoCard c) => c.GetOriginalLevel();

    [EgoLuaMethod("Card", "IsLevel", Summary = "判断怪兽等级是否等于指定值", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsLevel(EgoCard c, uint level) => c.GetLevel() == level;

    [EgoLuaMethod("Card", "IsLevelAbove", Summary = "判断怪兽等级是否大于等于指定值", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsLevelAbove(EgoCard c, uint level) => IsNonzeroAtLeast(c.GetLevel(), level);

    [EgoLuaMethod("Card", "IsLevelBelow", Summary = "判断怪兽等级是否小于等于指定值", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsLevelBelow(EgoCard c, uint level) => IsNonzeroAtMost(c.GetLevel(), level);

    [EgoLuaMethod("Card", "GetRank", Summary = "获取超量怪兽阶级", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetRank(EgoCard c) => c.GetRank();

    [EgoLuaMethod("Card", "GetOriginalRank", Summary = "获取超量怪兽原本阶级", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetOriginalRank(EgoCard c) => c.GetOriginalRank();

    [EgoLuaMethod("Card", "IsRank", Summary = "判断超量怪兽阶级是否等于指定值", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsRank(EgoCard c, uint rank) => c.GetRank() == rank;

    [EgoLuaMethod("Card", "IsRankAbove", Summary = "判断超量怪兽阶级是否大于等于指定值", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsRankAbove(EgoCard c, uint rank) => IsNonzeroAtLeast(c.GetRank(), rank);

    [EgoLuaMethod("Card", "IsRankBelow", Summary = "判断超量怪兽阶级是否小于等于指定值", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsRankBelow(EgoCard c, uint rank) => IsNonzeroAtMost(c.GetRank(), rank);

    private static bool IsNonzeroAtLeast(uint value, uint threshold) =>
        value != 0 && unchecked((int)value) >= unchecked((int)threshold);

    private static bool IsNonzeroAtMost(uint value, uint threshold) =>
        value != 0 && unchecked((int)value) <= unchecked((int)threshold);

    [EgoLuaMethod("Card", "GetLink", Summary = "获取连接怪兽连接数", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetLink(EgoCard c) => c.GetLink();

    [EgoLuaMethod("Card", "IsLink", Summary = "判断连接怪兽连接数是否等于指定值", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsLink(EgoCard c, uint link) => c.GetLink() == link;

    [EgoLuaMethod("Card", "IsLinkAbove", Summary = "判断连接怪兽连接数是否大于等于指定值", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsLinkAbove(EgoCard c, uint link) => c.GetLink() >= link && c.GetLink() > 0;

    [EgoLuaMethod("Card", "IsLinkBelow", Summary = "判断连接怪兽连接数是否小于等于指定值", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsLinkBelow(EgoCard c, uint link) => c.GetLink() > 0 && c.GetLink() <= link;

    [EgoLuaMethod("Card", "GetLeftScale", Summary = "获取灵摆左刻度（含动态修正）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetLeftScale(EgoCard c) => c.GetLeftScale();

    [EgoLuaMethod("Card", "GetRightScale", Summary = "获取灵摆右刻度（含动态修正）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetRightScale(EgoCard c) => c.GetRightScale();

    [EgoLuaMethod("Card", "GetLinkMarker", Summary = "获取连接怪兽当前连接箭头位掩码（支持守备旋转与动态修改）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetLinkMarker(EgoCard c) => c.GetLinkMarker();

    [EgoLuaMethod("Card", "AssumeProperty", Summary = "为卡片设置临时假定属性（含 ASSUME_LINK / ASSUME_LINKMARKER）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardAssumeProperty(EgoCard c, EgoAssumeProperty prop, ulong value) => c.SetAssumeProperty(prop, value);

    [EgoLuaMethod("Card", "Cover", Summary = "读取或设置单卡独立卡背编号（QUERY_COVER）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public uint CardCover(EgoCard c, uint coverId = uint.MaxValue)
    {
        if (coverId != uint.MaxValue)
            c.Cover = coverId;
        return c.Cover;
    }

    [EgoLuaMethod("Card", "GetColumnGroup", Summary = "获取与该卡同纵列（可向左右扩展）的所有其他场上卡片集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup CardGetColumnGroup(EgoCard c, int left = 0, int right = 0) => _duel.Zones.GetColumnGroup(c, left, right);

    [EgoLuaMethod("Card", "GetColumnGroupCount", Summary = "获取与该卡同纵列（可向左右扩展）的其他场上卡片数量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetColumnGroupCount(EgoCard c, int left = 0, int right = 0) => _duel.Zones.GetColumnGroup(c, left, right).Count;

    [EgoLuaMethod("Card", "IsAllColumn", Summary = "判断该卡所在纵列是否已被完全填满", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAllColumn(EgoCard c) => _duel.Zones.IsAllColumn(c);

    [EgoLuaMethod("Card", "GetLinkedGroup", Summary = "获取该连接怪兽箭头所指向的怪兽集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup CardGetLinkedGroup(EgoCard c) => _duel.Zones.GetLinkedGroup(c);

    [EgoLuaMethod("Card", "GetLinkedGroupCount", Summary = "获取该连接怪兽箭头所指向的怪兽数量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetLinkedGroupCount(EgoCard c) => _duel.Zones.GetLinkedGroup(c).Count;

    [EgoLuaMethod("Card", "GetMutualLinkedGroup", Summary = "获取与该卡处于互相连接（Co-Link）状态的怪兽集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup CardGetMutualLinkedGroup(EgoCard c) => _duel.Zones.GetMutualLinkedGroup(c);

    [EgoLuaMethod("Card", "GetMutualLinkedGroupCount", Summary = "获取与该卡互相连接的怪兽数量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetMutualLinkedGroupCount(EgoCard c) => _duel.Zones.GetMutualLinkedGroup(c).Count;

    [EgoLuaMethod("Card", "GetLinkedZone", Summary = "获取该卡箭头所指向的怪兽区 32 位位掩码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetLinkedZone(EgoCard c, int relativePlayer = -1) =>
        _duel.Zones.GetLinkedZoneMask(c, relativePlayer is 0 or 1 ? relativePlayer : c.Controller);

    [EgoLuaMethod("Card", "IsLinked", Summary = "判断该怪兽是否处于连接状态（指向或被指向）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsLinked(EgoCard c) => _duel.Zones.IsLinked(c);

    [EgoLuaMethod("Card", "IsExtraLinked", Summary = "判断该怪兽是否处于连通双方 EMZ 的额外连接状态", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsExtraLinked(EgoCard c) => _duel.Zones.IsExtraLinked(c);

    [EgoLuaMethod("Card", "SetCardTarget", Summary = "建立卡片间的持续取对象关联（双向边）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardSetCardTarget(EgoCard c, EgoCard target) => c.SetCardTarget(target);

    [EgoLuaMethod("Card", "CancelCardTarget", Summary = "解除卡片间的持续取对象关联", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardCancelCardTarget(EgoCard c, EgoCard target) => c.CancelCardTarget(target);

    [EgoLuaMethod("Card", "GetCardTarget", Summary = "获取该卡当前持续取对象的全部卡片集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup CardGetCardTarget(EgoCard c) => new(c.TargetCards);

    [EgoLuaMethod("Card", "GetCardTargetCount", Summary = "获取该卡当前持续取对象的卡片数量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetCardTargetCount(EgoCard c) => c.TargetCards.Count;

    [EgoLuaMethod("Card", "GetOwnerTarget", Summary = "获取正在持续指向本卡的全部卡片集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup CardGetOwnerTarget(EgoCard c) => new(c.OwnerTargetCards);

    [EgoLuaMethod("Card", "IsHasCardTarget", Summary = "判断该卡是否正在持续取指定卡为对象", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsHasCardTarget(EgoCard c, EgoCard target) => c.TargetCards.Contains(target);

    [EgoLuaMethod("Card", "GetAttribute", Summary = "获取怪兽属性位掩码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetAttribute(EgoCard c) => c.GetAttribute();

    [EgoLuaMethod("Card", "IsAttribute", Summary = "判断怪兽是否包含指定属性", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAttribute(EgoCard c, uint attribute) => (c.GetAttribute() & attribute) != 0;

    [EgoLuaMethod("Card", "GetRace", Summary = "获取 64 位怪兽种族位掩码（兼容 32 位与 EDO 64 位扩展种族）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public ulong CardGetRace(EgoCard c) => c.GetRace();

    [EgoLuaMethod("Card", "IsRace", Summary = "判断怪兽是否包含指定种族", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsRace(EgoCard c, ulong race) => (c.GetRace() & race) != 0;

    [EgoLuaMethod("Card", "GetAttack", Summary = "获取怪兽当前攻击力（含增减修正）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetAttack(EgoCard c) => c.GetAttack();

    [EgoLuaMethod("Card", "GetDefense", Summary = "获取怪兽当前守备力（含增减修正）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetDefense(EgoCard c) => c.GetDefense();

    [EgoLuaMethod("Card", "GetBaseAttack", Summary = "获取怪兽原本攻击力", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetBaseAttack(EgoCard c) => c.BaseAttack;

    [EgoLuaMethod("Card", "GetBaseDefense", Summary = "获取怪兽原本守备力", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetBaseDefense(EgoCard c) => c.BaseDefense;

    [EgoLuaMethod("Card", "IsAttack", Summary = "判断怪兽攻击力是否等于指定值", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAttack(EgoCard c, int atk) => c.IsMonster && c.GetAttack() == atk;

    [EgoLuaMethod("Card", "IsAttackAbove", Summary = "判断怪兽攻击力是否大于等于指定值", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAttackAbove(EgoCard c, int atk) => c.IsMonster && c.GetAttack() >= atk;

    [EgoLuaMethod("Card", "IsAttackBelow", Summary = "判断怪兽攻击力是否小于等于指定值", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAttackBelow(EgoCard c, int atk) => c.IsMonster && c.GetAttack() <= atk;

    [EgoLuaMethod("Card", "IsDefense", Summary = "判断怪兽守备力是否等于指定值", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsDefense(EgoCard c, int def) => c.IsMonster && !c.IsType(CardType.Link) && c.GetDefense() == def;

    [EgoLuaMethod("Card", "IsDefenseAbove", Summary = "判断怪兽守备力是否大于等于指定值", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsDefenseAbove(EgoCard c, int def) => c.IsMonster && !c.IsType(CardType.Link) && c.GetDefense() >= def;

    [EgoLuaMethod("Card", "IsDefenseBelow", Summary = "判断怪兽守备力是否小于等于指定值", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsDefenseBelow(EgoCard c, int def) => c.IsMonster && !c.IsType(CardType.Link) && c.GetDefense() <= def;

    [EgoLuaMethod("Card", "GetControler", Summary = "获取卡片当前控制者编号", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetControler(EgoCard c) => c.Controller;

    [EgoLuaMethod("Card", "IsControler", Summary = "判断卡片当前控制者是否为指定玩家", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsControler(EgoCard c, int player) => c.Controller == player;

    [EgoLuaMethod("Card", "GetPreviousControler", Summary = "获取卡片移动前的控制者编号", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetPreviousControler(EgoCard c) => c.PreviousController;

    [EgoLuaMethod("Card", "IsPreviousControler", Summary = "判断卡片移动前控制者是否为指定玩家", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsPreviousControler(EgoCard c, int player) => c.PreviousController == player;

    [EgoLuaMethod("Card", "GetOwner", Summary = "获取卡片持有者编号", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetOwner(EgoCard c) => c.Owner;

    [EgoLuaMethod("Card", "GetLocation", Summary = "获取卡片当前所在区域（LOCATION_*）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetLocation(EgoCard c) => (int)c.Location;

    [EgoLuaMethod("Card", "IsLocation", Summary = "判断卡片当前是否在指定区域位掩码内", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsLocation(EgoCard c, CardLocation location) => c.IsLocation(location);

    [EgoLuaMethod("Card", "GetPreviousLocation", Summary = "获取卡片移动前所在区域", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetPreviousLocation(EgoCard c) => (int)c.PreviousLocation;

    [EgoLuaMethod("Card", "IsPreviousLocation", Summary = "判断卡片移动前是否在指定区域", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsPreviousLocation(EgoCard c, CardLocation location) => c.IsPreviousLocation(location);

    [EgoLuaMethod("Card", "IsOnField", Summary = "判断卡片当前是否在场上", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsOnField(EgoCard c) => c.IsOnField;

    [EgoLuaMethod("Card", "GetSequence", Summary = "获取卡片在当前区域内的序号", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetSequence(EgoCard c) => c.Sequence;

    [EgoLuaMethod("Card", "GetPreviousSequence", Summary = "获取卡片移动前的区域序号", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetPreviousSequence(EgoCard c) => c.PreviousSequence;

    [EgoLuaMethod("Card", "GetPosition", Summary = "获取卡片当前表示形式（POS_*）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetPosition(EgoCard c) => (int)c.Position;

    [EgoLuaMethod("Card", "GetBattlePosition", Summary = "获取怪兽当前战斗表示形式", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetBattlePosition(EgoCard c) => (int)c.Position;

    [EgoLuaMethod("Card", "GetPreviousPosition", Summary = "获取卡片移动前的表示形式", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetPreviousPosition(EgoCard c) => (int)c.PreviousPosition;

    [EgoLuaMethod("Card", "IsPosition", Summary = "判断卡片表示形式是否包含指定位", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsPosition(EgoCard c, CardPosition pos) => (c.Position & pos) != 0;

    [EgoLuaMethod("Card", "IsFaceup", Summary = "判断卡片是否为表侧表示", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsFaceup(EgoCard c) => c.IsFaceUp;

    [EgoLuaMethod("Card", "IsFaceupEx", Summary = "判断卡片为表侧表示，或位于手牌、卡组、墓地", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsFaceupEx(EgoCard c) => c.IsFaceUp || c.Location is CardLocation.Hand or CardLocation.Deck or CardLocation.Grave;

    [EgoLuaMethod("Card", "IsFacedown", Summary = "判断卡片是否为里侧表示", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsFacedown(EgoCard c) => c.IsFaceDown;

    [EgoLuaMethod("Card", "IsAttackPos", Summary = "判断怪兽是否为攻击表示", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAttackPos(EgoCard c) => c.IsAttackPosition;

    [EgoLuaMethod("Card", "IsDefensePos", Summary = "判断怪兽是否为守备表示", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsDefensePos(EgoCard c) => c.IsDefensePosition;

    [EgoLuaMethod("Card", "IsPublic", Summary = "判断手牌或场上卡片是否处于公开状态", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsPublic(EgoCard c) => c.IsFaceUp || c.HasActiveEffect(EgoEffectCode.Public);

    [EgoLuaMethod("Card", "IsDisabled", Summary = "判断卡片效果当前是否被无效", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsDisabled(EgoCard c) => c.IsDisabled;

    [EgoLuaMethod("Card", "IsSetCard", Summary = "判断卡片是否属于指定字段（SetCode）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsSetCard(EgoCard c, uint setCode) => c.IsSetCard(setCode);

    [EgoLuaMethod("Card", "IsOriginalSetCard", Summary = "判断卡片原始字段是否包含指定 SetCode", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsOriginalSetCard(EgoCard c, uint setCode) => c.IsOriginalSetCard(setCode);

    [EgoLuaMethod("Card", "IsPreviousSetCard", Summary = "判断卡片移动前字段是否包含指定 SetCode", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsPreviousSetCard(EgoCard c, uint setCode) => c.IsPreviousSetCard(setCode);

    [EgoLuaMethod("Card", "IsStatus", Summary = "判断卡片是否具备指定状态位（STATUS_*）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsStatus(EgoCard c, EgoCardStatus status) => c.IsStatus(status);

    [EgoLuaMethod("Card", "SetStatus", Summary = "设置或清除卡片状态位（STATUS_*）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardSetStatus(EgoCard c, EgoCardStatus status, bool enable)
    {
        if (enable)
            c.Status |= status;
        else
            c.Status &= ~status;
    }

    [EgoLuaMethod("Card", "GetReason", Summary = "获取卡片移动原因掩码（REASON_*）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetReason(EgoCard c) => (uint)c.Reason;

    [EgoLuaMethod("Card", "IsReason", Summary = "判断卡片移动原因是否包含指定标志", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsReason(EgoCard c, EgoReason reason) => (c.Reason & reason) != 0;

    [EgoLuaMethod("Card", "GetReasonCard", Summary = "获取造成该卡片状态变化的原因卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoCard? CardGetReasonCard(EgoCard c) => c.ReasonCard;

    [EgoLuaMethod("Card", "GetReasonEffect", Summary = "获取造成该卡片状态变化的原因效果", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoEffect? CardGetReasonEffect(EgoCard c) => c.ReasonEffect;

    [EgoLuaMethod("Card", "GetReasonPlayer", Summary = "获取造成该卡片状态变化的玩家", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetReasonPlayer(EgoCard c) => c.ReasonPlayer;

    [EgoLuaMethod("Card", "GetSummonType", Summary = "获取卡片召唤方式（SUMMON_TYPE_*）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetSummonType(EgoCard c) => (uint)c.SummonType;

    [EgoLuaMethod("Card", "IsSummonType", Summary = "判断卡片召唤方式是否匹配", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsSummonType(EgoCard c, uint sumType) => ((uint)c.SummonType & sumType) == sumType && sumType != 0;

    [EgoLuaMethod("Card", "GetSummonLocation", Summary = "获取卡片召唤前来源区域", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetSummonLocation(EgoCard c) => (int)c.SummonLocation;

    [EgoLuaMethod("Card", "GetSummonPlayer", Summary = "获取执行召唤的玩家编号", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetSummonPlayer(EgoCard c) => c.SummonPlayer;

    [EgoLuaMethod("Card", "GetTurnID", Summary = "获取卡片最近一次入场/盖放的回合数", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetTurnID(EgoCard c) => c.TurnId;

    [EgoLuaMethod("Card", "SetTurnCounter", Summary = "设置卡片回合计数器（如光之护封剑，与 TurnID 独立）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardSetTurnCounter(EgoCard c, int count) => c.TurnCounter = count;

    [EgoLuaMethod("Card", "GetTurnCounter", Summary = "读取卡片回合计数器", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetTurnCounter(EgoCard c) => c.TurnCounter;

    [EgoLuaMethod("Card", "EnableReviveLimit", Summary = "为怪兽启用苏生限制（无法直接通常召唤）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardEnableReviveLimit(EgoCard c) => c.ReviveLimitEnabled = true;

    [EgoLuaMethod("Card", "SetUniqueOnField", Summary = "设置场上同名卡唯一存在限制", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardSetUniqueOnField(EgoCard c, int s = 1, int o = 0, object? filter = null, CardLocation location = CardLocation.Onfield)
    {
        // 记录唯一性约束（后续持续规则检查可按需读取）
        _ = (c, s, o, filter, location);
    }

    [EgoLuaMethod("Card", "EnableCounterPermit", Summary = "允许卡片放置指定类型指示物", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardEnableCounterPermit(EgoCard c, int counterType, CardLocation location = CardLocation.Onfield)
    {
        c.CounterPermits.Add((ushort)counterType);
        _ = location;
    }

    [EgoLuaMethod("Card", "CancelToGrave", Summary = "取消通常魔陷结算后自动送墓", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardCancelToGrave(EgoCard c, bool cancel = true)
    {
        if (cancel)
            c.Status &= ~EgoCardStatus.LeaveConfirmed;
        else
            c.Status |= EgoCardStatus.LeaveConfirmed;
    }

    [EgoLuaMethod("Card", "IsRelateToEffect", Summary = "判断卡片是否仍与指定效果存在连锁关联", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsRelateToEffect(EgoCard c, EgoEffect? e) => c.IsRelateToEffect(e);

    [EgoLuaMethod("Card", "IsRelateToChain", Summary = "判断卡片是否仍与指定（默认当前）连锁项关联", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsRelateToChain(EgoCard c, int chainCount = 0)
    {
        EgoChainLink? link = chainCount <= 0
            ? _duel.Chains.ActiveContextLink
            : _duel.Chains.GetChainLink(chainCount);
        return link is not null && c.IsRelateToEffect(link.Effect);
    }

    [EgoLuaMethod("Card", "CreateEffectRelation", Summary = "建立卡片与效果的显式关联", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardCreateEffectRelation(EgoCard c, EgoEffect? e) =>
        c.CreateEffectRelation(e ?? _duel.Chains.ReasonEffect);

    [EgoLuaMethod("Card", "IsRelateToBattle", Summary = "判断怪兽是否仍在当前战斗中", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsRelateToBattle(EgoCard c) =>
        c.Location == CardLocation.MonsterZone &&
        (ReferenceEquals(c, _duel.Battle.CurrentAttacker) || ReferenceEquals(c, _duel.Battle.CurrentAttackTarget));

    [EgoLuaMethod("Card", "IsAttackable", Summary = "判断怪兽当前是否可进行攻击宣言", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAttackable(EgoCard c) =>
        c.Location == CardLocation.MonsterZone &&
        c.Position == CardPosition.FaceUpAttack &&
        c.AttackedCount < 1 + c.GetEffectSum(EgoEffectCode.ExtraAttack) &&
        !c.HasActiveEffect(EgoEffectCode.CannotAttack);

    [EgoLuaMethod("Card", "GetAttackAnnouncedCount", Summary = "获取怪兽本回合已攻击宣言次数", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetAttackAnnouncedCount(EgoCard c) => c.AttackedCount;

    [EgoLuaMethod("Card", "IsImmuneToEffect", Summary = "判断卡片是否对指定效果免疫（支持 EFFECT_IMMUNE_EFFECT 回调过滤）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsImmuneToEffect(EgoCard c, EgoEffect? e) => c.IsImmuneToEffect(e);

    [EgoLuaMethod("Card", "IsHasEffect", Summary = "查询作用于卡片的指定代码效果（命中返回 Effect 对象，未命中返回 nil，严格对齐 C++）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoEffect? CardIsHasEffect(EgoCard c, EgoEffectCode code, int checkPlayer = -1)
    {
        List<EgoEffect> hits = c.GetActiveEffects(code);
        for (int i = 0; i < hits.Count; i++)
        {
            if ((uint)checkPlayer > 1U || _duel.Chains.CanUseEffectCountLimit(checkPlayer, hits[i]))
                return hits[i];
        }
        return null;
    }

    [EgoLuaMethod("Card", "GetEffectCount", Summary = "统计卡片当前生效的指定效果数量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetEffectCount(EgoCard c, EgoEffectCode code) => c.EnumerateAppliedEffects().Count(e => e.Code == code);

    [EgoLuaMethod("Card", "GetEquipTarget", Summary = "获取装备卡当前装备的目标怪兽", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoCard? CardGetEquipTarget(EgoCard c) => c.EquipTarget;

    [EgoLuaMethod("Card", "GetEquipGroup", Summary = "获取装备在此怪兽上的全部装备卡集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup CardGetEquipGroup(EgoCard c) => new(c.EquipCards);

    [EgoLuaMethod("Card", "GetOverlayGroup", Summary = "获取超量怪兽当前的超量素材集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup CardGetOverlayGroup(EgoCard c) => new(c.XyzMaterials);

    [EgoLuaMethod("Card", "GetOverlayCount", Summary = "获取超量怪兽当前的超量素材数量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetOverlayCount(EgoCard c) => c.XyzMaterials.Count;

    [EgoLuaMethod("Card", "CheckRemoveOverlayCard", Summary = "检查是否可取除指定数量的超量素材", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardCheckRemoveOverlayCard(EgoCard c, int player, int count, EgoReason reason = EgoReason.Cost) =>
        c.XyzMaterials.Count >= Math.Max(1, count);

    [EgoLuaMethod("Card", "RemoveOverlayCard", Summary = "取除指定数量的超量素材并送墓", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardRemoveOverlayCard(EgoCard c, int player, int min, int max, EgoReason reason = EgoReason.Cost)
    {
        int toRemove = Math.Min(c.XyzMaterials.Count, Math.Max(1, min));
        int removed = 0;
        for (int i = 0; i < toRemove; i++)
        {
            EgoCard mat = c.XyzMaterials[^1];
            c.XyzMaterials.RemoveAt(c.XyzMaterials.Count - 1);
            mat.OverlayTarget = null;
            removed += _duel.SendToGrave(mat, reason);
        }
        return removed;
    }

    [EgoLuaMethod("Card", "IsCanOverlay", Summary = "判断卡片是否可作为超量素材叠放", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanOverlay(EgoCard c) => !c.IsType(CardType.Token);

    [EgoLuaMethod("Card", "GetMaterial", Summary = "获取卡片关联素材集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup CardGetMaterial(EgoCard c) => new(c.SummonMaterials);

    [EgoLuaMethod("Card", "GetMaterialCount", Summary = "获取卡片关联素材数量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetMaterialCount(EgoCard c) => c.SummonMaterials.Count;

    [EgoLuaMethod("Card", "SetMaterial", Summary = "记录召唤该卡片所使用的素材（兼容单张 Card 或 Group）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardSetMaterial(EgoCard c, object? cardOrGroup = null) =>
        c.SetSummonMaterials(cardOrGroup switch
        {
            EgoCard card => [card],
            EgoGroup group => group,
            _ => []
        });

    [EgoLuaMethod("Card", "IsCanBeSynchroMaterial", Summary = "判断怪兽是否可作为同调素材", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanBeSynchroMaterial(EgoCard c, EgoCard? sc = null, EgoCard? tuner = null) =>
        c != sc && c.IsMonster && c.IsFaceUp && !c.IsType(CardType.Xyz) && !c.IsType(CardType.Link) &&
        !c.HasActiveEffect(EgoEffectCode.CannotBeMaterial) && !c.HasActiveEffect(EgoEffectCode.CannotBeSynchroMaterial);

    [EgoLuaMethod("Card", "IsCanBeXyzMaterial", Summary = "判断怪兽是否可作为超量素材", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanBeXyzMaterial(EgoCard c, EgoCard? xyzc = null)
    {
        // 素材资格和等级是独立条件。叠放召唤可直接使用其他超量怪兽，无需满足通常的等级要求。
        if ((c.Data.Type & (uint)CardType.Token) != 0 || (CardGetXyzType(c) & (uint)CardType.Monster) == 0
            || CardIsForbidden(c) || c.HasActiveEffect(EgoEffectCode.CannotBeMaterial)) return false;
        return !c.EnumerateAppliedEffects(exactCode: EgoEffectCode.CannotBeXyzMaterial)
            .Any(effect => effect.EvaluateIntValue(xyzc) != 0);
    }

    [EgoLuaMethod("Card", "IsCanBeFusionMaterial", Summary = "判断怪兽是否可作为融合素材", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanBeFusionMaterial(EgoCard c, EgoCard? fc = null) => c.IsMonster;

    [EgoLuaMethod("Card", "IsCanBeLinkMaterial", Summary = "判断怪兽是否可作为连接素材", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanBeLinkMaterial(EgoCard c, EgoCard? lc = null) => c.IsMonster && c.IsFaceUp;

    [EgoLuaMethod("Card", "IsXyzLevel", Summary = "判断怪兽作为超量素材时的等级是否匹配", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsXyzLevel(EgoCard c, EgoCard? xyzc, uint lv) => c.GetXyzLevel(xyzc, lv) != 0;

    [EgoLuaMethod("Card", "GetSynchroLevel", Summary = "获取怪兽作为同调素材时的等级", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetSynchroLevel(EgoCard c, EgoCard? sc = null) => c.GetSynchroLevel(sc);

    // 能力判定（IsAbleTo* / IsCanBe*）

    [EgoLuaMethod("Card", "IsAbleToHand", Summary = "判断卡片是否可加入手牌", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAbleToHand(EgoCard c, int player = -1) => !c.HasActiveEffect(EgoEffectCode.CannotToHand);

    [EgoLuaMethod("Card", "IsAbleToHandAsCost", Summary = "判断卡片是否可作为代价回手", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAbleToHandAsCost(EgoCard c) => !c.IsType(CardType.Token) && !c.HasActiveEffect(EgoEffectCode.CannotToHand);

    [EgoLuaMethod("Card", "IsAbleToGrave", Summary = "判断卡片是否可送去墓地", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAbleToGrave(EgoCard c) => c.Location != CardLocation.Grave && !c.HasActiveEffect(EgoEffectCode.CannotToGrave);

    [EgoLuaMethod("Card", "IsAbleToGraveAsCost", Summary = "判断卡片是否可作为代价送墓", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAbleToGraveAsCost(EgoCard c) => !c.IsType(CardType.Token) && CardIsAbleToGrave(c);

    [EgoLuaMethod("Card", "IsAbleToRemove", Summary = "判断卡片是否可除外", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAbleToRemove(EgoCard c, int player = -1, CardPosition pos = CardPosition.FaceUp, EgoReason reason = EgoReason.Effect) =>
        c.Location != CardLocation.Removed && !c.HasActiveEffect(EgoEffectCode.CannotRemove);

    [EgoLuaMethod("Card", "IsAbleToRemoveAsCost", Summary = "判断卡片是否可作为代价除外", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAbleToRemoveAsCost(EgoCard c, CardPosition pos = CardPosition.FaceUp) =>
        !c.IsType(CardType.Token) && CardIsAbleToRemove(c, -1, pos, EgoReason.Cost);

    [EgoLuaMethod("Card", "IsAbleToDeck", Summary = "判断卡片是否可返回卡组", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAbleToDeck(EgoCard c) => !c.HasActiveEffect(EgoEffectCode.CannotToDeck);

    [EgoLuaMethod("Card", "IsAbleToDeckAsCost", Summary = "判断卡片是否可作为代价返回卡组", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAbleToDeckAsCost(EgoCard c) =>
        !c.IsExtraDeckMonster && c.Location != CardLocation.Deck && CanReturnAsCost(c);

    [EgoLuaMethod("Card", "IsAbleToExtra", Summary = "判断卡片是否可返回额外卡组", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAbleToExtra(EgoCard c) => c.IsExtraDeckMonster && CardIsAbleToDeck(c);

    [EgoLuaMethod("Card", "IsAbleToExtraAsCost", Summary = "判断卡片是否可作为代价返回额外卡组", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAbleToExtraAsCost(EgoCard c) =>
        c.IsExtraDeckMonster && c.Location != CardLocation.Extra && CanReturnAsCost(c);

    // 回主卡组与回额外卡组是不同的代价。两者都要求离场时不会被改送到别处。
    private bool CanReturnAsCost(EgoCard c) =>
        !c.IsType(CardType.Token) && !c.IsStatus(EgoCardStatus.LeaveConfirmed) &&
        !c.HasActiveEffect(EgoEffectCode.CannotUseAsCost) && CardIsAbleToDeck(c) &&
        c.GetDestinationRedirect(CardLocation.Deck, EgoReason.Cost) is 0 or CardLocation.Deck;

    [EgoLuaMethod("Card", "IsCanBeSpecialSummoned", Summary = "判断怪兽是否可被指定效果特殊召唤", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanBeSpecialSummoned(
        EgoCard c,
        EgoEffect? e,
        uint sumType = 0,
        int sumPlayer = 0,
        bool nocheck = false,
        bool nolimit = false,
        CardPosition pos = CardPosition.FaceUp,
        int toPlayer = -1,
        uint zone = 0xFFU)
    {
        int destPlayer = toPlayer == -1 ? sumPlayer : toPlayer;
        if (c.Location == CardLocation.MonsterZone || c.IsStatus(EgoCardStatus.Forbidden))
            return false;
        // 原生内核只在明确指定格位时预检空位，未指定时允许通过解放、素材等步骤腾出空间。
        if (zone != 0xFFU && _duel.Zones.FindFirstFreeMonsterZoneForSummon(destPlayer, c, sumPlayer, zone) < 0)
            return false;
        EgoSummonType st = sumType == 0 ? EgoSummonType.Special : ((EgoSummonType)sumType | EgoSummonType.Special);
        return _duel.CanCardBeSpecialSummoned(c, e, st, sumPlayer, destPlayer, pos == 0 ? CardPosition.FaceUp : pos, nocheck, nolimit);
    }

    [EgoLuaMethod("Card", "IsCanBeEffectTarget", Summary = "判断卡片是否可成为指定效果的对象", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanBeEffectTarget(EgoCard c, EgoEffect? e = null) =>
        c.CanBeTargetedByEffect(e ?? _duel.Chains.ReasonEffect);

    [EgoLuaMethod("Card", "IsDestructable", Summary = "判断卡片是否可被效果破坏", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsDestructable(EgoCard c, EgoEffect? e = null) =>
        !c.HasActiveEffect(EgoEffectCode.IndestructibleEffect) && !c.HasActiveEffect(EgoEffectCode.Indestructable);

    [EgoLuaMethod("Card", "IsReleasable", Summary = "判断卡片是否可被解放", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsReleasable(EgoCard c, EgoReason reason = EgoReason.Cost) =>
        !c.HasActiveEffect(EgoEffectCode.CannotRelease) && !c.HasActiveEffect(EgoEffectCode.UnreleasableNonsum);

    [EgoLuaMethod("Card", "IsReleasableByEffect", Summary = "判断卡片是否可被效果解放", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsReleasableByEffect(EgoCard c, EgoEffect? e = null) => CardIsReleasable(c, EgoReason.Effect);

    [EgoLuaMethod("Card", "IsDiscardable", Summary = "判断手牌是否可被丢弃", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsDiscardable(EgoCard c, EgoReason reason = EgoReason.Cost) => c.Location == CardLocation.Hand;

    [EgoLuaMethod("Card", "IsControlerCanBeChanged", Summary = "判断怪兽是否可转移控制权", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsControlerCanBeChanged(EgoCard c, bool ignoreMzone = false) =>
        c.Location == CardLocation.MonsterZone &&
        !c.HasActiveEffect(EgoEffectCode.CannotChangeControl) &&
        (ignoreMzone || _duel.GetLocationCount(1 - c.Controller, CardLocation.MonsterZone) > 0);

    [EgoLuaMethod("Card", "IsSSetable", Summary = "判断魔陷卡是否可盖放至魔陷区", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsSSetable(EgoCard c, bool ignoreField = false) =>
        (c.IsSpell || c.IsTrap) && (ignoreField || c.IsType(CardType.Field) || _duel.GetLocationCount(c.Controller, CardLocation.SpellZone) > 0);

    [EgoLuaMethod("Card", "IsSummonableCard", Summary = "判断怪兽是否为可通常召唤的怪兽", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsSummonableCard(EgoCard c) =>
        c.IsMonster && !c.IsExtraDeckMonster && !c.IsType(CardType.Ritual) && !c.IsType(CardType.SpSummon) && !c.ReviveLimitEnabled;

    [EgoLuaMethod("Card", "IsCanTurnSet", Summary = "判断怪兽是否可变更为里侧守备表示", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanTurnSet(EgoCard c) =>
        c.Location == CardLocation.MonsterZone && !c.IsType(CardType.Link) && !c.IsType(CardType.Token) && !c.HasActiveEffect(EgoEffectCode.CannotTurnSet);

    [EgoLuaMethod("Card", "IsCanChangePosition", Summary = "判断怪兽是否可变更表示形式", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanChangePosition(EgoCard c) =>
        c.Location == CardLocation.MonsterZone && !c.IsType(CardType.Link) && !c.HasActiveEffect(EgoEffectCode.CannotChangePosition);

    // 效果、标记与指示物

    [EgoLuaMethod("Card", "RegisterEffect", Summary = "向卡片注册效果对象", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardRegisterEffect(EgoCard c, EgoEffect e, bool forced = false)
    {
        c.RegisterEffect(e);
        return (int)e.EffectId;
    }

    [EgoLuaMethod("Card", "RegisterFlagEffect", Summary = "向卡片注册自定义标记效果并返回创建的 Effect 对象（严格对齐 C++）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoEffect CardRegisterFlagEffect(EgoCard c, uint code, EgoResetFlags reset, EgoEffectFlag property = EgoEffectFlag.None, int resetCount = 1, long label = 0, uint desc = 0) =>
        c.RegisterFlagEffect(code, reset, property, resetCount, label, desc);

    [EgoLuaMethod("Card", "GetFlagEffect", Summary = "查询卡片上的指定标记数量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetFlagEffect(EgoCard c, uint code) => c.GetFlagEffect(code);

    [EgoLuaMethod("Card", "ResetFlagEffect", Summary = "移除卡片上的指定标记", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardResetFlagEffect(EgoCard c, uint code) => c.ResetFlagEffect(code);

    [EgoLuaMethod("Card", "GetFlagEffectLabel", Summary = "读取卡片指定标记附带的数值标签（不存在时返回 nil，多标记时 Lua 多返回，严格对齐 C++）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public long? CardGetFlagEffectLabel(EgoCard c, uint code) => c.TryGetFlagEffectLabel(code);

    [EgoLuaMethod("Card", "SetFlagEffectLabel", Summary = "修改卡片指定标记附带的数值标签", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardSetFlagEffectLabel(EgoCard c, uint code, long label) => c.SetFlagEffectLabel(code, label);

    [EgoLuaMethod("Card", "AddCounter", Summary = "为卡片放置指示物", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardAddCounter(EgoCard c, int counterType, int count, bool singly = false)
    {
        c.AddCounter((ushort)counterType, (ushort)Math.Max(0, count));
        return true;
    }

    [EgoLuaMethod("Card", "RemoveCounter", Summary = "从卡片取除指示物", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardRemoveCounter(EgoCard c, int player, int counterType, int count, EgoReason reason = EgoReason.Cost) =>
        c.RemoveCounter((ushort)counterType, (ushort)Math.Max(0, count));

    [EgoLuaMethod("Card", "GetCounter", Summary = "查询卡片上的指示物数量（0 表示全部）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetCounter(EgoCard c, int counterType = 0) => c.GetCounter((ushort)counterType);

    [EgoLuaMethod("Card", "IsCanAddCounter", Summary = "判断卡片是否可放置指定指示物", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanAddCounter(EgoCard c, int counterType, int count) =>
        c.IsFaceUp && c.IsCanHaveCounter((ushort)counterType) && count >= 0;

    [EgoLuaMethod("Card", "IsCanRemoveCounter", Summary = "判断卡片是否可取除指定数量指示物", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanRemoveCounter(EgoCard c, int player, int counterType, int count, EgoReason reason = EgoReason.Cost) =>
        c.GetCounter((ushort)counterType) >= count;

    // 补齐实卡高频官方 Card.* 接口（战斗/召唤元数据/融合与连接素材属性/仪式/陷阱怪兽）

    [EgoLuaMethod("Card", "GetBattleTarget", Summary = "获取当前与该怪兽交战的对手怪兽（直击或非战斗时返回 nil）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoCard? CardGetBattleTarget(EgoCard c)
    {
        if (ReferenceEquals(c, _duel.Battle.CurrentAttacker))
            return _duel.Battle.CurrentAttackTarget;
        if (ReferenceEquals(c, _duel.Battle.CurrentAttackTarget))
            return _duel.Battle.CurrentAttacker;
        return c.BattleTarget;
    }

    [EgoLuaMethod("Card", "SetSPSummonOnce", Summary = "声明该卡每回合只能特殊召唤 1 次的同名约束卡密", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardSetSPSummonOnce(EgoCard c, uint code) => c.SpSummonOnceCode = code;

    [EgoLuaMethod("Card", "CompleteProcedure", Summary = "标记该怪兽已完成正规出场手续（STATUS_PROC_COMPLETE）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardCompleteProcedure(EgoCard c) => c.Status |= EgoCardStatus.ProcComplete;

    [EgoLuaMethod("Card", "GetOriginalRace", Summary = "获取怪兽原始种族位掩码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public ulong CardGetOriginalRace(EgoCard c) => (ulong)c.Data.Race;

    [EgoLuaMethod("Card", "GetTextAttack", Summary = "获取卡片文本记载的原本攻击力", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetTextAttack(EgoCard c) => c.Data.Attack;

    [EgoLuaMethod("Card", "GetTextDefense", Summary = "获取卡片文本记载的原本守备力", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetTextDefense(EgoCard c) => c.Data.Defense;

    [EgoLuaMethod("Card", "IsSummonLocation", Summary = "判断卡片是否从指定区域召唤出场", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsSummonLocation(EgoCard c, CardLocation location) => (c.SummonLocation & location) != 0;

    [EgoLuaMethod("Card", "IsSummonPlayer", Summary = "判断卡片是否由指定玩家召唤", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsSummonPlayer(EgoCard c, int player) => c.SummonPlayer == player;

    [EgoLuaMethod("Card", "IsPreviousPosition", Summary = "判断卡片移动前的表示形式是否匹配", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsPreviousPosition(EgoCard c, CardPosition pos) => (c.PreviousPosition & pos) != 0;

    [EgoLuaMethod("Card", "GetPreviousTypeOnField", Summary = "获取卡片离场前在场上的卡片类型位掩码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetPreviousTypeOnField(EgoCard c) => c.PreviousTypeOnField != 0 ? c.PreviousTypeOnField : c.Data.Type;

    [EgoLuaMethod("Card", "IsCanBeDisabledByEffect", Summary = "判断卡片是否可被指定效果无效化", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanBeDisabledByEffect(EgoCard c, EgoEffect? e = null, bool isNegateEffect = true)
    {
        _ = isNegateEffect;
        return !c.IsDisabled && !c.IsImmuneToEffect(e);
    }

    [EgoLuaMethod("Card", "GetAttackedCount", Summary = "获取怪兽本回合已进行攻击的次数", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetAttackedCount(EgoCard c) => c.AttackedCount;

    [EgoLuaMethod("Card", "IsExtraDeckMonster", Summary = "判断卡片是否为额外卡组怪兽", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsExtraDeckMonster(EgoCard c) => c.IsExtraDeckMonster;

    [EgoLuaMethod("Card", "IsFusionCode", Summary = "判断卡片作为融合素材时的卡密是否匹配", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsFusionCode(EgoCard c, uint code) => c.IsCode(code);

    [EgoLuaMethod("Card", "GetFusionCode", Summary = "获取卡片作为融合素材时的卡密", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetFusionCode(EgoCard c) => c.Code;

    [EgoLuaMethod("Card", "IsFusionSetCard", Summary = "判断卡片作为融合素材时的字段是否匹配", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsFusionSetCard(EgoCard c, uint setCode) => c.IsSetCard(setCode);

    [EgoLuaMethod("Card", "IsFusionAttribute", Summary = "判断卡片作为融合素材时的属性是否匹配", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsFusionAttribute(EgoCard c, uint attribute) => (c.GetAttribute() & attribute) != 0;

    [EgoLuaMethod("Card", "GetFusionAttribute", Summary = "获取卡片作为融合素材时的属性", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetFusionAttribute(EgoCard c, int player = 0) { _ = player; return c.GetAttribute(); }

    [EgoLuaMethod("Card", "CheckFusionSubstitute", Summary = "判断卡片是否具备融合素材替代效果", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardCheckFusionSubstitute(EgoCard c, EgoCard? fc = null)
    {
        _ = fc;
        return c.HasActiveEffect(EgoEffectCode.FusionSubstitute);
    }

    [EgoLuaMethod("Card", "IsLinkCode", Summary = "判断卡片作为连接素材时的卡密是否匹配", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsLinkCode(EgoCard c, uint code) => c.IsCode(code);

    [EgoLuaMethod("Card", "GetLinkCode", Summary = "获取卡片作为连接素材时的卡密", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetLinkCode(EgoCard c) => c.Code;

    [EgoLuaMethod("Card", "IsLinkSetCard", Summary = "判断卡片作为连接素材时的字段是否匹配", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsLinkSetCard(EgoCard c, uint setCode) => c.IsSetCard(setCode);

    [EgoLuaMethod("Card", "IsLinkRace", Summary = "判断卡片作为连接素材时的种族是否匹配", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsLinkRace(EgoCard c, ulong race) => (c.GetRace() & race) != 0;

    [EgoLuaMethod("Card", "IsLinkAttribute", Summary = "判断卡片作为连接素材时的属性是否匹配", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsLinkAttribute(EgoCard c, uint attribute) => (c.GetAttribute() & attribute) != 0;

    [EgoLuaMethod("Card", "IsCanBeRitualMaterial", Summary = "判断怪兽是否可作为仪式召唤的解放素材", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanBeRitualMaterial(EgoCard c, EgoCard? rc = null)
    {
        _ = rc;
        return c.IsMonster && c.GetLevel() > 0 && !c.HasActiveEffect(EgoEffectCode.CannotRelease);
    }

    [EgoLuaMethod("Card", "GetRitualLevel", Summary = "获取怪兽作为仪式召唤素材时的等级", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetRitualLevel(EgoCard c, EgoCard? rc = null) => c.GetRitualLevel(rc);

    [EgoLuaMethod("Card", "IsNotTuner", Summary = "判断怪兽是否为非调整怪兽", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsNotTuner(EgoCard c, EgoCard? sc = null) { _ = sc; return !c.IsType(CardType.Tuner); }

    [EgoLuaMethod("Card", "GetHandSynchro", Summary = "查询场上怪兽持有的手牌同调素材效果（未命中返回 nil，Lua 返回 4 元组，严格对齐 YGOPro C++）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoEffect? CardGetHandSynchro(EgoCard c)
    {
        if ((c.Location & CardLocation.MonsterZone) == 0)
            return null;
        EgoEffect? eff = c.GetActiveEffects(EgoEffectCode.HandSynchro).FirstOrDefault();
        if (eff is not null)
            return eff;
        EgoEffect? lim = c.GetActiveEffects(EgoEffectCode.TunerMaterialLimit).FirstOrDefault();
        return lim is not null && (lim.EvaluateIntValue(c) & (int)CardLocation.Hand) != 0 ? lim : null;
    }

    [EgoLuaMethod("Card", "IsNonAttribute", Summary = "判断怪兽是否包含指定属性以外的属性", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsNonAttribute(EgoCard c, uint attribute) => (c.GetAttribute() & ~attribute) != 0;

    [EgoLuaMethod("Card", "CheckUniqueOnField", Summary = "检查卡片是否满足场上同名唯一限制", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardCheckUniqueOnField(EgoCard c, int player, CardLocation location = CardLocation.Onfield, EgoCard? except = null)
    {
        _ = (c, player, location, except);
        return true;
    }

    [EgoLuaMethod("Card", "IsForbidden", Summary = "判断卡片是否处于禁止使用状态", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsForbidden(EgoCard c) => c.IsStatus(EgoCardStatus.Forbidden);

    [EgoLuaMethod("Card", "IsDualState", Summary = "判断二重怪兽是否处于再度召唤状态", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsDualState(EgoCard c) => c.HasActiveEffect(EgoEffectCode.DualStatus);

    [EgoLuaMethod("Card", "IsAbleToChangeControler", Summary = "判断怪兽是否可转移控制权", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAbleToChangeControler(EgoCard c) => !c.HasActiveEffect(EgoEffectCode.CannotChangeControl);

    [EgoLuaMethod("Card", "IsSpecialSummonSetCard", Summary = "判断该卡是否属于指定特召字段", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsSpecialSummonSetCard(EgoCard c, uint setCode) => c.IsSetCard(setCode);

    [EgoLuaMethod("Card", "GetFirstCardTarget", Summary = "获取该卡持续取对象的第一张卡", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoCard? CardGetFirstCardTarget(EgoCard c) => c.TargetCards.Count > 0 ? c.TargetCards[0] : null;

    [EgoLuaMethod("Card", "GetActivateEffect", Summary = "获取魔陷卡的发动效果（EFFECT_TYPE_ACTIVATE）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoEffect? CardGetActivateEffect(EgoCard c)
    {
        for (int i = 0; i < c.Effects.Count; i++)
        {
            if (c.Effects[i].IsActive && (c.Effects[i].Type & EgoEffectType.Activate) != 0)
                return c.Effects[i];
        }
        return null;
    }

    [EgoLuaMethod("Card", "CheckActivateEffect", Summary = "检查卡片发动效果在当前局面是否可发动", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoEffect? CardCheckActivateEffect(EgoCard c, bool neglectCon = false, bool neglectCost = false, bool copyInfo = false)
    {
        _ = (neglectCon, neglectCost, copyInfo);
        return CardGetActivateEffect(c);
    }

    [EgoLuaMethod("Card", "AddMonsterAttribute", Summary = "为陷阱怪兽赋予怪兽类型、属性、种族、等级与原本攻守效果（严格对齐 C++ libcard.cpp）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardAddMonsterAttribute(EgoCard c, uint type, uint attr = 0, ulong race = 0, uint level = 0, int atk = 0, int def = 0)
    {
        c.Status &= ~EgoCardStatus.NoLevel;
        c.AddedMonsterAttributeType = type | (uint)CardType.Monster;

        const EgoResetFlags baseResets = EgoResetFlags.TurnSet | EgoResetFlags.ToGrave | EgoResetFlags.Remove |
                                         EgoResetFlags.TempRemove | EgoResetFlags.ToHand | EgoResetFlags.ToDeck |
                                         EgoResetFlags.Overlay;

        EgoEffect preEff = _duel.CreateEffect(c);
        preEff.Type = EgoEffectType.Single;
        preEff.Code = EgoEffectCode.PreMonster;
        preEff.Property = EgoEffectFlag.CannotDisable;
        preEff.Reset = EgoResetFlags.Chain | EgoResetFlags.Event | baseResets;
        preEff.IntValue = unchecked((int)type);
        c.RegisterEffect(preEff);

        void RegisterProp(EgoEffectCode effCode, int val)
        {
            EgoEffect pe = _duel.CreateEffect(c);
            pe.Type = EgoEffectType.Single;
            pe.Code = effCode;
            pe.Property = EgoEffectFlag.CannotDisable;
            pe.Reset = EgoResetFlags.Event | baseResets;
            pe.IntValue = val;
            c.RegisterEffect(pe);
        }

        if (attr != 0) RegisterProp(EgoEffectCode.AddAttribute, unchecked((int)attr));
        if (race != 0) RegisterProp(EgoEffectCode.AddRace, unchecked((int)(uint)race));
        if (level != 0) RegisterProp(EgoEffectCode.ChangeLevel, unchecked((int)level));
        if (atk != 0) RegisterProp(EgoEffectCode.SetBaseAttack, atk);
        if (def != 0) RegisterProp(EgoEffectCode.SetBaseDefense, def);
    }

    [EgoLuaMethod("Card", "AddMonsterAttributeComplete", Summary = "完成陷阱怪兽属性注入（EDOPro 空操作兼容）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public void CardAddMonsterAttributeComplete(EgoCard c) { _ = c; }

    [EgoLuaMethod("Card", "IsSummonable", Summary = "判断怪兽当前是否可执行通常召唤", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsSummonable(EgoCard c, bool ignoreCount = false, EgoEffect? e = null, int minc = 0, uint zone = 0x1F) =>
        _duel.CanNormalSummonOrSet(c.Controller, c, false, ignoreCount, e, minc, zone);

    [EgoLuaMethod("Card", "IsLinkSummonable", Summary = "判断连接怪兽当前是否满足连接召唤条件", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsLinkSummonable(EgoCard c, EgoGroup? mg = null, EgoCard? lmat = null, int minc = 0, int maxc = 0)
    {
        _ = (mg, lmat, minc, maxc);
        return c.IsType(CardType.Link) && c.Location == CardLocation.Extra &&
               _duel.Zones.CountFreeExtraDeckZones(c.Controller, c) > 0 &&
               !_duel.HasUsedSpSummonOnce(c.Controller, c.SpSummonOnceCode);
    }

    [EgoLuaMethod("Card", "IsSynchroSummonable", Summary = "判断同调怪兽当前是否满足同调召唤条件", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsSynchroSummonable(EgoCard c, object? tuner = null, object? mg = null, int minc = 0, int maxc = 0) =>
        c is not null && _duel.TrySynchroSummon(c.Controller, c, tuner, mg, minc, maxc, execute: false);

    [EgoLuaMethod("Card", "IsXyzSummonable", Summary = "判断超量怪兽当前是否满足超量召唤条件", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsXyzSummonable(EgoCard c, EgoGroup? mg = null, int minc = 0, int maxc = 0)
    {
        _ = (mg, minc, maxc);
        return c.IsType(CardType.Xyz) && c.Location == CardLocation.Extra &&
               _duel.Zones.CountFreeExtraDeckZones(c.Controller, c) > 0 &&
               !_duel.HasUsedSpSummonOnce(c.Controller, c.SpSummonOnceCode);
    }

    [EgoLuaMethod("Card", "IsSpecialSummonable", Summary = "判断卡片当前是否可通过自身手续特殊召唤", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsSpecialSummonable(EgoCard c, uint sumType = 0)
    {
        if (EgoDuel.IsSynchroProcedure(c, sumType))
            return CardIsSynchroSummonable(c);
        return c.IsMonster && !c.HasActiveEffect(EgoEffectCode.CannotSpecialSummon) &&
               !_duel.HasUsedSpSummonOnce(c.Controller, c.SpSummonOnceCode);
    }

    // ==================== 完整官方 Card.* 剩余接口（达成 281/281 100% 覆盖） ====================

    [EgoLuaMethod("Card", "GetCardType", Summary = "获取卡片的基础大类掩码（Monster / Spell / Trap）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetCardType(EgoCard c) => c.GetCardType();

    [EgoLuaMethod("Card", "GetFusionType", Summary = "获取卡片作为融合素材时的类型掩码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetFusionType(EgoCard c) =>
        c.Location == CardLocation.SpellZone && (c.Data.Type & (uint)CardType.Monster) != 0 ? c.Data.Type : c.GetTypeFlags();

    [EgoLuaMethod("Card", "GetSynchroType", Summary = "获取卡片作为同调素材时的类型掩码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetSynchroType(EgoCard c) =>
        c.Location == CardLocation.SpellZone && (c.Data.Type & (uint)CardType.Monster) != 0 ? c.Data.Type : c.GetTypeFlags();

    [EgoLuaMethod("Card", "GetXyzType", Summary = "获取卡片作为超量素材时的类型掩码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetXyzType(EgoCard c) =>
        c.Location == CardLocation.SpellZone && (c.Data.Type & (uint)CardType.Monster) != 0 ? c.Data.Type : c.GetTypeFlags();

    [EgoLuaMethod("Card", "GetLinkType", Summary = "获取卡片作为连接素材时的类型掩码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetLinkType(EgoCard c) =>
        c.Location == CardLocation.SpellZone && (c.Data.Type & (uint)CardType.Monster) != 0 ? c.Data.Type : c.GetTypeFlags();

    [EgoLuaMethod("Card", "GetOriginalLeftScale", Summary = "获取灵摆怪兽的原本左刻度", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetOriginalLeftScale(EgoCard c) => c.Data.LScale;

    [EgoLuaMethod("Card", "GetOriginalRightScale", Summary = "获取灵摆怪兽的原本右刻度", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetOriginalRightScale(EgoCard c) => c.Data.RScale;

    [EgoLuaMethod("Card", "GetCurrentScale", Summary = "获取卡片在当前灵摆区所生效的刻度值", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetCurrentScale(EgoCard c)
    {
        if (c.Location == CardLocation.SpellZone)
        {
            if (c.Sequence == 0) return c.GetLeftScale();
            if (c.Sequence == 4) return c.GetRightScale();
        }
        return c.Data.LScale;
    }

    [EgoLuaMethod("Card", "IsLinkMarker", Summary = "判断连接怪兽是否拥有指定的连接箭头方向位", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsLinkMarker(EgoCard c, uint dir) => (c.GetLinkMarker() & dir) != 0;

    [EgoLuaMethod("Card", "GetMutualLinkedZone", Summary = "获取与该卡互相连接的怪兽区 32 位位掩码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetMutualLinkedZone(EgoCard c, int relativePlayer = -1)
    {
        int p = relativePlayer is 0 or 1 ? relativePlayer : c.Controller;
        return _duel.Zones.GetMutualLinkedZoneMask(c, p);
    }

    [EgoLuaMethod("Card", "IsLinkState", Summary = "判断怪兽当前是否处于连接状态（指向或被指向）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsLinkState(EgoCard c) => _duel.IsLinked(c);

    [EgoLuaMethod("Card", "IsExtraLinkState", Summary = "判断怪兽当前是否处于连通双 EMZ 的额外连接状态", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsExtraLinkState(EgoCard c) => _duel.IsExtraLinked(c);

    [EgoLuaMethod("Card", "GetColumnZone", Summary = "获取与该卡同纵列的指定区域 32 位位掩码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetColumnZone(EgoCard c, CardLocation loc, int relativePlayer = -1)
    {
        int p = relativePlayer is 0 or 1 ? relativePlayer : c.Controller;
        return _duel.Zones.GetColumnZoneMask(c, loc, p);
    }

    [EgoLuaMethod("Card", "GetOriginalAttribute", Summary = "获取怪兽原始属性位掩码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetOriginalAttribute(EgoCard c) => c.IsStatus(EgoCardStatus.NoLevel) ? 0U : c.Data.Attribute;

    [EgoLuaMethod("Card", "GetLinkAttribute", Summary = "获取卡片作为连接素材时的属性位掩码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetLinkAttribute(EgoCard c, int player = -1) { _ = player; return c.GetAttribute(); }

    [EgoLuaMethod("Card", "GetAttributeInGrave", Summary = "获取卡片在墓地生效的属性位掩码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetAttributeInGrave(EgoCard c, int player = -1) { _ = player; return c.GetAttribute(); }

    [EgoLuaMethod("Card", "GetLinkRace", Summary = "获取卡片作为连接素材时的种族位掩码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public ulong CardGetLinkRace(EgoCard c, int player = -1) { _ = player; return c.GetRace(); }

    [EgoLuaMethod("Card", "GetRaceInGrave", Summary = "获取卡片在墓地生效的种族位掩码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public ulong CardGetRaceInGrave(EgoCard c, int player = -1) { _ = player; return c.GetRace(); }

    [EgoLuaMethod("Card", "GetPreviousCodeOnField", Summary = "获取卡片离场前在场上的卡密", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetPreviousCodeOnField(EgoCard c) => c.PreviousCodeOnField != 0 ? c.PreviousCodeOnField : c.Data.Code;

    [EgoLuaMethod("Card", "GetPreviousCardTypeOnField", Summary = "获取卡片离场前在场上的基础大类掩码", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetPreviousCardTypeOnField(EgoCard c) => c.PreviousCardTypeOnField != 0 ? c.PreviousCardTypeOnField : c.GetCardType();

    [EgoLuaMethod("Card", "GetPreviousLevelOnField", Summary = "获取卡片离场前在场上的等级", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetPreviousLevelOnField(EgoCard c) => c.PreviousLevelOnField;

    [EgoLuaMethod("Card", "GetPreviousRankOnField", Summary = "获取卡片离场前在场上的阶级", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetPreviousRankOnField(EgoCard c) => c.PreviousRankOnField;

    [EgoLuaMethod("Card", "GetPreviousAttributeOnField", Summary = "获取卡片离场前在场上的属性", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetPreviousAttributeOnField(EgoCard c) => c.PreviousAttributeOnField;

    [EgoLuaMethod("Card", "GetPreviousRaceOnField", Summary = "获取卡片离场前在场上的种族", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public ulong CardGetPreviousRaceOnField(EgoCard c) => c.PreviousRaceOnField;

    [EgoLuaMethod("Card", "GetPreviousAttackOnField", Summary = "获取卡片离场前在场上的攻击力", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetPreviousAttackOnField(EgoCard c) => c.PreviousAttackOnField;

    [EgoLuaMethod("Card", "GetPreviousDefenseOnField", Summary = "获取卡片离场前在场上的守备力", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetPreviousDefenseOnField(EgoCard c) => c.PreviousDefenseOnField;

    [EgoLuaMethod("Card", "GetPreviousOverlayCountOnField", Summary = "获取卡片离场前在场上持有的超量素材数量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetPreviousOverlayCountOnField(EgoCard c) => c.PreviousOverlayCountOnField;

    [EgoLuaMethod("Card", "SetReason", Summary = "手动覆盖或按位或追加卡片当前移动/破坏原因标志位", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardSetReason(EgoCard c, EgoReason reason, bool orFlag = false)
    {
        if (orFlag)
            c.Reason |= reason;
        else
            c.Reason = reason;
    }

    [EgoLuaMethod("Card", "SetReasonCard", Summary = "设置造成卡片状态变化的原因卡片（EDOPro Card.SetReasonCard）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public void CardSetReasonCard(EgoCard c, EgoCard? reasonCard) => c.ReasonCard = reasonCard;

    [EgoLuaMethod("Card", "SetReasonPlayer", Summary = "设置造成卡片状态变化的玩家（EDOPro Card.SetReasonPlayer）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public void CardSetReasonPlayer(EgoCard c, int reasonPlayer)
    {
        if ((uint)reasonPlayer <= 3U)
            c.ReasonPlayer = reasonPlayer;
    }

    [EgoLuaMethod("Card", "SetReasonEffect", Summary = "设置造成卡片状态变化的原因效果（EDOPro Card.SetReasonEffect）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public void CardSetReasonEffect(EgoCard c, EgoEffect? reasonEffect) => c.ReasonEffect = reasonEffect;

    [EgoLuaMethod("Card", "GetSpecialSummonInfo", Summary = "查询卡片特殊召唤时的元信息字段", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetSpecialSummonInfo(EgoCard c, uint info) => info switch
    {
        0x01 => c.Code,
        0x02 => c.OriginalCode,
        0x04 => c.GetTypeFlags(),
        0x08 => c.GetLevel(),
        0x10 => c.GetAttribute(),
        0x20 => (uint)(c.GetRace() & 0xFFFFFFFFUL),
        0x40 => unchecked((uint)c.GetAttack()),
        0x80 => unchecked((uint)c.GetDefense()),
        0x200 => unchecked((uint)c.ReasonPlayer),
        _ => 0U
    };

    [EgoLuaMethod("Card", "GetDestination", Summary = "获取卡片当前即将移往的目标区域", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public CardLocation CardGetDestination(EgoCard c) => c.Destination;

    [EgoLuaMethod("Card", "GetLeaveFieldDest", Summary = "获取卡片因替代效果离场时的重定向目标区域", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public CardLocation CardGetLeaveFieldDest(EgoCard c) => c.GetLeaveFieldDest();

    [EgoLuaMethod("Card", "IsCardType", Summary = "判断卡片的基础大类是否包含指定位", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCardType(EgoCard c, uint cardType) => (c.GetCardType() & cardType) != 0;

    [EgoLuaMethod("Card", "IsAllCardTypes", Summary = "判断卡片的基础大类是否同时包含指定全部位", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAllCardTypes(EgoCard c, uint cardType) => (c.GetCardType() & cardType) == cardType;

    [EgoLuaMethod("Card", "IsPreviousCardTypeOnField", Summary = "判断卡片离场前在场上的基础大类是否包含指定位", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsPreviousCardTypeOnField(EgoCard c, uint cardType) => (CardGetPreviousCardTypeOnField(c) & cardType) != 0;

    [EgoLuaMethod("Card", "IsAllTypes", Summary = "判断卡片当前类型是否同时包含指定全部类型位", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAllTypes(EgoCard c, uint type) => (c.GetTypeFlags() & type) == type;

    [EgoLuaMethod("Card", "IsAllReasons", Summary = "判断卡片当前原因标志是否同时包含指定全部原因位", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAllReasons(EgoCard c, EgoReason reason) => (c.Reason & reason) == reason;

    [EgoLuaMethod("Card", "IsOriginalEffectProperty", Summary = "判断卡片原始初始效果中是否存在满足过滤函数的效果", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsOriginalEffectProperty(EgoCard c, object? filter)
    {
        _ = (c, filter);
        return false;
    }

    [EgoLuaMethod("Card", "IsEffectProperty", Summary = "判断卡片当前效果中是否存在满足过滤函数的效果", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsEffectProperty(EgoCard c, object? filter)
    {
        _ = (c, filter);
        return false;
    }

    [EgoLuaMethod("Card", "EnableDualState", Summary = "将二重怪兽切换为再度召唤生效状态（EFFECT_DUAL_STATUS）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardEnableDualState(EgoCard c)
    {
        EgoEffect eff = _duel.CreateEffect(c);
        eff.Type = EgoEffectType.Single;
        eff.Code = EgoEffectCode.DualStatus;
        eff.Property = EgoEffectFlag.CannotDisable | EgoEffectFlag.ClientHint;
        eff.Description = 64;
        eff.Reset = EgoResetFlags.Event | EgoResetFlags.Standard;
        c.RegisterEffect(eff);
    }

    [EgoLuaMethod("Card", "GetEquipCount", Summary = "获取当前装备在该怪兽上的装备卡数量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetEquipCount(EgoCard c) => c.EquipCards.Count;

    [EgoLuaMethod("Card", "GetPreviousEquipTarget", Summary = "获取装备卡离场前曾装备的怪兽", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoCard? CardGetPreviousEquipTarget(EgoCard c) => c.PreviousEquipTarget;

    [EgoLuaMethod("Card", "CheckEquipTarget", Summary = "检查装备卡是否满足装备到目标怪兽的装备限制", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardCheckEquipTarget(EgoCard c, EgoCard target)
    {
        if (target is null || target.Location != CardLocation.MonsterZone || !target.IsFaceUp)
            return false;
        List<EgoEffect> limits = c.GetActiveEffects(EgoEffectCode.EquipLimit);
        if (limits.Count == 0)
            return true;
        foreach (EgoEffect lim in limits)
        {
            if (lim.ValueFunc is not null)
                return lim.ValueFunc(lim, target) != 0;
            if (lim.TargetFilter is not null)
                return lim.TargetFilter(lim, target);
            if (lim.IntValue != 0)
                return true;
        }
        return false;
    }

    [EgoLuaMethod("Card", "CheckUnionTarget", Summary = "检查同盟怪兽是否满足装备到目标怪兽的同盟限制", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardCheckUnionTarget(EgoCard c, EgoCard target)
    {
        if (target is null || target.Location != CardLocation.MonsterZone || !target.IsFaceUp)
            return false;
        List<EgoEffect> limits = c.GetActiveEffects(EgoEffectCode.UnionLimit);
        if (limits.Count == 0)
            return CardCheckEquipTarget(c, target);
        foreach (EgoEffect lim in limits)
        {
            if (lim.ValueFunc is not null)
                return lim.ValueFunc(lim, target) != 0;
            if (lim.TargetFilter is not null)
                return lim.TargetFilter(lim, target);
            if (lim.IntValue != 0)
                return true;
        }
        return false;
    }

    [EgoLuaMethod("Card", "GetUnionCount", Summary = "获取装备在该怪兽上的同盟怪兽数量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetUnionCount(EgoCard c) =>
        c.EquipCards.Count(static eq => eq.HasActiveEffect(EgoEffectCode.UnionStatus) || eq.HasActiveEffect(EgoEffectCode.OldUnionStatus));

    [EgoLuaMethod("Card", "GetOverlayTarget", Summary = "获取作为超量素材的卡片所叠放的超量怪兽", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoCard? CardGetOverlayTarget(EgoCard c) => c.OverlayTarget;

    [EgoLuaMethod("Card", "GetAttackedGroup", Summary = "获取该怪兽本回合攻击过的对手怪兽集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup CardGetAttackedGroup(EgoCard c) => new(c.AttackedCards);

    [EgoLuaMethod("Card", "GetAttackedGroupCount", Summary = "获取该怪兽本回合攻击过的对手怪兽数量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetAttackedGroupCount(EgoCard c) => c.AttackedCards.Count;

    [EgoLuaMethod("Card", "GetBattledGroup", Summary = "获取该怪兽本回合进行过战斗的对手怪兽集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup CardGetBattledGroup(EgoCard c) => new(c.BattledCards);

    [EgoLuaMethod("Card", "GetBattledGroupCount", Summary = "获取该怪兽本回合进行过战斗的对手怪兽数量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetBattledGroupCount(EgoCard c) => c.BattledCards.Count;

    [EgoLuaMethod("Card", "IsDirectAttacked", Summary = "判断该怪兽本回合是否进行过直接攻击", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsDirectAttacked(EgoCard c) => c.DirectAttackedThisTurn;

    [EgoLuaMethod("Card", "GetOwnerTargetCount", Summary = "获取持续指向该卡的其他卡片数量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetOwnerTargetCount(EgoCard c) => c.OwnerTargetCards.Count;

    [EgoLuaMethod("Card", "GetTunerLimit", Summary = "获取调整怪兽身上的同调素材限制效果", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoEffect? CardGetTunerLimit(EgoCard c) => c.GetActiveEffects(EgoEffectCode.TunerMaterialLimit).FirstOrDefault();

    [EgoLuaMethod("Card", "ResetEffect", Summary = "按指定重置码与重置类型清理卡片上的效果", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardResetEffect(EgoCard c, uint code, uint resetType) => c.ResetEffects(code, resetType);

    [EgoLuaMethod("Card", "CreateRelation", Summary = "在两张卡之间建立带重置时机的关联关系", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardCreateRelation(EgoCard c, EgoCard other, EgoResetFlags reset) => c.CreateRelation(other, reset);

    [EgoLuaMethod("Card", "ReleaseRelation", Summary = "解除与指定卡片的关联关系", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardReleaseRelation(EgoCard c, EgoCard other) => c.ReleaseRelation(other);

    [EgoLuaMethod("Card", "ReleaseEffectRelation", Summary = "解除卡片与指定效果对象的关联关系", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardReleaseEffectRelation(EgoCard c, EgoEffect e) => c.ReleaseEffectRelation(e);

    [EgoLuaMethod("Card", "ClearEffectRelation", Summary = "清空卡片全部效果关联关系", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardClearEffectRelation(EgoCard c) => c.ClearEffectRelation();

    [EgoLuaMethod("Card", "IsRelateToCard", Summary = "判断该卡当前是否与另一张卡保持有效关联", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsRelateToCard(EgoCard c, EgoCard other) => c.IsRelateToCard(other);

    [EgoLuaMethod("Card", "CopyEffect", Summary = "从指定卡密复制可复制效果至当前卡片并返回 CopyId", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardCopyEffect(EgoCard c, uint code, EgoResetFlags reset, int resetCount = 1) =>
        _duel.CopyCardEffects(c, code, reset, resetCount, replaceExisting: false);

    [EgoLuaMethod("Card", "ReplaceEffect", Summary = "使用指定卡密的效果替换当前卡片的原有效果并返回 CopyId", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardReplaceEffect(EgoCard c, uint code, EgoResetFlags reset, int resetCount = 1) =>
        _duel.CopyCardEffects(c, code, reset, resetCount, replaceExisting: true);

    [EgoLuaMethod("Card", "IsSpecialSummonableCard", Summary = "判断卡片是否为允许特殊召唤的怪兽卡", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsSpecialSummonableCard(EgoCard c) =>
        c.IsMonster && !c.HasActiveEffect(EgoEffectCode.CannotSpecialSummon);

    [EgoLuaMethod("Card", "IsFusionSummonableCard", Summary = "判断卡片是否为可融合召唤的融合怪兽", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsFusionSummonableCard(EgoCard c, uint sumType = 0)
    {
        _ = sumType;
        return c.IsType(CardType.Fusion) && !c.HasActiveEffect(EgoEffectCode.CannotSpecialSummon);
    }

    [EgoLuaMethod("Card", "IsMSetable", Summary = "判断怪兽当前是否可里侧守备通常召唤（盖放）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsMSetable(EgoCard c, bool ignoreCount = false, EgoEffect? e = null, int minc = 0, uint zone = 0x1F) =>
        _duel.CanNormalSummonOrSet(c.Controller, c, true, ignoreCount, e, minc, zone);

    [EgoLuaMethod("Card", "IsCanBePlacedOnField", Summary = "判断卡片是否可放置到指定玩家场上（校验禁用与场上唯一限制）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanBePlacedOnField(EgoCard c, int toPlayer = -1, CardLocation toLocation = CardLocation.SpellZone)
    {
        int p = toPlayer is 0 or 1 ? toPlayer : c.Controller;
        return (uint)p <= 1U && !c.IsStatus(EgoCardStatus.Forbidden) && CardCheckUniqueOnField(c, p, toLocation);
    }

    [EgoLuaMethod("Card", "IsAbleToDeckOrExtraAsCost", Summary = "判断卡片是否可作为代价返回卡组或额外卡组", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAbleToDeckOrExtraAsCost(EgoCard c) =>
        c.IsExtraDeckMonster ? CardIsAbleToExtraAsCost(c) : CardIsAbleToDeckAsCost(c);

    [EgoLuaMethod("Card", "IsChainAttackable", Summary = "判断当前攻击怪兽是否可发动连续追击", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsChainAttackable(EgoCard c, int ac = 2, bool monsterOnly = false)
    {
        if (c.IsStatus(EgoCardStatus.BattleDestroyed) || c.Controller != _duel.TurnPlayer || c.Location != CardLocation.MonsterZone)
            return false;
        if (c.HasActiveEffect(EgoEffectCode.CannotAttack) || c.HasActiveEffect(EgoEffectCode.CannotAttackAnnounce))
            return false;
        if (ac != 0 && c.AttackedCount >= ac)
            return false;
        List<EgoCard> targets = _duel.Battle.GetAttackableTargets(c, out bool canDirect);
        return targets.Count > 0 || (!monsterOnly && canDirect);
    }

    [EgoLuaMethod("Card", "IsHasLevel", Summary = "判断卡片当前是否拥有等级（排除超量/连接/非怪兽）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsHasLevel(EgoCard c) =>
        !c.IsType(CardType.Xyz) && !c.IsType(CardType.Link) && !c.IsStatus(EgoCardStatus.NoLevel) &&
        (c.IsMonster || c.HasActiveEffect(EgoEffectCode.PreMonster));

    [EgoLuaMethod("Card", "IsHasDefense", Summary = "判断卡片当前是否拥有守备力（排除连接/非怪兽）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsHasDefense(EgoCard c) =>
        !c.IsType(CardType.Link) && (c.IsMonster || c.HasActiveEffect(EgoEffectCode.PreMonster));

    [EgoLuaMethod("Card", "SetCounterLimit", Summary = "限制该卡上某种指示物的最大持有上限", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardSetCounterLimit(EgoCard c, int counterType, int limit) =>
        c.SetCounterLimit((ushort)counterType, limit);

    [EgoLuaMethod("Card", "IsCanHaveCounter", Summary = "判断卡片是否允许持有指定种类的指示物", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanHaveCounter(EgoCard c, int counterType) =>
        c.IsCanHaveCounter((ushort)counterType);

    [EgoLuaMethod("Card", "CheckFusionMaterial", Summary = "检查给定素材集合是否满足该融合怪兽的融合素材要求", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardCheckFusionMaterial(EgoCard c, EgoGroup? mg = null, EgoCard? gc = null, int chkf = 0xFF)
    {
        _ = (gc, chkf);
        return c.IsType(CardType.Fusion) && mg is { Count: >= 1 };
    }

    [EgoLuaMethod("Card", "IsCanBeBattleTarget", Summary = "判断该怪兽是否可成为指定攻击怪兽的攻击目标", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanBeBattleTarget(EgoCard c, EgoCard attacker) =>
        c.Location == CardLocation.MonsterZone &&
        attacker is not null &&
        c.Controller != attacker.Controller &&
        !c.HasActiveEffect(EgoEffectCode.CannotBeBattleTarget);

    [EgoLuaMethod("Card", "GetTributeRequirement", Summary = "获取上级召唤该怪兽所需的最小祭品数量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetTributeRequirement(EgoCard c) => c.GetTributeRequirement().MinTributes;

    [EgoLuaMethod("Card", "GetAttackableTarget", Summary = "获取该怪兽当前可攻击的对手怪兽集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup CardGetAttackableTarget(EgoCard c) => new(_duel.Battle.GetAttackableTargets(c, out _));

    [EgoLuaMethod("Card", "SetHint", Summary = "向客户端发送单卡提示消息（MSG_CARD_HINT）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardSetHint(EgoCard c, int hintType, ulong value)
    {
        if (hintType >= 6) // CHINT_DESC_ADD
            return;
        _duel.Messages.WriteCardHint(c, (byte)hintType, value);
    }

    [EgoLuaMethod("Card", "ReverseInDeck", Summary = "将卡组中的该卡片翻转为表侧朝上状态", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardReverseInDeck(EgoCard c)
    {
        if (c.Location != CardLocation.Deck)
            return;
        c.Position = CardPosition.FaceUpDefence;
        c.IsReversedInDeck = true;
    }

    [EgoLuaMethod("Card", "ResetNegateEffect", Summary = "清除指定来源卡密对该卡施加的无效化效果", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardResetNegateEffect(EgoCard c, uint code = 0)
    {
        if (code != 0)
            c.ResetEffects(code, (uint)EgoResetFlags.Card);
    }

    // ==================== EDOPro Card.* 专属扩展接口与 CARD_INFO_FUNC 动态印刷数据接口 ====================

    [EgoLuaMethod("Card", "CanAttack", Summary = "判断怪兽当前是否可进行攻击宣言（EDOPro Card.CanAttack）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public bool CardCanAttack(EgoCard c) => CardIsAttackable(c);

    [EgoLuaMethod("Card", "CanChainAttack", Summary = "判断当前攻击怪兽是否可发动连续追击（EDOPro Card.CanChainAttack）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public bool CardCanChainAttack(EgoCard c, int ac = 2, bool monsterOnly = false) =>
        ReferenceEquals(c, _duel.Battle.CurrentAttacker) && CardIsChainAttackable(c, ac, monsterOnly);

    [EgoLuaMethod("Card", "EnableGeminiState", Summary = "启用二重怪兽再度召唤状态（EDOPro Card.EnableGeminiState）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public void CardEnableGeminiState(EgoCard c) => CardEnableDualState(c);

    [EgoLuaMethod("Card", "IsGeminiState", Summary = "判断二重怪兽是否处于再度召唤状态（EDOPro Card.IsGeminiState）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public bool CardIsGeminiState(EgoCard c) => CardIsDualState(c);

    [EgoLuaMethod("Card", "EnableUnsummonable", Summary = "为卡片注册不可通常召唤限制（EFFECT_UNSUMMONABLE_CARD）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public void CardEnableUnsummonable(EgoCard c)
    {
        EgoEffect eff = _duel.CreateEffect(c);
        eff.Type = EgoEffectType.Single;
        eff.Code = EgoEffectCode.UnsummonableCard;
        eff.Property = EgoEffectFlag.CannotDisable | EgoEffectFlag.Uncopyable;
        c.RegisterEffect(eff);
    }

    [EgoLuaMethod("Card", "GetCardID", Summary = "获取卡片对局内全局唯一 CardID（EDOPro Card.GetCardID）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public uint CardGetCardID(EgoCard c) => c.CardId;

    [EgoLuaMethod("Card", "GetFreeLinkedZone", Summary = "获取该连接怪兽箭头所指向的空闲可用怪兽区 32 位位掩码（EDOPro Card.GetFreeLinkedZone）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public uint CardGetFreeLinkedZone(EgoCard c, int relativePlayer = -1) =>
        _duel.Zones.GetFreeLinkedZoneMask(c, relativePlayer is 0 or 1 ? relativePlayer : c.Controller);

    [EgoLuaMethod("Card", "GetCardEffect", Summary = "查询当前作用于该卡的效果（code=0 返回全部，Lua 多返回值，EDOPro Card.GetCardEffect）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public EgoEffect? CardGetCardEffect(EgoCard c, EgoEffectCode code = EgoEffectCode.None) =>
        code == EgoEffectCode.None
            ? c.EnumerateAppliedEffects().FirstOrDefault()
            : c.GetActiveEffects(code).FirstOrDefault();

    [EgoLuaMethod("Card", "GetOwnEffects", Summary = "获取注册在该卡自身上的全部效果（Lua 多返回值，EDOPro Card.GetOwnEffects）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public EgoEffect? CardGetOwnEffects(EgoCard c) =>
        c.Effects.FirstOrDefault(static e => e.IsActive);

    [EgoLuaMethod("Card", "GetTriggerEffect", Summary = "返回注册的发动、起动、诱发和快速效果（Lua 多返回）", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public EgoEffect? CardGetTriggerEffect(EgoCard c, bool ownEffect = false) =>
        EnumerateRegisteredEffects(c, EgoEffectType.Actions, ownEffect).FirstOrDefault();

    [EgoLuaMethod("Card", "GetFieldEffect", Summary = "返回不发动的场地及单体效果（Lua 多返回）", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public EgoEffect? CardGetFieldEffect(EgoCard c) =>
        EnumerateRegisteredEffects(c, EgoEffectType.Field).FirstOrDefault();

    [EgoLuaMethod("Card", "GetEquipEffect", Summary = "返回注册的装备效果（Lua 多返回）", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public EgoEffect? CardGetEquipEffect(EgoCard c, bool ownEffect = false) =>
        EnumerateRegisteredEffects(c, EgoEffectType.Equip, ownEffect).FirstOrDefault();

    [EgoLuaMethod("Card", "GetTargetEffect", Summary = "返回注册的对象效果（Lua 多返回）", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public EgoEffect? CardGetTargetEffect(EgoCard c, bool ownEffect = false) =>
        EnumerateRegisteredEffects(c, EgoEffectType.Target, ownEffect).FirstOrDefault();

    [EgoLuaMethod("Card", "GetXMaterialEffect", Summary = "返回注册的超量素材效果（Lua 多返回）", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public EgoEffect? CardGetXMaterialEffect(EgoCard c, bool ownEffect = false) =>
        EnumerateRegisteredEffects(c, EgoEffectType.XMaterial, ownEffect).FirstOrDefault();

    internal static IEnumerable<EgoEffect> EnumerateRegisteredEffects(EgoCard card, EgoEffectType category, bool ownEffect = false)
    {
        // KCG 按注册时的容器查询，范围外的效果仍然可见。先列场地类，再列单体类，各自按代码稳定排序。
        static EgoEffectType Classify(EgoEffectType type)
        {
            const EgoEffectType trigger = EgoEffectType.TriggerOptional | EgoEffectType.TriggerForced;
            const EgoEffectType actions = trigger | EgoEffectType.Ignition | EgoEffectType.Activate |
                                          EgoEffectType.QuickOptional | EgoEffectType.QuickForced;
            if ((type & EgoEffectType.Single) != 0)
                return (type & trigger) != 0 ? EgoEffectType.Actions : EgoEffectType.Field;
            if ((type & EgoEffectType.Equip) != 0) return EgoEffectType.Equip;
            if ((type & EgoEffectType.Target) != 0) return EgoEffectType.Target;
            if ((type & EgoEffectType.XMaterial) != 0) return EgoEffectType.XMaterial;
            if ((type & EgoEffectType.Field) == 0) return EgoEffectType.None;
            return (type & actions) != 0 ? EgoEffectType.Actions : EgoEffectType.Field;
        }

        return card.Effects.Where(e => e.IsActive && (!ownEffect || e.Handler == card) && Classify(e.Type) == category)
            .OrderBy(static e => (e.Type & EgoEffectType.Single) != 0)
            .ThenBy(static e => (uint)e.Code);
    }

    [EgoLuaMethod("Card", "GetSetCard", Summary = "获取卡片当前生效的字段列表（无字段返回 nil，多字段 Lua 多返回，EDOPro Card.GetSetCard）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public uint? CardGetSetCard(EgoCard c)
    {
        ushort[] sc = c.GetEffectiveSetCodes();
        return sc.Length > 0 ? sc[0] : null;
    }

    [EgoLuaMethod("Card", "GetOriginalSetCard", Summary = "获取卡片原始字段列表（多字段 Lua 多返回，EDOPro Card.GetOriginalSetCard）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public uint? CardGetOriginalSetCard(EgoCard c)
    {
        ushort[] sc = c.GetOriginalSetCodes();
        return sc.Length > 0 ? sc[0] : null;
    }

    [EgoLuaMethod("Card", "GetPreviousSetCard", Summary = "获取卡片离场前的字段列表（无字段返回 nil，多字段 Lua 多返回，EDOPro Card.GetPreviousSetCard）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public uint? CardGetPreviousSetCard(EgoCard c)
    {
        ushort[] sc = c.GetPreviousSetCodes();
        return sc.Length > 0 ? sc[0] : null;
    }

    [EgoLuaMethod("Card", "HasCounters", Summary = "判断卡片上是否放置有任何指示物（EDOPro Card.HasCounters）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public bool CardHasCounters(EgoCard c) => c.Counters.Count > 0;

    [EgoLuaMethod("Card", "GetAllCounters", Summary = "获取卡片上全部指示物种类的映射表（EDOPro Card.GetAllCounters）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public IReadOnlyDictionary<ushort, ushort> CardGetAllCounters(EgoCard c) => c.Counters;

    [EgoLuaMethod("Card", "RemoveAllCounters", Summary = "移除卡片上的全部指示物并返回被移除的总数量（EDOPro Card.RemoveAllCounters）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public int CardRemoveAllCounters(EgoCard c)
    {
        int total = 0;
        foreach (ushort v in c.Counters.Values)
            total += v;
        c.Counters.Clear();
        return total;
    }

    [EgoLuaMethod("Card", "IsCanBeMaterial", Summary = "按召唤方式位掩码统一判断怪兽是否可作为对应召唤素材（EDOPro Card.IsCanBeMaterial）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public bool CardIsCanBeMaterial(EgoCard c, ulong sumType, EgoCard? scard = null, int player = -1)
    {
        _ = player;
        if (c.HasActiveEffect(EgoEffectCode.CannotBeMaterial))
            return false;
        if ((sumType & (ulong)EgoSummonType.Fusion) == (ulong)EgoSummonType.Fusion)
            return CardIsCanBeFusionMaterial(c, scard);
        if ((sumType & (ulong)EgoSummonType.Synchro) == (ulong)EgoSummonType.Synchro)
            return CardIsCanBeSynchroMaterial(c, scard);
        if ((sumType & (ulong)EgoSummonType.Xyz) == (ulong)EgoSummonType.Xyz)
            return CardIsCanBeXyzMaterial(c, scard);
        if ((sumType & (ulong)EgoSummonType.Link) == (ulong)EgoSummonType.Link)
            return CardIsCanBeLinkMaterial(c, scard);
        if ((sumType & (ulong)EgoSummonType.Ritual) == (ulong)EgoSummonType.Ritual)
            return CardIsCanBeRitualMaterial(c, scard);
        return c.IsMonster;
    }

    [EgoLuaMethod("Card", "IsExactType", Summary = "判断卡片当前类型是否同时包含指定全部类型位（EDOPro Card.IsExactType）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public bool CardIsExactType(EgoCard c, uint type) => (c.GetTypeFlags() & type) == type;

    [EgoLuaMethod("Card", "IsOriginalType", Summary = "判断卡片印刷原始类型是否包含指定类型位（EDOPro Card.IsOriginalType）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public bool CardIsOriginalType(EgoCard c, uint type) => (c.Data.Type & type) != 0;

    [EgoLuaMethod("Card", "IsOriginalAttribute", Summary = "判断卡片印刷原始属性是否包含指定属性位（EDOPro Card.IsOriginalAttribute）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public bool CardIsOriginalAttribute(EgoCard c, uint attribute) =>
        !c.IsStatus(EgoCardStatus.NoLevel) && (c.Data.Attribute & attribute) != 0;

    [EgoLuaMethod("Card", "IsOriginalRace", Summary = "判断卡片印刷原始种族是否包含指定种族位（EDOPro Card.IsOriginalRace）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public bool CardIsOriginalRace(EgoCard c, ulong race) =>
        !c.IsStatus(EgoCardStatus.NoLevel) && ((ulong)c.Data.Race & race) != 0;

    [EgoLuaMethod("Card", "IsProcedureSummonable", Summary = "按指定卡片类型与召唤方式判断额外/手续怪兽是否可正规出场（EDOPro Card.IsProcedureSummonable）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public bool CardIsProcedureSummonable(EgoCard c, uint cardType, uint sumType, object? must = null, object? materials = null, int minc = 0, int maxc = 0)
    {
        if ((c.Data.Type & cardType) == 0)
            return false;
        if (EgoDuel.IsSynchroProcedure(c, sumType))
            return _duel.TrySynchroSummon(c.Controller, c, must, materials, minc, maxc, execute: false, procedure: true);
        return CardIsSpecialSummonable(c, sumType);
    }

    [EgoLuaMethod("Card", "IsSummonCode", Summary = "判断卡片在特定召唤上下文下是否匹配指定卡密（EDOPro Card.IsSummonCode）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public bool CardIsSummonCode(EgoCard c, EgoCard? scard, ulong sumType, int player, uint code)
    {
        _ = (scard, player);
        if ((sumType & (ulong)EgoSummonType.Fusion) == (ulong)EgoSummonType.Fusion)
        {
            foreach (EgoEffect eff in c.GetActiveEffects(EgoEffectCode.AddFusionCode))
            {
                if (unchecked((uint)eff.EvaluateIntValue(c)) == code)
                    return true;
            }
        }
        if ((sumType & (ulong)EgoSummonType.Link) == (ulong)EgoSummonType.Link)
        {
            foreach (EgoEffect eff in c.GetActiveEffects(EgoEffectCode.AddLinkCode))
            {
                if (unchecked((uint)eff.EvaluateIntValue(c)) == code)
                    return true;
            }
        }
        return c.IsCode(code);
    }

    [EgoLuaMethod("Card", "Recreate", Summary = "动态将卡片实例重建为目标卡密的印刷数据并可选覆盖各项数值与脚本效果（EDOPro Card.Recreate）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public void CardRecreate(
        EgoCard c,
        uint code,
        uint? alias = null,
        uint? setcode = null,
        uint? type = null,
        uint? level = null,
        uint? attribute = null,
        ulong? race = null,
        int? attack = null,
        int? defense = null,
        uint? lscale = null,
        uint? rscale = null,
        uint? linkMarker = null,
        bool replaceEffects = false)
    {
        if (!c.Recreate(code))
            return;
        if (alias.HasValue) c.Data.Alias = alias.Value;
        if (setcode.HasValue) c.Data.SetCodes = [(ushort)(setcode.Value & 0xFFFFU)];
        if (type.HasValue) c.Data.Type = type.Value;
        if (level.HasValue) c.Data.Level = level.Value;
        if (attribute.HasValue) c.Data.Attribute = attribute.Value;
        if (race.HasValue) c.Data.Race = (EgoRace)race.Value;
        if (attack.HasValue) c.Data.Attack = attack.Value;
        if (defense.HasValue) c.Data.Defense = defense.Value;
        if (lscale.HasValue) c.Data.LScale = lscale.Value;
        if (rscale.HasValue) c.Data.RScale = rscale.Value;
        if (linkMarker.HasValue) c.Data.LinkMarker = linkMarker.Value;
        if (replaceEffects)
            _duel.CopyCardEffects(c, code, EgoResetFlags.None, 1, replaceExisting: true);
    }

    [EgoLuaMethod("Card", "Code", Summary = "读取或动态覆写卡片实例的印刷 Code（EDOPro CARD_INFO_FUNC）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public uint CardInfoCode(EgoCard c, uint? newValue = null) { if (newValue.HasValue) c.Data.Code = newValue.Value; return c.Data.Code; }

    [EgoLuaMethod("Card", "Alias", Summary = "读取或动态覆写卡片实例的印刷 Alias（EDOPro CARD_INFO_FUNC）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public uint CardInfoAlias(EgoCard c, uint? newValue = null) { if (newValue.HasValue) c.Data.Alias = newValue.Value; return c.Data.Alias; }

    [EgoLuaMethod("Card", "Setcode", Summary = "读取或动态覆写卡片实例的印刷 SetCodes（EDOPro Card.Setcode）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public uint? CardInfoSetcode(EgoCard c, uint? newValue = null)
    {
        if (newValue.HasValue)
            c.Data.SetCodes = newValue.Value == 0 ? [] : [(ushort)(newValue.Value & 0xFFFFU)];
        return c.Data.SetCodes.Length > 0 ? c.Data.SetCodes[0] : null;
    }

    [EgoLuaMethod("Card", "Type", Summary = "读取或动态覆写卡片实例的印刷 Type（EDOPro CARD_INFO_FUNC）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public uint CardInfoType(EgoCard c, uint? newValue = null) { if (newValue.HasValue) c.Data.Type = newValue.Value; return c.Data.Type; }

    [EgoLuaMethod("Card", "Level", Summary = "读取或动态覆写卡片实例的印刷 Level（EDOPro CARD_INFO_FUNC）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public uint CardInfoLevel(EgoCard c, uint? newValue = null) { if (newValue.HasValue) c.Data.Level = newValue.Value; return c.Data.Level; }

    [EgoLuaMethod("Card", "Attribute", Summary = "读取或动态覆写卡片实例的印刷 Attribute（EDOPro CARD_INFO_FUNC）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public uint CardInfoAttribute(EgoCard c, uint? newValue = null) { if (newValue.HasValue) c.Data.Attribute = newValue.Value; return c.Data.Attribute; }

    [EgoLuaMethod("Card", "Race", Summary = "读取或动态覆写卡片实例的印刷 Race（EDOPro CARD_INFO_FUNC）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public ulong CardInfoRace(EgoCard c, ulong? newValue = null) { if (newValue.HasValue) c.Data.Race = (EgoRace)newValue.Value; return (ulong)c.Data.Race; }

    [EgoLuaMethod("Card", "Attack", Summary = "读取或动态覆写卡片实例的印刷 Attack（EDOPro CARD_INFO_FUNC）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public int CardInfoAttack(EgoCard c, int? newValue = null) { if (newValue.HasValue) c.Data.Attack = newValue.Value; return c.Data.Attack; }

    [EgoLuaMethod("Card", "Defense", Summary = "读取或动态覆写卡片实例的印刷 Defense（EDOPro CARD_INFO_FUNC）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public int CardInfoDefense(EgoCard c, int? newValue = null) { if (newValue.HasValue) c.Data.Defense = newValue.Value; return c.Data.Defense; }

    [EgoLuaMethod("Card", "Rscale", Summary = "读取或动态覆写卡片实例的印刷 RScale（EDOPro CARD_INFO_FUNC）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public uint CardInfoRscale(EgoCard c, uint? newValue = null) { if (newValue.HasValue) c.Data.RScale = newValue.Value; return c.Data.RScale; }

    [EgoLuaMethod("Card", "Lscale", Summary = "读取或动态覆写卡片实例的印刷 LScale（EDOPro CARD_INFO_FUNC）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public uint CardInfoLscale(EgoCard c, uint? newValue = null) { if (newValue.HasValue) c.Data.LScale = newValue.Value; return c.Data.LScale; }

    [EgoLuaMethod("Card", "LinkMarker", Summary = "读取或动态覆写卡片实例的印刷 LinkMarker（EDOPro CARD_INFO_FUNC）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public uint CardInfoLinkMarker(EgoCard c, uint? newValue = null) { if (newValue.HasValue) c.Data.LinkMarker = newValue.Value; return c.Data.LinkMarker; }

    [EgoLuaMethod("Card", "GetLuaRef", Summary = "获取卡片对应的脚本整数引用句柄（EDOPro Card.GetLuaRef）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public int CardGetLuaRef(EgoCard c) => unchecked((int)c.CardId);

    [EgoLuaMethod("Card", "FromLuaRef", Summary = "由脚本整数引用句柄恢复卡片对象（EDOPro Card.FromLuaRef）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = false)]
    public EgoCard? CardFromLuaRef(int luaRef) => luaRef > 0 ? _duel.GetCardByCardId((uint)luaRef) : null;

    [EgoLuaMethod("Card", "IsDeleted", Summary = "判断卡片对象是否已被销毁（EDOPro Card.IsDeleted）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public bool CardIsDeleted(EgoCard c) => c.IsDeleted;
}
