using System.Globalization;
using System.Text;

namespace YGOProSharp.Host.Services;

public sealed record AmountConstraintDto(int Min, int Max, int Step, int Initial);

public sealed record DiyComponentEntryDto(
    string Id,
    string Slot,
    string Name,
    string Scope,
    string Description,
    AmountConstraintDto? Amount = null);

public sealed record DiyDictionaryDto(string Version, IReadOnlyList<DiyComponentEntryDto> Items);

public sealed record BlueprintBlockArgsDto(int? Amount = null);

public sealed record BlueprintBlockDto(string Id, BlueprintBlockArgsDto? Args = null);

public sealed record BlueprintDto(string DictionaryVersion, uint CardCode, IReadOnlyList<BlueprintBlockDto> Blocks);

public sealed record PreviewRequestDto(string? Source, BlueprintDto? Blueprint, uint? CardCode = null, string? Text = null, string? DictionaryVersion = null);

public sealed record PreviewDiagnosticDto(int? Block, string Message, string Severity);

public sealed record PreviewResponseDto(
    BlueprintDto? Blueprint,
    string Ers,
    string? Lua,
    string Description,
    IReadOnlyList<PreviewDiagnosticDto> Diagnostics);

/// <summary>
/// 组合式制卡组件词典与静态校验/代码生成预览服务（严格遵循 docs/specs/compositional-diy-spec.md）。
/// 绝不在预览阶段执行不受信任的输入脚本，含 Ego 专属钩子或存在错误时禁止静默降级生成伪兼容 Lua。
/// </summary>
public static class DiyBlueprintPreviewService
{
    public const string CurrentVersion = "d1";

    private static readonly AmountConstraintDto LpAmount = new(100, 2000, 100, 500);
    private static readonly AmountConstraintDto BoostAmount = new(100, 2000, 100, 800);
    private static readonly AmountConstraintDto DrawAmount = new(1, 3, 1, 1);

    public static DiyDictionaryDto Dictionary { get; } = new(
        CurrentVersion,
        [
            new("summon", "Condition", "通常召唤成功时", "standard", "这张卡通常召唤成功时，可以发动。"),
            new("special", "Condition", "特殊召唤成功时", "standard", "这张卡特殊召唤成功时，可以发动。"),
            new("pay", "Cost", "支付基本分", "standard", "支付 {amount} LP。", LpAmount),
            new("free", "Cost", "无需代价", "standard", string.Empty),
            new("ally", "Target", "己方表侧怪兽", "standard", "以自己场上 1 只表侧表示怪兽为对象。"),
            new("enemy", "Target", "对方表侧怪兽", "standard", "以对方场上 1 只表侧表示怪兽为对象。"),
            new("none", "Target", "不取对象", "standard", string.Empty),
            new("boost", "Component", "提升攻击力", "standard", "对象的攻击力直到回合结束时上升 {amount}。", BoostAmount),
            new("destroy", "Component", "破坏对象", "standard", "破坏那只怪兽。"),
            new("draw", "Component", "从卡组抽卡", "standard", "自己抽 {amount} 张卡。", DrawAmount),
            new("recover", "Component", "回复基本分", "standard", "自己回复 {amount} LP。", LpAmount),
            new("charge", "Hook", "积累技能能量", "ego", "结算成功后，己方技能能量增加 1。"),
        ]);

    private static readonly Dictionary<string, DiyComponentEntryDto> ById =
        Dictionary.Items.ToDictionary(x => x.Id, StringComparer.Ordinal);

    public static (PreviewResponseDto? Response, int HttpStatus, string? ErrorCode, string? ErrorMessage) Evaluate(PreviewRequestDto request)
    {
        if (string.Equals(request.Source, "ers", StringComparison.Ordinal) ||
            string.Equals(request.Source, "lua", StringComparison.Ordinal))
        {
            if (!string.IsNullOrWhiteSpace(request.DictionaryVersion) &&
                !string.Equals(request.DictionaryVersion, CurrentVersion, StringComparison.Ordinal))
            {
                return (null, StatusCodes.Status409Conflict, "dictionary_version_conflict", $"词典版本不匹配，当前服务端词典为 {CurrentVersion}。");
            }

            if (request.CardCode is not uint code || code == 0)
            {
                return (null, StatusCodes.Status400BadRequest, "invalid_card_code", "脚本反向解析必须提供合法的非零卡号。");
            }

            string rawText = request.Text ?? string.Empty;
            var (parsedBp, parseDiags) = request.Source == "ers"
                ? DiyScriptReverseParser.ParseErs(code, rawText)
                : DiyScriptReverseParser.ParseLua(code, rawText);

            if (parsedBp is null || parseDiags.Any(d => d.Severity == "error"))
            {
                // 不能无损还原时保留原稿并返回 blueprint = null 与诊断，绝不执行输入脚本
                return (new PreviewResponseDto(
                    Blueprint: null,
                    Ers: request.Source == "ers" ? rawText : string.Empty,
                    Lua: request.Source == "lua" ? rawText : null,
                    Description: string.Empty,
                    Diagnostics: parseDiags), StatusCodes.Status200OK, null, null);
            }

            var evaluated = EvaluateBlueprint(parsedBp);
            if (evaluated.Response is PreviewResponseDto resp && resp.Diagnostics.Any(d => d.Severity == "error"))
            {
                return (new PreviewResponseDto(
                    Blueprint: null,
                    Ers: request.Source == "ers" ? rawText : resp.Ers,
                    Lua: request.Source == "lua" ? rawText : null,
                    Description: resp.Description,
                    Diagnostics: resp.Diagnostics), StatusCodes.Status200OK, null, null);
            }

            return evaluated;
        }

        if (!string.Equals(request.Source, "blueprint", StringComparison.Ordinal) || request.Blueprint is null)
        {
            return (null, StatusCodes.Status400BadRequest, "invalid_source", "preview 的 source 仅支持 blueprint、ers 或 lua。");
        }

        return EvaluateBlueprint(request.Blueprint);
    }

    private static (PreviewResponseDto? Response, int HttpStatus, string? ErrorCode, string? ErrorMessage) EvaluateBlueprint(BlueprintDto bp)
    {
        if (!string.Equals(bp.DictionaryVersion, CurrentVersion, StringComparison.Ordinal))
        {
            return (null, StatusCodes.Status409Conflict, "dictionary_version_conflict", $"词典版本不匹配，当前服务端词典为 {CurrentVersion}。");
        }

        var diagnostics = new List<PreviewDiagnosticDto>();
        var resolved = new List<(int Index, DiyComponentEntryDto Entry, int? Amount)>();

        int condCount = 0, costCount = 0, targetCount = 0, compCount = 0, hookCount = 0;
        for (int i = 0; i < bp.Blocks.Count; i++)
        {
            BlueprintBlockDto block = bp.Blocks[i];
            if (!ById.TryGetValue(block.Id, out DiyComponentEntryDto? entry))
            {
                diagnostics.Add(new PreviewDiagnosticDto(i, $"未知的积木组件 ID：{block.Id}", "error"));
                continue;
            }

            switch (entry.Slot)
            {
                case "Condition": condCount++; break;
                case "Cost": costCount++; break;
                case "Target": targetCount++; break;
                case "Component": compCount++; break;
                case "Hook": hookCount++; break;
            }

            int? amount = block.Args?.Amount;
            if (entry.Amount is AmountConstraintDto constraint)
            {
                int val = amount ?? constraint.Initial;
                if (val < constraint.Min || val > constraint.Max || (val - constraint.Min) % constraint.Step != 0)
                {
                    diagnostics.Add(new PreviewDiagnosticDto(i, $"参数 amount={val} 超出合法约束 [{constraint.Min}, {constraint.Max}]（步长 {constraint.Step}）。", "error"));
                }

                amount = val;
            }

            resolved.Add((i, entry, amount));
        }

        if (condCount != 1 || costCount != 1 || targetCount != 1 || compCount is < 1 or > 4 || hookCount > 1)
        {
            diagnostics.Add(new PreviewDiagnosticDto(null, "效果需包含 1 个条件、1 个代价、1 个对象、1–4 个结算动作及至多 1 个技能钩子。", "error"));
        }

        string? targetId = resolved.FirstOrDefault(x => x.Entry.Slot == "Target").Entry?.Id;
        int? targetBlockIdx = resolved.Where(x => x.Entry.Slot == "Target").Select(x => (int?)x.Index).FirstOrDefault();
        bool usesTarget = resolved.Any(x => x.Entry.Id is "boost" or "destroy");

        if (targetId == "none" && usesTarget)
        {
            diagnostics.Add(new PreviewDiagnosticDto(targetBlockIdx, "提升攻击力或破坏效果需要选定目标怪兽。", "error"));
        }
        else if (targetId is "ally" or "enemy" && !usesTarget)
        {
            diagnostics.Add(new PreviewDiagnosticDto(targetBlockIdx, "当前结算动作不使用对象，请将对象设为「不取对象」。", "error"));
        }

        bool destroyed = false;
        foreach (var (idx, entry, _) in resolved)
        {
            if (entry.Id is "boost" or "destroy" && destroyed)
            {
                diagnostics.Add(new PreviewDiagnosticDto(idx, "破坏对象后不能再次引用同一已消耗对象。", "error"));
            }

            if (entry.Id == "destroy")
            {
                destroyed = true;
            }
        }

        var normalizedBlocks = resolved
            .Select(x => new BlueprintBlockDto(x.Entry.Id, x.Amount is int a ? new BlueprintBlockArgsDto(a) : new BlueprintBlockArgsDto()))
            .ToArray();
        var normalizedBp = new BlueprintDto(CurrentVersion, bp.CardCode, normalizedBlocks);

        string description = string.Concat(resolved.Select(x =>
            x.Amount is int a
                ? x.Entry.Description.Replace("{amount}", a.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
                : x.Entry.Description));

        var ers = new StringBuilder();
        ers.AppendLine(string.Create(CultureInfo.InvariantCulture, $"card {bp.CardCode}"));
        foreach (var (_, entry, amount) in resolved)
        {
            ers.AppendLine(amount is int a
                ? string.Create(CultureInfo.InvariantCulture, $"  {entry.Id} {a}")
                : $"  {entry.Id}");
        }
        ers.Append("end");

        bool hasEgoOnly = resolved.Any(x => x.Entry.Scope == "ego");
        bool hasError = diagnostics.Any(d => d.Severity == "error");
        string? lua = hasEgoOnly || hasError ? null : EmitStandardOcgLua(bp.CardCode, resolved);

        return (new PreviewResponseDto(normalizedBp, ers.ToString(), lua, description, diagnostics), StatusCodes.Status200OK, null, null);
    }

    private static string EmitStandardOcgLua(uint cardCode, List<(int Index, DiyComponentEntryDto Entry, int? Amount)> resolved)
    {
        bool isSpecial = resolved.Any(x => x.Entry.Id == "special");
        var pay = resolved.FirstOrDefault(x => x.Entry.Id == "pay");
        string? targetId = resolved.FirstOrDefault(x => x.Entry.Slot == "Target").Entry?.Id;

        var sb = new StringBuilder();
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"c{cardCode}=c{cardCode} or {{}}"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"local s,id=(GetID and select(1,GetID()) or c{cardCode}),{cardCode}"));
        sb.AppendLine("function s.initial_effect(c)");
        sb.AppendLine("  local e1=Effect.CreateEffect(c)");
        sb.AppendLine("  e1:SetType(EFFECT_TYPE_SINGLE+EFFECT_TYPE_TRIGGER_O)");
        sb.AppendLine(isSpecial ? "  e1:SetCode(EVENT_SPSUMMON_SUCCESS)" : "  e1:SetCode(EVENT_SUMMON_SUCCESS)");

        if (pay.Entry is not null && pay.Amount is int lpCost)
        {
            sb.AppendLine("  e1:SetCost(function(e,tp,eg,ep,ev,re,r,rp,chk)");
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"    if chk==0 then return Duel.CheckLPCost(tp,{lpCost}) end"));
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"    Duel.PayLPCost(tp,{lpCost})"));
            sb.AppendLine("  end)");
        }

        if (targetId is "ally" or "enemy")
        {
            string range = targetId == "ally" ? "LOCATION_MZONE,0" : "0,LOCATION_MZONE";
            string ctrlCheck = targetId == "ally" ? "chkc:IsControler(tp)" : "chkc:IsControler(1-tp)";
            sb.AppendLine("  e1:SetProperty(EFFECT_FLAG_CARD_TARGET+EFFECT_FLAG_DELAY)");
            sb.AppendLine("  e1:SetTarget(function(e,tp,eg,ep,ev,re,r,rp,chk,chkc)");
            sb.AppendLine($"    if chkc then return chkc:IsLocation(LOCATION_MZONE) and {ctrlCheck} and chkc:IsFaceup() end");
            sb.AppendLine($"    if chk==0 then return Duel.IsExistingTarget(Card.IsFaceup,tp,{range},1,nil) end");
            sb.AppendLine($"    Duel.SelectTarget(tp,Card.IsFaceup,tp,{range},1,1,nil)");
            sb.AppendLine("  end)");
        }
        else
        {
            sb.AppendLine("  e1:SetProperty(EFFECT_FLAG_DELAY)");
        }

        sb.AppendLine("  e1:SetOperation(function(e,tp,eg,ep,ev,re,r,rp)");
        if (targetId is "ally" or "enemy")
        {
            sb.AppendLine("    local tc=Duel.GetFirstTarget()");
        }

        foreach (var (_, entry, amount) in resolved.Where(x => x.Entry.Slot == "Component"))
        {
            switch (entry.Id)
            {
                case "boost":
                    sb.AppendLine("    if tc and tc:IsRelateToEffect(e) and tc:IsFaceup() then");
                    sb.AppendLine("      local a=Effect.CreateEffect(e:GetHandler())");
                    sb.AppendLine("      a:SetType(EFFECT_TYPE_SINGLE)");
                    sb.AppendLine("      a:SetCode(EFFECT_UPDATE_ATTACK)");
                    sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"      a:SetValue({amount ?? 800})"));
                    sb.AppendLine("      a:SetReset(RESET_EVENT+RESETS_STANDARD+RESET_PHASE+PHASE_END)");
                    sb.AppendLine("      tc:RegisterEffect(a)");
                    sb.AppendLine("    end");
                    break;
                case "destroy":
                    sb.AppendLine("    if tc and tc:IsRelateToEffect(e) then Duel.Destroy(tc,REASON_EFFECT) end");
                    break;
                case "draw":
                    sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"    Duel.Draw(tp,{amount ?? 1},REASON_EFFECT)"));
                    break;
                case "recover":
                    sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"    Duel.Recover(tp,{amount ?? 500},REASON_EFFECT)"));
                    break;
            }
        }

        sb.AppendLine("  end)");
        sb.AppendLine("  c:RegisterEffect(e1)");
        sb.Append("end");
        return sb.ToString();
    }
}
