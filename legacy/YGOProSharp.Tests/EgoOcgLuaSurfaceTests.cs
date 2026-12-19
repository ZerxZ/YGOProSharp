using System.Text.RegularExpressions;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.Tests;

public sealed class EgoOcgLuaSurfaceTests
{
    [Fact]
    public void LuaDeclarationsKeepClassicEdoAndKcgExtensionsSeparate()
    {
        string kcg = EgoLuaApiGenerator.GenerateLuaLsDeclarations(EgoLuaApiTarget.KcgCompat);
        string edo = EgoLuaApiGenerator.GenerateLuaLsDeclarations(EgoLuaApiTarget.EdoCompat);
        string classic = EgoLuaApiGenerator.GenerateLuaLsDeclarations(EgoLuaApiTarget.YgoCompat);
        string unified = EgoLuaApiGenerator.GenerateLuaLsDeclarations(EgoLuaApiTarget.EgoUnified);
        Assert.Contains("function Duel.LoadScript(", unified);
        Assert.Contains("function Duel.Sendto(", unified);
        Assert.DoesNotContain("Duel.LoadScript", classic);
        Assert.Contains("function Duel.Sendto(", edo);
        Assert.DoesNotContain("Duel.Sendto(", classic);
        Assert.Contains("function Card:Recreate(", edo);
        Assert.DoesNotContain("Card:Recreate(", classic);
        Assert.Contains("function Duel.GetCardLevelFromCode(", kcg);
        Assert.Contains("function Duel.GetCardLevelFromCode(", edo);
        Assert.DoesNotContain("function Duel.GetCardLevelFromCode(", classic);
        Assert.Contains("function Duel.ReadCard(", kcg);
        Assert.Contains("function Effect:SetHandler(", kcg);
        Assert.Contains("CARDDATA_LINK_MARKER = 0xC", kcg);
        Assert.DoesNotContain("CARDDATA_LINK_MARKER", edo);
        Assert.DoesNotContain("function Duel.ReadCard(", edo);
        Assert.DoesNotContain("function Effect:SetHandler(", classic);
    }

    [Theory]
    [InlineData(EgoApiProfile.Classic, "YGOProSharp.Native/ygopro-core", 616)]
    [InlineData(EgoApiProfile.Edo, "YGOProSharp.Native.Edo/ygopro-core", 650)]
    [InlineData(EgoApiProfile.Kcg, "YGOProSharp.Native.Kcg/ocgcore-KCG", 670)]
    public void NativeExportsAreInTheGeneratedCatalog(EgoApiProfile profile, string path, int minimum)
    {
        string directory = Path.Combine(FindRepositoryRoot(), path);
        Assert.SkipUnless(File.Exists(Path.Combine(directory, "libcard.cpp")), $"未提供原生对照源码 {path}。");
        HashSet<string> expected = new(StringComparer.Ordinal);
        foreach (string library in new[] { "Card", "Effect", "Group", "Duel", "Debug" })
        {
            string source = File.ReadAllText(Path.Combine(directory, $"lib{library.ToLowerInvariant()}.cpp"));
            foreach (string name in ReadExports(source, profile))
                expected.Add($"{library}.{name}");
        }

        // 保留当前参考源码的下界，防止注册宏改名或解析器退化时空集合也能通过。
        Assert.True(expected.Count >= minimum, $"{profile} 只识别出 {expected.Count} 个 API，预期至少 {minimum} 个。");
        var target = profile switch
        {
            EgoApiProfile.Classic => EgoLuaApiCompat.Ygo,
            EgoApiProfile.Edo => EgoLuaApiCompat.Edo,
            EgoApiProfile.Kcg => EgoLuaApiCompat.Edo | EgoLuaApiCompat.Kcg,
            _ => throw new ArgumentOutOfRangeException(nameof(profile))
        };
        var generated = EgoLuaBridge.GeneratedMethods.Where(m => (m.Compat & target) != 0)
            .Select(m => $"{m.Library}.{m.LuaName}");
        var missing = expected.Except(generated, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        Assert.True(missing.Length == 0, $"{profile} 目录缺失 {string.Join(", ", missing)}");
    }

    private static IEnumerable<string> ReadExports(string source, EgoApiProfile profile)
    {
        // 先拼接 C++ 续行，再去掉注释与宏定义，防止将宏体中的形参当作真实函数名。
        string joined = Regex.Replace(source, @"\\\r?\n", "");
        string code = Regex.Replace(joined, @"(?s:/\*.*?\*/)|//[^\r\n]*|(?m:^[ \t]*#[^\r\n]*)", " ");
        if (profile == EgoApiProfile.Classic)
        {
            foreach (Match match in Regex.Matches(code, """\{\s*"(\w+)"\s*,\s*scriptlib::"""))
                yield return match.Groups[1].Value;
            yield break;
        }

        // 额外覆盖 LUA_FUNCTION_ALIAS 和 LUA_FUNCTION_EXISTING 注册的别名及已有函数。
        const string functions = @"(?m)^[ \t]*(?:LUA_(?:STATIC_)?FUNCTION(?:_ALIAS|_EXISTING)?|CARD_INFO_FUNC)\s*\(\s*(\w+)\s*[,)]";
        foreach (Match match in Regex.Matches(code, functions))
            yield return match.Groups[1].Value;
        foreach (Match match in Regex.Matches(code, @"(?m)^[ \t]*INFO_FUNC_FROM_CODE\s*\(\s*(\w+)\s*,"))
            yield return $"GetCard{match.Groups[1].Value}FromCode";
    }

    [Fact]
    public void EveryGeneratedMethodIsAFunctionInTheNluaSandbox()
    {
        // 即使没有检出子模块也要实际加载 NLua，检查最终安装的表。这里只读取函数类型，不调用调试写接口。
        List<string> errors = [];
        using EgoDuel duel = new(new EgoDuelOptions
        {
            LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate(),
            LogHandler = (message, type) => { if (type == EgoLogType.Error) errors.Add(message); }
        });
        StringBuilder script = new("""
            local missing = {}
            local function check(lib, prefix, names)
                for name in string.gmatch(names, '%S+') do
                    if type(lib) ~= 'table' or type(lib[name]) ~= 'function' then
                        missing[#missing + 1] = prefix .. '.' .. name
                    end
                end
            end
            """);
        Assert.NotEmpty(EgoLuaBridge.GeneratedMethods);
        foreach (var group in EgoLuaBridge.GeneratedMethods.GroupBy(m => m.Library, StringComparer.Ordinal))
        {
            string names = string.Join(' ', group.Select(m => m.LuaName).Order(StringComparer.Ordinal));
            script.AppendLine().Append($"check({group.Key}, '{group.Key}', '{names}')");
            if (group.Key == "Group")
            {
                string operators = string.Join(' ', group.Select(m => m.LuaName).Where(n => n.StartsWith("__", StringComparison.Ordinal)));
                Assert.NotEmpty(operators);
                script.AppendLine().Append($"check(getmetatable(Group.CreateGroup()), 'Group metatable', '{operators}')");
            }
        }
        script.AppendLine().Append("assert(#missing == 0, table.concat(missing, ', '))");
        bool loaded = duel.LoadLegacyLuaSource("lua-surface.lua", Encoding.UTF8.GetBytes(script.ToString()));
        Assert.True(loaded && errors.Count == 0, string.Join(Environment.NewLine, errors));
    }
}
