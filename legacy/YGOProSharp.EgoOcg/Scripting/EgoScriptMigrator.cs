using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Formats;
using YGOProSharp.EgoOcg.Formats.Legacy;

namespace YGOProSharp.EgoOcg.Scripting;

public enum EgoLegacyLuaDialect
{
    Unknown,
    YgoPro,
    EdoPro,
    DiyCustom
}

public sealed record EgoMigrationOptions
{
    public EgoCardKey? CardKey { get; init; }
    public uint? TargetCardCode { get; init; }
    public string? CardName { get; init; }
    /// <summary>仅为旧调用方保留。默认静态导出，无法转换时返回诊断。</summary>
    public bool EmbedEgoV2CompatShim { get; init; }
}

public sealed record EgoMigrationReport(
    bool Success,
    string OutputCode,
    uint? EffectiveWireCode,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> EgoOnlyFeaturesDetected,
    IReadOnlyList<string> Diagnostics);

public sealed record EgoReverseMigrationReport(
    bool Success,
    EgoLegacyLuaDialect DetectedDialect,
    uint? ExtractedCardCode,
    string EraScriptCode,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Diagnostics);

public sealed record EgoLegacyCardMigrationBundle(
    EgoCardDefinition CardDefinition,
    string ErcConfigText,
    EgoReverseMigrationReport ScriptReport);

/// <summary>
/// 双向脚本与卡片迁移引擎：
/// 1) 正向迁移：EraScript（<c>.ers</c>，含 EgoScript v2 <c>@Hook</c> / <c>setup(card)</c> 及传统 API 风格）
///    → 独立可运行的纯 YGOPro Lua（<c>c数字.lua</c>，Lua 5.3）或纯 EDOPro Lua（<c>local s,id=GetID()</c>，Lua 5.4），
///    并明确报告无法无损下沉的 Ego 专属能力；
/// 2) 逆向迁移：任意 YGOPro / EDOPro / DIY <c>.lua</c> 卡脚 → 现代 <c>.ers</c>（并经由真实 <c>EraCompiler</c> 静态验证）；
/// 3) 卡片包迁移：旧 <c>OcgCardData</c> + <c>.lua</c> → 独立 <c>ego/</c> 目录下的 <c>.erc</c> + <c>.ers</c>。
/// </summary>
public static partial class EgoScriptMigrator
{
    /// <summary>
    /// 将 EraScript（<c>.ers</c>）迁移生成纯 YGOPro 或纯 EDOPro Lua 脚本（零 EgoOcg 运行时依赖）。
    /// </summary>
    public static EgoMigrationReport MigrateEraScriptToLua(
        string eraSource,
        EgoLuaApiTarget target,
        EgoMigrationOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eraSource);
        options ??= new EgoMigrationOptions();
        if (!options.EmbedEgoV2CompatShim)
            return ExportPureLua(eraSource, target, options);

        List<string> warnings = [];
        List<string> egoOnlyFeatures = [];

        uint effectiveCode = options.TargetCardCode
            ?? (options.CardKey is { IsEmpty: false } k ? k.ComputeSyntheticWireCode() : 99000001U);

        if (!options.TargetCardCode.HasValue && options.CardKey is { IsEmpty: false } key && !key.TryGetLegacyCode(out _))
        {
            warnings.Add($"源卡片 '{key}' 无历史数字卡密，已为目标 {target} 分配 DIY 合成卡号 {effectiveCode}。");
        }

        // 检测仅 EgoOcg 原生支持、上游 YGO/EDO 不一定支持的特性
        if (eraSource.Contains("ctx.load_script(", StringComparison.Ordinal))
            egoOnlyFeatures.Add("ctx.load_script (隔离 ego/ .ers 模块加载，上游仅支持 Lua 脚本)");
        if (eraSource.Contains("Duel.GetDuelFlags(", StringComparison.Ordinal) && target == EgoLuaApiTarget.YgoCompat)
            egoOnlyFeatures.Add("Duel.GetDuelFlags (64 位规则标志，YGOPro 32 位核心不支持)");
        if (eraSource.Contains("Duel.LoadScript(", StringComparison.Ordinal) && target == EgoLuaApiTarget.YgoCompat)
            egoOnlyFeatures.Add("Duel.LoadScript (字符串脚本动态加载，YGOPro 原版内核不支持，需迁移至 EDOPro)");
        if (eraSource.Contains("RACE_YOKAI", StringComparison.Ordinal) && target == EgoLuaApiTarget.YgoCompat)
            egoOnlyFeatures.Add("RACE_YOKAI (64 位扩展种族，YGOPro 32 位种族掩码不支持)");

        bool isEgoV2Style = IsEgoV2EraScript(eraSource);
        string fileName = options.CardKey is { IsEmpty: false } ck ? $"{ck.Value.Replace(':', '_')}.ers" : $"c{effectiveCode}.ers";

        // 优先使用真实 EraCompiler 编译为标准目标方言 Lua（YGOPro -> Lua 5.3，EDOPro -> Lua 5.4）
        if (!EraScriptEgoRuntimeFactory.IsAvailable)
        {
            return new EgoMigrationReport(
                false,
                string.Empty,
                effectiveCode,
                warnings,
                egoOnlyFeatures,
                ["EraScript 编译器未启用，无法执行 .ers -> Lua 编译迁移。"]);
        }

        // 编译时使用 EgoUnified 目录以便合法解析 Ego v2 与自定义扩展 API，再按目标语言发射 Lua 5.3 / 5.4
        EgoEraCompileResult compiled = EraScriptEgoRuntimeFactory.CompileToLua(
            eraSource,
            target == EgoLuaApiTarget.YgoCompat && !isEgoV2Style ? EgoLuaApiTarget.YgoCompat : EgoLuaApiTarget.EgoUnified,
            fileName);

        if (!compiled.Success)
        {
            return new EgoMigrationReport(false, string.Empty, effectiveCode, warnings, egoOnlyFeatures, compiled.Diagnostics);
        }

        bool edoStyle = target != EgoLuaApiTarget.YgoCompat;
        string tableName = edoStyle ? "s" : $"c{effectiveCode}";

        StringBuilder sb = new(compiled.LuaCode.Length + 2048);
        sb.Append("-- Migrated from EraScript (.ers) by YGOProSharp.EgoOcg EgoScriptMigrator\n");
        sb.Append("-- Target: ").Append(edoStyle ? "EDOPro (Lua 5.4 / local s,id=GetID())" : "YGOPro (Lua 5.3 / c<id>.lua)").AppendLine();
        if (!string.IsNullOrWhiteSpace(options.CardName))
            sb.Append("-- Card: ").Append(options.CardName).Append(" (").Append(effectiveCode).AppendLine(")");
        if (egoOnlyFeatures.Count > 0)
        {
            sb.AppendLine("-- [Compatibility Notice] 检测到以下 Ego 专属特性，上游内核可能受限或需手工调整：");
            foreach (string feat in egoOnlyFeatures)
                sb.Append("--   * ").AppendLine(feat);
        }

        if (edoStyle)
            sb.AppendLine("local s,id=GetID()");
        else
            sb.Append("local id=").Append(effectiveCode).AppendLine();

        sb.AppendLine();

        if (isEgoV2Style && options.EmbedEgoV2CompatShim)
        {
            warnings.Add($"已将 EgoScript v2 风格代码降级并内联纯 Lua 兼容垫片（目标：{target}）。");
            EmitStandaloneEgoV2LuaShim(sb, tableName);
            sb.AppendLine("local __ego_mod = (function()");
            sb.AppendLine(Indent(compiled.LuaCode, "\t"));
            sb.AppendLine("end)()");
            sb.AppendLine();
            sb.Append("function ").Append(tableName).AppendLine(".initial_effect(c)");
            sb.AppendLine("\t__ego_v2_bind_card(c, __ego_mod, __ego_v2_hooks)");
            sb.AppendLine("end");
        }
        else
        {
            sb.AppendLine("local __ego_mod = (function()");
            sb.AppendLine(Indent(compiled.LuaCode, "\t"));
            sb.AppendLine("end)()");
            sb.AppendLine();
            sb.Append("function ").Append(tableName).AppendLine(".initial_effect(c)");
            sb.AppendLine("\tif type(__ego_mod) == 'table' and type(__ego_mod.initial_effect) == 'function' then");
            sb.AppendLine("\t\t__ego_mod.initial_effect(c)");
            sb.AppendLine("\tend");
            sb.AppendLine("end");
        }

        return new EgoMigrationReport(true, sb.ToString(), effectiveCode, warnings, egoOnlyFeatures, compiled.Diagnostics);
    }

    /// <summary>
    /// 将任意 YGOPro（<c>c数字.lua</c>）、EDOPro（<c>local s,id=GetID()</c>）或 DIY Lua 卡脚逆向迁移为现代 <c>.ers</c>（EraScript）。
    /// </summary>
    public static EgoReverseMigrationReport MigrateLuaToEraScript(
        string luaSource,
        uint? hintCardCode = null,
        string? fileName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(luaSource);

        List<string> warnings = [];
        EgoLegacyLuaDialect dialect = DetectLuaDialect(luaSource, out uint? extractedCode, out string scriptTableIdent);
        uint? finalCode = extractedCode ?? hintCardCode;

        string normalized = luaSource.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        string[] lines = normalized.Split('\n');

        StringBuilder sb = new(luaSource.Length + 512);
        sb.AppendLine("// Auto-migrated from Lua to modern EraScript (.ers) by YGOProSharp.EgoOcg");
        sb.Append("// Source Dialect: ").Append(dialect);
        if (finalCode.HasValue)
            sb.Append(" | CardCode: ").Append(finalCode.Value);
        sb.AppendLine();

        if (finalCode.HasValue)
            sb.Append("const CARD_ID = ").Append(finalCode.Value).AppendLine();

        string effectiveTable = string.IsNullOrEmpty(scriptTableIdent) ? "s" : scriptTableIdent;
        sb.Append("let ").Append(effectiveTable).AppendLine(": any = {}");
        if (finalCode.HasValue)
            sb.Append("const id = ").Append(finalCode.Value).AppendLine();
        sb.AppendLine();

        bool hasInitialEffect = false;
        int indentLevel = 0;

        foreach (string rawLine in lines)
        {
            string trimmed = rawLine.Trim();
            if (trimmed.Length == 0)
            {
                sb.AppendLine();
                continue;
            }

            // 跳过 EDOPro `local s,id=GetID()` 样板（已在文件头声明 `let s = {}` 与 `const id = ...`）
            if (GetIdLineRegex().IsMatch(trimmed))
                continue;

            // 注释迁移：-- -> //
            if (trimmed.StartsWith("--", StringComparison.Ordinal))
            {
                sb.Append(new string(' ', indentLevel * 4)).Append("//").AppendLine(trimmed[2..]);
                continue;
            }

            string code = StripInlineComment(trimmed, out string? inlineComment);
            string commentSuffix = inlineComment is not null ? $" // {inlineComment}" : string.Empty;

            // 结束块：end
            if (code == "end")
            {
                indentLevel = Math.Max(0, indentLevel - 1);
                sb.Append(new string(' ', indentLevel * 4)).Append('}').AppendLine(commentSuffix);
                continue;
            }

            // else
            if (code == "else")
            {
                int closeIndent = Math.Max(0, indentLevel - 1);
                sb.Append(new string(' ', closeIndent * 4)).Append("} else {").AppendLine(commentSuffix);
                continue;
            }

            // elseif cond then
            Match elseifMatch = ElseIfLineRegex().Match(code);
            if (elseifMatch.Success)
            {
                int closeIndent = Math.Max(0, indentLevel - 1);
                string cond = TranslateLuaExprToErs(elseifMatch.Groups[1].Value);
                sb.Append(new string(' ', closeIndent * 4)).Append("} else if (").Append(cond).Append(") {").AppendLine(commentSuffix);
                continue;
            }

            // 单行 if cond then stmt end
            Match singleIf = SingleLineIfRegex().Match(code);
            if (singleIf.Success)
            {
                string cond = TranslateLuaExprToErs(singleIf.Groups[1].Value);
                string body = TranslateLuaStmtToErs(singleIf.Groups[2].Value);
                sb.Append(new string(' ', indentLevel * 4)).Append("if (").Append(cond).Append(") { ").Append(body).Append(" }").AppendLine(commentSuffix);
                continue;
            }

            // 多行 if cond then
            Match multiIf = MultiLineIfRegex().Match(code);
            if (multiIf.Success)
            {
                string cond = TranslateLuaExprToErs(multiIf.Groups[1].Value);
                sb.Append(new string(' ', indentLevel * 4)).Append("if (").Append(cond).Append(") {").AppendLine(commentSuffix);
                indentLevel++;
                continue;
            }

            // 函数定义：function c123.initial_effect(c) / function s.op(...) / local function helper(...)
            Match fnMatch = LuaFunctionHeaderRegex().Match(code);
            if (fnMatch.Success)
            {
                bool isLocal = fnMatch.Groups["local"].Success;
                string? owner = fnMatch.Groups["owner"].Success ? fnMatch.Groups["owner"].Value : null;
                string fnName = fnMatch.Groups["name"].Value;
                string rawParams = fnMatch.Groups["args"].Value.Trim();

                if (fnName == "initial_effect")
                {
                    hasInitialEffect = true;
                    sb.Append(new string(' ', indentLevel * 4))
                      .Append("export function initial_effect(")
                      .Append(string.IsNullOrEmpty(rawParams) ? "c: Card" : $"{rawParams}: Card")
                      .Append(") {").AppendLine(commentSuffix);
                }
                else if (owner is not null)
                {
                    sb.Append(new string(' ', indentLevel * 4))
                      .Append(owner).Append('.').Append(fnName).Append(" = (").Append(rawParams).Append(") => {")
                      .AppendLine(commentSuffix);
                }
                else
                {
                    string prefix = isLocal ? string.Empty : "export ";
                    sb.Append(new string(' ', indentLevel * 4))
                      .Append(prefix).Append("function ").Append(fnName).Append('(').Append(rawParams).Append(") {")
                      .AppendLine(commentSuffix);
                }
                indentLevel++;
                continue;
            }

            // 普通语句翻译（local -> let、obj:Method -> obj.Method、~= -> != 等）
            string translated = TranslateLuaStmtToErs(code);
            sb.Append(new string(' ', indentLevel * 4)).Append(translated).AppendLine(commentSuffix);
        }

        if (!hasInitialEffect)
            warnings.Add("未在源 Lua 脚本中发现 `initial_effect(c)`（可能是 DIY 辅助库脚本，已保留为普通 .ers 模块）。");

        string ersResult = sb.ToString();
        List<string> compileDiagnostics = [];
        bool valid = true;

        // 若本地有真实 EraScript 编译器，立即做一次真实静态编译校验！
        if (EraScriptEgoRuntimeFactory.IsAvailable)
        {
            string checkName = string.IsNullOrWhiteSpace(fileName)
                ? (finalCode.HasValue ? $"cards/c{finalCode.Value}.ers" : "cards/migrated_diy.ers")
                : fileName;
            EgoEraCompileResult check = EraScriptEgoRuntimeFactory.CompileToLua(ersResult, EgoLuaApiTarget.EgoUnified, checkName);
            compileDiagnostics.AddRange(check.Diagnostics);
            if (!check.Success)
            {
                valid = false;
                warnings.Add("逆向迁移生成的 .ers 存在 DIY 自定义全局符号或未声明函数，请结合诊断信息补充声明或类型标注。");
            }
        }

        return new EgoReverseMigrationReport(valid, dialect, finalCode, ersResult, warnings, compileDiagnostics);
    }

    /// <summary>
    /// 一键将旧生态卡片（<see cref="OcgCardData"/> + YGO/EDO/DIY <c>.lua</c>）整体迁移为独立 <c>ego/</c> 目录下的 <c>.erc</c> + <c>.ers</c>。
    /// </summary>
    public static EgoLegacyCardMigrationBundle MigrateLegacyCardToEgoV2(
        in OcgCardData nativeCard,
        string cardName,
        string luaSource,
        EgoCardKey? targetKey = null)
    {
        EgoCardDefinition baseDef = EgoLegacyFormatAdapter.FromOcgCardData(in nativeCard, cardName);
        EgoCardKey finalKey = targetKey is { IsEmpty: false } k ? k : baseDef.Key;
        string scriptRelPath = $"cards/{finalKey.Value.Replace(':', '_')}.ers";

        EgoCardDefinition finalDef = baseDef with
        {
            Key = finalKey,
            Script = scriptRelPath
        };

        string ercText = EgoFormatCodec.SerializeErc(new EgoContentBundle { Cards = [finalDef] });
        EgoReverseMigrationReport scriptReport = MigrateLuaToEraScript(luaSource, nativeCard.Code, scriptRelPath);
        return new EgoLegacyCardMigrationBundle(finalDef, ercText, scriptReport);
    }

    private static bool IsEgoV2EraScript(string source) =>
        source.Contains("@Activate", StringComparison.Ordinal) ||
        source.Contains("@Quick", StringComparison.Ordinal) ||
        source.Contains("@Ignition", StringComparison.Ordinal) ||
        source.Contains("@Trigger", StringComparison.Ordinal) ||
        source.Contains("@Continuous", StringComparison.Ordinal) ||
        source.Contains("function setup(", StringComparison.Ordinal);

    private static EgoLegacyLuaDialect DetectLuaDialect(string source, out uint? cardCode, out string tableIdent)
    {
        cardCode = null;
        tableIdent = "s";

        Match getId = GetIdDetectRegex().Match(source);
        if (getId.Success)
        {
            tableIdent = getId.Groups[1].Value;
            return EgoLegacyLuaDialect.EdoPro;
        }

        Match classic = ClassicCardTableRegex().Match(source);
        if (classic.Success && uint.TryParse(classic.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint code))
        {
            cardCode = code;
            tableIdent = $"c{code}";
            return EgoLegacyLuaDialect.YgoPro;
        }

        return EgoLegacyLuaDialect.DiyCustom;
    }

    private static string TranslateLuaStmtToErs(string stmt)
    {
        string result = stmt;
        if (result.StartsWith("local ", StringComparison.Ordinal))
            result = "let " + result[6..];
        return TranslateLuaExprToErs(result);
    }

    private static string TranslateLuaExprToErs(string expr)
    {
        // 保护字符串字面量不被运算符替换误伤
        List<string> literals = [];
        string masked = StringLiteralRegex().Replace(expr, m =>
        {
            int idx = literals.Count;
            literals.Add(m.Value);
            return $"__STR_{idx}__";
        });

        // 冒号方法调用 obj:Method( -> obj.Method(
        masked = ColonCallRegex().Replace(masked, "$1.$2(");
        // Lua 运算符 -> 现代 EraScript 运算符
        masked = masked.Replace("~=", "!=", StringComparison.Ordinal);
        masked = AndKeywordRegex().Replace(masked, " && ");
        masked = OrKeywordRegex().Replace(masked, " || ");
        masked = NotKeywordRegex().Replace(masked, "!");
        masked = NilKeywordRegex().Replace(masked, "null");

        for (int i = 0; i < literals.Count; i++)
            masked = masked.Replace($"__STR_{i}__", literals[i], StringComparison.Ordinal);

        return masked.Trim();
    }

    private static string StripInlineComment(string line, out string? comment)
    {
        bool inSingle = false;
        bool inDouble = false;
        for (int i = 0; i < line.Length - 1; i++)
        {
            char ch = line[i];
            if (ch == '\'' && !inDouble) inSingle = !inSingle;
            else if (ch == '"' && !inSingle) inDouble = !inDouble;
            else if (!inSingle && !inDouble && ch == '-' && line[i + 1] == '-')
            {
                comment = line[(i + 2)..].Trim();
                return line[..i].TrimEnd();
            }
        }
        comment = null;
        return line;
    }

    private static void EmitStandaloneEgoV2LuaShim(StringBuilder sb, string tableName)
    {
        sb.AppendLine("-- Embedded Zero-Dependency EgoScript v2 -> YGOPro/EDOPro Lua Compatibility Shim");
        sb.AppendLine("local __ego_v2_hooks = {}");
        sb.AppendLine("local function __era_register_hook(attr, fn_name, opts, fn)");
        sb.AppendLine("\t__ego_v2_hooks[#__ego_v2_hooks + 1] = { attr = attr, name = fn_name, opts = opts or {}, fn = fn }");
        sb.AppendLine("end");
        sb.AppendLine("local function __ego_v2_make_ctx(e, tp)");
        sb.AppendLine("\tlocal function make_player(p)");
        sb.AppendLine("\t\treturn {");
        sb.AppendLine("\t\t\tid = p,");
        sb.AppendLine("\t\t\tdraw = function(n) return Duel.Draw(p, n or 1, REASON_EFFECT) end,");
        sb.AppendLine("\t\t\tdamage = function(n) return Duel.Damage(p, n or 0, REASON_EFFECT) end,");
        sb.AppendLine("\t\t\trecover = function(n) return Duel.Recover(p, n or 0, REASON_EFFECT) end,");
        sb.AppendLine("\t\t\tpay_lp = function(n) Duel.PayLPCost(p, n or 0); return true end,");
        sb.AppendLine("\t\t\tcan_pay_lp = function(n) return Duel.CheckLPCost(p, n or 0) end,");
        sb.AppendLine("\t\t\tmonsters = Duel.GetMatchingGroup(aux.TRUE, p, LOCATION_MZONE, 0, nil)");
        sb.AppendLine("\t\t}");
        sb.AppendLine("\tend");
        sb.AppendLine("\treturn {");
        sb.AppendLine("\t\tself = make_player(tp),");
        sb.AppendLine("\t\topponent = make_player(1 - tp),");
        sb.AppendLine("\t\tcard = e:GetHandler(),");
        sb.AppendLine("\t\tselect_card = function(g) if g and #g > 0 then return g:Select(tp, 1, 1, nil):GetFirst() end return nil end,");
        sb.AppendLine("\t\task_yes_no = function(_) return Duel.SelectYesNo(tp, aux.Stringid(id, 0)) end,");
        sb.AppendLine("\t\tdestroy = function(t) return Duel.Destroy(t, REASON_EFFECT) end,");
        sb.AppendLine("\t\tbanish = function(t) return Duel.Remove(t, POS_FACEUP, REASON_EFFECT) end,");
        sb.AppendLine("\t\tsend_to_grave = function(t) return Duel.SendtoGrave(t, REASON_EFFECT) end,");
        sb.AppendLine("\t\tsend_to_hand = function(t) return Duel.SendtoHand(t, nil, REASON_EFFECT) end");
        sb.AppendLine("\t}");
        sb.AppendLine("end");
        sb.AppendLine("local function __ego_v2_bind_card(c, mod, hooks)");
        sb.AppendLine("\tfor _, h in ipairs(hooks) do");
        sb.AppendLine("\t\tlocal e1 = Effect.CreateEffect(c)");
        sb.AppendLine("\t\te1:SetType(h.attr == 'Quick' and EFFECT_TYPE_QUICK_O or (h.attr == 'Ignition' and EFFECT_TYPE_IGNITION or EFFECT_TYPE_ACTIVATE))");
        sb.AppendLine("\t\te1:SetCode(EVENT_FREE_CHAIN)");
        sb.AppendLine("\t\tif h.opts.once or h.opts.once_per_turn then e1:SetCountLimit(1, id) end");
        sb.AppendLine("\t\tif h.opts.cost_lp then");
        sb.AppendLine("\t\t\te1:SetCost(function(e, tp, eg, ep, ev, re, r, rp, chk)");
        sb.AppendLine("\t\t\t\tif chk == 0 then return Duel.CheckLPCost(tp, h.opts.cost_lp) end");
        sb.AppendLine("\t\t\t\tDuel.PayLPCost(tp, h.opts.cost_lp)");
        sb.AppendLine("\t\t\tend)");
        sb.AppendLine("\t\tend");
        sb.AppendLine("\t\te1:SetOperation(function(e, tp) h.fn(__ego_v2_make_ctx(e, tp)) end)");
        sb.AppendLine("\t\tc:RegisterEffect(e1)");
        sb.AppendLine("\tend");
        sb.AppendLine("end");
        sb.AppendLine();
    }

    private static string Indent(string text, string prefix) =>
        string.Join("\n", text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Select(line => prefix + line));

    [GeneratedRegex(@"^\s*local\s+[A-Za-z_]\w*\s*,\s*[A-Za-z_]\w*\s*=\s*GetID\s*\(\s*\)\s*$")]
    private static partial Regex GetIdLineRegex();

    [GeneratedRegex(@"local\s+([A-Za-z_]\w*)\s*,\s*[A-Za-z_]\w*\s*=\s*GetID\s*\(\s*\)")]
    private static partial Regex GetIdDetectRegex();

    [GeneratedRegex(@"function\s+c(\d+)\.initial_effect\s*\(")]
    private static partial Regex ClassicCardTableRegex();

    [GeneratedRegex(@"^elseif\s+(.+?)\s+then$")]
    private static partial Regex ElseIfLineRegex();

    [GeneratedRegex(@"^if\s+(.+?)\s+then\s+(.+?)\s+end$")]
    private static partial Regex SingleLineIfRegex();

    [GeneratedRegex(@"^if\s+(.+?)\s+then$")]
    private static partial Regex MultiLineIfRegex();

    [GeneratedRegex(@"^(?<local>local\s+)?function\s+(?:(?<owner>[A-Za-z_]\w*)[.:])?(?<name>[A-Za-z_]\w*)\s*\((?<args>[^)]*)\)")]
    private static partial Regex LuaFunctionHeaderRegex();

    [GeneratedRegex(@"""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*'")]
    private static partial Regex StringLiteralRegex();

    [GeneratedRegex(@"\b([A-Za-z_]\w*):([A-Za-z_]\w*)\s*\(")]
    private static partial Regex ColonCallRegex();

    [GeneratedRegex(@"\s+\band\b\s+")]
    private static partial Regex AndKeywordRegex();

    [GeneratedRegex(@"\s+\bor\b\s+")]
    private static partial Regex OrKeywordRegex();

    [GeneratedRegex(@"\bnot\s+")]
    private static partial Regex NotKeywordRegex();

    [GeneratedRegex(@"\bnil\b")]
    private static partial Regex NilKeywordRegex();
}
