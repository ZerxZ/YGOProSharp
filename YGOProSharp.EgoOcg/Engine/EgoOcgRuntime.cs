using Microsoft.Extensions.Logging;
using YGOProSharp.Abstractions.Logging;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Formats;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.EgoOcg.Engine;

/// <summary>
/// EgoOcg 纯托管运行时（实现 <see cref="IOcgRuntime"/> 与 <see cref="IDuelFactory"/>）。
/// 可直接替代 <c>NativeOcgRuntime</c> 注入 <c>YGOProSharp.Server</c>，无需任何 C++ 原生动态库；
/// 同时原生支持独立 <c>ego/</c> 目录的新一代 <c>.erc</c>/<c>.ers</c> 内容目录与传统 <c>script/*.lua</c> 隔离加载。
/// </summary>
public sealed class EgoOcgRuntime(Func<IEgoLuaRuntime?>? luaRuntimeFactory = null) : IOcgRuntime, IDuelFactory
{
    private Func<uint, EgoCardData?>? _cardReader;
    private Func<string, byte[]?>? _scriptReader;
    private Func<string, byte[]?>? _eraScriptReader;
    private Func<IEgoLuaRuntime?> _luaRuntimeFactory = luaRuntimeFactory ?? EraScriptEgoRuntimeFactory.TryCreate;
    private bool _disposed;

    public EgoScriptRegistry ScriptRegistry { get; } = new();
    public EgoContentCatalog ContentCatalog { get; } = new();
    public EgoContentLayout ContentLayout { get; set; } = EgoContentLayout.Default;
    public IDuelFactory DuelFactory => this;

    public void Initialize(OcgRuntimeOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _cardReader = EgoDuelOptions.WrapClassicCardProvider(options.CardDataProvider);
        _scriptReader = EgoDuelOptions.WrapClassicScriptProvider(options.ScriptProvider);

        // 自动探测工作区下独立 ego/ 目录（若存在则加载 .erc/.ers，不触碰 script/）
        if (!string.IsNullOrWhiteSpace(options.RootPath))
        {
            EgoDirectoryContentSource eraDir = new(options.RootPath, ContentLayout);
            if (Directory.Exists(eraDir.EraRootFullPath))
            {
                var logger = AppLog.For<EgoOcgRuntime>();
                foreach (string diagnostic in eraDir.LoadAll(ContentCatalog, ScriptRegistry))
                    logger.LogWarning("EgoOcg 加载内容时收到诊断 {Diagnostic}", diagnostic);
                _eraScriptReader = eraDir.TryReadEraScript;
            }
        }
    }

    public void SetEraScriptReader(Func<string, byte[]?>? reader) => _eraScriptReader = reader;

    public void SetLuaRuntimeFactory(Func<IEgoLuaRuntime?> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _luaRuntimeFactory = factory;
    }

    public IDuelSession Create(uint seed)
    {
        ThrowIfDisposed();
        return CreateSession(new EgoMt19937Rng(seed));
    }

    public IDuelSession Create(ReadOnlySpan<uint> seedSequence)
    {
        ThrowIfDisposed();
        return CreateSession(new EgoMt19937Rng(seedSequence));
    }

    public IDuelSession CreateLegacy(uint seed)
    {
        ThrowIfDisposed();
        return CreateSession(new EgoMt19937Rng(seed));
    }

    public EgoDuelSession CreateEdoStyle(ReadOnlySpan<ulong> xoshiroSeed, EgoDuelFlags flags = EgoDuelFlags.ModeMr5)
    {
        ThrowIfDisposed();
        return CreateSession(new EgoXoshiro256Rng(xoshiroSeed), flags);
    }

    private EgoDuelSession CreateSession(IEgoRng rng, EgoDuelFlags flags = EgoDuelFlags.ModeMr5) =>
        new(new EgoDuelOptions
        {
            Flags = flags,
            Rng = rng,
            ContentCatalog = ContentCatalog.Cards.Count > 0 ? ContentCatalog : null,
            ContentLayout = ContentLayout,
            EraScriptReader = _eraScriptReader,
            CardReader = _cardReader,
            ScriptReader = _scriptReader,
            ScriptRegistry = ScriptRegistry,
            LuaRuntime = _luaRuntimeFactory()
        });

    public void Dispose() => _disposed = true;

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
