using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Formats;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.EgoOcg.Engine;

/// <summary>
/// 单方玩家开局配置值对象。
/// </summary>
public sealed record EgoPlayerStartConfig(int StartLp = 8000, int StartHand = 5, int DrawCount = 1);

/// <summary>选择宿主的消息、响应和卡片数据语义，和决斗规则版本互相独立。</summary>
public enum EgoApiProfile { Classic, Edo, Kcg }

/// <summary>
/// 单局 EgoOcg 配置：
/// 1) 新一代内容入口（<see cref="ContentCatalog"/>、<see cref="ContentLayout"/> 与独立隔离的 <see cref="EraScriptReader"/>，仅读 <c>ego/</c> 目录）；
/// 2) 旧生态兼容入口（<see cref="CardReader"/>、<see cref="ScriptReader"/>，仅读 <c>script/</c> 下的 <c>.lua</c>）。
/// </summary>
public sealed record EgoDuelOptions
{
    public EgoApiProfile Profile { get; init; }
    public EgoDuelFlags Flags { get; init; } = EgoDuelFlags.ModeMr5;
    public int MasterRule { get; init; } = 5;
    public IEgoRng? Rng { get; init; }

    /// <summary>仅在宿主没有排好牌序且明确请求时洗起始牌组。</summary>
    public bool ShuffleOnStart { get; init; }

    /// <summary>按原生消息流程要求客户端对空连锁窗口也显式回复 -1。现代会话默认开启。</summary>
    public bool? PromptEmptyChains { get; init; }

    public int Team0StartLp { get; init; } = 8000;
    public int Team0StartHand { get; init; } = 5;
    public int Team0DrawCount { get; init; } = 1;

    public int Team1StartLp { get; init; } = 8000;
    public int Team1StartHand { get; init; } = 5;
    public int Team1DrawCount { get; init; } = 1;

    /// <summary>新一代无包袱内容目录（.erc / JSON 卡片、字段、卡组、规则集、禁限表）。</summary>
    public EgoContentCatalog? ContentCatalog { get; init; }

    /// <summary>目录隔离布局（默认 <c>ego/</c> 承载 EraScript，<c>script/</c> 仅承载传统 YGO/EDO Lua）。</summary>
    public EgoContentLayout ContentLayout { get; init; } = EgoContentLayout.Default;

    /// <summary>独立隔离的 EraScript 读取器（仅加载 <c>ego/</c> 目录下的 <c>.ers</c>，不与旧 <c>script/*.lua</c> 混用）。</summary>
    public Func<string, byte[]?>? EraScriptReader { get; init; }

    /// <summary>旧生态卡片数据读取器（兼容 <c>cards.cdb</c> / <see cref="ICardDataProvider"/>）。</summary>
    public Func<uint, EgoCardData?>? CardReader { get; init; }

    /// <summary>读取数据后立即复制，在此回调中可回收原始卡片数据。</summary>
    public Action<EgoCardData>? CardReaderDone { get; init; }

    /// <summary>KCG 整库筛选的候选卡密。只读卡库，由宿主提供。</summary>
    public Func<IEnumerable<uint>>? CardCodes { get; init; }

    /// <summary>旧生态 Lua 脚本读取器（仅加载传统 <c>script/*.lua</c>，不混入 <c>.ers</c>）。</summary>
    public Func<string, byte[]?>? ScriptReader { get; init; }

    public EgoScriptRegistry? ScriptRegistry { get; init; }
    public IEgoLuaRuntime? LuaRuntime { get; init; }
    public Action<string, EgoLogType>? LogHandler { get; init; }

    /// <summary>每次创建对局时为该局注册宿主钩子。同一份配置可以用于多局。</summary>
    public Action<EgoDuelHooks>? ConfigureHooks { get; init; }

    /// <summary>
    /// 是否允许脚本调用 <c>Debug.AddCard</c> / <c>Debug.SetPlayerInfo</c> 等状态改写调试接口（默认关闭，仅残局/测试可开启；<c>Debug.Message</c> 始终可用）。
    /// </summary>
    public bool AllowDebugApi { get; init; }

    /// <summary>
    /// 当存在多个合法放置区域时是否挂起下发 <c>MSG_SELECT_PLACE</c> 询问玩家（<see cref="EgoDuelSession"/> 联机/客户端会话默认开启，裸 <see cref="EgoDuel"/> 单元测试默认关闭以保持单步确定性）。
    /// </summary>
    public bool? PromptZoneSelection { get; init; }

    /// <summary>
    /// 单次同步脚本加载与初始化钩子（<c>initial_effect</c> / <c>setup</c>）的执行超时上限，用于阻断死循环 DoS（设为 <see cref="TimeSpan.Zero"/> 表示不限）。
    /// </summary>
    public TimeSpan ScriptExecutionTimeout { get; init; } = TimeSpan.FromSeconds(2);

    public EgoPlayerStartConfig GetPlayerConfig(int player) => player == 0
        ? new EgoPlayerStartConfig(Team0StartLp, Team0StartHand, Team0DrawCount)
        : new EgoPlayerStartConfig(Team1StartLp, Team1StartHand, Team1DrawCount);

    public static (EgoDuelFlags Flags, int MasterRule) ConvertClassicOptions(uint classicOptions)
    {
        int duelRule = (int)(classicOptions >> 16);
        if (duelRule is < 1 or > 5)
            duelRule = (classicOptions & (uint)EgoClassicStartFlags.ObsoleteRuling) != 0 ? 1 : 5;

        EgoDuelFlags flags = duelRule switch
        {
            1 => EgoDuelFlags.ModeMr1,
            2 => EgoDuelFlags.ModeMr2,
            3 => EgoDuelFlags.ModeMr3,
            4 => EgoDuelFlags.ModeMr4,
            _ => EgoDuelFlags.ModeMr5
        };

        EgoClassicStartFlags classicLow = (EgoClassicStartFlags)(classicOptions & 0xFFFFU);
        if ((classicLow & EgoClassicStartFlags.TestMode) != 0)
            flags |= EgoDuelFlags.TestMode;
        if ((classicLow & EgoClassicStartFlags.AttackFirstTurn) != 0)
            flags |= EgoDuelFlags.AttackFirstTurn;
        if ((classicLow & EgoClassicStartFlags.PseudoShuffle) != 0)
            flags |= EgoDuelFlags.PseudoShuffle;
        if ((classicLow & EgoClassicStartFlags.TagMode) != 0)
            flags |= EgoDuelFlags.ClassicTagMode;
        if ((classicLow & EgoClassicStartFlags.SimpleAi) != 0)
            flags |= EgoDuelFlags.SimpleAi;

        return (flags, duelRule);
    }

    internal static Func<uint, EgoCardData?> WrapClassicCardProvider(ICardDataProvider provider) =>
        code => provider.TryGetCardData(code, out OcgCardData nativeData)
            ? EgoCardData.FromOcgCardData(in nativeData)
            : null;

    internal static Func<string, byte[]?> WrapClassicScriptProvider(IScriptProvider provider) =>
        name => provider.TryGetScript(name, out byte[] bytes) ? bytes : null;
}
