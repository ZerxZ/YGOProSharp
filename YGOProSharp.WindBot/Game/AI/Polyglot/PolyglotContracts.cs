using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace WindBot.Game.AI.Polyglot
{
    /// <summary>
    /// 多编程语言扩展卡组描述符（涵盖跨进程 JSON-RPC、Python、TypeScript/Node、Go、Rust、JS、Wasm 等任意外部执行器）。
    /// </summary>
    public sealed record ExternalDeckDescriptor(
        string Name,
        string File,
        string Kind,
        string Level = "Normal",
        string ScriptOrEndpoint = null,
        bool AllowOverride = false);

    /// <summary>
    /// 通用多语言卡组 AI 执行器提供者契约。
    /// 任意外部语言运行时或跨进程桥接器只需实现本接口并注册到 <see cref="DecksManager"/>，即可与内置 C# / Lua 执行器平等调度。
    /// </summary>
    public interface IDeckExecutorProvider
    {
        /// <summary>
        /// 语言或协议标识（如 <c>jsonrpc</c>、<c>python</c>、<c>typescript</c>、<c>go</c>、<c>js</c>、<c>wasm</c>）。
        /// </summary>
        string Kind { get; }

        /// <summary>
        /// 返回当前提供者已静态声明或目录扫描发现的卡组描述符列表。
        /// </summary>
        IReadOnlyList<ExternalDeckDescriptor> GetRegisteredDecks();

        /// <summary>
        /// 尝试按请求卡组名或 <c>.ydk</c> 文件名匹配并创建对应的 <see cref="Executor"/> 实例。
        /// </summary>
        bool TryCreateExecutor(
            string deckName,
            GameAI ai,
            Duel duel,
            out Executor executor,
            out ExternalDeckDescriptor matchedDescriptor);
    }

    /// <summary>
    /// 面向 <see cref="JsonRpcDeckExecutor"/> 的同步/短延迟 JSON-RPC 2.0 请求传输通道契约。
    /// </summary>
    public interface IJsonRpcBotTransport : IDisposable
    {
        /// <summary>
        /// 发送单条 JSON-RPC 2.0 请求并在指定超时（毫秒）内返回 JSON-RPC 响应对象；超时或连接断开时返回 <c>null</c> 或抛出异常由执行器兜底。
        /// </summary>
        JsonObject SendRequest(JsonObject request, int timeoutMilliseconds);
    }

    /// <summary>
    /// <c>Decks/Polyglot/*.deck.json</c> 跨语言卡组清单配置模型。
    /// </summary>
    public sealed class JsonRpcDeckManifest
    {
        [JsonPropertyName("name")]
        public string Name { get; set; }

        [JsonPropertyName("deck")]
        public string Deck { get; set; }

        [JsonPropertyName("language")]
        public string Language { get; set; } = "jsonrpc";

        [JsonPropertyName("level")]
        public string Level { get; set; } = "Normal";

        /// <summary>
        /// 传输方式：<c>http</c>（默认 HTTP POST JSON-RPC）、<c>ws</c>/<c>websocket</c>（持久 WebSocket）、<c>stdio</c>（受控本地子进程，默认需显式开启 <c>AllowProcessTransport</c>）。
        /// </summary>
        [JsonPropertyName("transport")]
        public string Transport { get; set; } = "http";

        /// <summary>
        /// <c>http(s)://...</c> 或 <c>ws(s)://...</c> 端点地址。
        /// </summary>
        [JsonPropertyName("endpoint")]
        public string Endpoint { get; set; }

        /// <summary>
        /// 当 <c>transport == "stdio"</c> 且宿主允许进程传输时的可执行文件名（禁止包含 shell 元字符）。
        /// </summary>
        [JsonPropertyName("command")]
        public string Command { get; set; }

        /// <summary>
        /// 当 <c>transport == "stdio"</c> 时传给可执行文件的参数数组。
        /// </summary>
        [JsonPropertyName("args")]
        public string[] Args { get; set; }

        /// <summary>
        /// 单次决策超时时间（毫秒，默认 1500ms，上限 15000ms）。
        /// </summary>
        [JsonPropertyName("timeoutMs")]
        public int TimeoutMilliseconds { get; set; } = 1500;

        /// <summary>
        /// 是否覆盖同名内置 C# 卡组。
        /// </summary>
        [JsonPropertyName("allowOverride")]
        public bool AllowOverride { get; set; }

        /// <summary>
        /// 远程异常或超时时是否抛出（默认 false：自动回退 C# <see cref="DefaultExecutor"/>）。
        /// </summary>
        [JsonPropertyName("throwOnError")]
        public bool ThrowOnError { get; set; }
    }

    /// <summary>
    /// 编程式注册的跨语言 JSON-RPC 卡组定义（支持自定义内存/网络/进程传输工厂）。
    /// </summary>
    public sealed class JsonRpcDeckDefinition
    {
        public string Name { get; init; }
        public string DeckFile { get; init; }
        public string Language { get; init; } = "jsonrpc";
        public string Level { get; init; } = "Normal";
        public string EndpointDescription { get; init; }
        public int TimeoutMilliseconds { get; init; } = 1500;
        public bool AllowOverride { get; init; }
        public bool ThrowOnError { get; init; }
        public Func<IJsonRpcBotTransport> TransportFactory { get; init; }
    }

    /// <summary>
    /// 标准 JSON-RPC 2.0 跨语言卡组提供者：
    /// 支持编程式注册、目录扫描 <c>*.deck.json</c> 清单，以及可选的默认远端多卡组服务端点（<see cref="DefaultEndpoint"/>）。
    /// </summary>
    public sealed class JsonRpcDeckExecutorProvider : IDeckExecutorProvider
    {
        private static readonly JsonSerializerOptions ManifestJsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        private readonly object _gate = new object();
        private readonly Dictionary<string, JsonRpcDeckDefinition> _byName =
            new Dictionary<string, JsonRpcDeckDefinition>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, JsonRpcDeckDefinition> _byFile =
            new Dictionary<string, JsonRpcDeckDefinition>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _manifestDirectories = new List<string>();

        public string Kind { get; }

        /// <summary>
        /// 是否允许通过 <c>*.deck.json</c> 启动本地 <c>stdio</c> 子进程传输（默认 <c>false</c>，防止不可信配置触发命令执行）。
        /// </summary>
        public bool AllowProcessTransport { get; init; }

        /// <summary>
        /// 可选的统一远端 JSON-RPC 端点（如 <c>http://127.0.0.1:8765/windbot</c> 或 <c>ws://127.0.0.1:8765/ws</c>），
        /// 配置后可按 <c>rpc:&lt;DeckName&gt;</c> 前缀动态创建跨语言执行器。
        /// </summary>
        public string DefaultEndpoint { get; init; }

        /// <summary>
        /// 默认单次回调超时时间（毫秒）。
        /// </summary>
        public int DefaultTimeoutMilliseconds { get; init; } = 1500;

        public JsonRpcDeckExecutorProvider(
            string kind = "jsonrpc",
            IEnumerable<string> manifestDirectories = null,
            bool allowProcessTransport = false,
            string defaultEndpoint = null,
            int defaultTimeoutMilliseconds = 1500)
        {
            Kind = string.IsNullOrWhiteSpace(kind) ? "jsonrpc" : kind.Trim();
            AllowProcessTransport = allowProcessTransport;
            DefaultEndpoint = string.IsNullOrWhiteSpace(defaultEndpoint) ? null : defaultEndpoint.Trim();
            DefaultTimeoutMilliseconds = Math.Clamp(defaultTimeoutMilliseconds, 50, 15000);

            if (manifestDirectories != null)
            {
                foreach (string dir in manifestDirectories)
                {
                    if (!string.IsNullOrWhiteSpace(dir))
                        _manifestDirectories.Add(dir.Trim());
                }
            }
        }

        private readonly HashSet<string> _manifestNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private long _lastManifestScanTick;

        public void Register(JsonRpcDeckDefinition definition)
        {
            ArgumentNullException.ThrowIfNull(definition);
            if (string.IsNullOrWhiteSpace(definition.Name))
                throw new ArgumentException("JsonRpcDeckDefinition.Name is required.", nameof(definition));
            if (definition.TransportFactory == null)
                throw new ArgumentException("JsonRpcDeckDefinition.TransportFactory is required.", nameof(definition));

            lock (_gate)
            {
                string trimmedName = definition.Name.Trim();
                _manifestNames.Remove(trimmedName);
                _byName[trimmedName] = definition;
                if (!string.IsNullOrWhiteSpace(definition.DeckFile))
                    _byFile[definition.DeckFile.Trim()] = definition;
            }
        }

        private void EnsureManifestsFresh()
        {
            if (_manifestDirectories.Count == 0)
                return;

            long now = Environment.TickCount64;
            if (now - Interlocked.Read(ref _lastManifestScanTick) < 2000)
                return;

            ReloadManifestDirectories();
        }

        public int ReloadManifestDirectories()
        {
            Interlocked.Exchange(ref _lastManifestScanTick, Environment.TickCount64);
            if (_manifestDirectories.Count == 0)
                return 0;

            List<JsonRpcDeckDefinition> discovered = new List<JsonRpcDeckDefinition>();
            foreach (string dir in _manifestDirectories)
            {
                if (!Directory.Exists(dir))
                    continue;

                foreach (string file in Directory.EnumerateFiles(dir, "*.deck.json", SearchOption.TopDirectoryOnly))
                {
                    try
                    {
                        JsonRpcDeckManifest manifest = JsonSerializer.Deserialize<JsonRpcDeckManifest>(File.ReadAllText(file), ManifestJsonOptions);
                        if (manifest == null || string.IsNullOrWhiteSpace(manifest.Name))
                            continue;

                        JsonRpcDeckDefinition def = BuildDefinitionFromManifest(manifest, Path.GetDirectoryName(Path.GetFullPath(file)));
                        discovered.Add(def);
                    }
                    catch (Exception ex)
                    {
                        Logger.WriteErrorLine($"[Polyglot] Failed to load deck manifest '{file}': {ex.Message}");
                    }
                }
            }

            lock (_gate)
            {
                foreach (string prevManifestName in _manifestNames)
                {
                    if (_byName.TryGetValue(prevManifestName, out JsonRpcDeckDefinition oldDef))
                    {
                        _byName.Remove(prevManifestName);
                        if (!string.IsNullOrWhiteSpace(oldDef.DeckFile) &&
                            _byFile.TryGetValue(oldDef.DeckFile.Trim(), out JsonRpcDeckDefinition mapped) &&
                            ReferenceEquals(mapped, oldDef))
                        {
                            _byFile.Remove(oldDef.DeckFile.Trim());
                        }
                    }
                }
                _manifestNames.Clear();

                for (int i = 0; i < discovered.Count; i++)
                {
                    JsonRpcDeckDefinition def = discovered[i];
                    string trimmedName = def.Name.Trim();
                    _manifestNames.Add(trimmedName);
                    _byName[trimmedName] = def;
                    if (!string.IsNullOrWhiteSpace(def.DeckFile))
                        _byFile[def.DeckFile.Trim()] = def;
                }
            }

            return discovered.Count;
        }

        public IReadOnlyList<ExternalDeckDescriptor> GetRegisteredDecks()
        {
            EnsureManifestsFresh();
            List<ExternalDeckDescriptor> list = new List<ExternalDeckDescriptor>();
            lock (_gate)
            {
                foreach (JsonRpcDeckDefinition def in _byName.Values)
                {
                    list.Add(new ExternalDeckDescriptor(
                        Name: def.Name,
                        File: def.DeckFile,
                        Kind: string.IsNullOrWhiteSpace(def.Language) ? Kind : def.Language,
                        Level: string.IsNullOrWhiteSpace(def.Level) ? "Normal" : def.Level,
                        ScriptOrEndpoint: def.EndpointDescription,
                        AllowOverride: def.AllowOverride));
                }
            }

            list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return list;
        }

        public bool TryCreateExecutor(
            string deckName,
            GameAI ai,
            Duel duel,
            out Executor executor,
            out ExternalDeckDescriptor matchedDescriptor)
        {
            executor = null;
            matchedDescriptor = null;
            if (string.IsNullOrWhiteSpace(deckName))
                return false;

            EnsureManifestsFresh();

            string trimmed = deckName.Trim();
            JsonRpcDeckDefinition def = null;
            lock (_gate)
            {
                if (!_byName.TryGetValue(trimmed, out def))
                    _byFile.TryGetValue(trimmed, out def);
            }

            if (def != null)
            {
                IJsonRpcBotTransport transport = def.TransportFactory();
                int timeoutMs = Math.Clamp(def.TimeoutMilliseconds, 50, 15000);
                JsonRpcDeckExecutor rpcExec = new JsonRpcDeckExecutor(
                    ai,
                    duel,
                    transport,
                    targetDeckName: def.Name,
                    defaultDeckFile: def.DeckFile,
                    timeoutMilliseconds: timeoutMs,
                    throwOnError: def.ThrowOnError);

                matchedDescriptor = new ExternalDeckDescriptor(
                    Name: def.Name,
                    File: rpcExec.Deck ?? def.DeckFile,
                    Kind: string.IsNullOrWhiteSpace(def.Language) ? Kind : def.Language,
                    Level: string.IsNullOrWhiteSpace(def.Level) ? "Normal" : def.Level,
                    ScriptOrEndpoint: def.EndpointDescription,
                    AllowOverride: def.AllowOverride);
                executor = rpcExec;
                return true;
            }

            // 支持配置了 DefaultEndpoint 时通过 "rpc:<DeckName>" 动态路由到外部跨语言服务
            if (!string.IsNullOrWhiteSpace(DefaultEndpoint) &&
                trimmed.StartsWith("rpc:", StringComparison.OrdinalIgnoreCase) &&
                trimmed.Length > 4)
            {
                string remoteDeck = trimmed.Substring(4).Trim();
                IJsonRpcBotTransport transport = CreateEndpointTransport(DefaultEndpoint);
                JsonRpcDeckExecutor rpcExec = new JsonRpcDeckExecutor(
                    ai,
                    duel,
                    transport,
                    targetDeckName: remoteDeck,
                    defaultDeckFile: remoteDeck,
                    timeoutMilliseconds: DefaultTimeoutMilliseconds,
                    throwOnError: false);

                matchedDescriptor = new ExternalDeckDescriptor(
                    Name: remoteDeck,
                    File: rpcExec.Deck ?? remoteDeck,
                    Kind: Kind,
                    Level: "Normal",
                    ScriptOrEndpoint: DefaultEndpoint,
                    AllowOverride: false);
                executor = rpcExec;
                return true;
            }

            return false;
        }

        private JsonRpcDeckDefinition BuildDefinitionFromManifest(JsonRpcDeckManifest manifest, string manifestDirectory)
        {
            string transportMode = (manifest.Transport ?? "http").Trim().ToLowerInvariant();
            int timeoutMs = Math.Clamp(manifest.TimeoutMilliseconds <= 0 ? DefaultTimeoutMilliseconds : manifest.TimeoutMilliseconds, 50, 15000);

            if (transportMode == "stdio" || transportMode == "process")
            {
                if (!AllowProcessTransport)
                {
                    throw new InvalidOperationException(
                        $"Manifest '{manifest.Name}' requests 'stdio' process transport, which is disabled by default for security. Set AllowProcessPolyglot=true or AllowProcessTransport=true to enable.");
                }

                if (string.IsNullOrWhiteSpace(manifest.Command))
                    throw new ArgumentException($"Manifest '{manifest.Name}' requires a non-empty 'command' for stdio transport.");

                string cmd = manifest.Command.Trim();
                string[] cmdArgs = manifest.Args ?? Array.Empty<string>();
                return new JsonRpcDeckDefinition
                {
                    Name = manifest.Name.Trim(),
                    DeckFile = string.IsNullOrWhiteSpace(manifest.Deck) ? manifest.Name.Trim() : manifest.Deck.Trim(),
                    Language = string.IsNullOrWhiteSpace(manifest.Language) ? "stdio" : manifest.Language.Trim(),
                    Level = string.IsNullOrWhiteSpace(manifest.Level) ? "Normal" : manifest.Level.Trim(),
                    EndpointDescription = $"stdio:{cmd}",
                    TimeoutMilliseconds = timeoutMs,
                    AllowOverride = manifest.AllowOverride,
                    ThrowOnError = manifest.ThrowOnError,
                    TransportFactory = () => new StdioProcessJsonRpcBotTransport(cmd, cmdArgs, manifestDirectory)
                };
            }

            string endpoint = string.IsNullOrWhiteSpace(manifest.Endpoint) ? DefaultEndpoint : manifest.Endpoint.Trim();
            if (string.IsNullOrWhiteSpace(endpoint))
                throw new ArgumentException($"Manifest '{manifest.Name}' requires an 'endpoint' URL.");

            return new JsonRpcDeckDefinition
            {
                Name = manifest.Name.Trim(),
                DeckFile = string.IsNullOrWhiteSpace(manifest.Deck) ? manifest.Name.Trim() : manifest.Deck.Trim(),
                Language = string.IsNullOrWhiteSpace(manifest.Language) ? Kind : manifest.Language.Trim(),
                Level = string.IsNullOrWhiteSpace(manifest.Level) ? "Normal" : manifest.Level.Trim(),
                EndpointDescription = endpoint,
                TimeoutMilliseconds = timeoutMs,
                AllowOverride = manifest.AllowOverride,
                ThrowOnError = manifest.ThrowOnError,
                TransportFactory = () => CreateEndpointTransport(endpoint, transportMode)
            };
        }

        private static IJsonRpcBotTransport CreateEndpointTransport(string endpoint, string explicitMode = null)
        {
            if (!Uri.TryCreate(endpoint, UriKind.Absolute, out Uri uri))
                throw new ArgumentException($"Invalid JSON-RPC endpoint URI '{endpoint}'.", nameof(endpoint));

            string scheme = uri.Scheme.ToLowerInvariant();
            bool useWs = string.Equals(explicitMode, "ws", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(explicitMode, "websocket", StringComparison.OrdinalIgnoreCase) ||
                         scheme == "ws" ||
                         scheme == "wss";

            if (useWs)
                return new WebSocketJsonRpcBotTransport(uri);

            if (scheme == "http" || scheme == "https")
                return new HttpJsonRpcBotTransport(uri);

            throw new NotSupportedException($"Unsupported JSON-RPC endpoint scheme '{uri.Scheme}'. Use http, https, ws, or wss.");
        }
    }
}
