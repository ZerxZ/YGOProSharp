using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using YGOProSharp.Abstractions.Scripting;

namespace WindBot.Game.AI.Lua
{
    internal static class DeckScriptNames
    {
        internal static bool HasExtension(string name) =>
            name.EndsWith(".lua", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith(".ers", StringComparison.OrdinalIgnoreCase);

        internal static string LogicalName(string name)
        {
            string file = Path.GetFileName(name.Replace('\\', '/'));
            return HasExtension(file) ? Path.GetFileNameWithoutExtension(file) : file;
        }

        // 显式指定后缀时必须精确匹配。同目录有同名脚本时保留旧 Lua 的优先级。
        internal static IEnumerable<string> Candidates(string name)
        {
            if (HasExtension(name))
            {
                yield return name;
                yield break;
            }
            yield return name + ".lua";
            yield return name + ".ers";
        }
    }

    /// <summary>
    /// 基于内存字典的 Lua 卡组脚本提供者，适用于单元测试、热重载、嵌入式资源或 Unity TextAsset 桥接。
    /// </summary>
    public sealed class InMemoryLuaDeckScriptProvider : ILuaScriptSourceProvider
    {
        private readonly Dictionary<string, string> _scripts;

        public InMemoryLuaDeckScriptProvider()
        {
            _scripts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        public InMemoryLuaDeckScriptProvider(IEnumerable<KeyValuePair<string, string>> scripts)
            : this()
        {
            if (scripts == null)
                return;

            foreach (KeyValuePair<string, string> pair in scripts)
                Add(pair.Key, pair.Value);
        }

        public InMemoryLuaDeckScriptProvider Add(string scriptName, string source)
        {
            if (string.IsNullOrWhiteSpace(scriptName))
                throw new ArgumentException("Script name cannot be null or whitespace.", nameof(scriptName));
            ArgumentNullException.ThrowIfNull(source);

            string normalized = NormalizeKey(scriptName);
            lock (_scripts)
                _scripts[normalized] = source;
            return this;
        }

        public bool Remove(string scriptName)
        {
            if (string.IsNullOrWhiteSpace(scriptName))
                return false;

            lock (_scripts)
                return DeckScriptNames.Candidates(scriptName.Trim().Replace('\\', '/')).Any(_scripts.Remove);
        }

        public bool TryGetScriptSource(string scriptName, out string source, out string chunkName)
        {
            source = null;
            chunkName = null;
            if (string.IsNullOrWhiteSpace(scriptName))
                return false;

            string key = scriptName.Trim().Replace('\\', '/');
            lock (_scripts)
            {
                foreach (string candidate in DeckScriptNames.Candidates(key))
                {
                    if (!_scripts.TryGetValue(candidate, out source))
                        continue;
                    chunkName = candidate;
                    return true;
                }
            }
            return false;
        }

        private static string NormalizeKey(string scriptName)
        {
            string trimmed = scriptName.Trim().Replace('\\', '/');
            return DeckScriptNames.HasExtension(trimmed) ? trimmed : trimmed + ".lua";
        }
    }

    /// <summary>
    /// 按候选目录查找 Lua / EraScript 卡组脚本。
    /// </summary>
    public sealed class FileSystemLuaDeckScriptProvider : ILuaScriptSourceProvider
    {
        private readonly string[] _searchDirectories;

        public FileSystemLuaDeckScriptProvider(params string[] searchDirectories)
        {
            if (searchDirectories != null && searchDirectories.Length > 0)
            {
                List<string> normalized = new List<string>(searchDirectories.Length);
                foreach (string directory in searchDirectories)
                {
                    if (!string.IsNullOrWhiteSpace(directory))
                        normalized.Add(directory.Trim());
                }

                _searchDirectories = normalized.Count > 0 ? normalized.ToArray() : CreateDefaultSearchDirectories();
            }
            else
            {
                _searchDirectories = CreateDefaultSearchDirectories();
            }
        }

        public IReadOnlyList<string> SearchDirectories => _searchDirectories;

        public bool TryGetScriptSource(string scriptName, out string source, out string chunkName)
        {
            source = null;
            chunkName = null;

            if (string.IsNullOrWhiteSpace(scriptName))
                return false;

            string path = ResolvePath(scriptName.Trim());
            if (path == null)
                return false;

            source = File.ReadAllText(path);
            chunkName = Path.GetFileName(path);
            return true;
        }

        /// <summary>
        /// 扫描搜索目录下的卡组脚本，生成对应的 <see cref="LuaDeckDescriptor"/> 列表。
        /// </summary>
        public IReadOnlyList<LuaDeckDescriptor> DiscoverDecks(
            string level = "Normal",
            bool allowOverride = false,
            SearchOption searchOption = SearchOption.TopDirectoryOnly)
        {
            List<LuaDeckDescriptor> result = new List<LuaDeckDescriptor>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string directory in _searchDirectories)
            {
                if (!Directory.Exists(directory))
                    continue;

                foreach (string filePath in Directory.EnumerateFiles(directory, "*.lua", searchOption)
                    .Concat(Directory.EnumerateFiles(directory, "*.ers", searchOption)))
                {
                    string deckName = Path.GetFileNameWithoutExtension(filePath);
                    if (string.IsNullOrWhiteSpace(deckName) || !seen.Add(deckName))
                        continue;

                    result.Add(new LuaDeckDescriptor(
                        name: deckName,
                        file: deckName,
                        scriptName: Path.GetFullPath(filePath),
                        level: level,
                        allowOverride: allowOverride));
                }
            }

            return result;
        }

        private string ResolvePath(string scriptName)
        {
            if (scriptName.Contains("..", StringComparison.Ordinal))
                return null;

            if (Path.IsPathRooted(scriptName))
            {
                foreach (string path in DeckScriptNames.Candidates(scriptName))
                    if (File.Exists(path) && IsWithinSearchDirectories(path))
                        return Path.GetFullPath(path);
                return null;
            }

            foreach (string directory in _searchDirectories)
            {
                if (string.IsNullOrWhiteSpace(directory))
                    continue;

                foreach (string candidate in DeckScriptNames.Candidates(scriptName))
                {
                    string path = Path.Combine(directory, candidate);
                    if (File.Exists(path) && IsWithinDirectory(path, directory))
                        return Path.GetFullPath(path);
                }
            }

            return null;
        }

        private bool IsWithinSearchDirectories(string candidatePath)
        {
            foreach (string directory in _searchDirectories)
            {
                if (!string.IsNullOrWhiteSpace(directory) && IsWithinDirectory(candidatePath, directory))
                    return true;
            }
            return false;
        }

        private static bool IsWithinDirectory(string candidatePath, string baseDirectory)
        {
            try
            {
                string fullCandidate = Path.GetFullPath(candidatePath);
                string fullBase = Path.GetFullPath(baseDirectory)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    + Path.DirectorySeparatorChar;
                StringComparison cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
                return fullCandidate.StartsWith(fullBase, cmp);
            }
            catch
            {
                return false;
            }
        }

        private static string[] CreateDefaultSearchDirectories()
        {
            string baseDir = AppContext.BaseDirectory;
            return
            [
                Path.Combine("Decks", "Lua"),
                Path.Combine("Deck", "Lua"),
                Path.Combine("Data", "WindBot", "Decks", "Lua"),
                "LuaDecks",
                Path.Combine("Data", "WindBot", "LuaDecks"),
                Path.Combine("Scripts", "WindBot"),
                Path.Combine(baseDir, "Decks", "Lua"),
                Path.Combine(baseDir, "Deck", "Lua"),
                Path.Combine(baseDir, "Data", "WindBot", "Decks", "Lua"),
                Path.Combine(baseDir, "LuaDecks"),
                Path.Combine(baseDir, "Data", "WindBot", "LuaDecks"),
                Path.Combine(baseDir, "Scripts", "WindBot")
            ];
        }
    }

    /// <summary>
    /// 组合多个 <see cref="ILuaScriptSourceProvider"/>，按顺序优先查找（常用于内存热更脚本覆盖磁盘脚本）。
    /// </summary>
    public sealed class CompositeLuaDeckScriptProvider : ILuaScriptSourceProvider
    {
        private readonly ILuaScriptSourceProvider[] _providers;

        public CompositeLuaDeckScriptProvider(params ILuaScriptSourceProvider[] providers)
        {
            List<ILuaScriptSourceProvider> list = new List<ILuaScriptSourceProvider>();
            if (providers != null)
            {
                foreach (ILuaScriptSourceProvider provider in providers)
                {
                    if (provider != null)
                        list.Add(provider);
                }
            }

            _providers = list.ToArray();
        }

        public bool TryGetScriptSource(string scriptName, out string source, out string chunkName)
        {
            foreach (ILuaScriptSourceProvider provider in _providers)
            {
                if (provider.TryGetScriptSource(scriptName, out source, out chunkName))
                    return true;
            }

            source = null;
            chunkName = null;
            return false;
        }
    }
}
