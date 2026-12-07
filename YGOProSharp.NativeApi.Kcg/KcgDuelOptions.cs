namespace YGOProSharp.NativeApi.Kcg;

/// <summary>
/// 创建单局 KCG（knight00/ocgcore-KCG）duel 的托管配置（每局独立回调、Xoshiro256 种子与可选 <c>Duel.GetRandomGroup</c> 卡池）。
/// </summary>
public sealed class KcgDuelOptions
{
    /// <summary>
    /// Xoshiro256 随机种子（必须为 4 个 <see cref="ulong"/> 且不能全为 0）。
    /// </summary>
    public ulong[] Seed { get; init; } = [0x9E3779B97F4A7C15UL, 0xBF58476D1CE4E5B9UL, 0x94D049BB133111EBUL, 0xD6E8FEB86659FD93UL];

    public KcgDuelFlags Flags { get; init; } = KcgDuelFlags.ModeMr5;

    public KcgPlayerOptions Team1 { get; init; } = KcgPlayerOptions.Default;

    public KcgPlayerOptions Team2 { get; init; } = KcgPlayerOptions.Default;

    public required Func<uint, KcgCardData?> CardReader { get; init; }

    public required Func<string, byte[]?> ScriptReader { get; init; }

    public Action<string, KcgLogType>? LogHandler { get; init; }

    /// <summary>
    /// 可选：注入供 KCG 扩展 Lua 函数 <c>Duel.GetRandomGroup</c>（<c>options.payload5</c>）检索的候选卡池。
    /// 若为空，托管封装会自动注入空 C++ 字典以确保 <c>OCG_DestroyDuel</c> 安全释放。
    /// </summary>
    public IReadOnlyList<KcgCardData>? RandomCardPool { get; init; }

    /// <summary>
    /// 默认禁用 Lua 的 <c>io</c> / <c>dofile</c> / <c>loadfile</c> 等危险能力。
    /// </summary>
    public bool EnableUnsafeLibraries { get; init; }

    /// <summary>
    /// 是否在建局时自动加载零热路径开销的 Lua 硬化引导脚本（默认开启；拦截字节码、<c>Group.__gc</c> UAF、<c>Debug</c> 写接口与 <c>FromLuaRef</c>）。
    /// </summary>
    public bool EnableLuaHardening { get; init; } = true;
}
