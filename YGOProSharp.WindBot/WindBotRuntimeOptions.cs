using System.Collections.Generic;
using WindBot.Game.AI.Lua;
using YGOProSharp.Abstractions.Scripting;
using YGOProSharp.Core.Cards;

namespace WindBot;

public sealed class WindBotRuntimeOptions
{
    public INamedCardRepository CardRepository { get; init; } = EmptyNamedCardRepository.Instance;

    /// <summary>
    /// 可选的多语种卡片库映射（键为 <c>zh-CN</c>、<c>zh-TW</c>、<c>ja-JP</c>、<c>en-US</c>、<c>ko-KR</c> 等区域标识），
    /// 允许同一进程内的不同 Bot 按各自 <see cref="WindBotInfo.Locale"/> 输出对应语言的卡名与提示。
    /// </summary>
    public IReadOnlyDictionary<string, INamedCardRepository> LocalizedCardRepositories { get; init; }

    public int TickDelayMilliseconds { get; init; } = 30;
    public WindBotInfo DefaultBot { get; init; } = new WindBotInfo();
    public Random Random { get; init; }

    /// <summary>启用 Lua 和 EraScript 卡组。关闭时清除本运行时的脚本卡组注册。</summary>
    public bool EnableLuaDecks { get; init; } = true;

    /// <summary>启用 Lua 台词。关闭时仅使用内置或自定义 JSON 台词。</summary>
    public bool EnableLuaDialogs { get; init; } = true;

    /// <summary>
    /// 卡组和对话共用的 Lua 运行时。加载 .ers 卡组时还需实现 <see cref="IEraDeckCompiler"/>。
    /// </summary>
    public ILuaRuntime LuaRuntime { get; init; }

    /// <summary>
    /// 可选的 Lua / EraScript 卡组脚本源码提供者。未指定时默认使用 <see cref="FileSystemLuaDeckScriptProvider"/>。
    /// </summary>
    public ILuaScriptSourceProvider LuaScriptProvider { get; init; }

    /// <summary>
    /// 可选的静态注册 Lua 卡组描述符列表。
    /// </summary>
    public IReadOnlyList<LuaDeckDescriptor> LuaDecks { get; init; }

    /// <summary>
    /// 当 Lua 卡组与内置 C# 卡组同名时，是否默认优先使用 Lua 卡组执行器。
    /// </summary>
    public bool PreferLuaDecks { get; init; }

    /// <summary>
    /// 可选的 Lua 对话脚本源码提供者。未指定时默认使用 <see cref="FileSystemLuaDialogScriptProvider"/>。
    /// </summary>
    public ILuaScriptSourceProvider LuaDialogScriptProvider { get; init; }

    /// <summary>
    /// 可选的静态注册 Lua 对话描述符列表。
    /// </summary>
    public IReadOnlyList<LuaDialogDescriptor> LuaDialogs { get; init; }

    /// <summary>
    /// 当 Lua 对话与内置 JSON 对话同名时，是否默认优先使用 Lua 对话脚本。
    /// </summary>
    public bool PreferLuaDialogs { get; init; }

    /// <summary>
    /// Lua 钩子发生异常时是否向上抛出（默认 false：记录错误日志并回退默认行为）。
    /// </summary>
    public bool ThrowOnLuaScriptError { get; init; }

    /// <summary>
    /// 默认本地化区域标识（如 <c>zh-CN</c>、<c>zh-TW</c>、<c>en-US</c>），供对话资源与脚本自动按语言解析。
    /// </summary>
    public string Locale { get; init; }

    /// <summary>
    /// Bot 连续发送聊天消息的最小间隔（毫秒，默认 800ms；设为 0 关闭节流立即发送）。
    /// </summary>
    public int ChatIntervalMilliseconds { get; init; } = 800;

    /// <summary>
    /// 对局开始（<c>GameMessage.Start</c>）后延后推送聊天的时间（毫秒，默认 4000ms），避免消息在客户端切场加载期间被截留。
    /// </summary>
    public int DuelStartChatDelayMilliseconds { get; init; } = 4000;

    /// <summary>
    /// 待发送聊天队列最大长度（默认 6 条；超出时丢弃最旧待发台词，避免积压过久）。
    /// </summary>
    public int MaxQueuedChatMessages { get; init; } = 6;

    /// <summary>
    /// 是否启用旧版（未削弱/勘误前）效果策略（供部分怀旧卡组如 Monarch506 使用）。
    /// </summary>
    public bool UsePreErrataEffects { get; init; }

    /// <summary>
    /// 是否运行在 ServerMode（部分日志行为如聊天回显会据此静默）。
    /// </summary>
    public bool ServerMode { get; init; }
}

public sealed class WindBotServerModeOptions
{
    public int ServerPort { get; init; } = 2399;
    public string BotListPath { get; init; }
    public WindBotRuntimeOptions RuntimeOptions { get; init; } = new WindBotRuntimeOptions();
}
