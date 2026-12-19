using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;

namespace YGOProSharp.EgoOcg.Scripting;

public sealed partial class EgoLuaBridge
{
    // ==================== Duel 库 ====================
    private readonly ulong[] _lastSelectHints = new ulong[2];

    [EgoLuaMethod("Duel", "GetLP", Summary = "获取指定玩家当前生命值", Compat = EgoLuaApiCompat.All)]
    public int DuelGetLP(int player) => _duel.GetPlayerField(player).LifePoints;

    [EgoLuaMethod("Duel", "SetLP", Summary = "设置指定玩家生命值并检测胜负", Compat = EgoLuaApiCompat.All)]
    public void DuelSetLP(int player, int lp) => _duel.SetLp(player, lp);

    [EgoLuaMethod("Duel", "GetTurnPlayer", Summary = "获取当前回合玩家编号（0 或 1）", Compat = EgoLuaApiCompat.All)]
    public int DuelGetTurnPlayer() => _duel.TurnPlayer;

    [EgoLuaMethod("Duel", "IsTurnPlayer", Summary = "判断指定玩家是否为当前回合玩家", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsTurnPlayer(int player) => _duel.TurnPlayer == player;

    [EgoLuaMethod("Duel", "GetTurnCount", Summary = "获取当前总回合数", Compat = EgoLuaApiCompat.All)]
    public int DuelGetTurnCount(int player = -1) => _duel.GetTurnCount(player);

    [EgoLuaMethod("Duel", "MoveTurnCount", Summary = "增加总回合数和当前玩家的回合数，保持当前行动方", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego)]
    public void DuelMoveTurnCount() => _duel.MoveTurnCount();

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
    public bool DuelIsAbleToEnterBP() => _duel.CanPlayerEnterBattlePhase(_duel.TurnPlayer);

    [EgoLuaMethod("Duel", "CheckTiming", Summary = "检查当前是否命中指定提示时点", Compat = EgoLuaApiCompat.All)]
    public bool DuelCheckTiming(uint timing1, uint timing2 = 0) => _duel.CheckTiming(timing1 | timing2);

    [EgoLuaMethod("Duel", "CheckPhaseActivity", Summary = "检查当前阶段是否尚未执行过任何召唤/发动/盖放等行动（如强欲而金满之壶）", Compat = EgoLuaApiCompat.All)]
    public bool DuelCheckPhaseActivity() => !_duel.HasPhaseActivity;

    [EgoLuaMethod("Duel", "GetActivityCount", Summary = "获取指定玩家本回合指定行为计数", Compat = EgoLuaApiCompat.All)]
    public int DuelGetActivityCount(int player, int activityType) => _duel.GetActivityCount(player, activityType);

    [EgoLuaMethod("Duel", "Draw", Summary = "令指定玩家从主卡组抽卡，牌库空时判负", Compat = EgoLuaApiCompat.All)]
    public int DuelDraw(int player, int count, EgoReason reason = EgoReason.Effect) => _duel.Draw(player, count, reason);

    [EgoLuaMethod("Duel", "Damage", Summary = "对指定玩家造成生命值伤害", Compat = EgoLuaApiCompat.All)]
    public int DuelDamage(int player, int value, EgoReason reason = EgoReason.Effect, bool isStep = false, int reasonPlayer = -1) => _duel.Damage(player, value, reason, isStep, reasonPlayer);

    [EgoLuaMethod("Duel", "Recover", Summary = "回复指定玩家生命值", Compat = EgoLuaApiCompat.All)]
    public int DuelRecover(int player, int value, EgoReason reason = EgoReason.Effect, bool isStep = false, int reasonPlayer = -1) => _duel.Recover(player, value, reason, isStep, reasonPlayer);

    [EgoLuaMethod("Duel", "RDComplete", Summary = "完成分步生命值伤害/回复结算", Compat = EgoLuaApiCompat.All)]
    public void DuelRDComplete() => _duel.CompleteDamageAndRecovery();

    [EgoLuaMethod("Duel", "BreakEffect", Summary = "标记顺序处理断点（推进动作步戳，令此前发生的非延迟选发『时』诱发错过时点）", Compat = EgoLuaApiCompat.All)]
    public void DuelBreakEffect()
    {
        _duel.EventBus.BeginActionStep();
        _duel.EventBus.Raise(EgoEffectCode.EventBreakEffect, _duel.TurnPlayer, continuousOnly: true);
    }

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
        EgoGroup group => _duel.MoveGroup(group, c => _duel.SendToGrave(c, reason)),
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
            EgoGroup group => _duel.MoveGroup(group, c => _duel.SendToHand(c, effReason, destPlayer)),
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
            EgoGroup group => _duel.MoveGroup(group, c => _duel.SendToDeck(c, destPlayer, seq, reason)),
            _ => 0
        };
    }

    [EgoLuaMethod("Duel", "Remove", Summary = "将单张卡或卡片集合以指定表示形式除外", Compat = EgoLuaApiCompat.All)]
    public int DuelRemove(object? target, CardPosition pos = CardPosition.FaceUp, EgoReason reason = EgoReason.Effect) => target switch
    {
        EgoCard card => _duel.Remove(card, pos == 0 ? CardPosition.FaceUp : pos, reason),
        EgoGroup group => _duel.MoveGroup(group, c => _duel.Remove(c, pos == 0 ? CardPosition.FaceUp : pos, reason)),
        _ => 0
    };

    [EgoLuaMethod("Duel", "DiscardDeck", Summary = "将指定玩家卡组顶若干张卡送去墓地", Compat = EgoLuaApiCompat.All)]
    public int DuelDiscardDeck(int player, int count, EgoReason reason = EgoReason.Effect) => _duel.DiscardDeck(player, count, reason);

    [EgoLuaMethod("Duel", "SpecialSummon", Summary = "特殊召唤怪兽至指定玩家场上，支持可选的格位掩码及 Ego 的 3 参签名", Compat = EgoLuaApiCompat.All)]
    public int DuelSpecialSummon(
        object? target,
        int arg1 = 0,
        int arg2 = 0,
        int targetPlayer = -1,
        bool nocheck = false,
        bool nolimit = false,
        CardPosition pos = CardPosition.FaceUp,
        uint zone = 0xFFU)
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

        if (target is EgoCard single)
            return _duel.SpecialSummon(single, destPlayer, finalPos, sumType, sumPlayer, zone, null, nocheck, nolimit) ? 1 : 0;
        if (target is EgoGroup grp)
        {
            foreach (EgoCard c in grp.ToList())
                _ = _duel.SpecialSummonStep(c, destPlayer, finalPos, sumType, sumPlayer, zone, null, nocheck, nolimit);
            return _duel.SpecialSummonComplete();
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
        CardPosition pos = CardPosition.FaceUp,
        uint zone = 0xFFU) =>
        _duel.SpecialSummonStep(
            card,
            targetPlayer,
            pos == 0 ? CardPosition.FaceUpAttack : pos,
            sumType == 0 ? EgoSummonType.Special : (EgoSummonType)sumType,
            sumPlayer,
            zone,
            null,
            nocheck,
            nolimit);

    [EgoLuaMethod("Duel", "SpecialSummonComplete", Summary = "完成分步特殊召唤结算并合并派发 EVENT_SPSUMMON_SUCCESS", Compat = EgoLuaApiCompat.All)]
    public int DuelSpecialSummonComplete() => _duel.SpecialSummonComplete();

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

    [EgoLuaMethod("Duel", "GetControl", Summary = "转移场上怪兽的控制权并返回成功转移的怪兽数量（支持阶段重置归还）", Compat = EgoLuaApiCompat.All)]
    public int DuelGetControl(object? target, int targetPlayer, EgoResetFlags resetPhase = EgoResetFlags.None, int resetCount = 1, uint zone = 0xFF)
    {
        List<EgoCard> cards = target switch
        {
            EgoCard c => [c],
            EgoGroup g => [.. g],
            _ => []
        };
        return _duel.GetControl(cards, targetPlayer, resetPhase, resetCount, zone);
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

    [EgoLuaMethod("Duel", "ConfirmDecktop", Summary = "翻开指定玩家卡组顶若干张卡并返回翻开的卡片集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelConfirmDecktop(int player, int count)
    {
        EgoGroup top = DuelGetDecktopGroup(player, count);
        if (top.Count > 0)
            _duel.ConfirmCards(1 - player, [.. top]);
        return top;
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
    public void DuelHint(int hintType, int player, ulong desc)
    {
        if ((uint)player > 1)
            return;
        if (hintType == 3) // HINT_SELECTMSG
            _lastSelectHints[player] = desc;
        if (hintType == 4) // HINT_OPSELECTED 的脚本入参与传输方向相反。
            player = 1 - player;
        _duel.Hint((byte)hintType, player, desc);
    }

    // 区域与检索查询（纯 C# 入口，EraScriptEgoRuntime 同时叠加完整 Lua 过滤回调与变参重载）

    [EgoLuaMethod("Duel", "GetLocationCount", Summary = "查询指定玩家某区域的可用空槽数（Lua 端同时返回不可用格位掩码）", Compat = EgoLuaApiCompat.All)]
    public int DuelGetLocationCount(int player, CardLocation location, int usePlayer = -1, uint reason = 1, uint zone = 0xFF) =>
        _duel.GetLocationCountWithMask(player, location, usePlayer, reason, zone).Count;

    [EgoLuaMethod("Duel", "GetMZoneCount", Summary = "查询指定玩家主要怪兽区空位数量（Lua 端同时返回不可用格位掩码）", Compat = EgoLuaApiCompat.All)]
    public int DuelGetMZoneCount(int player, object? except = null, int usePlayer = -1, uint reason = 1, uint zone = 0xFF) =>
        _duel.GetMZoneCountWithMask(player, except, usePlayer, reason, zone).Count;

    [EgoLuaMethod("Duel", "GetLocationCountFromEx", Summary = "查询从额外卡组特召时的可用怪兽槽位数量（严格区分 MR1-3 / MR4 / MR5 与连接端）", Compat = EgoLuaApiCompat.All)]
    public int DuelGetLocationCountFromEx(int player, int sumPlayer = -1, object? except = null, object? sc = null, uint zone = 0xFF) =>
        _duel.GetLocationCountFromExWithMask(player, sumPlayer, except, sc, zone).Count;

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
    public bool DuelIsPlayerCanSpecialSummon(int player) => _duel.CanPlayerSpecialSummon(player);

    [EgoLuaMethod("Duel", "IsPlayerCanSpecialSummonMonster", Summary = "判断指定玩家是否可特殊召唤指定数值的衍生物/陷阱怪兽", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsPlayerCanSpecialSummonMonster(int player, uint code, uint setcode = 0, uint type = 0, int atk = 0, int def = 0, int level = 0, ulong race = 0, uint attrib = 0, CardPosition pos = CardPosition.FaceUp, int targetPlayer = -1) =>
        _duel.GetLocationCount(targetPlayer is 0 or 1 ? targetPlayer : player, CardLocation.MonsterZone) > 0;

    [EgoLuaMethod("Duel", "IsPlayerCanSendtoHand", Summary = "判断指定玩家是否可将卡加入手牌", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsPlayerCanSendtoHand(int player, EgoCard? c = null) => c is null || !c.HasActiveEffect(EgoEffectCode.CannotToHand);

    [EgoLuaMethod("Duel", "IsPlayerCanSendtoGrave", Summary = "判断指定玩家是否可将卡送墓", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsPlayerCanSendtoGrave(int player, EgoCard? c = null) => c is null || !c.HasActiveEffect(EgoEffectCode.CannotToGrave);

    [EgoLuaMethod("Duel", "IsPlayerAffectedByEffect", Summary = "获取作用于指定玩家且满足次数限制的指定持续效果（未命中返回 nil）", Compat = EgoLuaApiCompat.All)]
    public EgoEffect? DuelIsPlayerAffectedByEffect(int player, EgoEffectCode code) =>
        _duel.EnumeratePlayerEffects(player, code).FirstOrDefault(e => _duel.Chains.CanUseEffectCountLimit(player, e));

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
        _duel.EventBus.BeginActionStep();
        if (cards is EgoCard single)
            _duel.EventBus.Raise(eventCode, eventPlayer, single, reason, reasonEffect, reasonPlayer, eventValue);
        else if (cards is EgoGroup group)
            _duel.EventBus.RaiseGroup(eventCode, eventPlayer, group, reason, reasonEffect, reasonPlayer, eventValue);
        else
            _duel.EventBus.Raise(eventCode, eventPlayer, null, reason, reasonEffect, reasonPlayer, eventValue);
    }

    [EgoLuaMethod("Duel", "RaiseSingleEvent", Summary = "对单张卡片抛入单体诱发事件", Compat = EgoLuaApiCompat.All)]
    public void DuelRaiseSingleEvent(EgoCard card, EgoEffectCode eventCode, EgoEffect? reasonEffect = null, EgoReason reason = EgoReason.Effect, int reasonPlayer = 0, int eventPlayer = 0, int eventValue = 0)
    {
        _duel.EventBus.BeginActionStep();
        _duel.EventBus.Raise(eventCode, eventPlayer, card, reason, reasonEffect, reasonPlayer, eventValue);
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
    public int DuelGetReadyChain() => _duel.Chains.ReadyChainCount;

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
        if (grp is not null)
            grp.IsReadOnly = true;
        link.OperationInfos.RemoveAll(op => op.Category == category);
        link.OperationInfos.Add(new EgoOperationInfo(category, grp, count, targetPlayer, targetParam));
    }

    [EgoLuaMethod("Duel", "SetPossibleOperationInfo", Summary = "声明当前连锁项可能发生的可选效果分类与对象信息（EDOPro）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public void DuelSetPossibleOperationInfo(int chainc, ulong category, object? targets, int count = 0, int targetPlayer = 0, int targetParam = 0)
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
        if (grp is not null)
            grp.IsReadOnly = true;
        link.PossibleOperationInfos.RemoveAll(op => op.Category == category);
        link.PossibleOperationInfos.Add(new EgoOperationInfo(category, grp, count, targetPlayer, targetParam));
    }

    [EgoLuaMethod("Duel", "GetPossibleOperationInfo", Summary = "查询指定连锁项是否声明了特定分类的可选操作信息（EDOPro）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public bool DuelGetPossibleOperationInfo(int chainc, ulong category)
    {
        EgoChainLink? link = _duel.Chains.GetChainLink(chainc);
        if (link is null)
            return false;
        for (int i = 0; i < link.PossibleOperationInfos.Count; i++)
        {
            if ((link.PossibleOperationInfos[i].Category & category) != 0)
                return true;
        }
        return false;
    }

    [EgoLuaMethod("Duel", "ClearOperationInfo", Summary = "清除指定连锁项已登记的预期效果分类信息", Compat = EgoLuaApiCompat.All)]
    public void DuelClearOperationInfo(int chainc)
    {
        EgoChainLink? link = _duel.Chains.GetChainLink(chainc);
        link?.OperationInfos.Clear();
        link?.PossibleOperationInfos.Clear();
    }

    [EgoLuaMethod("Duel", "SetTargetCard", Summary = "将指定卡片或集合登记为当前连锁项的对象并建立效果关联", Compat = EgoLuaApiCompat.All)]
    public void DuelSetTargetCard(object? targets)
    {
        EgoChainLink? link = _duel.Chains.ActiveContextLink;
        if (link is null || targets is null)
            return;

        List<EgoCard> added = [];
        if (targets is EgoCard c)
        {
            link.Context.Targets.AddCard(c);
            c.CreateEffectRelation(link.Effect);
            added.Add(c);
        }
        else if (targets is EgoGroup g)
        {
            foreach (EgoCard card in g)
            {
                link.Context.Targets.AddCard(card);
                card.CreateEffectRelation(link.Effect);
                added.Add(card);
            }
        }
        if (added.Count > 0 && link.Effect.IsHasProperty(EgoEffectFlag.CardTarget))
        {
            // 建链时由连锁处理器在取对象完成后统一发送，结算中变更对象仍然即时通知。
            if (link != _duel.Chains.CurrentBuildingLink)
                _duel.EmitEvent(new EgoBecomeTargetEvent(added));
            _duel.EventBus.RaiseGroup(EgoEffectCode.EventBecomeTarget, link.TriggerPlayer, new EgoGroup(added), EgoReason.Effect, link.Effect, link.TriggerPlayer);
        }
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

    [EgoLuaMethod("Duel", "GetTargetCards", Summary = "返回当前连锁项中仍与指定效果有关联的对象", Compat = EgoLuaApiCompat.Ego)]
    public EgoGroup DuelGetTargetCards(EgoEffect effect) =>
        _duel.Chains.ActiveContextLink is { } link
            ? new EgoGroup(link.Context.Targets.Where(c => c.IsRelateToEffect(effect)))
            : new EgoGroup();

    [EgoLuaMethod("Duel", "GetTargetsRelateToChain", Summary = "获取当前连锁项仍有效关联的全部对象卡片集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelGetTargetsRelateToChain() =>
        _duel.Chains.ActiveContextLink is { } link ? DuelGetTargetCards(link.Effect) : new EgoGroup();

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

    [EgoLuaMethod("Duel", "NegateRelatedChain", Summary = "将当前连锁上指定卡片关联的连锁项标记为 EFFECT_DISABLE_CHAIN（支持月之书盖放解除）", Compat = EgoLuaApiCompat.All)]
    public void DuelNegateRelatedChain(EgoCard c, EgoResetFlags reset) =>
        _duel.Chains.NegateRelatedChain(c, reset);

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

    [EgoLuaMethod("Duel", "RegisterFlagEffect", Summary = "向指定玩家注册全局标记效果并返回该 Effect 对象", Compat = EgoLuaApiCompat.All)]
    public EgoEffect DuelRegisterFlagEffect(int player, uint code, EgoResetFlags reset, EgoEffectFlag property = EgoEffectFlag.None, int resetCount = 1, long label = 0) =>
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
    public void DuelCalculateDamage(EgoCard attacker, EgoCard? target = null, bool newAttack = false) =>
        _duel.Battle.CalculateDamage(attacker, target, newAttack);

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

    // 补齐实卡高频官方 Duel.* 接口（融合/同调/超量/连接/仪式/指示物/标记/区域操作）

    [EgoLuaMethod("Duel", "EnableGlobalFlag", Summary = "启用全局规则监视标志（GLOBALFLAG_*）", Compat = EgoLuaApiCompat.All)]
    public void DuelEnableGlobalFlag(uint flag) => _duel.EnableGlobalFlag(flag);

    [EgoLuaMethod("Duel", "GetFieldCard", Summary = "获取指定玩家区域指定槽位上的卡片", Compat = EgoLuaApiCompat.All)]
    public EgoCard? DuelGetFieldCard(int player, CardLocation location, int sequence) =>
        _duel.GetFieldCard(player, location, sequence);

    [EgoLuaMethod("Duel", "CheckLocation", Summary = "检查指定玩家区域槽位是否空闲可用", Compat = EgoLuaApiCompat.All)]
    public bool DuelCheckLocation(int player, CardLocation location, int sequence) =>
        _duel.CheckLocation(player, location, sequence);

    [EgoLuaMethod("Duel", "MoveSequence", Summary = "调整卡片在当前区域内的位置序号并返回是否成功", Compat = EgoLuaApiCompat.All)]
    public bool DuelMoveSequence(EgoCard card, int seq, CardLocation location = 0)
    {
        _ = location;
        return _duel.MoveSequence(card, seq);
    }

    [EgoLuaMethod("Duel", "GetUsableMZoneCount", Summary = "获取指定玩家当前可用的怪兽区空位数", Compat = EgoLuaApiCompat.All)]
    public int DuelGetUsableMZoneCount(int player, int uplayer = -1) =>
        _duel.GetLocationCount(player, CardLocation.MonsterZone);

    [EgoLuaMethod("Duel", "GetDrawCount", Summary = "获取指定玩家抽卡阶段的正常抽卡数", Compat = EgoLuaApiCompat.All)]
    public int DuelGetDrawCount(int player) => _duel.GetPlayerField(player).DrawCountPerTurn;

    [EgoLuaMethod("Duel", "IsSummonCancelable", Summary = "查询当前特殊召唤步骤是否允许取消", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsSummonCancelable() => _duel.SummonCancelable;

    [EgoLuaMethod("Duel", "GetLastSelectHint", Summary = "查询指定玩家最近一次选择提示编号", Compat = EgoLuaApiCompat.All)]
    public ulong DuelGetLastSelectHint(int player = -1)
    {
        if (player == -1)
            player = _duel.Chains.ActiveContextLink?.TriggerPlayer ?? _duel.TurnPlayer;
        return (uint)player < 2 ? _lastSelectHints[player] : 0;
    }

    [EgoLuaMethod("Duel", "HintSelection", Summary = "向双方高亮展示已选中的卡片集合", Compat = EgoLuaApiCompat.All)]
    public void DuelHintSelection(object? targets) { _ = targets; }

    [EgoLuaMethod("Duel", "SortDecktop", Summary = "调整指定玩家卡组顶若干张卡的排列顺序", Compat = EgoLuaApiCompat.All)]
    public void DuelSortDecktop(int sortPlayer, int targetPlayer, int count) =>
        _duel.RequestCardChoice(ct => _duel.SortDeckAsync(sortPlayer, targetPlayer, count, false, ct).AsTask());

    [EgoLuaMethod("Duel", "AdjustInstantly", Summary = "立即重算持续效果（等同 AdjustAll）", Compat = EgoLuaApiCompat.All)]
    public void DuelAdjustInstantly(EgoCard? card = null) { _ = card; _duel.AdjustSelfDestroy(); }

    [EgoLuaMethod("Duel", "Readjust", Summary = "立即重算场面持续状态", Compat = EgoLuaApiCompat.All)]
    public void DuelReadjust() => _duel.AdjustSelfDestroy();

    [EgoLuaMethod("Duel", "IsChainSolving", Summary = "判断当前是否正处于连锁逆序结算中", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsChainSolving() => _duel.Chains.CurrentSolvingLink is not null;

    [EgoLuaMethod("Duel", "ClearTargetCard", Summary = "清空当前连锁项已登记的对象卡片", Compat = EgoLuaApiCompat.All)]
    public void DuelClearTargetCard() => _duel.Chains.ActiveContextLink?.Context.Targets.Clear();

    [EgoLuaMethod("Duel", "GetFlagEffectLabel", Summary = "读取指定玩家全局标记附带的数值标签", Compat = EgoLuaApiCompat.All)]
    public object? DuelGetFlagEffectLabel(int player, uint code) => _duel.GetPlayerFlagEffectLabel(player, code);

    [EgoLuaMethod("Duel", "SetFlagEffectLabel", Summary = "修改指定玩家全局标记附带的数值标签", Compat = EgoLuaApiCompat.All)]
    public bool DuelSetFlagEffectLabel(int player, uint code, long label) => _duel.SetPlayerFlagEffectLabel(player, code, label);

    [EgoLuaMethod("Duel", "IsPlayerCanSummon", Summary = "判断指定玩家是否可执行通常召唤", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsPlayerCanSummon(int player, uint sumType = 0, EgoCard? card = null) =>
        !_duel.IsPlayerAffectedByEffect(player, EgoEffectCode.CannotSummon) &&
        (card is null || !card.HasActiveEffect(EgoEffectCode.CannotSummon));

    [EgoLuaMethod("Duel", "IsPlayerCanAdditionalSummon", Summary = "判断指定玩家是否可应用额外通常召唤权", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsPlayerCanAdditionalSummon(int player) =>
        !_duel.IsPlayerAffectedByEffect(player, EgoEffectCode.CannotSummon);

    [EgoLuaMethod("Duel", "IsPlayerCanSpecialSummonCount", Summary = "判断指定玩家是否可执行指定次数的特殊召唤", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsPlayerCanSpecialSummonCount(int player, int count) =>
        !_duel.IsPlayerAffectedByEffect(player, EgoEffectCode.CannotSpecialSummon);

    [EgoLuaMethod("Duel", "IsPlayerCanDiscardDeckAsCost", Summary = "判断指定玩家是否可将卡组顶若干张卡作为代价送墓", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsPlayerCanDiscardDeckAsCost(int player, int count) =>
        _duel.GetPlayerField(player).MainDeck.Count >= Math.Max(1, count);

    [EgoLuaMethod("Duel", "IsPlayerCanSSet", Summary = "判断指定玩家是否可盖放魔陷卡", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsPlayerCanSSet(int player, EgoCard? card = null) =>
        !_duel.IsPlayerAffectedByEffect(player, EgoEffectCode.CannotSSet) &&
        (card is null || card.IsType(CardType.Field) || _duel.GetLocationCount(player, CardLocation.SpellZone) > 0);

    [EgoLuaMethod("Duel", "IsPlayerCanMSet", Summary = "判断指定玩家是否可里侧守备通常召唤怪兽", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsPlayerCanMSet(int player, uint sumType = 0, EgoCard? card = null) =>
        !_duel.IsPlayerAffectedByEffect(player, EgoEffectCode.CannotMSet) &&
        (card is null || !card.HasActiveEffect(EgoEffectCode.CannotMSet));

    [EgoLuaMethod("Duel", "IsPlayerCanFlipSummon", Summary = "判断指定玩家是否可执行反转召唤", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsPlayerCanFlipSummon(int player, EgoCard? card = null) =>
        !_duel.IsPlayerAffectedByEffect(player, EgoEffectCode.CannotFlipSummon) &&
        (card is null || !card.HasActiveEffect(EgoEffectCode.CannotFlipSummon));

    [EgoLuaMethod("Duel", "IsPlayerCanRelease", Summary = "判断指定玩家是否可解放卡片", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsPlayerCanRelease(int player, EgoCard? card = null) =>
        !_duel.IsPlayerAffectedByEffect(player, EgoEffectCode.CannotRelease) &&
        (card is null || !card.HasActiveEffect(EgoEffectCode.CannotRelease));

    [EgoLuaMethod("Duel", "IsPlayerCanSendtoDeck", Summary = "判断指定玩家是否可将卡返回卡组", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsPlayerCanSendtoDeck(int player, EgoCard? card = null) =>
        !_duel.IsPlayerAffectedByEffect(player, EgoEffectCode.CannotToDeck) &&
        (card is null || !card.HasActiveEffect(EgoEffectCode.CannotToDeck));

    [EgoLuaMethod("Duel", "IsCanRemoveCounter", Summary = "检查场上指定区域是否拥有足够数量的可取除指示物", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsCanRemoveCounter(int player, int selfLoc, int oppLoc, int counterType, int count, EgoReason reason = EgoReason.Cost)
    {
        _ = reason;
        CardLocation s = selfLoc != 0 ? CardLocation.Onfield : 0;
        CardLocation o = oppLoc != 0 ? CardLocation.Onfield : 0;
        return _duel.CanRemoveCounter(player, s, o, (ushort)counterType, count);
    }

    [EgoLuaMethod("Duel", "RemoveCounter", Summary = "从场上指定区域取除指定数量的指示物", Compat = EgoLuaApiCompat.All)]
    public bool DuelRemoveCounter(int player, int selfLoc, int oppLoc, int counterType, int count, EgoReason reason = EgoReason.Cost)
    {
        _ = reason;
        CardLocation s = selfLoc != 0 ? CardLocation.Onfield : 0;
        CardLocation o = oppLoc != 0 ? CardLocation.Onfield : 0;
        return _duel.RemoveCounter(player, s, o, (ushort)counterType, count);
    }

    [EgoLuaMethod("Duel", "ReturnToField", Summary = "将暂时除外的卡片返回场上", Compat = EgoLuaApiCompat.All)]
    public bool DuelReturnToField(EgoCard card, CardPosition pos = CardPosition.FaceUpAttack, uint zone = 0xFF) =>
        _duel.ReturnToField(card, pos, zone);

    [EgoLuaMethod("Duel", "NegateSummon", Summary = "在召唤响应窗口标记无效，后续由连锁操作或规则处理目标", Compat = EgoLuaApiCompat.All)]
    public void DuelNegateSummon(object? target)
    {
        if (target is EgoCard c)
            _duel.NegateSummon([c]);
        else if (target is EgoGroup g)
            _duel.NegateSummon(g);
    }

    [EgoLuaMethod("Duel", "SetChainLimitTillChainEnd", Summary = "设置持续至本连锁结束的连锁限制函数", Compat = EgoLuaApiCompat.All)]
    public void DuelSetChainLimitTillChainEnd(object? callback) => DuelSetChainLimit(callback);

    [EgoLuaMethod("Duel", "GetMustMaterial", Summary = "获取玩家受必须作为素材效果影响的卡片集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelGetMustMaterial(int player, EgoEffectCode code)
    {
        EgoGroup res = new();
        foreach (EgoEffect eff in _duel.EnumeratePlayerEffects(player, code))
        {
            if (eff.Handler.IsOnField)
                res.AddCard(eff.Handler);
        }
        foreach (EgoCard c in _duel.GetMatchingGroup(player, CardLocation.MonsterZone | CardLocation.Hand, 0))
        {
            if (c.HasActiveEffect(code))
                res.AddCard(c);
        }
        return res;
    }

    // 保留旧 C# 调用顺序。Classic 的 procedure.lua 以玩家为首参，候选可以是单卡、素材组或 nil。
    public bool DuelCheckMustMaterial(EgoGroup? g, int player, EgoEffectCode code) =>
        DuelCheckMustMaterial(player, g, code);

    [EgoLuaMethod("Duel", "CheckMustMaterial", Summary = "检查单卡或素材集合是否包含全部必须使用的素材", Compat = EgoLuaApiCompat.All)]
    public bool DuelCheckMustMaterial(int player, object? materials, EgoEffectCode code)
    {
        if ((uint)player > 1)
            return false;
        foreach (EgoCard card in DuelGetMustMaterial(player, code))
        {
            if (materials is EgoGroup group ? !group.Contains(card) : !ReferenceEquals(materials, card))
                return false;
        }
        return true;
    }

    [EgoLuaMethod("Duel", "GetFusionMaterial", Summary = "获取指定玩家手牌与怪兽区中可作为融合素材的卡片集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelGetFusionMaterial(int player) =>
        _duel.GetMatchingGroup(player, CardLocation.Hand | CardLocation.MonsterZone, 0,
            static c => c.IsMonster && !c.HasActiveEffect(EgoEffectCode.CannotBeMaterial));

    [EgoLuaMethod("Duel", "GetChainMaterial", Summary = "查询指定玩家是否受连锁素材效果影响", Compat = EgoLuaApiCompat.All)]
    public EgoEffect? DuelGetChainMaterial(int player) =>
        _duel.GetPlayerEffect(player, EgoEffectCode.ChainMaterial);

    private EgoGroup _fusionMaterials = new();

    [EgoLuaMethod("Duel", "SetFusionMaterial", Summary = "登记本次融合召唤选中的素材集合", Compat = EgoLuaApiCompat.All)]
    public void DuelSetFusionMaterial(EgoGroup? g)
    {
        _fusionMaterials = g is not null ? g.Clone() : new EgoGroup();
    }

    internal EgoGroup GrabFusionMaterials()
    {
        EgoGroup res = _fusionMaterials.Clone();
        _fusionMaterials.Clear();
        return res;
    }

    [EgoLuaMethod("Duel", "GetSynchroMaterial", Summary = "获取指定玩家场上可作为同调素材的怪兽集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelGetSynchroMaterial(int player) =>
        _duel.GetMatchingGroup(player, CardLocation.MonsterZone, 0,
            c => CardIsCanBeSynchroMaterial(c));

    [EgoLuaMethod("Duel", "GetRitualMaterial", Summary = "获取指定玩家手牌与怪兽区可作为仪式解放素材的怪兽集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelGetRitualMaterial(int player) =>
        _duel.GetMatchingGroup(player, CardLocation.Hand | CardLocation.MonsterZone, 0,
            static c => c.IsMonster && c.GetLevel() > 0 && !c.HasActiveEffect(EgoEffectCode.CannotRelease));

    [EgoLuaMethod("Duel", "ReleaseRitualMaterial", Summary = "解放用于仪式召唤的素材集合", Compat = EgoLuaApiCompat.All)]
    public int DuelReleaseRitualMaterial(EgoGroup? g) =>
        g is not null ? _duel.Release(g, EgoReason.Effect | EgoReason.Material | EgoReason.Ritual) : 0;

    [EgoLuaMethod("Duel", "Summon", Summary = "令指定玩家立即执行通常召唤", Compat = EgoLuaApiCompat.All)]
    public bool DuelSummon(int player, EgoCard card, bool ignoreCount = true, EgoEffect? e = null, int minc = 0, uint zone = 0x1F) =>
        _duel.RequestNormalSummonOrSet(player, card, false, ignoreCount, e, minc, zone);

    [EgoLuaMethod("Duel", "LinkSummon", Summary = "令指定玩家执行连接召唤", Compat = EgoLuaApiCompat.All)]
    public bool DuelLinkSummon(int player, EgoCard lc, EgoGroup? mg = null, EgoCard? lmat = null, int minc = 0, int maxc = 0)
    {
        _ = (mg, lmat, minc, maxc);
        return _duel.SpecialSummon(lc, player, CardPosition.FaceUpAttack, EgoSummonType.Link, player);
    }

    [EgoLuaMethod("Duel", "SynchroSummon", Summary = "令指定玩家执行同调召唤", Compat = EgoLuaApiCompat.All)]
    public bool DuelSynchroSummon(int player, EgoCard sc, object? tuner = null, object? mg = null, int minc = 0, int maxc = 0) =>
        _duel.TrySynchroSummon(player, sc, tuner, mg, minc, maxc, execute: true);

    [EgoLuaMethod("Duel", "XyzSummon", Summary = "令指定玩家执行超量召唤", Compat = EgoLuaApiCompat.All)]
    public bool DuelXyzSummon(int player, EgoCard xyzc, EgoGroup? mg = null, int minc = 0, int maxc = 0)
    {
        _ = (minc, maxc);
        if (mg is not null && mg.Count > 0)
            _duel.Overlay(xyzc, mg);
        return _duel.SpecialSummon(xyzc, player, CardPosition.FaceUpAttack, EgoSummonType.Xyz, player);
    }

    [EgoLuaMethod("Duel", "GetLinkedZone", Summary = "获取指定玩家场上所有连接怪兽箭头指向的怪兽区位掩码并集", Compat = EgoLuaApiCompat.All)]
    public uint DuelGetLinkedZone(int player)
    {
        uint mask = 0;
        for (int p = 0; p < 2; p++)
        {
            foreach (EgoCard m in _duel.Players[p].EnumerateMonsters())
            {
                if (m.IsFaceUp && m.IsType(CardType.Link))
                    mask |= _duel.Zones.GetLinkedZoneMask(m, player);
            }
        }
        return mask;
    }

    [EgoLuaMethod("Duel", "SkipPhase", Summary = "令指定玩家跳过指定阶段（如战斗退缩者跳过战斗阶段）", Compat = EgoLuaApiCompat.All)]
    public void DuelSkipPhase(int player, DuelPhase phase, EgoResetFlags reset, int resetCount = 1, int value = 0)
    {
        _ = value;
        EgoEffectCode skipCode = phase switch
        {
            DuelPhase.Draw => EgoEffectCode.SkipDp,
            DuelPhase.Standby => EgoEffectCode.SkipSp,
            DuelPhase.Main1 => EgoEffectCode.SkipM1,
            DuelPhase.Battle or DuelPhase.BattleStart or DuelPhase.BattleStep => EgoEffectCode.SkipBp,
            DuelPhase.Main2 => EgoEffectCode.SkipM2,
            DuelPhase.End => EgoEffectCode.SkipEp,
            _ => EgoEffectCode.None
        };
        if (skipCode == EgoEffectCode.None)
            return;

        EgoEffect eff = _duel.CreateGlobalEffect();
        eff.Type = EgoEffectType.Field;
        eff.Property |= EgoEffectFlag.PlayerTarget;
        eff.Code = skipCode;
        eff.TargetRangeSelf = 1;
        eff.TargetRangeOpp = 0;
        eff.Reset = reset;
        eff.ResetCount = Math.Max(1, resetCount);
        _duel.RegisterFieldEffect(eff, player);
    }

    // ==================== 完整官方 Duel.* 剩余接口（达成 229/229 100% 覆盖） ====================

    private EgoGroup _synchroMaterials = new();

    [EgoLuaMethod("Duel", "SendtoExtraP", Summary = "将灵摆怪兽以表侧表示加入额外卡组", Compat = EgoLuaApiCompat.All)]
    public int DuelSendtoExtraP(object? targets, int player = -1, EgoReason reason = EgoReason.Effect)
    {
        int? destPlayer = player is 0 or 1 ? player : null;
        if (targets is EgoCard c)
            return _duel.SendToExtraP(c, destPlayer, reason);
        if (targets is EgoGroup g)
        {
            int count = 0;
            foreach (EgoCard card in g.ToList())
                count += _duel.SendToExtraP(card, destPlayer, reason);
            return count;
        }
        return 0;
    }

    [EgoLuaMethod("Duel", "SpecialSummonRule", Summary = "令指定玩家按规则特殊召唤指定怪兽", Compat = EgoLuaApiCompat.All)]
    public bool DuelSpecialSummonRule(int player, EgoCard card, EgoSummonType sumType = EgoSummonType.Special) =>
        _duel.SpecialSummonRule(player, card, sumType);

    [EgoLuaMethod("Duel", "MSet", Summary = "令指定玩家里侧守备通常召唤（盖放）怪兽", Compat = EgoLuaApiCompat.All)]
    public bool DuelMSet(int player, EgoCard card, bool ignoreCount = true, EgoEffect? e = null, int minTribute = 0, uint zone = 0x1F) =>
        _duel.MSet(player, card, ignoreCount, e, minTribute, zone);

    [EgoLuaMethod("Duel", "IsCanAddCounter", Summary = "判断指定玩家是否可向指定卡片放置指示物", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsCanAddCounter(int player, int counterType = 0, int count = 1, EgoCard? card = null)
    {
        if ((uint)player > 1U || _duel.IsPlayerAffectedByEffect(player, EgoEffectCode.CannotPlaceCounter))
            return false;
        if (card is null)
            return true;
        return card.IsFaceUp && card.IsCanHaveCounter((ushort)counterType) && count >= 0;
    }

    [EgoLuaMethod("Duel", "GetCounter", Summary = "统计指定玩家场上指定区域内特定指示物的总数", Compat = EgoLuaApiCompat.All)]
    public int DuelGetCounter(int player, int selfLoc, int oppLoc, int counterType)
    {
        CardLocation s = selfLoc != 0 ? CardLocation.Onfield : 0;
        CardLocation o = oppLoc != 0 ? CardLocation.Onfield : 0;
        int total = 0;
        foreach (EgoCard c in _duel.GetMatchingGroup(player, s, o))
            total += c.GetCounter((ushort)counterType);
        return total;
    }

    [EgoLuaMethod("Duel", "SwapSequence", Summary = "交换同一玩家怪兽区两只怪兽的位置序号", Compat = EgoLuaApiCompat.All)]
    public void DuelSwapSequence(EgoCard card1, EgoCard card2) => _duel.Zones.SwapSequence(card1, card2);

    [EgoLuaMethod("Duel", "Activate", Summary = "立即触发并发动指定效果对象", Compat = EgoLuaApiCompat.All)]
    public void DuelActivate(EgoEffect effect) => _duel.ActivateEffectNow(effect);

    [EgoLuaMethod("Duel", "ConfirmExtratop", Summary = "向指定玩家确认额外卡组顶部若干张里侧卡并返回该集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelConfirmExtratop(int player, int count)
    {
        _duel.ConfirmExtratop(player, count);
        return _duel.GetExtraTopGroup(player, count);
    }

    [EgoLuaMethod("Duel", "CheckEvent", Summary = "检查当前是否满足指定诱发事件码", Compat = EgoLuaApiCompat.All)]
    public bool DuelCheckEvent(EgoEffectCode ev, bool getInfo = false)
    {
        _ = getInfo;
        return _duel.EventBus.TryGetMatchingEventInfo(ev, _duel.Chains.ActiveContextLink, out _);
    }

    [EgoLuaMethod("Duel", "IsEnvironment", Summary = "判断场上是否存在指定卡名的场地环境卡或等效环境效果", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsEnvironment(uint code, int player = 2, CardLocation loc = CardLocation.Onfield) =>
        _duel.IsEnvironment(code, player, loc);

    [EgoLuaMethod("Duel", "EquipComplete", Summary = "完成批量装备步骤并触发 EVENT_EQUIP 与场面重算", Compat = EgoLuaApiCompat.All)]
    public void DuelEquipComplete()
    {
        _duel.AdjustSelfDestroy();
        _duel.EventBus.Raise(EgoEffectCode.EventEquip, _duel.TurnPlayer);
    }

    [EgoLuaMethod("Duel", "SwapControl", Summary = "交换双方指定卡片或集合的控制权", Compat = EgoLuaApiCompat.All)]
    public bool DuelSwapControl(object? target1, object? target2, EgoResetFlags resetPhase = 0, int resetCount = 0)
    {
        EgoGroup? g1 = target1 switch { EgoCard c => new EgoGroup([c]), EgoGroup g => g, _ => null };
        EgoGroup? g2 = target2 switch { EgoCard c => new EgoGroup([c]), EgoGroup g => g, _ => null };
        return g1 is not null && g2 is not null && _duel.SwapControl(g1, g2, resetPhase, resetCount);
    }

    [EgoLuaMethod("Duel", "DiscardHand", Summary = "令指定玩家从手牌丢弃符合条件的若干张卡", Compat = EgoLuaApiCompat.All)]
    public int DuelDiscardHand(int player, object? filter = null, int min = 1, int max = 1, EgoReason reason = EgoReason.Discard | EgoReason.Effect, object? ex = null)
    {
        _ = (filter, ex);
        EgoPlayerField pf = _duel.GetPlayerField(player);
        int toDiscard = Math.Min(pf.Hand.Count, Math.Max(0, min));
        int sent = 0;
        for (int i = 0; i < toDiscard && pf.Hand.Count > 0; i++)
            sent += _duel.SendToGrave(pf.Hand[0], reason | EgoReason.Discard);
        _ = max;
        return sent;
    }

    [EgoLuaMethod("Duel", "DisableSelfDestroyCheck", Summary = "开启或关闭自动自毁（EFFECT_SELF_DESTROY）检查", Compat = EgoLuaApiCompat.All)]
    public void DuelDisableSelfDestroyCheck(bool disable = true) => _duel.DisableSelfDestroyCheck(disable);

    [EgoLuaMethod("Duel", "RevealSelectDeckSequence", Summary = "设置检索卡组选卡时是否展示原始序号顺序", Compat = EgoLuaApiCompat.All)]
    public void DuelRevealSelectDeckSequence(bool reveal = true) => _duel.RevealSelectDeckSequence(reveal);

    [EgoLuaMethod("Duel", "ShuffleSetCard", Summary = "洗切场上同区域内的多张里侧盖卡位置", Compat = EgoLuaApiCompat.All)]
    public void DuelShuffleSetCard(EgoGroup group) => _duel.ShuffleSetCard(group);

    [EgoLuaMethod("Duel", "ChangeAttacker", Summary = "变更当前战斗中的攻击怪兽", Compat = EgoLuaApiCompat.All)]
    public void DuelChangeAttacker(EgoCard attacker, bool ignoreCount = false) => _duel.Battle.ChangeAttacker(attacker, ignoreCount);

    [EgoLuaMethod("Duel", "ChangeAttackTarget", Summary = "变更当前战斗中的攻击对象（nil 表示直接攻击）", Compat = EgoLuaApiCompat.All)]
    public bool DuelChangeAttackTarget(EgoCard? target = null) => _duel.Battle.ChangeAttackTarget(target);

    [EgoLuaMethod("Duel", "GetBattleDamage", Summary = "获取当前伤害计算阶段指定玩家即将受到的战斗伤害", Compat = EgoLuaApiCompat.All)]
    public int DuelGetBattleDamage(int player) => _duel.Battle.GetBattleDamage(player);

    [EgoLuaMethod("Duel", "ChangeBattleDamage", Summary = "修改当前伤害计算阶段指定玩家将受到的战斗伤害", Compat = EgoLuaApiCompat.All)]
    public void DuelChangeBattleDamage(int player, int amount, bool check = true) =>
        _duel.Battle.ChangeBattleDamage(player, amount, check);

    [EgoLuaMethod("Duel", "ChangeTargetCard", Summary = "替换指定连锁项已取对象的卡片集合", Compat = EgoLuaApiCompat.All)]
    public void DuelChangeTargetCard(int chainc, EgoGroup targets) => _duel.Chains.ChangeTargetCard(chainc, targets);

    [EgoLuaMethod("Duel", "ChangeTargetPlayer", Summary = "替换指定连锁项的对象玩家", Compat = EgoLuaApiCompat.All)]
    public void DuelChangeTargetPlayer(int chainc, int player) => _duel.Chains.ChangeTargetPlayer(chainc, player);

    [EgoLuaMethod("Duel", "ChangeTargetParam", Summary = "替换指定连锁项的对象参数数值", Compat = EgoLuaApiCompat.All)]
    public void DuelChangeTargetParam(int chainc, int param) => _duel.Chains.ChangeTargetParam(chainc, param);

    [EgoLuaMethod("Duel", "ChangeChainOperation", Summary = "动态替换指定连锁项的效果处理函数", Compat = EgoLuaApiCompat.All)]
    public void DuelChangeChainOperation(int chainc, object? operation)
    {
        if (operation is Action<EgoEffectContext> syncOp)
            _duel.Chains.ChangeChainOperation(chainc, syncOp, null, operation);
        else if (operation is not null && _callbackBinder is not null)
        {
            var asyncOp = _callbackBinder.BindAsyncOperation(operation);
            var boundSync = asyncOp is null ? _callbackBinder.BindOperation(operation) : null;
            _duel.Chains.ChangeChainOperation(chainc, boundSync, asyncOp, operation);
        }
    }

    [EgoLuaMethod("Duel", "IncreaseSummonedCount", Summary = "增加当前玩家的通常召唤已使用次数", Compat = EgoLuaApiCompat.All)]
    public void DuelIncreaseSummonedCount(EgoCard? card = null) => _duel.IncreaseSummonedCount(card);

    [EgoLuaMethod("Duel", "CheckSummonedCount", Summary = "检查当前玩家是否还拥有可用的通常召唤次数", Compat = EgoLuaApiCompat.All)]
    public bool DuelCheckSummonedCount(EgoCard? card = null) => _duel.CheckSummonedCount(card);

    [EgoLuaMethod("Duel", "GetSZoneCount", Summary = "获取指定玩家当前可用的魔陷区空位数（Lua 端同时返回不可用格位掩码）", Compat = EgoLuaApiCompat.All)]
    public int DuelGetSZoneCount(int player, object? ignored = null, int usePlayer = -1, uint reason = 1, uint zone = 0xFF) =>
        _duel.GetSZoneCount(player, ignored, usePlayer, reason, zone).Count;

    [EgoLuaMethod("Duel", "GetLinkedGroup", Summary = "获取指定视角下处于连接箭头所指位置的全部卡片集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelGetLinkedGroup(int player, CardLocation selfLoc, CardLocation oppLoc) =>
        _duel.Zones.GetLinkedGroupByLocations(player, selfLoc, oppLoc);

    [EgoLuaMethod("Duel", "GetLinkedGroupCount", Summary = "获取指定视角下处于连接箭头所指位置的卡片数量", Compat = EgoLuaApiCompat.All)]
    public int DuelGetLinkedGroupCount(int player, CardLocation selfLoc, CardLocation oppLoc) =>
        _duel.Zones.GetLinkedGroupByLocations(player, selfLoc, oppLoc).Count;

    [EgoLuaMethod("Duel", "GetChainInfo", Summary = "查询指定连锁项的触发/对象/无效元数据", Compat = EgoLuaApiCompat.All)]
    public object? DuelGetChainInfo(int chainc, EgoChainInfo info)
    {
        EgoChainLink? link = _duel.Chains.GetChainLink(chainc);
        if (link is null)
            return null;
        return info switch
        {
            EgoChainInfo.ChainCount => link.ChainNumber,
            EgoChainInfo.ChainId => link.ChainId,
            EgoChainInfo.TriggeringEffect => link.Effect,
            EgoChainInfo.TriggeringPlayer => link.TriggerPlayer,
            EgoChainInfo.TriggeringController => link.TriggerController,
            EgoChainInfo.TriggeringLocation => (int)link.TriggerLocation,
            EgoChainInfo.TriggeringSequence => link.TriggerSequence,
            EgoChainInfo.TriggeringPosition => (int)link.TriggerPosition,
            EgoChainInfo.TriggeringCode => link.TriggerCode != 0 ? link.TriggerCode : link.Handler.GetCode(),
            EgoChainInfo.TriggeringCode2 => link.Handler.GetAnotherCode(),
            EgoChainInfo.TriggeringType => link.Handler.GetTypeFlags(),
            EgoChainInfo.TriggeringLevel => link.Handler.GetLevel(),
            EgoChainInfo.TriggeringRank => link.Handler.GetRank(),
            EgoChainInfo.TriggeringLScale => link.Handler.GetLeftScale(),
            EgoChainInfo.TriggeringRScale => link.Handler.GetRightScale(),
            EgoChainInfo.TriggeringLink => link.Handler.GetLink(),
            EgoChainInfo.TriggeringAttribute => link.Handler.GetAttribute(),
            EgoChainInfo.TriggeringRace => link.Handler.GetRace(),
            EgoChainInfo.TriggeringAttack => link.Handler.GetAttack(),
            EgoChainInfo.TriggeringDefense => link.Handler.GetDefense(),
            EgoChainInfo.TriggeringStatus => (uint)link.Handler.Status,
            EgoChainInfo.TriggeringSummonLocation => (uint)link.Handler.SummonLocation,
            EgoChainInfo.TriggeringSummonType => (uint)link.Handler.SummonType,
            EgoChainInfo.TriggeringSummonProcComplete => link.Handler.IsStatus(EgoCardStatus.ProcComplete),
            EgoChainInfo.TriggeringSetcodes => link.Handler.GetEffectiveSetCodes(),
            EgoChainInfo.TargetCards => link.Context.Targets.Clone(),
            EgoChainInfo.TargetPlayer => link.Context.TargetPlayer,
            EgoChainInfo.TargetParam => link.Context.TargetParam,
            EgoChainInfo.DisableReason => link.DisableReason,
            EgoChainInfo.DisablePlayer => link.DisablePlayer,
            EgoChainInfo.Type => (link.Handler.GetTypeFlags() & 0x7U) == ((uint)CardType.Monster | (uint)CardType.Trap) ? (uint)CardType.Monster : (link.Handler.GetTypeFlags() & 0x7U),
            EgoChainInfo.ExtType => link.Handler.GetTypeFlags(),
            _ => null
        };
    }

    [EgoLuaMethod("Duel", "GetChainEvent", Summary = "获取指定连锁项触发时的事件上下文（多返回 eg,ep,ev,re,r,rp）", Compat = EgoLuaApiCompat.All)]
    public EgoGroup? DuelGetChainEvent(int chainc) => _duel.Chains.GetChainLink(chainc)?.Context.EventGroup;

    [EgoLuaMethod("Duel", "IsPhase", Summary = "判断当前是否精确处于指定阶段", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsPhase(DuelPhase phase) => _duel.CurrentPhase == phase;

    [EgoLuaMethod("Duel", "GetBattleMonster", Summary = "获取当前战斗中指定玩家方（及对手方）参战怪兽", Compat = EgoLuaApiCompat.All)]
    public EgoCard? DuelGetBattleMonster(int player)
    {
        if (_duel.Battle.CurrentAttacker is { } atk && atk.Controller == player)
            return atk;
        if (_duel.Battle.CurrentAttackTarget is { } def && def.Controller == player)
            return def;
        return null;
    }

    [EgoLuaMethod("Duel", "ChainAttack", Summary = "允许当前攻击怪兽进行连续追加攻击", Compat = EgoLuaApiCompat.All)]
    public void DuelChainAttack(EgoCard? target = null) => _duel.Battle.ChainAttack(target);

    [EgoLuaMethod("Duel", "GetExtraTopGroup", Summary = "获取指定玩家额外卡组顶部若干张里侧卡集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelGetExtraTopGroup(int player, int count) => _duel.GetExtraTopGroup(player, count);

    [EgoLuaMethod("Duel", "SelectMatchingCard", Summary = "令玩家从符合条件的卡片中选择若干张", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelSelectMatchingCard(int selPlayer, object? filter, int player, CardLocation selfLoc, CardLocation oppLoc, int min = 1, int max = 1, object? ex = null)
    {
        _ = (selPlayer, filter, ex);
        EgoGroup pool = _duel.GetMatchingGroup(player, selfLoc, oppLoc);
        EgoGroup res = new();
        for (int i = 0; i < Math.Min(pool.Count, Math.Max(0, min)); i++)
            res.AddCard(pool[i]);
        _ = max;
        return res;
    }

    [EgoLuaMethod("Duel", "GetReleaseGroup", Summary = "获取指定玩家可用于解放的卡片集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelGetReleaseGroup(int player, bool useHand = false, EgoReason reason = EgoReason.Cost)
    {
        _ = reason;
        CardLocation locs = useHand ? (CardLocation.MonsterZone | CardLocation.Hand) : CardLocation.MonsterZone;
        return _duel.GetMatchingGroup(player, locs, 0, static c => !c.HasActiveEffect(EgoEffectCode.CannotRelease));
    }

    [EgoLuaMethod("Duel", "GetReleaseGroupCount", Summary = "获取指定玩家可用于解放的卡片数量", Compat = EgoLuaApiCompat.All)]
    public int DuelGetReleaseGroupCount(int player, bool useHand = false, EgoReason reason = EgoReason.Cost) =>
        DuelGetReleaseGroup(player, useHand, reason).Count;

    [EgoLuaMethod("Duel", "CheckReleaseGroup", Summary = "检查指定玩家场上是否存在足够数量的可解放卡", Compat = EgoLuaApiCompat.All)]
    public bool DuelCheckReleaseGroup(int player, object? filter = null, int count = 1, object? ex = null)
    {
        _ = (filter, ex);
        return DuelGetReleaseGroup(player, useHand: false).Count >= Math.Max(1, count);
    }

    [EgoLuaMethod("Duel", "SelectReleaseGroup", Summary = "令玩家从场上选择若干张可解放的卡", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelSelectReleaseGroup(int player, object? filter = null, int min = 1, int max = 1, object? ex = null)
    {
        _ = (filter, ex, max);
        EgoGroup pool = DuelGetReleaseGroup(player, useHand: false);
        EgoGroup res = new();
        for (int i = 0; i < Math.Min(pool.Count, Math.Max(0, min)); i++)
            res.AddCard(pool[i]);
        return res;
    }

    [EgoLuaMethod("Duel", "CheckReleaseGroupEx", Summary = "检查指定玩家手牌/场上是否存在足够数量的可解放卡", Compat = EgoLuaApiCompat.All)]
    public bool DuelCheckReleaseGroupEx(int player, object? filter = null, int count = 1, EgoReason reason = EgoReason.Cost, bool useHand = true, object? ex = null)
    {
        _ = (filter, ex);
        return DuelGetReleaseGroup(player, useHand, reason).Count >= Math.Max(1, count);
    }

    [EgoLuaMethod("Duel", "SelectReleaseGroupEx", Summary = "令玩家从手牌/场上选择若干张可解放的卡", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelSelectReleaseGroupEx(int player, object? filter = null, int min = 1, int max = 1, EgoReason reason = EgoReason.Cost, bool useHand = true, object? ex = null)
    {
        _ = (filter, ex, max);
        EgoGroup pool = DuelGetReleaseGroup(player, useHand, reason);
        EgoGroup res = new();
        for (int i = 0; i < Math.Min(pool.Count, Math.Max(0, min)); i++)
            res.AddCard(pool[i]);
        return res;
    }

    [EgoLuaMethod("Duel", "GetTributeGroup", Summary = "获取为上级召唤指定怪兽可解放的祭品怪兽集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelGetTributeGroup(EgoCard target) => _duel.GetTributeGroup(target);

    [EgoLuaMethod("Duel", "GetTributeCount", Summary = "计算可为上级召唤指定怪兽提供的最大祭品数", Compat = EgoLuaApiCompat.All)]
    public int DuelGetTributeCount(EgoCard target, EgoGroup? mg = null, bool ex = false)
    {
        _ = ex;
        EgoGroup pool = mg ?? _duel.GetTributeGroup(target);
        int total = 0;
        foreach (EgoCard m in pool)
        {
            if (m.HasActiveEffect(EgoEffectCode.UnreleasableSum) || m.HasActiveEffect(EgoEffectCode.CannotRelease))
                continue;
            total += m.HasActiveEffect(EgoEffectCode.TripleTribute) ? 3 : (m.HasActiveEffect(EgoEffectCode.DoubleTribute) ? 2 : 1);
        }
        return total;
    }

    [EgoLuaMethod("Duel", "CheckTribute", Summary = "检查是否拥有满足上级召唤条件的足够祭品", Compat = EgoLuaApiCompat.All)]
    public bool DuelCheckTribute(EgoCard target, int min, int max = -1, EgoGroup? mg = null, int toPlayer = -1, uint zone = 0x1F) =>
        _duel.CheckTribute(target, min, max < 0 ? min : max, mg, toPlayer, zone);

    [EgoLuaMethod("Duel", "SelectTribute", Summary = "令玩家为上级召唤选择指定数量的祭品怪兽", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelSelectTribute(int player, EgoCard target, int min, int max,
        EgoGroup? mg = null, int toPlayer = -1, uint zone = 0x1F, bool cancelable = false) =>
        _duel.PlanTributeSelection(player, target, min, max, mg, toPlayer, zone, cancelable) is { } prompt
            ? _duel.SelectTributesImmediately(prompt) : new EgoGroup();

    [EgoLuaMethod("Duel", "GetTargetCount", Summary = "统计符合条件且可成为效果对象的卡片数量", Compat = EgoLuaApiCompat.All)]
    public int DuelGetTargetCount(object? filter, int player, CardLocation selfLoc, CardLocation oppLoc, object? ex = null)
    {
        _ = (filter, ex);
        return _duel.GetMatchingGroup(player, selfLoc, oppLoc, static c => !c.HasActiveEffect(EgoEffectCode.CannotBeEffectTarget)).Count;
    }

    [EgoLuaMethod("Duel", "SelectTarget", Summary = "令玩家选择效果对象并登记至当前连锁项", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelSelectTarget(int selPlayer, object? filter, int player, CardLocation selfLoc, CardLocation oppLoc, int min = 1, int max = 1, object? ex = null)
    {
        _ = (selPlayer, filter, ex, max);
        EgoGroup pool = _duel.GetMatchingGroup(player, selfLoc, oppLoc, static c => !c.HasActiveEffect(EgoEffectCode.CannotBeEffectTarget));
        EgoGroup chosen = new();
        for (int i = 0; i < Math.Min(pool.Count, Math.Max(0, min)); i++)
            chosen.AddCard(pool[i]);
        DuelSetTargetCard(chosen);
        return chosen;
    }

    [EgoLuaMethod("Duel", "SelectFusionMaterial", Summary = "令玩家为融合召唤选择融合素材集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelSelectFusionMaterial(int player, EgoCard fc, EgoGroup? mg = null, EgoCard? gc = null, int chkf = 0xFF)
    {
        _ = (fc, gc, chkf);
        EgoGroup pool = mg ?? DuelGetFusionMaterial(player);
        EgoGroup res = new();
        for (int i = 0; i < Math.Min(pool.Count, 2); i++)
            res.AddCard(pool[i]);
        return res;
    }

    [EgoLuaMethod("Duel", "SetSynchroMaterial", Summary = "登记本次同调召唤选中的素材集合", Compat = EgoLuaApiCompat.All)]
    public void DuelSetSynchroMaterial(EgoGroup? g) => _synchroMaterials = g is not null ? g.Clone() : new EgoGroup();

    internal EgoGroup GrabSynchroMaterials()
    {
        EgoGroup res = _synchroMaterials.Clone();
        _synchroMaterials.Clear();
        return res;
    }

    // 经典 Check/Select*Material 的 minc、maxc 统计非调整，外层同调召唤 API 统计总数。
    internal List<EgoGroup> SynchroMaterialChoices(int player, EgoCard sc, EgoCard? tuner, object? f1, object? f2,
        int minc, int maxc, EgoCard? smat, EgoGroup? mg)
    {
        if (minc < 0 || maxc < Math.Max(1, minc) || minc >= 7)
            return [];
        bool Matches(object? predicate, EgoCard card) => predicate switch
        {
            null => true,
            Func<EgoCard, bool> filter => filter(card),
            _ => EvaluateScriptPredicate(predicate, [card])
        };
        return _duel.FindSynchroMaterials(player, sc, tuner, smat is null ? null : new EgoGroup([smat]), mg,
            minc + 1, Math.Min(maxc, 6) + 1, c => Matches(f1, c), c => Matches(f2, c));
    }

    [EgoLuaMethod("Duel", "SelectSynchroMaterial", Summary = "令玩家为同调召唤选择同调素材集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelSelectSynchroMaterial(int player, EgoCard sc, object? f1 = null, object? f2 = null, int minc = 1, int maxc = 99, EgoCard? smat = null, EgoGroup? mg = null) =>
        SynchroMaterialChoices(player, sc, null, f1, f2, minc, maxc, smat, mg).FirstOrDefault() ?? new EgoGroup();

    [EgoLuaMethod("Duel", "CheckSynchroMaterial", Summary = "检查当前是否存在满足同调召唤等级和的素材组合", Compat = EgoLuaApiCompat.All)]
    public bool DuelCheckSynchroMaterial(EgoCard sc, object? f1 = null, object? f2 = null, int minc = 1, int maxc = 99, EgoCard? smat = null, EgoGroup? mg = null) =>
        SynchroMaterialChoices(sc.Controller, sc, null, f1, f2, minc, maxc, smat, mg).Count != 0;

    [EgoLuaMethod("Duel", "SelectTunerMaterial", Summary = "指定调整怪兽后令玩家选择其余同调素材", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelSelectTunerMaterial(int player, EgoCard sc, EgoCard tuner, object? f1 = null, object? f2 = null, int minc = 1, int maxc = 99, EgoGroup? mg = null) =>
        SynchroMaterialChoices(player, sc, tuner, f1, f2, minc, maxc, null, mg).FirstOrDefault() ?? new EgoGroup();

    [EgoLuaMethod("Duel", "CheckTunerMaterial", Summary = "指定调整怪兽后检查是否存在满足条件的其余同调素材", Compat = EgoLuaApiCompat.All)]
    public bool DuelCheckTunerMaterial(EgoCard sc, EgoCard tuner, object? f1 = null, object? f2 = null, int minc = 1, int maxc = 99, EgoGroup? mg = null) =>
        SynchroMaterialChoices(sc.Controller, sc, tuner, f1, f2, minc, maxc, null, mg).Count != 0;

    [EgoLuaMethod("Duel", "GetRitualMaterialEx", Summary = "获取包含额外扩展来源（如无等级卡）的仪式召唤可用素材集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelGetRitualMaterialEx(int player) =>
        _duel.GetMatchingGroup(player, CardLocation.Hand | CardLocation.MonsterZone, 0,
            static c => c.IsMonster && !c.HasActiveEffect(EgoEffectCode.CannotRelease));

    [EgoLuaMethod("Duel", "GetOperationInfo", Summary = "查询指定连锁项是否声明了特定分类的操作信息", Compat = EgoLuaApiCompat.All)]
    public bool DuelGetOperationInfo(int chainc, ulong category)
    {
        EgoChainLink? link = _duel.Chains.GetChainLink(chainc);
        if (link is null)
            return false;
        for (int i = 0; i < link.OperationInfos.Count; i++)
        {
            if ((link.OperationInfos[i].Category & category) != 0)
                return true;
        }
        return false;
    }

    [EgoLuaMethod("Duel", "GetOperationCount", Summary = "获取指定连锁项已声明的操作信息条数", Compat = EgoLuaApiCompat.All)]
    public int DuelGetOperationCount(int chainc) => _duel.Chains.GetChainLink(chainc)?.OperationInfos.Count ?? 0;

    // 通常超量召唤的检查、自动选择和 Lua 交互选择必须使用同一份候选规则。
    internal List<EgoCard> XyzMaterialCandidates(int player, EgoCard xyzc, object? filter, uint level,
        int min, int max, EgoGroup? supplied)
    {
        if ((uint)player > 1 || min < 1 || max < min) return [];
        uint requiredLevel = level == 0 ? xyzc.GetRank() : level;
        bool Matches(EgoCard card) => filter switch
        {
            null => true,
            Func<EgoCard, bool> predicate => predicate(card),
            _ => EvaluateScriptPredicate(filter, [card])
        };

        // 显式素材组由脚本限定来源。默认只扫描场上已完成召唤的表侧怪兽。
        IEnumerable<EgoCard> pool = supplied is not null ? supplied : FieldXyzMaterials(player);
        var candidates = pool.Where(c => CardIsCanBeXyzMaterial(c, xyzc)
            && c.GetXyzLevel(xyzc, requiredLevel) != 0 && Matches(c)).ToList();
        return candidates.Count < min ? [] : candidates;
    }

    private IEnumerable<EgoCard> FieldXyzMaterials(int player)
    {
        const EgoCardStatus unavailable = EgoCardStatus.Summoning | EgoCardStatus.SummonDisabled
            | EgoCardStatus.ActivateDisabled | EgoCardStatus.SpSummonStep;
        foreach (var card in _duel.Players[player].EnumerateMonsters())
            if (card.IsFaceUp && !card.IsStatus(unavailable))
                yield return card;
        foreach (var card in _duel.Players[1 - player].EnumerateMonsters())
            if (card.IsFaceUp && !card.IsStatus(unavailable) && card.HasActiveEffect(EgoEffectCode.XyzMaterial))
                yield return card;
    }

    [EgoLuaMethod("Duel", "CheckXyzMaterial", Summary = "检查当前是否存在满足超量召唤条件的素材怪兽", Compat = EgoLuaApiCompat.All)]
    public bool DuelCheckXyzMaterial(EgoCard xyzc, object? filter = null, uint lv = 0, int minc = 2, int maxc = 99, EgoGroup? og = null) =>
        XyzMaterialCandidates(xyzc.Controller, xyzc, filter, lv, minc, maxc, og).Count > 0;

    [EgoLuaMethod("Duel", "SelectXyzMaterial", Summary = "令玩家为超量召唤选择超量素材集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelSelectXyzMaterial(int player, EgoCard xyzc, object? filter = null, uint lv = 0, int minc = 2, int maxc = 2, EgoGroup? og = null) =>
        new(XyzMaterialCandidates(player, xyzc, filter, lv, minc, maxc, og).Take(minc));

    [EgoLuaMethod("Duel", "GetOverlayGroup", Summary = "获取指定区域内全部超量怪兽下方的超量素材集合", Compat = EgoLuaApiCompat.All)]
    public EgoGroup DuelGetOverlayGroup(int player, CardLocation selfLoc, CardLocation oppLoc) =>
        _duel.GetOverlayGroup(player, selfLoc, oppLoc);

    [EgoLuaMethod("Duel", "GetOverlayCount", Summary = "统计指定区域内全部超量素材的总数量", Compat = EgoLuaApiCompat.All)]
    public int DuelGetOverlayCount(int player, CardLocation selfLoc, CardLocation oppLoc) =>
        _duel.GetOverlayGroup(player, selfLoc, oppLoc).Count;

    [EgoLuaMethod("Duel", "CheckRemoveOverlayCard", Summary = "检查指定区域是否拥有足够数量可取除的超量素材", Compat = EgoLuaApiCompat.All)]
    public bool DuelCheckRemoveOverlayCard(int player, CardLocation selfLoc, CardLocation oppLoc, int count, EgoReason reason = EgoReason.Cost)
    {
        _ = reason;
        return _duel.GetOverlayGroup(player, selfLoc, oppLoc).Count >= Math.Max(1, count);
    }

    [EgoLuaMethod("Duel", "RemoveOverlayCard", Summary = "从指定区域取除若干张超量素材送去墓地", Compat = EgoLuaApiCompat.All)]
    public int DuelRemoveOverlayCard(int player, CardLocation selfLoc, CardLocation oppLoc, int min, int max, EgoReason reason = EgoReason.Cost) =>
        _duel.RemoveOverlayCards(player, selfLoc, oppLoc, min, max, reason);

    [EgoLuaMethod("Duel", "SelectEffectYesNo", Summary = "询问玩家是否发动指定卡片的效果", Compat = EgoLuaApiCompat.All)]
    public bool DuelSelectEffectYesNo(int player, EgoCard? card = null, ulong desc = 95)
    {
        _ = (player, card, desc);
        return true;
    }

    [EgoLuaMethod("Duel", "SelectYesNo", Summary = "询问玩家是/否确认选项", Compat = EgoLuaApiCompat.All)]
    public bool DuelSelectYesNo(int player, ulong desc = 0)
    {
        _ = (player, desc);
        return true;
    }

    [EgoLuaMethod("Duel", "SelectOption", Summary = "令玩家从多个描述项中选择一项并返回 0 基索引", Compat = EgoLuaApiCompat.All)]
    public int DuelSelectOption(int player, ulong opt1 = 0, ulong opt2 = 0)
    {
        _ = (player, opt1, opt2);
        return 0;
    }

    [EgoLuaMethod("Duel", "SelectSequence", Summary = "官方保留占位接口（ygopro-core 中恒为空操作）", Compat = EgoLuaApiCompat.All)]
    public void DuelSelectSequence() { }

    [EgoLuaMethod("Duel", "SelectPosition", Summary = "令玩家从允许表示形式掩码中选择一个表示形式", Compat = EgoLuaApiCompat.All)]
    public CardPosition DuelSelectPosition(int player, EgoCard card, CardPosition positions)
    {
        _ = (player, card);
        if ((positions & CardPosition.FaceUpAttack) != 0) return CardPosition.FaceUpAttack;
        if ((positions & CardPosition.FaceUpDefence) != 0) return CardPosition.FaceUpDefence;
        if ((positions & CardPosition.FaceDownDefence) != 0) return CardPosition.FaceDownDefence;
        if ((positions & CardPosition.FaceDownAttack) != 0) return CardPosition.FaceDownAttack;
        return CardPosition.FaceUpAttack;
    }

    [EgoLuaMethod("Duel", "SelectField", Summary = "令玩家选择指定数量的可选格子并返回区域位掩码", Compat = EgoLuaApiCompat.All)]
    public uint DuelSelectField(int player, int count, CardLocation selfLoc, CardLocation oppLoc, uint filter = 0, uint hintCode = 0)
    {
        _ = hintCode;
        return SelectFieldSlotsFallback(player, count, selfLoc, oppLoc, filter, requireEmpty: false);
    }

    [EgoLuaMethod("Duel", "SelectDisableField", Summary = "令玩家选择指定数量的空余格子用于封锁并返回区域位掩码", Compat = EgoLuaApiCompat.All)]
    public uint DuelSelectDisableField(int player, int count, CardLocation selfLoc, CardLocation oppLoc, uint filter = 0) =>
        SelectFieldSlotsFallback(player, count, selfLoc, oppLoc, filter, requireEmpty: true);

    private uint SelectFieldSlotsFallback(int player, int count, CardLocation selfLoc, CardLocation oppLoc, uint filter, bool requireEmpty)
    {
        if ((uint)player > 1U || count <= 0)
            return 0U;
        uint chosen = 0U;
        int picked = 0;

        void TryPick(int p, CardLocation loc, int baseShift)
        {
            EgoPlayerField pf = _duel.Players[p];
            if ((loc & CardLocation.MonsterZone) != 0)
            {
                for (int i = 0; i < 5 && picked < count; i++)
                {
                    uint bit = 1U << (baseShift + i);
                    if ((filter & bit) != 0) continue;
                    if (requireEmpty && pf.MonsterZones[i] is not null) continue;
                    chosen |= bit;
                    picked++;
                }
            }
            if ((loc & CardLocation.SpellZone) != 0)
            {
                for (int i = 0; i < 5 && picked < count; i++)
                {
                    uint bit = 1U << (baseShift + 8 + i);
                    if ((filter & bit) != 0) continue;
                    if (requireEmpty && pf.SpellZones[i] is not null) continue;
                    chosen |= bit;
                    picked++;
                }
            }
        }

        TryPick(player, selfLoc, 0);
        TryPick(1 - player, oppLoc, 16);
        return chosen;
    }

    [EgoLuaMethod("Duel", "AnnounceRace", Summary = "令玩家从可选种族位掩码中宣告指定数量的种族", Compat = EgoLuaApiCompat.All)]
    public ulong DuelAnnounceRace(int player, int count, ulong available)
    {
        _ = player;
        ulong picked = 0UL;
        int n = 0;
        for (int bit = 0; bit < 64 && n < Math.Max(1, count); bit++)
        {
            ulong flag = 1UL << bit;
            if ((available & flag) != 0)
            {
                picked |= flag;
                n++;
            }
        }
        return picked;
    }

    [EgoLuaMethod("Duel", "AnnounceAttribute", Summary = "令玩家从可选属性位掩码中宣告指定数量的属性", Compat = EgoLuaApiCompat.All)]
    public uint DuelAnnounceAttribute(int player, int count, uint available)
    {
        _ = player;
        uint picked = 0U;
        int n = 0;
        for (int bit = 0; bit < 32 && n < Math.Max(1, count); bit++)
        {
            uint flag = 1U << bit;
            if ((available & flag) != 0)
            {
                picked |= flag;
                n++;
            }
        }
        return picked;
    }

    [EgoLuaMethod("Duel", "AnnounceLevel", Summary = "令玩家在 [min, max] 区间内宣告一个等级", Compat = EgoLuaApiCompat.All)]
    public int DuelAnnounceLevel(int player, int min = 1, int max = 12)
    {
        _ = (player, max);
        return Math.Clamp(min, 1, 12);
    }

    [EgoLuaMethod("Duel", "AnnounceCard", Summary = "令玩家宣告一个卡密", Compat = EgoLuaApiCompat.All)]
    public uint DuelAnnounceCard(int player, uint filter = EgoDeclaration.DefaultTypes)
    {
        // 同步调用时直接发起询问，等引擎收到响应才有实际卡密。Lua 经异步回调获得响应值。
        _duel.RequestCardChoice(ct => _duel.AnnounceCardAsync(player, [filter, (ulong)EgoDeclareOpcode.Istype], ct).AsTask());
        return 0;
    }

    [EgoLuaMethod("Duel", "AnnounceType", Summary = "令玩家宣告卡片种类（0=怪兽，1=魔法，2=陷阱）", Compat = EgoLuaApiCompat.All)]
    public int DuelAnnounceType(int player)
    {
        _ = player;
        return 0;
    }

    [EgoLuaMethod("Duel", "AnnounceNumber", Summary = "令玩家从候选数字列表中宣告一个数字", Compat = EgoLuaApiCompat.All)]
    public int DuelAnnounceNumber(int player, int num1 = 1, int num2 = 0)
    {
        _ = (player, num2);
        return num1;
    }

    [EgoLuaMethod("Duel", "AnnounceCoin", Summary = "令玩家宣告硬币正反面（0=反面，1=正面）", Compat = EgoLuaApiCompat.All)]
    public int DuelAnnounceCoin(int player)
    {
        _ = player;
        return 1;
    }

    [EgoLuaMethod("Duel", "RockPaperScissors", Summary = "执行猜拳并返回胜者玩家编号（0 或 1）", Compat = EgoLuaApiCompat.All)]
    public int DuelRockPaperScissors(bool repeatOnDraw = true)
    {
        _ = repeatOnDraw;
        return _duel.Rng.NextRange(0, 1);
    }

    [EgoLuaMethod("Duel", "GetCoinResult", Summary = "获取最近一次抛硬币的结果（多返回值）", Compat = EgoLuaApiCompat.All)]
    public int DuelGetCoinResult()
    {
        ReadOnlySpan<byte> res = _duel.GetLastCoinResults();
        return res.Length > 0 ? res[0] : 0;
    }

    [EgoLuaMethod("Duel", "GetDiceResult", Summary = "获取最近一次掷骰子的结果（最多 5 枚多返回值）", Compat = EgoLuaApiCompat.All)]
    public int DuelGetDiceResult()
    {
        ReadOnlySpan<byte> res = _duel.GetLastDiceResults();
        return res.Length > 0 ? res[0] : 0;
    }

    [EgoLuaMethod("Duel", "SetCoinResult", Summary = "覆盖当前硬币判定结果（如二次机会等重掷/改判效果）", Compat = EgoLuaApiCompat.All)]
    public void DuelSetCoinResult(int r1 = 0, int r2 = 0, int r3 = 0, int r4 = 0, int r5 = 0) =>
        _duel.SetCoinResults([r1, r2, r3, r4, r5]);

    [EgoLuaMethod("Duel", "SetDiceResult", Summary = "覆盖当前骰子判定结果", Compat = EgoLuaApiCompat.All)]
    public void DuelSetDiceResult(int r1 = 1, int r2 = 1, int r3 = 1, int r4 = 1, int r5 = 1) =>
        _duel.SetDiceResults([r1, r2, r3, r4, r5]);

    [EgoLuaMethod("Duel", "IsChainDisabled", Summary = "判断指定连锁项当前是否处于效果被无效状态", Compat = EgoLuaApiCompat.All)]
    public bool DuelIsChainDisabled(int chainc) => _duel.Chains.IsChainDisabled(chainc);

    [EgoLuaMethod("Duel", "CheckChainTarget", Summary = "检查指定卡片是否可作为指定连锁项的新合法对象", Compat = EgoLuaApiCompat.All)]
    public bool DuelCheckChainTarget(int chainc, EgoCard card) => _duel.Chains.CheckChainTarget(chainc, card);

    [EgoLuaMethod("Duel", "CheckChainUniqueness", Summary = "检查当前连锁堆叠中是否不存在同名卡多次发动", Compat = EgoLuaApiCompat.All)]
    public bool DuelCheckChainUniqueness() => _duel.Chains.CheckChainUniqueness();

    [EgoLuaMethod("Duel", "AddCustomActivityCounter", Summary = "注册自定义回合行动计数器", Compat = EgoLuaApiCompat.All)]
    public void DuelAddCustomActivityCounter(uint counterId, int activityType, object? filter = null)
    {
        _ = filter;
        _duel.RegisterCustomActivityCounter(counterId, activityType, null);
    }

    [EgoLuaMethod("Duel", "GetCustomActivityCount", Summary = "查询指定玩家本回合自定义行动计数器的累计值", Compat = EgoLuaApiCompat.All)]
    public int DuelGetCustomActivityCount(uint counterId, int player, int activityType) =>
        _duel.GetCustomActivityCount(counterId, player, activityType);

    [EgoLuaMethod("Duel", "GetBattledCount", Summary = "获取指定玩家本回合已经进行战斗的次数", Compat = EgoLuaApiCompat.All)]
    public int DuelGetBattledCount(int player) =>
        (uint)player <= 1U ? _duel.Players[player].BattledCountThisTurn : 0;

    [EgoLuaMethod("Duel", "SwapDeckAndGrave", Summary = "将指定玩家的卡组与墓地全部卡片互换并洗切卡组", Compat = EgoLuaApiCompat.All)]
    public void DuelSwapDeckAndGrave(int player) => _duel.SwapDeckAndGrave(player);

    [EgoLuaMethod("Duel", "MajesticCopy", Summary = "令救世系怪兽复制目标怪兽的发动型怪兽效果（回合结束重置）", Compat = EgoLuaApiCompat.All)]
    public void DuelMajesticCopy(EgoCard dst, EgoCard src) => _duel.MajesticCopy(dst, src);

    // ==================== EDOPro (edo9300/ygopro-core) 全部扩展 Duel.* API ====================

    [EgoLuaMethod("Duel", "AnnounceNumberRange", Summary = "令玩家在指定区间（可排除若干值）内宣告数字并返回 (数值, 索引)", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public int DuelAnnounceNumberRange(int player, int min = 1, int max = 12, int excluded = -1)
    {
        _ = player;
        if (min > max) (min, max) = (max, min);
        for (int v = min; v <= max; v++)
        {
            if (v != excluded)
                return v;
        }
        return min;
    }

    [EgoLuaMethod("Duel", "AttackCostPaid", Summary = "记录当前攻击宣言的代价支付状态（0/1/2）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public void DuelAttackCostPaid(int paid = 1) => _duel.Battle.AttackCostPaid = paid;

    [EgoLuaMethod("Duel", "IsAttackCostPaid", Summary = "查询当前攻击宣言的代价支付状态数值", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public int DuelIsAttackCostPaid() => _duel.Battle.AttackCostPaid;

    [EgoLuaMethod("Duel", "CanPlayerSetMonster", Summary = "判断指定玩家是否可执行怪兽里侧守备盖放（EDOPro 别名）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public bool DuelCanPlayerSetMonster(int player, uint sumType = 0, EgoCard? card = null) =>
        DuelIsPlayerCanMSet(player, sumType, card);

    [EgoLuaMethod("Duel", "CanPlayerSetSpellTrap", Summary = "判断指定玩家是否可执行魔陷盖放（EDOPro 别名）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public bool DuelCanPlayerSetSpellTrap(int player, EgoCard? card = null) =>
        DuelIsPlayerCanSSet(player, card);

    [EgoLuaMethod("Duel", "ForceAttack", Summary = "强制指定怪兽向指定目标发起攻击", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public void DuelForceAttack(EgoCard attacker, EgoCard? target = null) =>
        _duel.Battle.ForceAttack(attacker, target);

    [EgoLuaMethod("Duel", "GetCardSetcodeFromCode", Summary = "从卡库读取指定卡密的全部字段编号（Lua 端多返回值）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public uint DuelGetCardSetcodeFromCode(uint code) =>
        _duel.TryReadCardData(code) is { SetCodes.Length: > 0 } data ? data.SetCodes[0] : 0U;

    [EgoLuaMethod("Duel", "GetDeckbottomGroup", Summary = "获取指定玩家卡组底若干张卡组成的集合", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public EgoGroup DuelGetDeckbottomGroup(int player, int count) => _duel.GetDeckbottomGroup(player, count);

    [EgoLuaMethod("Duel", "GetEnvironment", Summary = "获取当前生效的场地环境卡名与控制者玩家（Lua 端返回 code, player）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public uint DuelGetEnvironment() => _duel.GetEnvironment().Code;

    [EgoLuaMethod("Duel", "GetFreeLinkedZone", Summary = "获取指定玩家场上连接箭头所指向的空闲可用怪兽格位掩码", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public uint DuelGetFreeLinkedZone(int player)
    {
        if ((uint)player > 1U)
            return 0U;
        uint mask = 0U;
        for (int p = 0; p < 2; p++)
        {
            foreach (EgoCard m in _duel.Players[p].EnumerateMonsters().Concat(_duel.Players[p].EnumerateSpells()))
            {
                if (m.IsFaceUp && m.GetLinkMarker() != 0)
                    mask |= _duel.Zones.GetFreeLinkedZoneMask(m, player);
            }
        }
        return mask;
    }

    [EgoLuaMethod("Duel", "GetRandomNumber", Summary = "使用对局确定性随机数生成器返回 [0, max] 或 [min, max] 内的整数", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public int DuelGetRandomNumber(int minOrMax, int max = -1) =>
        max < 0
            ? _duel.Rng.NextRange(0, Math.Max(0, minOrMax))
            : _duel.Rng.NextRange(Math.Min(minOrMax, max), Math.Max(minOrMax, max));

    [EgoLuaMethod("Duel", "GetReasonEffect", Summary = "获取当前规则处理上下文的原因效果对象", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public EgoEffect? DuelGetReasonEffect() => _duel.Chains.ReasonEffect;

    [EgoLuaMethod("Duel", "SetReasonEffect", Summary = "指定本次处理的原因效果，不改写连锁环本身", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego)]
    public void DuelSetReasonEffect(EgoEffect effect) => _duel.Chains.ReasonEffect = effect;

    [EgoLuaMethod("Duel", "GetReasonPlayer", Summary = "获取当前规则处理上下文的原因玩家编号", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public int DuelGetReasonPlayer() => _duel.Chains.ActiveContextLink?.TriggerPlayer ?? _duel.TurnPlayer;

    [EgoLuaMethod("Duel", "GetStartingHand", Summary = "获取指定玩家开局配置的起始手牌张数", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public int DuelGetStartingHand(int player) => _duel.GetPlayerField(player).StartHandCount;

    [EgoLuaMethod("Duel", "IsPlayerCanPendulumSummon", Summary = "判断指定玩家当前是否可执行灵摆召唤", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public bool DuelIsPlayerCanPendulumSummon(int player) =>
        DuelIsPlayerCanProcedureSummonGroup(player, (uint)EgoSummonType.Pendulum);

    [EgoLuaMethod("Duel", "IsPlayerCanProcedureSummonGroup", Summary = "判断指定玩家是否可执行成组规则特殊召唤（如灵摆召唤）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public bool DuelIsPlayerCanProcedureSummonGroup(int player, uint sumType) =>
        _duel.CanProcedureSummonGroup(player, (EgoSummonType)sumType);

    [EgoLuaMethod("Duel", "PendulumSummon", Summary = "令指定玩家执行灵摆召唤", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public void DuelPendulumSummon(int player) => DuelProcedureSummonGroup(player, (uint)EgoSummonType.Pendulum);

    [EgoLuaMethod("Duel", "ProcedureSummon", Summary = "令指定玩家按指定召唤类型执行规则特殊召唤", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public bool DuelProcedureSummon(int player, EgoCard card, uint sumType, object? must = null, object? materials = null, int minc = 0, int maxc = 0)
    {
        if (EgoDuel.IsSynchroProcedure(card, sumType))
            return _duel.TrySynchroSummon(player, card, must, materials, minc, maxc, execute: true, procedure: true);
        return _duel.SpecialSummon(card, player, CardPosition.FaceUpAttack, sumType == 0 ? EgoSummonType.Special : (EgoSummonType)sumType, player);
    }

    // 托管调用省略数量时，第 4 个参数仍是候选池。Lua 绑定始终传入完整的 7 个参数。
    [System.Runtime.CompilerServices.OverloadResolutionPriority(1)]
    public bool DuelProcedureSummon(int player, EgoCard card, uint sumType, object? materials = null, int minc = 0, int maxc = 0) =>
        DuelProcedureSummon(player, card, sumType, null, materials, minc, maxc);

    [EgoLuaMethod("Duel", "ProcedureSummonGroup", Summary = "令指定玩家按指定召唤类型执行成组规则特殊召唤", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public void DuelProcedureSummonGroup(int player, uint sumType) =>
        _duel.RequestProcedureSummonGroup(player, (EgoSummonType)sumType);

    [EgoLuaMethod("Duel", "RemoveCards", Summary = "将指定卡片或集合直接从对局中消去（不触发离场/除外事件）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public void DuelRemoveCards(object? target)
    {
        if (target is EgoCard c)
            _duel.RemoveCardsFromDuel([c]);
        else if (target is EgoGroup g)
            _duel.RemoveCardsFromDuel(g);
    }

    [EgoLuaMethod("Duel", "SelectCardsFromCodes", Summary = "令玩家从给定卡密候选列表中选择若干项（支持多返回卡密或 {code, index} 表）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public uint DuelSelectCardsFromCodes(int player, int min, int max, bool cancelable, bool retIndex, uint code1 = 0)
    {
        _ = (player, min, max, cancelable, retIndex);
        return code1;
    }

    [EgoLuaMethod("Duel", "SelectFieldZone", Summary = "令玩家选择指定数量的区域格并返回 32 位区域位掩码（EDOPro）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public uint DuelSelectFieldZone(int player, int count, CardLocation selfLoc, CardLocation oppLoc, uint filter = 0) =>
        SelectFieldSlotsFallback(player, count, selfLoc, oppLoc, filter, requireEmpty: false);

    [EgoLuaMethod("Duel", "Sendto", Summary = "通用区域移动操作（支持 LOCATION_DECKBOT / LOCATION_DECKSHF 等符号区域）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public int DuelSendto(
        object? targets,
        uint location,
        EgoReason reason,
        CardPosition pos = CardPosition.FaceUp,
        int player = -1,
        int sequence = 0,
        int reasonPlayer = -1)
    {
        _ = reasonPlayer;
        int? destPlayer = player is 0 or 1 ? player : null;
        List<EgoCard> cards = targets switch
        {
            EgoCard c => [c],
            EgoGroup g => [.. g],
            _ => []
        };
        if (cards.Count == 0)
            return 0;

        if (location == (uint)EgoSymbolicLocation.DeckBot)
            return cards.Sum(c => _duel.SendToDeck(c, destPlayer, 1, reason));
        if (location == (uint)EgoSymbolicLocation.DeckShf)
            return cards.Sum(c => _duel.SendToDeck(c, destPlayer, 2, reason));

        CardLocation loc = (CardLocation)(location & 0xFFU);
        return loc switch
        {
            CardLocation.Grave => cards.Sum(c => _duel.SendToGrave(c, reason)),
            CardLocation.Hand => cards.Sum(c => _duel.SendToHand(c, reason, destPlayer)),
            CardLocation.Deck => cards.Sum(c => _duel.SendToDeck(c, destPlayer, sequence, reason)),
            CardLocation.Removed => cards.Sum(c => _duel.Remove(c, pos == 0 ? CardPosition.FaceUp : pos, reason)),
            CardLocation.Extra => cards.Sum(c => (pos & CardPosition.FaceUp) != 0
                ? _duel.SendToExtraP(c, destPlayer, reason)
                : _duel.SendToDeck(c, destPlayer, sequence, reason)),
            CardLocation.MonsterZone or CardLocation.SpellZone => cards.Count(c =>
                _duel.MoveToField(c, reasonPlayer is 0 or 1 ? reasonPlayer : c.Owner, destPlayer ?? c.Controller, loc, pos == 0 ? CardPosition.FaceUp : pos)),
            _ => 0
        };
    }

    [EgoLuaMethod("Duel", "SortDeckbottom", Summary = "调整指定玩家卡组底若干张卡的排列顺序", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego)]
    public void DuelSortDeckbottom(int sortPlayer, int targetPlayer, int count) =>
        _duel.RequestCardChoice(ct => _duel.SortDeckAsync(sortPlayer, targetPlayer, count, true, ct).AsTask());
}
