using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Scripting;

public sealed partial class EgoLuaBridge
{
    // ==================== Group 库 ====================

    [EgoLuaMethod("Group", "CreateGroup", Summary = "创建一个空的卡片集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = false)]
    public EgoGroup GroupCreateGroup() => new();

    [EgoLuaMethod("Group", "FromCards", Summary = "由单张或若干张卡构建卡片集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = false)]
    public EgoGroup GroupFromCards(EgoCard? card = null) => card is not null ? new EgoGroup([card]) : new EgoGroup();

    [EgoLuaMethod("Group", "GetCount", Summary = "获取集合内的卡片数量", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public int GroupGetCount(EgoGroup g) => g.Count;

    [EgoLuaMethod("Group", "AddCard", Summary = "向集合添加卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void GroupAddCard(EgoGroup g, EgoCard c) => g.AddCard(c);

    [EgoLuaMethod("Group", "RemoveCard", Summary = "从集合移除卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool GroupRemoveCard(EgoGroup g, EgoCard c) => g.RemoveCard(c);

    [EgoLuaMethod("Group", "Clear", Summary = "清空集合内的所有卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void GroupClear(EgoGroup g) => g.Clear();

    [EgoLuaMethod("Group", "KeepAlive", Summary = "保持集合跨阶段存活（托管 GC 自动管理，空操作兼容）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void GroupKeepAlive(EgoGroup g) { _ = g; }

    [EgoLuaMethod("Group", "DeleteGroup", Summary = "释放集合（托管 GC 自动管理，空操作兼容）", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void GroupDeleteGroup(EgoGroup g) => g.Clear();

    [EgoLuaMethod("Group", "Clone", Summary = "克隆当前卡片集合", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup GroupClone(EgoGroup g) => g.Clone();

    [EgoLuaMethod("Group", "GetFirst", Summary = "重置迭代游标并返回首张卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoCard? GroupGetFirst(EgoGroup g) => g.GetFirst();

    [EgoLuaMethod("Group", "GetNext", Summary = "推进迭代游标并返回下一张卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoCard? GroupGetNext(EgoGroup g) => g.GetNext();

    [EgoLuaMethod("Group", "Merge", Summary = "合并另一集合的所有卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void GroupMerge(EgoGroup g, EgoGroup other) => g.Merge(other);

    [EgoLuaMethod("Group", "Sub", Summary = "从当前集合剔除另一集合的卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public void GroupSub(EgoGroup g, EgoGroup other) => g.Sub(other);

    [EgoLuaMethod("Group", "IsContains", Summary = "判断集合是否包含指定卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool GroupIsContains(EgoGroup g, EgoCard c) => g.Contains(c);

    [EgoLuaMethod("Group", "Includes", Summary = "判断当前集合是否为指定子集的超集（EDOPro Group.Includes）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public bool GroupIncludes(EgoGroup g, EgoGroup subset) => g.Includes(subset);

    [EgoLuaMethod("Group", "TakeatPos", Summary = "按索引取出并移除指定位置的卡片（EDOPro Group.TakeatPos）", Compat = EgoLuaApiCompat.Edo | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public EgoCard? GroupTakeatPos(EgoGroup g, int index) => g.TakeAt(index);

    [EgoLuaMethod("Group", "Equal", Summary = "判断两个集合是否包含完全相同的卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public bool GroupEqual(EgoGroup g, EgoGroup other) => g.Count == other.Count && g.Includes(other);

    [EgoLuaMethod("Group", "RandomSelect", Summary = "从集合中随机抽取指定数量的卡片", Compat = EgoLuaApiCompat.All, IsInstanceMethod = true)]
    public EgoGroup GroupRandomSelect(EgoGroup g, int player, int count)
    {
        List<EgoCard> pool = [.. g];
        _duel.Rng.Shuffle(pool);
        EgoGroup res = new();
        for (int i = 0; i < Math.Min(count, pool.Count); i++)
            res.AddCard(pool[i]);
        _ = player;
        return res;
    }
}
