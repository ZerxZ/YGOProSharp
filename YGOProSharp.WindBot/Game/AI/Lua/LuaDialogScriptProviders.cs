using System;
using System.Collections.Generic;
using System.IO;
using YGOProSharp.Abstractions.Scripting;

namespace WindBot.Game.AI.Lua
{
    /// <summary>
    /// 基于内存字典的 Lua 对话脚本提供者，适用于单元测试、热重载、嵌入式资源或 Unity TextAsset 桥接。
    /// </summary>
    public sealed class InMemoryLuaDialogScriptProvider : ILuaScriptSourceProvider
    {
        private readonly Dictionary<string, string> _scripts;

        public InMemoryLuaDialogScriptProvider()
        {
            _scripts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        public InMemoryLuaDialogScriptProvider(IEnumerable<KeyValuePair<string, string>> scripts)
            : this()
        {
            if (scripts == null)
                return;

            foreach (KeyValuePair<string, string> pair in scripts)
                Add(pair.Key, pair.Value);
        }

        public InMemoryLuaDialogScriptProvider Add(string scriptName, string source)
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
                return _scripts.Remove(NormalizeKey(scriptName));
        }

        public bool TryGetScriptSource(string scriptName, out string source, out string chunkName)
        {
            source = null;
            chunkName = null;
            if (string.IsNullOrWhiteSpace(scriptName))
                return false;

            lock (_scripts)
            {
                foreach (string key in DialogNames.ScriptFiles(scriptName.Trim()))
                {
                    if (!_scripts.TryGetValue(key, out source))
                        continue;
                    chunkName = key;
                    return true;
                }
            }
            return false;
        }

        private static string NormalizeKey(string scriptName)
        {
            string path = scriptName.Trim().Replace('\\', '/');
            return DialogNames.IsLua(path) ? path : path + ".lua";
        }
    }

    /// <summary>
    /// 基于文件系统的 Lua 对话脚本提供者。按候选目录查找 <c>.lua</c> 对话脚本。
    /// </summary>
    public sealed class FileSystemLuaDialogScriptProvider : ILuaScriptSourceProvider
    {
        private readonly string[] _searchDirectories;

        public FileSystemLuaDialogScriptProvider(params string[] searchDirectories)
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
        /// 扫描搜索目录下的所有 <c>.lua</c> 文件，生成对应的 <see cref="LuaDialogDescriptor"/> 列表。
        /// </summary>
        public IReadOnlyList<LuaDialogDescriptor> DiscoverDialogs(
            bool allowOverride = false,
            SearchOption searchOption = SearchOption.TopDirectoryOnly)
        {
            List<LuaDialogDescriptor> result = new List<LuaDialogDescriptor>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string directory in _searchDirectories)
            {
                if (!Directory.Exists(directory))
                    continue;

                foreach (string filePath in Directory.EnumerateFiles(directory, "*.lua", searchOption))
                {
                    string dialogName = Path.GetFileNameWithoutExtension(filePath);
                    if (string.IsNullOrWhiteSpace(dialogName) || !seen.Add(dialogName))
                        continue;

                    result.Add(new LuaDialogDescriptor(
                        name: dialogName,
                        scriptName: Path.GetFullPath(filePath),
                        allowOverride: allowOverride));
                }
            }

            return result;
        }

        private string ResolvePath(string scriptName)
        {
            if (scriptName.Contains("..", StringComparison.Ordinal))
                return null;

            foreach (string directory in _searchDirectories)
            {
                foreach (string candidate in DialogNames.ScriptFiles(scriptName))
                {
                    string path = Path.Combine(directory, candidate);
                    if (IsWithinDirectory(path, directory) && File.Exists(path))
                        return Path.GetFullPath(path);
                }
            }
            return null;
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
                Path.Combine("Dialogs", "Lua"),
                Path.Combine("Dialog", "Lua"),
                "Dialogs",
                Path.Combine("Data", "WindBot", "Dialogs", "Lua"),
                Path.Combine("Data", "WindBot", "Dialogs"),
                "LuaDialogs",
                Path.Combine("Data", "WindBot", "LuaDialogs"),
                Path.Combine(baseDir, "Dialogs", "Lua"),
                Path.Combine(baseDir, "Dialog", "Lua"),
                Path.Combine(baseDir, "Dialogs"),
                Path.Combine(baseDir, "Data", "WindBot", "Dialogs", "Lua"),
                Path.Combine(baseDir, "Data", "WindBot", "Dialogs"),
                Path.Combine(baseDir, "LuaDialogs"),
                Path.Combine(baseDir, "Data", "WindBot", "LuaDialogs")
            ];
        }
    }

    /// <summary>
    /// 组合多个 <see cref="ILuaScriptSourceProvider"/>，按顺序优先查找对话脚本。
    /// </summary>
    public sealed class CompositeLuaDialogScriptProvider : ILuaScriptSourceProvider
    {
        private readonly ILuaScriptSourceProvider[] _providers;

        public CompositeLuaDialogScriptProvider(params ILuaScriptSourceProvider[] providers)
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
