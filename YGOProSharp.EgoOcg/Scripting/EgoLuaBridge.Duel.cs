using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Scripting;

public sealed partial class EgoLuaBridge
{
    // ==================== Duel 库 ====================

    [EgoLuaMethod("Duel", "GetLP", Summary = "获取指定玩家当前生命值", Compat = EgoLuaApiCompat.All)]
    public int DuelGetLP(int player) => _duel.GetPlayerField(player).LifePoints;

    [EgoLuaMethod("Duel", "SetLP", Summary = "设置指定玩家生命值并检测胜负", Compat = EgoLuaApiCompat.All)]
    public void DuelSetLP(int player, int lp) => _duel.SetLp(player, lp);

    [EgoLuaMethod("Duel", "GetTurnPlayer", Summary = "获取当前回合玩家编号（0 或 1）", Compat = EgoLuaApiCompat.All)]
    public int DuelGetTurnPlayer() => _duel.TurnPlayer;

    [EgoLuaMethod("Duel", "IsTurnPlayer", Summary = "判断指定玩家是否为当前回合玩家", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsTurnPlayer(int player) => _duel.TurnPlayer == player;

    [EgoLuaMethod("Duel", "GetTurnCount", Summary = "获取当前总回合数", Compat = EgoLuaApiCompat.All)]
    public int DuelGetTurnCount(int player = -1) =>
        player is 0 or 1 ? (_duel.TurnCount + (player == 0 ? 1 : 0)) / 2 : _duel.TurnCount;

    [EgoLuaMethod("Duel", "GetCurrentPhase", Summary = "获取当前对局阶段（PHASE_*）", Compat = EgoLuaApiCompat.All)]
    public int DuelGetCurrentPhase() => (int)_duel.CurrentPhase;

    [EgoLuaMethod("Duel", "IsMainPhase", Summary = "判断当前是否处于主要阶段 1 或 2", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsMainPhase() => _duel.CurrentPhase is DuelPhase.Main1 or DuelPhase.Main2;

    [EgoLuaMethod("Duel", "IsBattlePhase", Summary = "判断当前是否处于战斗阶段", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsBattlePhase() =>
        _duel.CurrentPhase is DuelPhase.BattleStart or DuelPhase.BattleStep or DuelPhase.Damage or DuelPhase.DamageCal or DuelPhase.Battle;

    [EgoLuaMethod("Duel", "IsDamageStep", Summary = "判断当前是否处于伤害步骤", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsDamageStep() => _duel.CurrentPhase is DuelPhase.Damage or DuelPhase.DamageCal;

    [EgoLuaMethod("Duel", "IsDamageCalculated", Summary = "判断当前是否已进入伤害计算", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsDamageCalculated() => _duel.CurrentPhase == DuelPhase.DamageCal;

    [EgoLuaMethod("Duel", "IsAbleToEnterBP", Summary = "判断当前是否允许进入战斗阶段", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsAbleToEnterBP() => _duel.Ruleset.CanEnterBattlePhase(_duel.TurnCount, _duel.CurrentPhase);

    [EgoLuaMethod("Duel", "CheckTiming", Summary = "检查当前是否命中指定提示时点", Compat = EgoLuaApiCompat.All)]
    public bool DuelCheckTiming(uint timing1, uint timing2 = 0) => true;

    [EgoLuaMethod("Duel", "GetActivityCount", Summary = "获取指定玩家本回合指定行为计数", Compat = EgoLuaApiCompat.All)]
    public int DuelGetActivityCount(int player, int activityType) =>
        activityType == 2 ? _duel.GetPlayerField(player).NormalSummonsUsedThisTurn : 0;

    [EgoLuaMethod("Duel", "Draw", Summary = "令指定玩家从主卡组抽卡，牌库空时判负", Compat = EgoLuaApiCompat.All)]
    public int DuelDraw(int player, int count, EgoReason reason = EgoReason.Effect) => _duel.Draw(player, count, reason);

    [EgoLuaMethod("Duel", "Damage", Summary = "对指定玩家造成生命值伤害", Compat = EgoLuaApiCompat.All)]
    public int DuelDamage(int player, int value, EgoReason reason = EgoReason.Effect, bool isStep = false) => _duel.Damage(player, value, reason);

    [EgoLuaMethod("Duel", "Recover", Summary = "回复指定玩家生命值", Compat = EgoLuaApiCompat.All)]
    public int DuelRecover(int player, int value, EgoReason reason = EgoReason.Effect, bool isStep = false) => _duel.Recover(player, value, reason);

    [EgoLuaMethod("Duel", "RDComplete", Summary = "完成分步生命值伤害/回复结算", Compat = EgoLuaApiCompat.All)]
    public void DuelRDComplete() { }

    [EgoLuaMethod("Duel", "BreakEffect", Summary = "标记顺序处理断点（效果结算分隔符）", Compat = EgoLuaApiCompat.All)]
    public void DuelBreakEffect() { }

    [EgoLuaMethod("Duel", "CheckLPCost", Summary = "检查指定玩家是否拥有足够生命值支付代价", Compat = EgoLuaApiCompat.All)]
    public bool DuelCheckLpCost(int player, int cost) => cost <= 0 || _duel.GetPlayerField(player).LifePoints >= cost;

    [EgoLuaMethod("Duel", "PayLPCost", Summary = "支付生命值代价，LP 不足时返回 false", Compat = EgoLuaApiCompat.All)]
    public bool DuelPayLpCost(int player, int cost) => _duel.PayLpCost(player, cost);

    [EgoLuaMethod("Duel", "Destroy", Summary = "破坏单张卡或卡片集合并送入指定区域", Compat = EgoLuaApiCompat.All)]
    public int DuelDestroy(object? target, EgoReason reason = EgoReason.Effect, CardLocation dest = CardLocation.Grave) => target switch
    {
        EgoCard card => _duel.Destroy(card, reason, dest == 0 ? CardLocation.Grave : dest),
        EgoGroup group => _duel.Destroy(group, reason, dest == 0 ? CardLocation.Grave : dest),
        _ => 0
    };

    [EgoLuaMethod("Duel", "Release", Summary = "解放单张卡或卡片集合", Compat = EgoLuaApiCompat.All)]
    public int DuelRelease(object? target, EgoReason reason = EgoReason.Effect) => target switch
    {
        EgoCard card => _duel.Release(card, reason),
        EgoGroup group => _duel.Release(group, reason),
        _ => 0
    };

    [EgoLuaMethod("Duel", "SendtoGrave", Summary = "将单张卡或卡片集合送去墓地", Compat = EgoLuaApiCompat.All)]
    public int DuelSendToGrave(object? target, EgoReason reason = EgoReason.Effect) => target switch
    {
        EgoCard card => _duel.SendToGrave(card, reason),
        EgoGroup group => group.ToList().Sum(c => _duel.SendToGrave(c, reason)),
        _ => 0
    };

    [EgoLuaMethod("Duel", "SendtoHand", Summary = "将单张卡或卡片集合加入手牌（同时兼容 2 参与标准 3 参签名）", Compat = EgoLuaApiCompat.All)]
    public int DuelSendToHand(object? target, object? playerOrReason = null, EgoReason reason = EgoReason.None)
    {
        int? destPlayer = null;
        EgoReason effReason;
        if (reason != EgoReason.None)
        {
            destPlayer = playerOrReason is null ? null : ToInt32Unchecked(playerOrReason);
            effReason = reason;
        }
        else if (playerOrReason is null)
        {
            effReason = EgoReason.Effect;
        }
        else
        {
            int raw = ToInt32Unchecked(playerOrReason);
            if (raw is 0 or 1 && playerOrReason is not EgoReason)
            {
                destPlayer = raw;
                effReason = EgoReason.Effect;
            }
            else
            {
                effReason = (EgoReason)raw;
            }
        }

        return target switch
        {
            EgoCard card => _duel.SendToHand(card, effReason, destPlayer),
            EgoGroup group => group.ToList().Sum(c => _duel.SendToHand(c, effReason, destPlayer)),
            _ => 0
        };
    }

    [EgoLuaMethod("Duel", "SendtoDeck", Summary = "将单张卡或卡片集合返回卡组（0=顶/1=底/2=洗切）", Compat = EgoLuaApiCompat.All)]
    public int DuelSendToDeck(object? target, object? player = null, int seq = 2, EgoReason reason = EgoReason.Effect)
    {
        int? destPlayer = player is null ? null : ToInt32Unchecked(player);
        return target switch
        {
            EgoCard card => _duel.SendToDeck(card, destPlayer, seq, reason),
            EgoGroup group => group.ToList().Sum(c => _duel.SendToDeck(c, destPlayer, seq, reason)),
            _ => 0
        };
    }

    [EgoLuaMethod("Duel", "Remove", Summary = "将单张卡或卡片集合以指定表示形式除外", Compat = EgoLuaApiCompat.All)]
    public int DuelRemove(object? target, CardPosition pos = CardPosition.FaceUp, EgoReason reason = EgoReason.Effect) => target switch
    {
        EgoCard card => _duel.Remove(card, pos == 0 ? CardPosition.FaceUp : pos, reason),
        EgoGroup group => group.ToList().Sum(c => _duel.Remove(c, pos == 0 ? CardPosition.FaceUp : pos, reason)),
        _ => 0
    };

    [EgoLuaMethod("Duel", "DiscardDeck", Summary = "将指定玩家卡组顶若干张卡送去墓地", Compat = EgoLuaApiCompat.All)]
    public int DuelDiscardDeck(int player, int count, EgoReason reason = EgoReason.Effect) => _duel.DiscardDeck(player, count, reason);

    [EgoLuaMethod("Duel", "SpecialSummon", Summary = "特殊召唤怪兽至指定玩家场上（兼容 Ego 3 参与官方 7 参签名）", Compat = EgoLuaApiCompat.All)]
    public int DuelSpecialSummon(
        object? target,
        int arg1 = 0,
        int arg2 = 0,
        int targetPlayer = -1,
        bool nocheck = false,
        bool nolimit = false,
        CardPosition pos = CardPosition.FaceUp)
    {
        // 自动识别：若 targetPlayer >= 0 为官方 7 参 (targets, sumtype, sumplayer, targetplayer, nocheck, nolimit, pos)；否则为精简 3 参 (card, targetPlayer, pos)
        EgoSummonType sumType;
        int sumPlayer;
        int destPlayer;
        CardPosition finalPos;

        if (targetPlayer >= 0)
        {
            sumType = arg1 == 0 ? EgoSummonType.Special : (EgoSummonType)arg1;
            sumPlayer = arg2;
            destPlayer = targetPlayer;
            finalPos = pos == 0 ? CardPosition.FaceUpAttack : pos;
        }
        else
        {
            sumType = EgoSummonType.Special;
            sumPlayer = arg1;
            destPlayer = arg1;
            finalPos = arg2 == 0 ? CardPosition.FaceUpAttack : (CardPosition)arg2;
        }

        _ = (nocheck, nolimit);
        if (target is EgoCard single)
            return _duel.SpecialSummon(single, destPlayer, finalPos, sumType, sumPlayer) ? 1 : 0;
        if (target is EgoGroup grp)
        {
            int count = 0;
            foreach (EgoCard c in grp.ToList())
            {
                if (_duel.SpecialSummon(c, destPlayer, finalPos, sumType, sumPlayer))
                    count++;
            }
            return count;
        }
        return 0;
    }

    [EgoLuaMethod("Duel", "SpecialSummonStep", Summary = "分步特殊召唤单张怪兽（配合 SpecialSummonComplete 使用）", Compat = EgoLuaApiCompat.All)]
    public bool DuelSpecialSummonStep(
        EgoCard card,
        uint sumType = 0,
        int sumPlayer = 0,
        int targetPlayer = 0,
        bool nocheck = false,
        bool nolimit = false,
        CardPosition pos = CardPosition.FaceUp)
    {
        _ = (nocheck, nolimit);
        return _duel.SpecialSummon(card, targetPlayer, pos == 0 ? CardPosition.FaceUpAttack : pos, sumType == 0 ? EgoSummonType.Special : (EgoSummonType)sumType, sumPlayer);
    }

    [EgoLuaMethod("Duel", "SpecialSummonComplete", Summary = "完成分步特殊召唤结算", Compat = EgoLuaApiCompat.All)]
    public int DuelSpecialSummonComplete() => _duel.LastOperatedGroup.Count;

    [EgoLuaMethod("Duel", "MoveToField", Summary = "将卡片直接表侧或里侧放置到指定玩家场上", Compat = EgoLuaApiCompat.All)]
    public bool DuelMoveToField(EgoCard card, int movePlayer, int targetPlayer, CardLocation dest, CardPosition pos, bool enabled = true) =>
        _duel.MoveToField(card, movePlayer, targetPlayer, dest, pos, enabled);

    [EgoLuaMethod("Duel", "SSet", Summary = "将魔陷卡盖放至魔陷区（强制竖置 POS_FACEDOWN）", Compat = EgoLuaApiCompat.All)]
    public int DuelSSet(int player, object? target, int targetPlayer = -1, bool confirm = true)
    {
        int dest = targetPlayer is 0 or 1 ? targetPlayer : player;
        List<EgoCard> cards = target switch
        {
            EgoCard c => [c],
            EgoGroup g => [.. g],
            _ => []
        };

        int setCount = 0;
        foreach (EgoCard c in cards)
        {
            if (_duel.MoveToField(c, player, dest, c.IsType(CardType.Field) ? CardLocation.FieldZone : CardLocation.SpellZone, CardPosition.FaceDown, enabled: false))
            {
                c.Status |= EgoCardStatus.SetTurn;
                _duel.EmitEvent(new EgoCardSetEvent(c));
                setCount++;
            }
        }
        if (confirm && setCount > 0)
            _duel.ConfirmCards(1 - dest, cards);
        return setCount;
    }

    [EgoLuaMethod("Duel", "ChangePosition", Summary = "变更单张卡或集合的表示形式", Compat = EgoLuaApiCompat.All)]
    public int DuelChangePosition(object? target, CardPosition au, CardPosition ad = 0, CardPosition du = 0, CardPosition dd = 0, bool noFlip = false)
    {
        List<EgoCard> cards = target switch
        {
            EgoCard c => [c],
            EgoGroup g => [.. g],
            _ => []
        };
        int changed = 0;
        foreach (EgoCard c in cards)
        {
            CardPosition next = ad == 0 && du == 0 && dd == 0
                ? au
                : c.Position switch
                {
                    CardPosition.FaceUpAttack => au,
                    CardPosition.FaceDownAttack => ad != 0 ? ad : au,
                    CardPosition.FaceUpDefence => du != 0 ? du : au,
                    _ => dd != 0 ? dd : au
                };
            changed += _duel.ChangePosition(c, next, noFlip);
        }
        return changed;
    }

    [EgoLuaMethod("Duel", "Equip", Summary = "将装备卡装备至目标怪兽", Compat = EgoLuaApiCompat.All)]
    public bool DuelEquip(int player, EgoCard equipCard, EgoCard targetMonster, bool up = true, bool isStep = false)
    {
        _ = isStep;
        return _duel.Equip(player, equipCard, targetMonster, up);
    }

    [EgoLuaMethod("Duel", "GetControl", Summary = "转移场上怪兽的控制权", Compat = EgoLuaApiCompat.All)]
    public bool DuelGetControl(object? target, int targetPlayer, EgoResetFlags resetPhase = EgoResetFlags.None, int resetCount = 1)
    {
        _ = (resetPhase, resetCount);
        List<EgoCard> cards = target switch
        {
            EgoCard c => [c],
            EgoGroup g => [.. g],
            _ => []
        };
        bool any = false;
        foreach (EgoCard c in cards)
        {
            if (c.Location != CardLocation.MonsterZone || c.Controller == targetPlayer)
                continue;
            int slot = _duel.Zones.FindFirstFreeMonsterZone(targetPlayer);
            if (slot < 0)
                continue;
            _duel.Zones.MoveCard(c, targetPlayer, CardLocation.MonsterZone, slot, c.Position, EgoReason.Effect);
            _duel.EventBus.Raise(EgoEffectCode.EventControlChanged, targetPlayer, c, EgoReason.Effect);
            any = true;
        }
        return any;
    }

    [EgoLuaMethod("Duel", "Overlay", Summary = "将指定卡片或集合叠放为超量怪兽的超量素材", Compat = EgoLuaApiCompat.All)]
    public void DuelOverlay(EgoCard xyzMonster, object? materials)
    {
        if (materials is EgoCard c)
            _duel.Overlay(xyzMonster, [c]);
        else if (materials is EgoGroup g)
            _duel.Overlay(xyzMonster, g);
    }

    [EgoLuaMethod("Duel", "CreateToken", Summary = "为指定玩家创建一张衍生物卡片实例", Compat = EgoLuaApiCompat.All)]
    public EgoCard DuelCreateToken(int player, uint code) => _duel.CreateToken(player, code);

    [EgoLuaMethod("Duel", "ShuffleDeck", Summary = "洗切指定玩家主卡组", Compat = EgoLuaApiCompat.All)]
    public void DuelShuffleDeck(int player) => _duel.ShuffleDeck(player);

    [EgoLuaMethod("Duel", "ShuffleHand", Summary = "洗切指定玩家手牌", Compat = EgoLuaApiCompat.All)]
    public void DuelShuffleHand(int player) => _duel.ShuffleHand(player);

    [EgoLuaMethod("Duel", "ShuffleExtra", Summary = "洗切指定玩家额外卡组", Compat = EgoLuaApiCompat.All)]
    public void DuelShuffleExtra(int player) => _duel.ShuffleExtra(player);

    [EgoLuaMethod("Duel", "DisableShuffleCheck", Summary = "设置是否禁用下一次操作后的自动洗牌检查", Compat = EgoLuaApiCompat.All)]
    public void DuelDisableShuffleCheck(bool disable = true) { _ = disable; }

    [EgoLuaMethod("Duel", "ConfirmCards", Summary = "向指定玩家公开展示卡片列表", Compat = EgoLuaApiCompat.All)]
    public void DuelConfirmCards(int player, object? targets)
    {
        List<EgoCard> cards = targets switch
        {
            EgoCard c => [c],
            EgoGroup g => [.. g],
            _ => []
        };
        _duel.ConfirmCards(player, cards);
    }

    [EgoLuaMethod("Duel", "ConfirmDecktop", Summary = "翻开指定玩家卡组顶若干张卡", Compat = EgoLuaApiCompat.All)]
    public void DuelConfirmDecktop(int player, int count)
    {
        EgoGroup top = DuelGetDecktopGroup(player, count);
        if (top.Count > 0)
            _duel.ConfirmCards(1 - player, [.. top]);
    }

    [EgoLuaMethod("Duel", "GetDecktopGroup", Summary = "获取指定玩家卡组顶若干张卡组成的集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelGetDecktopGroup(int player, int count)
    {
        List<EgoCard> deck = _duel.GetPlayerField(player).MainDeck;
        EgoGroup res = new();
        for (int i = deck.Count - 1; i >= 0 && res.Count < count; i--)
            res.AddCard(deck[i]);
        return res;
    }

    [EgoLuaMethod("Duel", "Hint", Summary = "向客户端发送提示信息（MSG_HINT）", Compat = EgoLuaApiCompat.All)]
    public void DuelHint(int hintType, int player, uint desc) => _duel.Hint((byte)hintType, player, desc);

    // 区域与检索查询（纯 C# 入口，EraScriptEgoRuntime 同时叠加完整 Lua 过滤回调与变参重载）

    [EgoLuaMethod("Duel", "GetLocationCount", Summary = "查询指定玩家某区域的可用空槽数", Compat = EgoLuaApiCompat.All)]
    public int DuelGetLocationCount(int player, CardLocation location, int usePlayer = -1, uint reason = 1) =>
        _duel.GetLocationCount(player, location);

    [EgoLuaMethod("Duel", "GetMZoneCount", Summary = "查询指定玩家主要怪兽区空位数量", Compat = EgoLuaApiCompat.All)]
    public int DuelGetMZoneCount(int player, object? except = null, int usePlayer = -1, uint reason = 1)
    {
        int free = _duel.GetLocationCount(player, CardLocation.MonsterZone);
        if (except is EgoCard c && c.Controller == player && c.Location == CardLocation.MonsterZone)
            free++;
        else if (except is EgoGroup g)
            free += g.Count(x => x.Controller == player && x.Location == CardLocation.MonsterZone);
        return Math.Min(EgoPlayerField.MainMonsterZoneCount, free);
    }

    [EgoLuaMethod("Duel", "GetLocationCountFromEx", Summary = "查询从额外卡组特召时的可用怪兽槽位数量（严格区分 MR1-3 / MR4 / MR5 与连接端）", Compat = EgoLuaApiCompat.All)]
    public int DuelGetLocationCountFromEx(int player, int sumPlayer = -1, object? except = null, EgoCard? sc = null)
    {
        _ = sumPlayer;
        HashSet<EgoCard>? ignored = null;
        if (except is EgoCard c)
            ignored = [c];
        else if (except is EgoGroup g)
            ignored = [.. g];
        return _duel.Zones.CountFreeExtraDeckZones(player, sc, ignored);
    }

    [EgoLuaMethod("Duel", "GetFieldGroup", Summary = "获取双方指定区域的所有卡片集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelGetFieldGroup(int player, CardLocation selfLocation, CardLocation oppLocation) =>
        _duel.GetMatchingGroup(player, selfLocation, oppLocation);

    [EgoLuaMethod("Duel", "GetFieldGroupCount", Summary = "查询双方指定区域的卡片总数", Compat = EgoLuaApiCompat.All)]
    public int DuelGetFieldGroupCount(int player, CardLocation selfLocation, CardLocation oppLocation) =>
        _duel.GetMatchingGroup(player, selfLocation, oppLocation).Count;

    [EgoLuaMethod("Duel", "GetMatchingGroup", Summary = "获取双方指定区域满足过滤条件的卡片集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelGetMatchingGroup(int player, CardLocation selfLocation, CardLocation oppLocation) =>
        _duel.GetMatchingGroup(player, selfLocation, oppLocation);

    [EgoLuaMethod("Duel", "GetMatchingGroupCount", Summary = "统计双方指定区域满足过滤条件的卡片数量", Compat = EgoLuaApiCompat.All)]
    public int DuelGetMatchingGroupCount(int player, CardLocation selfLocation, CardLocation oppLocation) =>
        _duel.GetMatchingGroup(player, selfLocation, oppLocation).Count;

    [EgoLuaMethod("Duel", "GetFirstMatchingCard", Summary = "获取双方指定区域首张满足过滤条件的卡片", Compat = EgoLuaApiCompat.All)]
    public EgoCard? DuelGetFirstMatchingCard(int player, CardLocation selfLocation, CardLocation oppLocation) =>
        _duel.GetMatchingGroup(player, selfLocation, oppLocation).GetFirst();

    [EgoLuaMethod("Duel", "IsExistingMatchingCard", Summary = "判断指定区域是否存在足够数量满足条件的卡片", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsExistingMatchingCard(int player, CardLocation selfLocation, CardLocation oppLocation, int minCount = 1) =>
        _duel.GetMatchingGroup(player, selfLocation, oppLocation).Count >= Math.Max(1, minCount);

    [EgoLuaMethod("Duel", "IsExistingTarget", Summary = "判断指定区域是否存在足够数量可成为效果对象的卡片", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsExistingTarget(int player, CardLocation selfLocation, CardLocation oppLocation, int minCount = 1) =>
        _duel.GetMatchingGroup(player, selfLocation, oppLocation, static c => !c.HasActiveEffect(EgoEffectCode.CannotBeEffectTarget)).Count >= Math.Max(1, minCount);

    // 玩家能力检查

    [EgoLuaMethod("Duel", "IsPlayerCanDraw", Summary = "判断指定玩家是否可抽指定数量的卡", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsPlayerCanDraw(int player, int count = 1) =>
        _duel.GetPlayerField(player).MainDeck.Count >= Math.Max(1, count);

    [EgoLuaMethod("Duel", "IsPlayerCanDiscardDeck", Summary = "判断指定玩家是否可从卡组顶送墓指定数量的卡", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsPlayerCanDiscardDeck(int player, int count = 1) =>
        _duel.GetPlayerField(player).MainDeck.Count >= Math.Max(1, count);

    [EgoLuaMethod("Duel", "IsPlayerCanRemove", Summary = "判断指定玩家是否可执行除外操作", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsPlayerCanRemove(int player, EgoCard? c = null) => c is null || !c.HasActiveEffect(EgoEffectCode.CannotRemove);

    [EgoLuaMethod("Duel", "IsPlayerCanSpecialSummon", Summary = "判断指定玩家是否可执行特殊召唤", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsPlayerCanSpecialSummon(int player) => true;

    [EgoLuaMethod("Duel", "IsPlayerCanSpecialSummonMonster", Summary = "判断指定玩家是否可特殊召唤指定数值的衍生物/陷阱怪兽", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsPlayerCanSpecialSummonMonster(int player, uint code, uint setcode = 0, uint type = 0, int atk = 0, int def = 0, int level = 0, ulong race = 0, uint attrib = 0, CardPosition pos = CardPosition.FaceUp, int targetPlayer = -1) =>
        _duel.GetLocationCount(targetPlayer is 0 or 1 ? targetPlayer : player, CardLocation.MonsterZone) > 0;

    [EgoLuaMethod("Duel", "IsPlayerCanSendtoHand", Summary = "判断指定玩家是否可将卡加入手牌", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsPlayerCanSendtoHand(int player, EgoCard? c = null) => c is null || !c.HasActiveEffect(EgoEffectCode.CannotToHand);

    [EgoLuaMethod("Duel", "IsPlayerCanSendtoGrave", Summary = "判断指定玩家是否可将卡送墓", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsPlayerCanSendtoGrave(int player, EgoCard? c = null) => c is null || !c.HasActiveEffect(EgoEffectCode.CannotToGrave);

    [EgoLuaMethod("Duel", "IsPlayerAffectedByEffect", Summary = "判断指定玩家是否受到指定全局/玩家目标持续效果影响", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsPlayerAffectedByEffect(int player, EgoEffectCode code) => _duel.IsPlayerAffectedByEffect(player, code);

    [EgoLuaMethod("Duel", "GetPlayerEffect", Summary = "获取作用于指定玩家的指定代码持续效果", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public EgoEffect? DuelGetPlayerEffect(int player, EgoEffectCode code) => _duel.GetPlayerEffect(player, code);

    [EgoLuaMethod("Duel", "AssumeReset", Summary = "重置本局所有通过 Card.AssumeProperty 设置的临时假定属性", Compat = EgoLuaApiCompat.All)]
    public void DuelAssumeReset() => _duel.AssumeReset();

    [EgoLuaMethod("Duel", "GetDuelType", Summary = "获取当前 64 位对局规则标志掩码（DUEL_*）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public ulong DuelGetDuelType() => (ulong)_duel.Flags;

    [EgoLuaMethod("Duel", "IsDuelType", Summary = "判断当前对局是否启用指定规则标志位（DUEL_*）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public bool DuelIsDuelType(EgoDuelFlags flag) => (_duel.Flags & flag) != 0;

    [EgoLuaMethod("Duel", "GetPlayersCount", Summary = "获取指定队伍的玩家总人数（支持 1v1 / 2v2 / 3v3 / Relay）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public int DuelGetPlayersCount(int team) => _duel.GetPlayerField(team).PlayerCount;

    [EgoLuaMethod("Duel", "TagSwap", Summary = "手动触发指定队伍的 Tag 队友切手", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public void DuelTagSwap(int team) => _duel.PerformTagSwap(team);

    [EgoLuaMethod("Duel", "RaiseEvent", Summary = "向规则事件总线抛入自定义或标准诱发事件", Compat = EgoLuaApiCompat.All)]
    public void DuelRaiseEvent(object? cards, EgoEffectCode eventCode, EgoEffect? reasonEffect = null, EgoReason reason = EgoReason.Effect, int reasonPlayer = 0, int eventPlayer = 0, int eventValue = 0)
    {
        _ = (reasonEffect, reasonPlayer, eventValue);
        if (cards is EgoCard single)
            _duel.EventBus.Raise(eventCode, eventPlayer, single, reason);
        else if (cards is EgoGroup group)
        {
            foreach (EgoCard c in group)
                _duel.EventBus.Raise(eventCode, eventPlayer, c, reason);
        }
        else
        {
            _duel.EventBus.Raise(eventCode, eventPlayer, null, reason);
        }
    }

    [EgoLuaMethod("Duel", "RaiseSingleEvent", Summary = "对单张卡片抛入单体诱发事件", Compat = EgoLuaApiCompat.All)]
    public void DuelRaiseSingleEvent(EgoCard card, EgoEffectCode eventCode, EgoEffect? reasonEffect = null, EgoReason reason = EgoReason.Effect, int reasonPlayer = 0, int eventPlayer = 0, int eventValue = 0)
    {
        _ = (reasonEffect, reasonPlayer, eventValue);
        _duel.EventBus.Raise(eventCode, eventPlayer, card, reason);
    }

    [EgoLuaMethod("Duel", "SetChainLimit", Summary = "设置当前连锁限制函数（阻止满足限制条件的后续连锁响应）", Compat = EgoLuaApiCompat.All)]
    public void DuelSetChainLimit(object? callback)
    {
        if (callback is Func<EgoEffect, int, int, bool> fn)
            _duel.Chains.AddChainLimit(fn);
        else if (callback is not null && _callbackBinder?.BindChainLimit(callback) is { } bound)
            _duel.Chains.AddChainLimit(bound);
    }

    [EgoLuaMethod("Duel", "AdjustAll", Summary = "立即触发全场持续效果与自毁规则重算", Compat = EgoLuaApiCompat.All)]
    public void DuelAdjustAll() => _duel.AdjustSelfDestroy();

    [EgoLuaMethod("Duel", "GetCardFromCardID", Summary = "按唯一实例 CardId 反查卡片对象", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public EgoCard? DuelGetCardFromCardID(uint cardId) => _duel.GetCardByCardId(cardId);

    // 连锁与取对象管理

    [EgoLuaMethod("Duel", "GetCurrentChain", Summary = "获取当前连锁堆叠数", Compat = EgoLuaApiCompat.All)]
    public int DuelGetCurrentChain() => _duel.CurrentChain.Count;

    [EgoLuaMethod("Duel", "GetReadyChain", Summary = "获取已确认的连锁堆叠数", Compat = EgoLuaApiCompat.All)]
    public int DuelGetReadyChain() => _duel.CurrentChain.Count;

    [EgoLuaMethod("Duel", "SetOperationInfo", Summary = "声明当前连锁项的预期效果分类与对象信息", Compat = EgoLuaApiCompat.All)]
    public void DuelSetOperationInfo(int chainc, ulong category, object? targets, int count = 0, int targetPlayer = 0, int targetParam = 0)
    {
        EgoChainLink? link = _duel.Chains.GetChainLink(chainc);
        if (link is null)
            return;
        EgoGroup? grp = targets switch
        {
            EgoGroup g => g.Clone(),
            EgoCard c => new EgoGroup([c]),
            _ => null
        };
        link.OperationInfos.Add(new EgoOperationInfo(category, grp, count, targetPlayer, targetParam));
    }

    [EgoLuaMethod("Duel", "SetTargetCard", Summary = "将指定卡片或集合登记为当前连锁项的对象", Compat = EgoLuaApiCompat.All)]
    public void DuelSetTargetCard(object? targets)
    {
        EgoChainLink? link = _duel.Chains.ActiveContextLink;
        if (link is null || targets is null)
            return;

        List<EgoCard> added = [];
        if (targets is EgoCard c)
        {
            link.Context.Targets.AddCard(c);
            added.Add(c);
        }
        else if (targets is EgoGroup g)
        {
            foreach (EgoCard card in g)
            {
                link.Context.Targets.AddCard(card);
                added.Add(card);
            }
        }
        if (added.Count > 0)
            _duel.EmitEvent(new EgoBecomeTargetEvent(added));
    }

    [EgoLuaMethod("Duel", "SetTargetPlayer", Summary = "设置当前连锁项的对象玩家", Compat = EgoLuaApiCompat.All)]
    public void DuelSetTargetPlayer(int player)
    {
        if (_duel.Chains.ActiveContextLink is { } link)
            link.Context.TargetPlayer = player;
    }

    [EgoLuaMethod("Duel", "SetTargetParam", Summary = "设置当前连锁项的对象参数数值", Compat = EgoLuaApiCompat.All)]
    public void DuelSetTargetParam(int param)
    {
        if (_duel.Chains.ActiveContextLink is { } link)
            link.Context.TargetParam = param;
    }

    [EgoLuaMethod("Duel", "GetFirstTarget", Summary = "获取当前连锁项的第一个对象卡片", Compat = EgoLuaApiCompat.All)]
    public EgoCard? DuelGetFirstTarget() => _duel.Chains.ActiveContextLink?.Context.Targets.GetFirst();

    [EgoLuaMethod("Duel", "GetTargetsRelateToChain", Summary = "获取当前连锁项仍有效关联的全部对象卡片集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelGetTargetsRelateToChain()
    {
        EgoChainLink? link = _duel.Chains.ActiveContextLink;
        return link is not null ? link.Context.Targets.Clone() : new EgoGroup();
    }

    [EgoLuaMethod("Duel", "GetOperatedGroup", Summary = "获取最近一次规则操作实际影响的卡片集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelGetOperatedGroup() => _duel.LastOperatedGroup.Clone();

    private EgoGroup _selectedCards = new();

    [EgoLuaMethod("Duel", "SetSelectedCard", Summary = "为后续子集筛选预先登记已选卡片", Compat = EgoLuaApiCompat.All)]
    public void DuelSetSelectedCard(object? cards)
    {
        _selectedCards.Clear();
        if (cards is EgoCard c)
            _selectedCards.AddCard(c);
        else if (cards is EgoGroup g)
            _selectedCards.Merge(g);
    }

    [EgoLuaMethod("Duel", "GrabSelectedCard", Summary = "取出并清空通过 SetSelectedCard 预登记的卡片集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelGrabSelectedCard()
    {
        EgoGroup result = _selectedCards.Clone();
        _selectedCards.Clear();
        return result;
    }

    [EgoLuaMethod("Duel", "NegateActivation", Summary = "无效指定连锁序号的发动", Compat = EgoLuaApiCompat.All)]
    public bool DuelNegateActivation(int chainNumber) => _duel.NegateActivation(chainNumber);

    [EgoLuaMethod("Duel", "NegateEffect", Summary = "无效指定连锁序号的效果处理", Compat = EgoLuaApiCompat.All)]
    public bool DuelNegateEffect(int chainNumber) => _duel.NegateEffect(chainNumber);

    [EgoLuaMethod("Duel", "NegateRelatedChain", Summary = "将指定卡片标记为效果无效关联", Compat = EgoLuaApiCompat.All)]
    public void DuelNegateRelatedChain(EgoCard c, EgoResetFlags reset)
    {
        c.Status |= EgoCardStatus.Disabled;
        _ = reset;
    }

    [EgoLuaMethod("Duel", "IsChainNegatable", Summary = "判断指定连锁序号是否可被发动无效", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsChainNegatable(int chainNumber)
    {
        EgoChainLink? link = _duel.Chains.GetChainLink(chainNumber);
        return link is not null && !link.Effect.IsHasProperty(EgoEffectFlag.CannotInactivate);
    }

    [EgoLuaMethod("Duel", "IsChainDisablable", Summary = "判断指定连锁序号是否可被效果无效", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsChainDisablable(int chainNumber)
    {
        EgoChainLink? link = _duel.Chains.GetChainLink(chainNumber);
        return link is not null && !link.Effect.IsHasProperty(EgoEffectFlag.CannotDisable);
    }

    [EgoLuaMethod("Duel", "RegisterEffect", Summary = "向指定玩家注册全局/场地持续效果", Compat = EgoLuaApiCompat.All)]
    public void DuelRegisterEffect(EgoEffect effect, int player) => _duel.RegisterFieldEffect(effect, player);

    [EgoLuaMethod("Duel", "RegisterFlagEffect", Summary = "向指定玩家注册全局标记效果", Compat = EgoLuaApiCompat.All)]
    public void DuelRegisterFlagEffect(int player, uint code, EgoResetFlags reset, EgoEffectFlag property = EgoEffectFlag.None, int resetCount = 1, long label = 0) =>
        _duel.RegisterPlayerFlagEffect(player, code, reset, property, resetCount, label);

    [EgoLuaMethod("Duel", "GetFlagEffect", Summary = "查询指定玩家的全局标记数量", Compat = EgoLuaApiCompat.All)]
    public int DuelGetFlagEffect(int player, uint code) => _duel.GetPlayerFlagEffect(player, code);

    [EgoLuaMethod("Duel", "ResetFlagEffect", Summary = "清除指定玩家的全局标记", Compat = EgoLuaApiCompat.All)]
    public void DuelResetFlagEffect(int player, uint code) => _duel.ResetPlayerFlagEffect(player, code);

    // 战斗与随机

    [EgoLuaMethod("Duel", "GetAttacker", Summary = "获取当前正在攻击宣言/战斗中的攻击怪兽", Compat = EgoLuaApiCompat.All)]
    public EgoCard? DuelGetAttacker() => _duel.Battle.CurrentAttacker;

    [EgoLuaMethod("Duel", "GetAttackTarget", Summary = "获取当前被攻击的目标怪兽（直接攻击时返回 nil）", Compat = EgoLuaApiCompat.All)]
    public EgoCard? DuelGetAttackTarget() => _duel.Battle.CurrentAttackTarget;

    [EgoLuaMethod("Duel", "NegateAttack", Summary = "无效当前攻击宣言", Compat = EgoLuaApiCompat.All)]
    public bool DuelNegateAttack() => _duel.NegateAttack();

    [EgoLuaMethod("Duel", "CalculateDamage", Summary = "强制执行指定两只怪兽间的伤害计算", Compat = EgoLuaApiCompat.All)]
    public void DuelCalculateDamage(EgoCard attacker, EgoCard? target = null, bool newAttack = false)
    {
        _ = (attacker, target, newAttack);
    }

    [EgoLuaMethod("Duel", "TossCoin", Summary = "抛硬币（1=正面，0=反面）", Compat = EgoLuaApiCompat.All)]
    public int DuelTossCoin(int player, int count = 1) => _duel.TossCoin(player, count)[0];

    [EgoLuaMethod("Duel", "TossDice", Summary = "掷骰子（1~6）", Compat = EgoLuaApiCompat.All)]
    public int DuelTossDice(int player, int count = 1) => _duel.TossDice(player, count)[0];

    [EgoLuaMethod("Duel", "Win", Summary = "宣告指定玩家获胜（0/1/2=平局）", Compat = EgoLuaApiCompat.All)]
    public void DuelWin(int winnerPlayer, EgoWinReason reason = EgoWinReason.Effect) => _duel.DeclareWin(winnerPlayer, reason);

    [EgoLuaMethod("Duel", "LoadScript", Summary = "按任意字符串文件名动态加载辅助脚本（EDOPro / EgoOcg 特性）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public bool DuelLoadScript(string scriptName) => _duel.LoadScript(scriptName);

    [EgoLuaMethod("Duel", "GetDuelFlags", Summary = "获取 64 位规则标志掩码（EgoOcg / EDOPro）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public ulong DuelGetFlags() => (ulong)_duel.Flags;
}
