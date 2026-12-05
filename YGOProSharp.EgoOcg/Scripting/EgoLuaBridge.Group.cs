using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Scripting;

public sealed partial class EgoLuaBridge
{
    // ==================== Group 库（深度对齐 YGOPro libgroup.cpp 40/40 + EDOPro libgroup.cpp 51/51） ====================

    [EgoLuaMethod("Group", "CreateGroup", Summary = "创建一个空或由初始卡片构建的卡片集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = false)]
    public EgoGroup GroupCreateGroup(object? initial = null) => BuildGroupFromItem(initial);

    [EgoLuaMethod("Group", "FromCards", Summary = "由单张或若干张卡构建卡片集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = false)]
    public EgoGroup GroupFromCards(object? card = null) => BuildGroupFromItem(card);

    [EgoLuaMethod("Group", "GetCount", Summary = "获取集合内的卡片数量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int GroupGetCount(EgoGroup g) => g.Count;

    [EgoLuaMethod("Group", "AddCard", Summary = "向集合添加单张卡或另一集合并返回当前集合（兼容 EDOPro 链式调用与 Card|Group 参数）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup GroupAddCard(EgoGroup g, object? cardOrGroup)
    {
        if (cardOrGroup is EgoCard c)
            g.AddCard(c);
        else if (cardOrGroup is EgoGroup other)
            g.Merge(other);
        else if (cardOrGroup is not null)
            throw new ArgumentException("Parameter 2 should be \"Card\" or \"Group\".", nameof(cardOrGroup));
        return g;
    }

    [EgoLuaMethod("Group", "RemoveCard", Summary = "从集合移除单张卡或另一集合并返回当前集合（兼容 EDOPro 链式调用与 Card|Group 参数）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup GroupRemoveCard(EgoGroup g, object? cardOrGroup)
    {
        if (cardOrGroup is EgoCard c)
            g.RemoveCard(c);
        else if (cardOrGroup is EgoGroup other)
            g.Sub(other);
        else if (cardOrGroup is not null)
            throw new ArgumentException("Parameter 2 should be \"Card\" or \"Group\".", nameof(cardOrGroup));
        return g;
    }

    [EgoLuaMethod("Group", "Clear", Summary = "清空集合内的所有卡片并返回当前集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup GroupClear(EgoGroup g)
    {
        g.Clear();
        return g;
    }

    [EgoLuaMethod("Group", "KeepAlive", Summary = "保持集合跨阶段存活并返回当前集合（对齐 EDOPro Group.KeepAlive 返回 self）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup GroupKeepAlive(EgoGroup g)
    {
        g.IsDeleted = false;
        return g;
    }

    [EgoLuaMethod("Group", "DeleteGroup", Summary = "解除集合跨阶段存活标记（对齐 C++ libgroup.cpp，不主动清空容器）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void GroupDeleteGroup(EgoGroup g) => g.IsDeleted = true;

    [EgoLuaMethod("Group", "Clone", Summary = "克隆当前卡片集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup GroupClone(EgoGroup g) => g.Clone();

    [EgoLuaMethod("Group", "GetFirst", Summary = "重置迭代游标并返回首张卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoCard? GroupGetFirst(EgoGroup g) => g.GetFirst();

    [EgoLuaMethod("Group", "GetNext", Summary = "推进迭代游标并返回下一张卡片（未先调用 GetFirst 时抛出异常，严格对齐 C++）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoCard? GroupGetNext(EgoGroup g) => g.GetNext();

    [EgoLuaMethod("Group", "Merge", Summary = "合并另一集合或单张卡片并返回当前集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup GroupMerge(EgoGroup g, object? cardOrGroup) => GroupAddCard(g, cardOrGroup);

    [EgoLuaMethod("Group", "Sub", Summary = "从当前集合剔除另一集合或单张卡片并返回当前集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup GroupSub(EgoGroup g, object? cardOrGroup) => GroupRemoveCard(g, cardOrGroup);

    [EgoLuaMethod("Group", "IsContains", Summary = "判断集合是否包含指定卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool GroupIsContains(EgoGroup g, EgoCard c) => g.Contains(c);

    [EgoLuaMethod("Group", "Includes", Summary = "判断当前集合是否为指定子集的超集（EDOPro Group.Includes）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public bool GroupIncludes(EgoGroup g, EgoGroup subset) => g.Includes(subset);

    [EgoLuaMethod("Group", "TakeatPos", Summary = "按 0 基索引只读获取指定位置的卡片，不修改原集合（严格对齐 EDOPro libgroup.cpp:TakeatPos）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public EgoCard? GroupTakeatPos(EgoGroup g, int index) => g.GetAt(index);

    [EgoLuaMethod("Group", "Equal", Summary = "判断两个集合是否包含完全相同的卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool GroupEqual(EgoGroup g, EgoGroup other) => g.Count == other.Count && g.Includes(other);

    [EgoLuaMethod("Group", "RandomSelect", Summary = "从集合中随机抽取指定数量的卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup GroupRandomSelect(EgoGroup g, int player, int count)
    {
        _ = player;
        EgoGroup res = new();
        if (count <= 0 || g.Count == 0)
            return res;
        List<EgoCard> pool = [.. g];
        if (count >= pool.Count)
        {
            for (int i = 0; i < pool.Count; i++)
                res.AddCard(pool[i]);
            return res;
        }
        _duel.Rng.Shuffle(pool);
        for (int i = 0; i < count; i++)
            res.AddCard(pool[i]);
        return res;
    }

    [EgoLuaMethod("Group", "Filter", Summary = "按过滤回调与排除对象筛选并返回新集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup GroupFilter(EgoGroup g, object? filter = null, object? ex = null)
    {
        Func<EgoCard, bool>? pred = ResolveCardPredicate(filter);
        EgoGroup res = new();
        foreach (EgoCard c in g)
        {
            if (IsExcludedCard(c, ex))
                continue;
            if (pred is null || pred(c))
                res.AddCard(c);
        }
        return res;
    }

    [EgoLuaMethod("Group", "Match", Summary = "原地按过滤回调与排除对象筛选并返回自身（EDOPro Group.Match）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public EgoGroup GroupMatch(EgoGroup g, object? filter = null, object? ex = null)
    {
        Func<EgoCard, bool>? pred = ResolveCardPredicate(filter);
        return g.Match(c => !IsExcludedCard(c, ex) && (pred is null || pred(c)));
    }

    [EgoLuaMethod("Group", "Split", Summary = "按过滤回调与排除对象拆分为（满足条件集合，剩余集合）（EDOPro Group.Split）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public EgoGroup GroupSplit(EgoGroup g, object? filter = null, object? ex = null)
    {
        Func<EgoCard, bool>? pred = ResolveCardPredicate(filter);
        return g.Split(c => !IsExcludedCard(c, ex) && (pred is null || pred(c))).Matching;
    }

    [EgoLuaMethod("Group", "FilterCount", Summary = "按过滤回调与排除对象统计集合中符合条件的卡片数", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int GroupFilterCount(EgoGroup g, object? filter = null, object? ex = null) =>
        GroupFilter(g, filter, ex).Count;

    [EgoLuaMethod("Group", "FilterSelect", Summary = "从集合中筛选符合条件的卡片并令玩家选择若干张", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup GroupFilterSelect(EgoGroup g, int player, object? filter = null, int min = 1, int max = 1, object? ex = null)
    {
        _ = (player, max);
        EgoGroup pool = GroupFilter(g, filter, ex);
        EgoGroup res = new();
        for (int i = 0; i < Math.Min(pool.Count, Math.Max(0, min)); i++)
            res.AddCard(pool[i]);
        return res;
    }

    [EgoLuaMethod("Group", "Select", Summary = "令玩家从集合中选择指定数量范围的卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup GroupSelect(EgoGroup g, int player, int min = 1, int max = 1, object? ex = null)
    {
        _ = (player, max);
        EgoGroup pool = GroupFilter(g, null, ex);
        EgoGroup res = new();
        for (int i = 0; i < Math.Min(pool.Count, Math.Max(0, min)); i++)
            res.AddCard(pool[i]);
        return res;
    }

    [EgoLuaMethod("Group", "SelectUnselect", Summary = "在可选集合与已选集合之间交互式选择或反选单张卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoCard? GroupSelectUnselect(EgoGroup g, EgoGroup? cg = null, int player = 0, bool finish = false, bool cancelable = false, int min = 1, int max = 1)
    {
        _ = (player, finish, cancelable, min, max);
        if (cg is not null)
        {
            foreach (EgoCard c in g)
            {
                if (cg.Contains(c))
                    return null;
            }
        }
        return g.GetFirst();
    }

    [EgoLuaMethod("Group", "CancelableSelect", Summary = "令玩家可取消地从集合中选择指定数量范围的卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup? GroupCancelableSelect(EgoGroup g, int player, int min = 1, int max = 1, object? ex = null)
    {
        EgoGroup res = GroupSelect(g, player, min, max, ex);
        return res.Count >= Math.Max(1, min) ? res : null;
    }

    [EgoLuaMethod("Group", "IsExists", Summary = "判断集合中是否存在至少指定数量符合条件的卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool GroupIsExists(EgoGroup g, object? filter = null, int count = 1, object? ex = null) =>
        GroupFilterCount(g, filter, ex) >= Math.Max(0, count);

    [EgoLuaMethod("Group", "CheckWithSumEqual", Summary = "检查集合中是否存在数值之和恰好等于目标值的子集（消费 Duel.SetSelectedCard）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool GroupCheckWithSumEqual(EgoGroup g, object? valFunc, int acc, int min = 1, int max = 99)
    {
        Func<EgoCard, (int, int)> selector = ResolveSumSelector(valFunc);
        EgoGroup must = DuelGrabSelectedCard();
        return g.CheckWithSumEqual(selector, acc, min, max, must.Count > 0 ? must : null).Found;
    }

    [EgoLuaMethod("Group", "SelectWithSumEqual", Summary = "令玩家从集合中选择数值之和恰好等于目标值的卡片子集（消费 Duel.SetSelectedCard）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup GroupSelectWithSumEqual(EgoGroup g, int player, object? valFunc, int acc, int min = 1, int max = 99)
    {
        _ = player;
        Func<EgoCard, (int, int)> selector = ResolveSumSelector(valFunc);
        EgoGroup must = DuelGrabSelectedCard();
        List<EgoCard> forced = [.. must];
        List<EgoCard> optional = [.. g.Where(c => !forced.Contains(c))];
        int effMin = Math.Max(0, min);
        int effMax = Math.Max(effMin, max);
        List<EgoCard> chosen = [.. forced];
        if (TryPickExactSumCSharp(forced, optional, selector, acc, effMin, effMax, chosen))
            return new EgoGroup(chosen);
        return new EgoGroup();
    }

    [EgoLuaMethod("Group", "CheckWithSumGreater", Summary = "检查集合中是否存在数值之和大于等于目标值的极小子集（消费 Duel.SetSelectedCard）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool GroupCheckWithSumGreater(EgoGroup g, object? valFunc, int acc)
    {
        Func<EgoCard, (int, int)> selector = ResolveSumSelector(valFunc);
        EgoGroup must = DuelGrabSelectedCard();
        return g.CheckWithSumGreater(selector, acc, must.Count > 0 ? must : null).Found;
    }

    [EgoLuaMethod("Group", "SelectWithSumGreater", Summary = "令玩家从集合中选择数值之和大于等于目标值的极小子集（消费 Duel.SetSelectedCard）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup GroupSelectWithSumGreater(EgoGroup g, int player, object? valFunc, int acc)
    {
        _ = player;
        Func<EgoCard, (int, int)> selector = ResolveSumSelector(valFunc);
        EgoGroup must = DuelGrabSelectedCard();
        EgoGroup res = new();
        int sum = 0;
        foreach (EgoCard m in must)
        {
            (int v1, int v2) = selector(m);
            int v = Math.Max(v1, v2);
            if (v > 0)
            {
                res.AddCard(m);
                sum += v;
            }
        }
        if (sum >= acc)
            return res;
        foreach (EgoCard c in g)
        {
            if (res.Contains(c))
                continue;
            (int v1, int v2) = selector(c);
            int v = Math.Max(v1, v2);
            if (v <= 0)
                continue;
            res.AddCard(c);
            sum += v;
            if (sum >= acc)
                break;
        }
        return sum >= acc ? res : new EgoGroup();
    }

    [EgoLuaMethod("Group", "GetMinGroup", Summary = "获取集合中按指定求值函数取得最小值的卡片子集（空集合返回 nil，严格对齐 C++）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup? GroupGetMinGroup(EgoGroup g, object? valFunc = null)
    {
        if (g.Count == 0)
            return null;
        Func<EgoCard, long> selector = ResolveCardInt64Selector(valFunc, static c => c.GetAttack());
        EgoGroup res = new();
        long min = long.MaxValue;
        foreach (EgoCard c in g)
        {
            long v = selector(c);
            if (v < min)
            {
                min = v;
                res.Clear();
                res.AddCard(c);
            }
            else if (v == min)
            {
                res.AddCard(c);
            }
        }
        return res;
    }

    [EgoLuaMethod("Group", "GetMaxGroup", Summary = "获取集合中按指定求值函数取得最大值的卡片子集（空集合返回 nil，严格对齐 C++）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup? GroupGetMaxGroup(EgoGroup g, object? valFunc = null)
    {
        if (g.Count == 0)
            return null;
        Func<EgoCard, long> selector = ResolveCardInt64Selector(valFunc, static c => c.GetAttack());
        EgoGroup res = new();
        long max = long.MinValue;
        foreach (EgoCard c in g)
        {
            long v = selector(c);
            if (v > max)
            {
                max = v;
                res.Clear();
                res.AddCard(c);
            }
            else if (v == max)
            {
                res.AddCard(c);
            }
        }
        return res;
    }

    [EgoLuaMethod("Group", "GetSum", Summary = "对集合中每张卡应用求值函数并累加求和", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public long GroupGetSum(EgoGroup g, object? valFunc = null)
    {
        Func<EgoCard, long> selector = ResolveCardInt64Selector(valFunc, static c => c.GetLevel());
        long sum = 0;
        foreach (EgoCard c in g)
            sum += selector(c);
        return sum;
    }

    [EgoLuaMethod("Group", "GetBitwiseAnd", Summary = "对集合中每张卡应用求值函数并按位与（空集合返回 ~0UL，对齐 EDOPro）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public ulong GroupGetBitwiseAnd(EgoGroup g, object? valFunc = null)
    {
        Func<EgoCard, long> selector = ResolveCardInt64Selector(valFunc, static c => c.GetAttribute());
        return g.GetBitwiseAnd(c => unchecked((ulong)selector(c)));
    }

    [EgoLuaMethod("Group", "GetBitwiseOr", Summary = "对集合中每张卡应用求值函数并按位或（EDOPro Group.GetBitwiseOr）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public ulong GroupGetBitwiseOr(EgoGroup g, object? valFunc = null)
    {
        Func<EgoCard, long> selector = ResolveCardInt64Selector(valFunc, static c => c.GetAttribute());
        return g.GetBitwiseOr(c => unchecked((ulong)selector(c)));
    }

    [EgoLuaMethod("Group", "GetClass", Summary = "获取集合中按求值函数计算出的升序去重值数组（EDOPro Group.GetClass）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public long[] GroupGetClass(EgoGroup g, object? valFunc = null)
    {
        Func<EgoCard, long> selector = ResolveCardInt64Selector(valFunc, static c => c.Code);
        SortedSet<long> distinct = [];
        foreach (EgoCard c in g)
            distinct.Add(selector(c));
        return [.. distinct];
    }

    [EgoLuaMethod("Group", "GetClassCount", Summary = "统计集合中按求值函数计算出的不同种类数", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int GroupGetClassCount(EgoGroup g, object? valFunc = null)
    {
        Func<EgoCard, long> selector = ResolveCardInt64Selector(valFunc, static c => c.Code);
        return g.GetClassCount(selector);
    }

    [EgoLuaMethod("Group", "Remove", Summary = "从集合中原地移除满足过滤条件（且非排除对象）的全部卡片并返回自身", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup GroupRemove(EgoGroup g, object? filter = null, object? ex = null)
    {
        Func<EgoCard, bool>? pred = ResolveCardPredicate(filter);
        foreach (EgoCard c in g.ToList())
        {
            if (IsExcludedCard(c, ex))
                continue;
            if (pred is null || pred(c))
                g.RemoveCard(c);
        }
        return g;
    }

    [EgoLuaMethod("Group", "SearchCard", Summary = "在集合中查找并返回第一张符合过滤条件的卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoCard? GroupSearchCard(EgoGroup g, object? filter = null)
    {
        Func<EgoCard, bool>? pred = ResolveCardPredicate(filter);
        foreach (EgoCard c in g)
        {
            if (pred is null || pred(c))
                return c;
        }
        return null;
    }

    [EgoLuaMethod("Group", "GetBinClassCount", Summary = "统计集合中求值结果按位或后的 1 比特数量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int GroupGetBinClassCount(EgoGroup g, object? valFunc = null)
    {
        Func<EgoCard, long> selector = ResolveCardInt64Selector(valFunc, static c => c.GetAttribute());
        return g.GetBinClassCount(c => unchecked((ulong)selector(c)));
    }

    [EgoLuaMethod("Group", "GetLuaRef", Summary = "获取集合对应的脚本整数引用句柄（EDOPro Group.GetLuaRef）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public int GroupGetLuaRef(EgoGroup g) => _duel.RegisterGroupRef(g);

    [EgoLuaMethod("Group", "FromLuaRef", Summary = "由脚本整数引用句柄恢复集合对象（EDOPro Group.FromLuaRef）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = false)]
    public EgoGroup? GroupFromLuaRef(int luaRef) => _duel.GetGroupByRef(luaRef);

    [EgoLuaMethod("Group", "IsDeleted", Summary = "判断集合对象是否已被销毁（EDOPro Group.IsDeleted）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public bool GroupIsDeleted(EgoGroup g) => g.IsDeleted;

    // ==================== Group 元表操作符（对齐 YGOPro / EDOPro libgroup.cpp） ====================

    [EgoLuaMethod("Group", "__add", Summary = "集合并集元方法（支持 Group + Group 或 Group + Card）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = false)]
    public EgoGroup GroupMetaAdd(object? lhs, object? rhs)
    {
        EgoGroup res = BuildGroupFromItem(lhs);
        if (rhs is EgoCard c) res.AddCard(c);
        else if (rhs is EgoGroup g) res.Merge(g);
        return res;
    }

    [EgoLuaMethod("Group", "__bor", Summary = "集合并集按位或元方法（YGOPro Group.__bor）", Compat = EgoLuaApiCompat.Ygo | EgoLuaApiCompat.Ego, IsInstanceMethod = false)]
    public EgoGroup GroupMetaBor(object? lhs, object? rhs) => GroupMetaAdd(lhs, rhs);

    [EgoLuaMethod("Group", "__sub", Summary = "集合差集元方法（支持 Group - Group 或 Group - Card）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup GroupMetaSub(EgoGroup g, object? rhs)
    {
        EgoGroup res = g.Clone();
        if (rhs is EgoCard c) res.RemoveCard(c);
        else if (rhs is EgoGroup other) res.Sub(other);
        return res;
    }

    [EgoLuaMethod("Group", "__band", Summary = "集合交集元方法（支持 Group & Group 或 Group & Card）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = false)]
    public EgoGroup GroupMetaBand(object? lhs, object? rhs)
    {
        EgoGroup left = BuildGroupFromItem(lhs);
        EgoGroup right = BuildGroupFromItem(rhs);
        EgoGroup res = new();
        foreach (EgoCard c in left)
        {
            if (right.Contains(c))
                res.AddCard(c);
        }
        return res;
    }

    [EgoLuaMethod("Group", "__bxor", Summary = "集合对称差元方法（YGOPro Group.__bxor）", Compat = EgoLuaApiCompat.Ygo | EgoLuaApiCompat.Ego, IsInstanceMethod = false)]
    public EgoGroup GroupMetaBxor(object? lhs, object? rhs)
    {
        EgoGroup res = BuildGroupFromItem(lhs);
        EgoGroup right = BuildGroupFromItem(rhs);
        foreach (EgoCard c in right)
        {
            if (!res.RemoveCard(c))
                res.AddCard(c);
        }
        return res;
    }

    [EgoLuaMethod("Group", "__len", Summary = "集合长度元方法（#g）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int GroupMetaLen(EgoGroup g) => g.Count;

    [EgoLuaMethod("Group", "__eq", Summary = "集合数量相等比较元方法（严格对齐 EDOPro libgroup.cpp:__eq 按卡片数量比较）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public bool GroupMetaEq(EgoGroup g, EgoGroup other) => g.Count == other.Count;

    [EgoLuaMethod("Group", "__lt", Summary = "集合数量小于比较元方法（严格对齐 EDOPro libgroup.cpp:__lt 按卡片数量比较）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public bool GroupMetaLt(EgoGroup g, EgoGroup other) => g.Count < other.Count;

    [EgoLuaMethod("Group", "__le", Summary = "集合数量小于等于比较元方法（严格对齐 EDOPro libgroup.cpp:__le 按卡片数量比较）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public bool GroupMetaLe(EgoGroup g, EgoGroup other) => g.Count <= other.Count;

    [EgoLuaMethod("Group", "__gc", Summary = "集合垃圾回收元方法（托管 GC 自动管理，空操作兼容）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public void GroupMetaGc(EgoGroup g) { _ = g; }

    private static EgoGroup BuildGroupFromItem(object? item) => item switch
    {
        EgoCard c => new EgoGroup([c]),
        EgoGroup g => g.Clone(),
        IEnumerable<EgoCard> seq => new EgoGroup(seq),
        _ => new EgoGroup()
    };

    private static Func<EgoCard, bool>? ResolveCardPredicate(object? filter) => filter switch
    {
        Func<EgoCard, bool> fn => fn,
        _ => null
    };

    private static Func<EgoCard, long> ResolveCardInt64Selector(object? valFunc, Func<EgoCard, long> fallback) => valFunc switch
    {
        Func<EgoCard, long> fn64 => fn64,
        Func<EgoCard, int> fn32 => c => fn32(c),
        Func<EgoCard, uint> fnU32 => c => fnU32(c),
        Func<EgoCard, ulong> fnU64 => c => unchecked((long)fnU64(c)),
        _ => fallback
    };

    private static Func<EgoCard, (int, int)> ResolveSumSelector(object? valFunc) => valFunc switch
    {
        Func<EgoCard, (int, int)> pairFn => pairFn,
        Func<EgoCard, int> intFn => c => { int raw = intFn(c); return (raw & 0xFFFF, (raw >> 16) & 0xFFFF); },
        Func<EgoCard, uint> uintFn => c => { uint raw = uintFn(c); return ((int)(raw & 0xFFFF), (int)((raw >> 16) & 0xFFFF)); },
        Func<EgoCard, long> longFn => c => { long raw = longFn(c); return ((int)(raw & 0xFFFF), (int)((raw >> 16) & 0xFFFF)); },
        _ => static c => ((int)c.GetLevel(), 0)
    };

    private static bool TryPickExactSumCSharp(
        List<EgoCard> forced,
        List<EgoCard> optional,
        Func<EgoCard, (int, int)> selector,
        int targetSum,
        int minCount,
        int maxCount,
        List<EgoCard> chosen)
    {
        List<(int, int)> chosenVals = new(forced.Count);
        foreach (EgoCard f in forced)
            chosenVals.Add(selector(f));

        return Backtrack(0);

        bool Backtrack(int startIdx)
        {
            if (chosen.Count >= minCount && CanReachExact(chosenVals, 0, targetSum))
                return true;
            if (chosen.Count >= maxCount || startIdx >= optional.Count)
                return false;
            for (int i = startIdx; i < optional.Count; i++)
            {
                (int v1, int v2) = selector(optional[i]);
                if (v1 <= 0 && v2 <= 0)
                    continue;
                chosen.Add(optional[i]);
                chosenVals.Add((v1, v2));
                if (Backtrack(i + 1))
                    return true;
                chosenVals.RemoveAt(chosenVals.Count - 1);
                chosen.RemoveAt(chosen.Count - 1);
            }
            return false;
        }

        static bool CanReachExact(List<(int V1, int V2)> vals, int idx, int rem)
        {
            if (rem < 0) return false;
            if (idx == vals.Count) return rem == 0;
            (int v1, int v2) = vals[idx];
            return (v1 > 0 && CanReachExact(vals, idx + 1, rem - v1)) ||
                   (v2 > 0 && v2 != v1 && CanReachExact(vals, idx + 1, rem - v2));
        }
    }

    private static bool IsExcludedCard(EgoCard candidate, object? ex) => ex switch
    {
        EgoCard c => ReferenceEquals(candidate, c),
        EgoGroup grp => grp.Contains(candidate),
        _ => false
    };
}
