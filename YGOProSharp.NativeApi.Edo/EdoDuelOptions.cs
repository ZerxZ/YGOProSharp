namespace YGOProSharp.NativeApi.Edo;

/// <summary>
/// 创建单局 EDOPro duel 的托管配置（每局独立回调与 Xoshiro256 种子）。
/// </summary>
public sealed class EdoDuelOptions
{
    /// <summary>
    /// Xoshiro256 随机种子（必须为 4 个 <see cref="ulong"/> 且不能全为 0）。
    /// </summary>
    public ulong[] Seed { get; init; } = [0x9E3779B97F4A7C15UL, 0xBF58476D1CE4E5B9UL, 0x94D049BB133111EBUL, 0xD6E8FEB86659FD93UL];

    public EdoDuelFlags Flags { get; init; } = EdoDuelFlags.ModeMr5;

    public EdoPlayerOptions Team1 { get; init; } = EdoPlayerOptions.Default;

    public EdoPlayerOptions Team2 { get; init; } = EdoPlayerOptions.Default;

    public required Func<uint, EdoCardData?> CardReader { get; init; }

    public required Func<string, byte[]?> ScriptReader { get; init; }

    public Action<string, EdoLogType>? LogHandler { get; init; }

    /// <summary>
    /// 默认禁用 Lua 的 <c>io</c> / <c>dofile</c> / <c>loadfile</c> 等危险能力。
    /// </summary>
    public bool EnableUnsafeLibraries { get; init; }

    /// <summary>
    /// 是否在建局时自动加载零热路径开销的 Lua 硬化引导脚本（默认开启；拦截字节码、<c>Group.__gc</c> UAF、<c>Debug</c> 写接口与 <c>FromLuaRef</c>）。
    /// </summary>
    public bool EnableLuaHardening { get; init; } = true;
}
