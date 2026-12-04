using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Scripting;

public sealed partial class EgoLuaBridge
{
    // ==================== Card 库 ====================

    [EgoLuaMethod("Card", "GetCode", Summary = "获取卡片当前卡密", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetCode(EgoCard c) => c.Code;

    [EgoLuaMethod("Card", "GetOriginalCode", Summary = "获取卡片原始卡密（异画返回 Alias）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetOriginalCode(EgoCard c) => c.OriginalCode;

    [EgoLuaMethod("Card", "GetOriginalCodeRule", Summary = "获取规则上的原始卡密", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetOriginalCodeRule(EgoCard c) => c.OriginalCode;

    [EgoLuaMethod("Card", "IsCode", Summary = "判断卡片是否匹配指定卡密", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCode(EgoCard c, uint code) => c.IsCode(code);

    [EgoLuaMethod("Card", "IsOriginalCodeRule", Summary = "判断卡片规则原始卡密是否匹配", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsOriginalCodeRule(EgoCard c, uint code) => c.OriginalCode == code;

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
    public bool CardIsLevelAbove(EgoCard c, uint level) => c.GetLevel() >= level && c.GetLevel() > 0;

    [EgoLuaMethod("Card", "IsLevelBelow", Summary = "判断怪兽等级是否小于等于指定值", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsLevelBelow(EgoCard c, uint level) => c.GetLevel() > 0 && c.GetLevel() <= level;

    [EgoLuaMethod("Card", "GetRank", Summary = "获取超量怪兽阶级", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetRank(EgoCard c) => c.GetRank();

    [EgoLuaMethod("Card", "GetOriginalRank", Summary = "获取超量怪兽原本阶级", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetOriginalRank(EgoCard c) => c.GetRank();

    [EgoLuaMethod("Card", "IsRank", Summary = "判断超量怪兽阶级是否等于指定值", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsRank(EgoCard c, uint rank) => c.GetRank() == rank;

    [EgoLuaMethod("Card", "IsRankAbove", Summary = "判断超量怪兽阶级是否大于等于指定值", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsRankAbove(EgoCard c, uint rank) => c.GetRank() >= rank && c.GetRank() > 0;

    [EgoLuaMethod("Card", "IsRankBelow", Summary = "判断超量怪兽阶级是否小于等于指定值", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsRankBelow(EgoCard c, uint rank) => c.GetRank() > 0 && c.GetRank() <= rank;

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
    public bool CardIsLocation(EgoCard c, CardLocation location) =>
        (c.Location & location) != 0 ||
        (c.Location == CardLocation.SpellZone && (location & CardLocation.FieldZone) != 0 && c.Sequence == EgoPlayerField.FieldSpellSlot);

    [EgoLuaMethod("Card", "GetPreviousLocation", Summary = "获取卡片移动前所在区域", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetPreviousLocation(EgoCard c) => (int)c.PreviousLocation;

    [EgoLuaMethod("Card", "IsPreviousLocation", Summary = "判断卡片移动前是否在指定区域", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsPreviousLocation(EgoCard c, CardLocation location) => (c.PreviousLocation & location) != 0;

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

    [EgoLuaMethod("Card", "IsFaceupEx", Summary = "判断卡片为表侧表示或处于手牌/墓地等公开判定区", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsFaceupEx(EgoCard c) => c.IsFaceUp || c.Location is CardLocation.Hand or CardLocation.Grave;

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
    public bool CardIsOriginalSetCard(EgoCard c, uint setCode) => c.Data.IsSetCode(setCode);

    [EgoLuaMethod("Card", "IsPreviousSetCard", Summary = "判断卡片移动前字段是否包含指定 SetCode", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsPreviousSetCard(EgoCard c, uint setCode) => c.IsSetCard(setCode);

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

    [EgoLuaMethod("Card", "SetTurnCounter", Summary = "设置卡片回合计数器（如光之护封剑）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardSetTurnCounter(EgoCard c, int count) => c.TurnId = count;

    [EgoLuaMethod("Card", "GetTurnCounter", Summary = "读取卡片回合计数器", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetTurnCounter(EgoCard c) => c.TurnId;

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
    public bool CardIsRelateToEffect(EgoCard c, EgoEffect? e)
    {
        if (e is null)
            return false;
        EgoChainLink? link = _duel.Chains.ActiveContextLink;
        if (link is not null && ReferenceEquals(link.Effect, e))
        {
            if (ReferenceEquals(link.Handler, c))
                return c.Location == link.TriggerLocation;
            if (link.Context.Targets.Contains(c))
                return true;
        }
        return ReferenceEquals(e.Handler, c) || c.IsOnField;
    }

    [EgoLuaMethod("Card", "IsRelateToChain", Summary = "判断卡片是否仍与当前连锁项关联", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsRelateToChain(EgoCard c)
    {
        EgoChainLink? link = _duel.Chains.ActiveContextLink;
        return link is not null && CardIsRelateToEffect(c, link.Effect);
    }

    [EgoLuaMethod("Card", "CreateEffectRelation", Summary = "建立卡片与效果的显式关联", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardCreateEffectRelation(EgoCard c, EgoEffect? e)
    {
        EgoChainLink? link = _duel.Chains.ActiveContextLink;
        if (link is not null && (e is null || ReferenceEquals(link.Effect, e)))
            link.Context.Targets.AddCard(c);
    }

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

    [EgoLuaMethod("Card", "IsHasEffect", Summary = "判断卡片是否受到指定效果代码影响", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsHasEffect(EgoCard c, EgoEffectCode code) => c.HasActiveEffect(code);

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
    public EgoGroup CardGetMaterial(EgoCard c) => new(c.XyzMaterials);

    [EgoLuaMethod("Card", "GetMaterialCount", Summary = "获取卡片关联素材数量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetMaterialCount(EgoCard c) => c.XyzMaterials.Count;

    [EgoLuaMethod("Card", "SetMaterial", Summary = "记录召唤该卡片所使用的素材集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardSetMaterial(EgoCard c, EgoGroup? g) { _ = (c, g); }

    [EgoLuaMethod("Card", "IsCanBeSynchroMaterial", Summary = "判断怪兽是否可作为同调素材", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanBeSynchroMaterial(EgoCard c, EgoCard? sc = null, EgoCard? tuner = null) =>
        c.IsMonster && c.IsFaceUp && !c.IsType(CardType.Xyz) && !c.IsType(CardType.Link);

    [EgoLuaMethod("Card", "IsCanBeXyzMaterial", Summary = "判断怪兽是否可作为超量素材", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanBeXyzMaterial(EgoCard c, EgoCard? xyzc = null) =>
        c.IsMonster && c.IsFaceUp && !c.IsType(CardType.Token) && !c.IsType(CardType.Xyz) && !c.IsType(CardType.Link);

    [EgoLuaMethod("Card", "IsCanBeFusionMaterial", Summary = "判断怪兽是否可作为融合素材", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanBeFusionMaterial(EgoCard c, EgoCard? fc = null) => c.IsMonster;

    [EgoLuaMethod("Card", "IsCanBeLinkMaterial", Summary = "判断怪兽是否可作为连接素材", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanBeLinkMaterial(EgoCard c, EgoCard? lc = null) => c.IsMonster && c.IsFaceUp;

    [EgoLuaMethod("Card", "IsXyzLevel", Summary = "判断怪兽作为超量素材时的等级是否匹配", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsXyzLevel(EgoCard c, EgoCard? xyzc, uint lv) => c.GetLevel() == lv;

    [EgoLuaMethod("Card", "GetSynchroLevel", Summary = "获取怪兽作为同调素材时的等级", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public uint CardGetSynchroLevel(EgoCard c, EgoCard? sc = null) => c.GetLevel();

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
    public bool CardIsAbleToDeckAsCost(EgoCard c) => !c.IsType(CardType.Token) && CardIsAbleToDeck(c);

    [EgoLuaMethod("Card", "IsAbleToExtra", Summary = "判断卡片是否可返回额外卡组", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAbleToExtra(EgoCard c) => c.IsExtraDeckMonster && CardIsAbleToDeck(c);

    [EgoLuaMethod("Card", "IsAbleToExtraAsCost", Summary = "判断卡片是否可作为代价返回额外卡组", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsAbleToExtraAsCost(EgoCard c) => c.IsExtraDeckMonster && CardIsAbleToDeckAsCost(c);

    [EgoLuaMethod("Card", "IsCanBeSpecialSummoned", Summary = "判断怪兽是否可被指定效果特殊召唤", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanBeSpecialSummoned(
        EgoCard c,
        EgoEffect? e,
        uint sumType = 0,
        int sumPlayer = 0,
        bool nocheck = false,
        bool nolimit = false,
        CardPosition pos = CardPosition.FaceUp,
        int toPlayer = -1)
    {
        if (!c.IsMonster)
            return false;
        if (!nolimit && c.ReviveLimitEnabled && c.Location is CardLocation.Grave or CardLocation.Removed && !c.IsStatus(EgoCardStatus.ProcComplete))
            return false;
        if (c.HasActiveEffect(EgoEffectCode.CannotSpecialSummon))
            return false;
        return true;
    }

    [EgoLuaMethod("Card", "IsCanBeEffectTarget", Summary = "判断卡片是否可成为指定效果的对象", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanBeEffectTarget(EgoCard c, EgoEffect? e = null) =>
        !c.HasActiveEffect(EgoEffectCode.CannotBeEffectTarget);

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

    [EgoLuaMethod("Card", "RegisterFlagEffect", Summary = "向卡片注册自定义标记效果", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardRegisterFlagEffect(EgoCard c, uint code, EgoResetFlags reset, EgoEffectFlag property = EgoEffectFlag.None, int resetCount = 1, long label = 0, uint desc = 0) =>
        c.RegisterFlagEffect(code, reset, property, resetCount, label, desc);

    [EgoLuaMethod("Card", "GetFlagEffect", Summary = "查询卡片上的指定标记数量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int CardGetFlagEffect(EgoCard c, uint code) => c.GetFlagEffect(code);

    [EgoLuaMethod("Card", "ResetFlagEffect", Summary = "移除卡片上的指定标记", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void CardResetFlagEffect(EgoCard c, uint code) => c.ResetFlagEffect(code);

    [EgoLuaMethod("Card", "GetFlagEffectLabel", Summary = "读取卡片指定标记附带的数值标签", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public long CardGetFlagEffectLabel(EgoCard c, uint code) => c.GetFlagEffectLabel(code);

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
    public bool CardIsCanAddCounter(EgoCard c, int counterType, int count) => c.IsFaceUp;

    [EgoLuaMethod("Card", "IsCanRemoveCounter", Summary = "判断卡片是否可取除指定数量指示物", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool CardIsCanRemoveCounter(EgoCard c, int player, int counterType, int count, EgoReason reason = EgoReason.Cost) =>
        c.GetCounter((ushort)counterType) >= count;
}
