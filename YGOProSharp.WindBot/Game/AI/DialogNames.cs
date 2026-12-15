namespace WindBot.Game.AI;

/// <summary>脚本、注册名和 JSON 使用一致的区域、主语言、通用名称查找顺序。</summary>
internal static class DialogNames
{
    internal static bool IsLua(string name) => name.EndsWith(".lua", StringComparison.OrdinalIgnoreCase);
    internal static bool IsJson(string name) => name.EndsWith(".json", StringComparison.OrdinalIgnoreCase);
    internal static string WithoutLua(string name) => IsLua(name) ? name[..^4] : name;

    internal static string FileLocale(string name)
    {
        string stem = IsJson(name) ? name[..^5] : WithoutLua(name);
        string suffix = stem[(stem.LastIndexOf('.') + 1)..];
        return WindBotLocalization.SupportedLocales.FirstOrDefault(
            tag => tag.Equals(suffix, StringComparison.OrdinalIgnoreCase));
    }

    // 同一角色允许按文件名或目录分语言。内存和磁盘都不能退到其他目录的同名文件。
    internal static IEnumerable<string> ScriptFiles(string name)
    {
        string path = name.Replace('\\', '/');
        yield return IsLua(path) ? path : path + ".lua";
        if (Path.IsPathRooted(path))
            yield break;

        string stem = WithoutLua(path);
        int dot = stem.LastIndexOf('.');
        if (dot > stem.LastIndexOf('/') + 1 && dot + 1 < stem.Length)
            yield return stem[..dot] + "/" + stem[(dot + 1)..] + ".lua";
        else if (!stem.Contains('/'))
        {
            yield return stem + "/default.lua";
            yield return stem + "/index.lua";
        }
    }

    internal static IEnumerable<string> Candidates(string name, string locale)
    {
        string stem = WithoutLua(name);
        if (!string.IsNullOrEmpty(locale) && !HasSuffix(stem, locale) && FileLocale(name) == null)
        {
            bool generic = stem.Equals("default", StringComparison.OrdinalIgnoreCase);
            yield return stem + "." + locale;
            if (generic)
                yield return locale;

            string primary = WindBotLocalization.GetPrimaryLanguage(locale);
            if (!primary.Equals(locale, StringComparison.OrdinalIgnoreCase) && !HasSuffix(stem, primary))
            {
                yield return stem + "." + primary;
                if (generic)
                    yield return primary;
            }
        }

        yield return stem;
    }

    // 带区域后缀的脚本可以继续使用不带后缀的 dialog("角色名")。
    internal static string Scope(string name, string locale)
    {
        string stem = Path.GetFileName(WithoutLua(name).Replace('\\', '/'));
        if (FileLocale(name) is { } fileLocale && stem.Length > fileLocale.Length)
            return stem[..^(fileLocale.Length + 1)];
        if (!string.IsNullOrEmpty(locale))
        {
            if (stem.EndsWith("." + locale, StringComparison.OrdinalIgnoreCase))
                return stem[..^(locale.Length + 1)];
            string primary = WindBotLocalization.GetPrimaryLanguage(locale);
            if (stem.EndsWith("." + primary, StringComparison.OrdinalIgnoreCase))
                return stem[..^(primary.Length + 1)];
        }
        return stem;
    }

    private static bool HasSuffix(string name, string tag) =>
        name.Equals(tag, StringComparison.OrdinalIgnoreCase) || name.EndsWith("." + tag, StringComparison.OrdinalIgnoreCase);
}
