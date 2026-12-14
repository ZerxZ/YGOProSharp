using Microsoft.Extensions.Logging;
using YGOProSharp.Abstractions.Logging;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Formats;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.EgoOcg.Engine;

/// <summary>OCG 11.0 创建结果，数值与 EDO 和 KCG 一致。</summary>
public enum EgoDuelCreationStatus
{
    Success, NoOutput, NotCreated, NullDataReader, NullScriptReader, IncompatibleLuaApi, NullRngSeed
}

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
    /// <summary>所有建局入口共用的注册器。每局先注册运行时钩子，再注册该局自有钩子。</summary>
    public Action<EgoDuelHooks>? ConfigureHooks { get; init; }
    public IDuelFactory DuelFactory => this;

    public void Initialize(OcgRuntimeOptions options)
    {
        ThrowIfDisposed();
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

    /// <summary>与 NativeDuelFactory 一致，使用单种子产生八个种子字，再调用 v2。</summary>
    public IDuelSession Create(uint seed)
    {
        ThrowIfDisposed();
        EgoMt19937Rng generator = new(seed);
        Span<uint> words = stackalloc uint[OcgCoreConstants.SeedCount];
        for (int i = 0; i < words.Length; i++)
            words[i] = generator.NextUInt32();
        return Create(words);
    }

    public IDuelSession Create(ReadOnlySpan<uint> seedSequence)
    {
        ThrowIfDisposed();
        if (seedSequence.Length != OcgCoreConstants.SeedCount)
            throw new ArgumentException($"需要 {OcgCoreConstants.SeedCount} 个 32 位种子字。", nameof(seedSequence));
        return CreateSession(new EgoDuelOptions { Rng = new EgoMt19937Rng(seedSequence) });
    }

    public IDuelSession CreateLegacy(uint seed)
    {
        ThrowIfDisposed();
        return CreateSession(new EgoDuelOptions { Rng = new EgoMt19937Rng(seed) });
    }

    /// <summary>报告兼容的宿主 API 版本，与脚本和规则的覆盖范围独立。</summary>
    public static Version GetVersion() => new(11, 0);

    public EgoDuelSession CreateEdoStyle(ReadOnlySpan<ulong> xoshiroSeed, EgoDuelFlags flags = EgoDuelFlags.ModeMr5) =>
        CreateModern(xoshiroSeed, flags, EgoApiProfile.Edo);

    public EgoDuelSession CreateKcgStyle(ReadOnlySpan<ulong> xoshiroSeed, EgoDuelFlags flags = EgoDuelFlags.ModeMr5) =>
        CreateModern(xoshiroSeed, flags, EgoApiProfile.Kcg);

    private EgoDuelSession CreateModern(ReadOnlySpan<ulong> seed, EgoDuelFlags flags, EgoApiProfile profile)
    {
        ThrowIfDisposed();
        return CreateSession(new EgoDuelOptions
        {
            Flags = flags,
            MasterRule = EgoDuelRuleset.InferMasterRule(flags),
            Rng = new EgoXoshiro256Rng(seed),
            Profile = profile
        });
    }

    /// <summary>OCG_CreateDuel 对应的严格入口。允许按局覆盖读取器、两队开局数值及日志。</summary>
    public EgoDuelCreationStatus CreateDuel(ReadOnlySpan<ulong> seed, EgoDuelOptions options,
        out EgoDuelSession? session)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(options);
        session = null;
        if (options.CardReader is null && _cardReader is null)
            return EgoDuelCreationStatus.NullDataReader;
        if (options.ScriptReader is null && _scriptReader is null)
            return EgoDuelCreationStatus.NullScriptReader;
        if (seed.Length != 4 || !seed.ContainsAnyExcept(0UL))
            return EgoDuelCreationStatus.NullRngSeed;

        session = CreateSession(options with
        {
            Profile = options.Profile == EgoApiProfile.Kcg ? EgoApiProfile.Kcg : EgoApiProfile.Edo,
            MasterRule = EgoDuelRuleset.InferMasterRule(options.Flags),
            Rng = new EgoXoshiro256Rng(seed)
        });
        return EgoDuelCreationStatus.Success;
    }

    public EgoDuelSession CreateSession(EgoDuelOptions options)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(options);
        IEgoLuaRuntime? lua = options.LuaRuntime ?? _luaRuntimeFactory();
        try
        {
            return new EgoDuelSession(options with
            {
                ContentCatalog = options.ContentCatalog ?? ContentCatalog,
                ContentLayout = options.ContentLayout == EgoContentLayout.Default ? ContentLayout : options.ContentLayout,
                EraScriptReader = options.EraScriptReader ?? _eraScriptReader,
                CardReader = options.CardReader ?? _cardReader,
                ScriptReader = options.ScriptReader ?? _scriptReader,
                ScriptRegistry = options.ScriptRegistry ?? ScriptRegistry,
                ConfigureHooks = ConfigureHooks + options.ConfigureHooks,
                LuaRuntime = lua
            });
        }
        catch
        {
            if (options.LuaRuntime is null)
                lua?.Dispose();
            throw;
        }
    }

    public void Dispose() => _disposed = true;

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
