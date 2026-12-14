using System.Text;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Scripting;

/// <summary>各字段对应原生 OCG 的回调阶段。这里的 Lua 片段只来自内置模板和校验过的数值。</summary>
internal sealed record EgoLuaComponent(
    string? Condition = null,
    string? CostCheck = null,
    string? Cost = null,
    string? CostKey = null,
    string? TargetCheck = null,
    string? CheckCard = null,
    string? OnTarget = null,
    string? Operation = null,
    EgoEffectCategory Category = 0,
    string? Filter = null)
{
    // 命名延后到整张卡展开之后，跨文件引用的组件也能复用相同的筛选函数。
    internal EgoLuaComponent BindFilter(string name) => this with
    {
        Condition = Condition?.Replace("$filter", name),
        CostCheck = CostCheck?.Replace("$filter", name),
        Cost = Cost?.Replace("$filter", name),
        TargetCheck = TargetCheck?.Replace("$filter", name),
        CheckCard = CheckCard?.Replace("$filter", name),
        OnTarget = OnTarget?.Replace("$filter", name),
        Operation = Operation?.Replace("$filter", name)
    };

    internal static EgoLuaComponent Action(IEgoCardAction action, EgoEffectCategory category = 0)
    {
        StringBuilder text = new();
        action.EmitLua(text);
        return new(Operation: text.ToString().ReplaceLineEndings("\n").Replace("\n\t", "\n").Trim(), Category: category);
    }
}

internal sealed record EgoLuaEffect(EgoEffectBlueprint Header, IReadOnlyList<EgoLuaComponent> Parts)
{
    public int? StringIndex { get; init; }
    public int? CountIndex { get; init; }
    public uint? ClassicCountCode { get; init; }
    public uint? SelfTiming { get; init; }
    public uint? OpponentTiming { get; init; }
    public EgoEffectCategory ExtraCategories { get; init; }
    public bool HasCondition => Header.Conditions.Count > 0 || Parts.Any(p => p.Condition != null);
    public bool HasCost => Header.CostActions.Count > 0 || Parts.Any(p => p.Cost != null);
    public bool HasOperation => Header.OperationActions.Count > 0 || Parts.Any(p => p.Operation != null);
    public EgoEffectCategory Categories => Parts.Aggregate(ExtraCategories, (value, p) => value | p.Category);

    public void EmitTarget(StringBuilder sb)
    {
        var target = Parts.SingleOrDefault(p => p.CheckCard != null);
        if (target != null)
            sb.Append("\tif chkc then return ").Append(target.CheckCard).AppendLine(" end");
        sb.AppendLine("\tif chk==0 then");
        foreach (var part in Parts)
            if (part.TargetCheck != null)
                sb.Append("\t\tif not (").Append(part.TargetCheck).AppendLine(") then return false end");
        sb.AppendLine("\t\treturn true");
        sb.AppendLine("\tend");
        foreach (var part in Parts)
            if (part.OnTarget != null)
                sb.Append('\t').AppendLine(part.OnTarget.ReplaceLineEndings(Environment.NewLine + "\t"));
    }
}

internal sealed record EgoLuaCard(uint CardCode, string? CardName)
{
    public List<EgoLuaEffect> Effects { get; } = [];
}
