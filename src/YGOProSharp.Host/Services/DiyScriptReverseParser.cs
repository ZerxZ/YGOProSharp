using System.Globalization;
using System.Text.RegularExpressions;

namespace YGOProSharp.Host.Services;

/// <summary>
/// M5 组合式制卡静态双向逆向解析器（.ers / 受支持 OCG .lua -> BlueprintDto）。
/// 严禁加载或执行任何输入脚本；仅通过纯文本词法与静态结构匹配还原受支持子集，
/// 遇到不支持的控制流、外部引用或无法无损映射的语句时返回 blueprint = null 并附明确诊断。
/// </summary>
internal static partial class DiyScriptReverseParser
{
    public static (BlueprintDto? Blueprint, IReadOnlyList<PreviewDiagnosticDto> Diagnostics) ParseErs(uint cardCode, string text)
    {
        var diagnostics = new List<PreviewDiagnosticDto>();
        if (string.IsNullOrWhiteSpace(text))
        {
            diagnostics.Add(new PreviewDiagnosticDto(null, "输入的 .ers 脚本为空，无法还原蓝图。", "error"));
            return (null, diagnostics);
        }

        string[] rawLines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        bool sawHeader = false;
        bool sawEnd = false;
        uint parsedCode = cardCode;
        var blocks = new List<BlueprintBlockDto>();

        for (int lineNo = 0; lineNo < rawLines.Length; lineNo++)
        {
            string line = StripComment(rawLines[lineNo]).Trim();
            if (line.Length == 0) continue;

            if (sawEnd)
            {
                diagnostics.Add(new PreviewDiagnosticDto(null, $"第 {lineNo + 1} 行：end 之后存在多余语句，无法无损还原。", "error"));
                return (null, diagnostics);
            }

            if (!sawHeader)
            {
                string[] headerParts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (headerParts.Length != 2 || !string.Equals(headerParts[0], "card", StringComparison.Ordinal) ||
                    !uint.TryParse(headerParts[1], NumberStyles.None, CultureInfo.InvariantCulture, out parsedCode))
                {
                    diagnostics.Add(new PreviewDiagnosticDto(null, $"第 {lineNo + 1} 行：首行必须为 `card <卡号>` 声明。", "error"));
                    return (null, diagnostics);
                }

                if (cardCode > 0 && parsedCode != cardCode)
                {
                    diagnostics.Add(new PreviewDiagnosticDto(null, $"第 {lineNo + 1} 行：脚本卡号 {parsedCode} 与目标底卡 {cardCode} 不一致。", "error"));
                    return (null, diagnostics);
                }

                sawHeader = true;
                continue;
            }

            if (string.Equals(line, "end", StringComparison.Ordinal))
            {
                sawEnd = true;
                continue;
            }

            string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length is < 1 or > 2)
            {
                diagnostics.Add(new PreviewDiagnosticDto(blocks.Count, $"第 {lineNo + 1} 行：无法解析的 .ers 指令 `{line}`。", "error"));
                return (null, diagnostics);
            }

            string id = parts[0];
            int? amount = null;
            if (parts.Length == 2)
            {
                if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int val))
                {
                    diagnostics.Add(new PreviewDiagnosticDto(blocks.Count, $"第 {lineNo + 1} 行：参数 `{parts[1]}` 不是合法整数。", "error"));
                    return (null, diagnostics);
                }

                amount = val;
            }

            blocks.Add(new BlueprintBlockDto(id, new BlueprintBlockArgsDto(amount)));
        }

        if (!sawHeader || !sawEnd)
        {
            diagnostics.Add(new PreviewDiagnosticDto(null, "缺少完整的 `card <卡号> ... end` 区块结构。", "error"));
            return (null, diagnostics);
        }

        return (new BlueprintDto(DiyBlueprintPreviewService.CurrentVersion, parsedCode, blocks), diagnostics);
    }

    public static (BlueprintDto? Blueprint, IReadOnlyList<PreviewDiagnosticDto> Diagnostics) ParseLua(uint cardCode, string text)
    {
        var diagnostics = new List<PreviewDiagnosticDto>();
        if (string.IsNullOrWhiteSpace(text))
        {
            diagnostics.Add(new PreviewDiagnosticDto(null, "输入的 Lua 脚本为空，无法静态还原蓝图。", "error"));
            return (null, diagnostics);
        }

        Match forbiddenMatch = ForbiddenLuaRegex().Match(text);
        if (forbiddenMatch.Success)
        {
            diagnostics.Add(new PreviewDiagnosticDto(null, $"包含不支持的动态控制流或受限调用（`{forbiddenMatch.Value}`），无法无损还原蓝图。", "error"));
            return (null, diagnostics);
        }

        if (text.Contains("SetEgoHook", StringComparison.Ordinal))
        {
            diagnostics.Add(new PreviewDiagnosticDto(null, "纯 OCG Lua 逆向不支持 Ego 专属钩子，请改用 .ers 编辑。", "error"));
            return (null, diagnostics);
        }

        Match condMatch = CondRegex().Match(text);
        if (!condMatch.Success)
        {
            diagnostics.Add(new PreviewDiagnosticDto(null, "未识别到受支持的单一召唤触发时点（EVENT_SUMMON_SUCCESS / EVENT_SPSUMMON_SUCCESS）。", "error"));
            return (null, diagnostics);
        }

        string condId = condMatch.Groups[1].Value == "EVENT_SPSUMMON_SUCCESS" ? "special" : "summon";

        // 静态提取 Cost（仅支持 Duel.CheckLPCost + Duel.PayLPCost 同一数值）
        BlueprintBlockDto costBlock;
        if (text.Contains("SetCost(", StringComparison.Ordinal))
        {
            Match checkLp = CheckLpRegex().Match(text);
            Match payLp = PayLpRegex().Match(text);
            if (!checkLp.Success || !payLp.Success || checkLp.Groups[1].Value != payLp.Groups[1].Value ||
                !int.TryParse(payLp.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int lpVal))
            {
                diagnostics.Add(new PreviewDiagnosticDto(1, "SetCost 块超出受支持的固定 LP 支付子集，无法无损还原。", "error"));
                return (null, diagnostics);
            }

            costBlock = new BlueprintBlockDto("pay", new BlueprintBlockArgsDto(lpVal));
        }
        else
        {
            costBlock = new BlueprintBlockDto("free", new BlueprintBlockArgsDto());
        }

        // 静态提取 Target（仅支持己方/对方表侧怪兽单目标）
        BlueprintBlockDto targetBlock;
        if (text.Contains("SetTarget(", StringComparison.Ordinal))
        {
            Match targetMatch = SelectTargetRegex().Match(text);
            if (!targetMatch.Success)
            {
                diagnostics.Add(new PreviewDiagnosticDto(2, "SetTarget 块超出受支持的单表侧怪兽取对象子集。", "error"));
                return (null, diagnostics);
            }

            string selfRange = targetMatch.Groups[1].Value;
            string oppRange = targetMatch.Groups[2].Value;
            if (selfRange == "LOCATION_MZONE" && oppRange == "0")
            {
                targetBlock = new BlueprintBlockDto("ally", new BlueprintBlockArgsDto());
            }
            else if (selfRange == "0" && oppRange == "LOCATION_MZONE")
            {
                targetBlock = new BlueprintBlockDto("enemy", new BlueprintBlockArgsDto());
            }
            else
            {
                diagnostics.Add(new PreviewDiagnosticDto(2, $"不支持的取对象区域组合（{selfRange}, {oppRange}）。", "error"));
                return (null, diagnostics);
            }
        }
        else
        {
            targetBlock = new BlueprintBlockDto("none", new BlueprintBlockArgsDto());
        }

        // 静态提取 Operation 体内的有序动作序列
        int opStart = text.IndexOf("e1:SetOperation(function(", StringComparison.Ordinal);
        int regIdx = text.IndexOf("c:RegisterEffect(e1)", StringComparison.Ordinal);
        if (opStart < 0 || regIdx < opStart)
        {
            diagnostics.Add(new PreviewDiagnosticDto(null, "未找到标准的 e1:SetOperation 与 c:RegisterEffect(e1) 结构。", "error"));
            return (null, diagnostics);
        }

        int opBodyStart = text.IndexOf('\n', opStart);
        int opBodyEnd = text.LastIndexOf("end)", regIdx, StringComparison.Ordinal);
        if (opBodyStart < 0 || opBodyEnd <= opBodyStart)
        {
            diagnostics.Add(new PreviewDiagnosticDto(null, "无法静态定位 SetOperation 函数体边界。", "error"));
            return (null, diagnostics);
        }

        string opBody = text[(opBodyStart + 1)..opBodyEnd];
        if (!TryParseOperationComponents(opBody, out List<BlueprintBlockDto> components, diagnostics))
        {
            return (null, diagnostics);
        }

        var blocks = new List<BlueprintBlockDto>(3 + components.Count)
        {
            new(condId, new BlueprintBlockArgsDto()),
            costBlock,
            targetBlock,
        };
        blocks.AddRange(components);

        return (new BlueprintDto(DiyBlueprintPreviewService.CurrentVersion, cardCode, blocks), diagnostics);
    }

    private static bool TryParseOperationComponents(
        string opBody,
        out List<BlueprintBlockDto> components,
        List<PreviewDiagnosticDto> diagnostics)
    {
        components = [];
        string[] lines = opBody.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        int i = 0;

        while (i < lines.Length)
        {
            string line = StripLuaComment(lines[i]).Trim();
            i++;
            if (line.Length == 0 || line == "local tc=Duel.GetFirstTarget()") continue;

            if (line == "if tc and tc:IsRelateToEffect(e) and tc:IsFaceup() then")
            {
                int? boostAmount = null;
                bool closed = false;
                while (i < lines.Length)
                {
                    string inner = StripLuaComment(lines[i]).Trim();
                    i++;
                    if (inner == "end") { closed = true; break; }
                    Match valM = BoostValueRegex().Match(inner);
                    if (valM.Success && int.TryParse(valM.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int amt))
                    {
                        boostAmount = amt;
                    }
                }

                if (!closed || boostAmount is null)
                {
                    diagnostics.Add(new PreviewDiagnosticDto(3 + components.Count, "攻击力上升区块不完整或含自定义脚本，无法无损还原。", "error"));
                    return false;
                }

                components.Add(new BlueprintBlockDto("boost", new BlueprintBlockArgsDto(boostAmount.Value)));
                continue;
            }

            if (DestroyLineRegex().IsMatch(line))
            {
                components.Add(new BlueprintBlockDto("destroy", new BlueprintBlockArgsDto()));
                continue;
            }

            Match drawM = DrawLineRegex().Match(line);
            if (drawM.Success && int.TryParse(drawM.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int drawCnt))
            {
                components.Add(new BlueprintBlockDto("draw", new BlueprintBlockArgsDto(drawCnt)));
                continue;
            }

            Match recM = RecoverLineRegex().Match(line);
            if (recM.Success && int.TryParse(recM.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int recAmt))
            {
                components.Add(new BlueprintBlockDto("recover", new BlueprintBlockArgsDto(recAmt)));
                continue;
            }

            diagnostics.Add(new PreviewDiagnosticDto(3 + components.Count, $"SetOperation 中包含不受支持的 Lua 语句：`{line}`。", "error"));
            return false;
        }

        if (components.Count == 0)
        {
            diagnostics.Add(new PreviewDiagnosticDto(null, "SetOperation 中未解析到任何受支持的结算动作。", "error"));
            return false;
        }

        return true;
    }

    private static string StripComment(string line)
    {
        int hash = line.IndexOf('#');
        int dash = line.IndexOf("--", StringComparison.Ordinal);
        int cut = hash >= 0 && dash >= 0 ? Math.Min(hash, dash) : Math.Max(hash, dash);
        return cut >= 0 ? line[..cut] : line;
    }

    private static string StripLuaComment(string line)
    {
        int dash = line.IndexOf("--", StringComparison.Ordinal);
        return dash >= 0 ? line[..dash] : line;
    }

    [GeneratedRegex(@"e1:SetCode\(\s*(EVENT_SUMMON_SUCCESS|EVENT_SPSUMMON_SUCCESS)\s*\)")]
    private static partial Regex CondRegex();

    [GeneratedRegex(@"Duel\.CheckLPCost\(\s*tp\s*,\s*(\d+)\s*\)")]
    private static partial Regex CheckLpRegex();

    [GeneratedRegex(@"Duel\.PayLPCost\(\s*tp\s*,\s*(\d+)\s*\)")]
    private static partial Regex PayLpRegex();

    [GeneratedRegex(@"Duel\.SelectTarget\(\s*tp\s*,\s*Card\.IsFaceup\s*,\s*tp\s*,\s*(LOCATION_MZONE|0)\s*,\s*(LOCATION_MZONE|0)\s*,\s*1\s*,\s*1\s*,\s*nil\s*\)")]
    private static partial Regex SelectTargetRegex();

    [GeneratedRegex(@"a:SetValue\(\s*(-?\d+)\s*\)")]
    private static partial Regex BoostValueRegex();

    [GeneratedRegex(@"^if\s+tc\s+and\s+tc:IsRelateToEffect\(e\)\s+then\s+Duel\.Destroy\(\s*tc\s*,\s*REASON_EFFECT\s*\)\s+end$")]
    private static partial Regex DestroyLineRegex();

    [GeneratedRegex(@"^Duel\.Draw\(\s*tp\s*,\s*(-?\d+)\s*,\s*REASON_EFFECT\s*\)$")]
    private static partial Regex DrawLineRegex();

    [GeneratedRegex(@"^Duel\.Recover\(\s*tp\s*,\s*(-?\d+)\s*,\s*REASON_EFFECT\s*\)$")]
    private static partial Regex RecoverLineRegex();

    [GeneratedRegex(@"\b(while|for|repeat|goto|load|loadstring|dofile|loadfile|require|coroutine|luanet|setmetatable|getmetatable)\b|(?:os|io|debug)\.")]
    private static partial Regex ForbiddenLuaRegex();
}
