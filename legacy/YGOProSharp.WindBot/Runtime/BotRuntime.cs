using WindBot.Game;
using WindBot.Game.AI;

namespace WindBot;

/// <summary>一个服务的资源与配置。兼容入口使用独立的默认实例。</summary>
internal sealed class BotRuntime
{
    internal static BotRuntime Default { get; } = new();

    // 仅在同步调用旧执行器时提供静态查询兼容。作用域可嵌套，不传播到异步任务。
    [ThreadStatic] private static BotRuntime _active;
    internal static BotRuntime Current => _active ?? Default;

    internal Scope Enter() => new(this);

    internal readonly struct Scope : IDisposable
    {
        private readonly BotRuntime _previous;

        internal Scope(BotRuntime runtime)
        {
            _previous = _active;
            _active = runtime;
        }

        public void Dispose() => _active = _previous;
    }

    internal DeckRegistry Decks { get; } = new();
    internal DialogRegistry Dialogs { get; } = new();
    internal BotCardCatalog Cards { get; } = new();
    internal Random Random { get; private set; } = Random.Shared;
    internal bool UsePreErrataEffects { get; private set; }
    internal bool ServerMode { get; set; }
    internal string Locale { get; set; }
    internal int ChatIntervalMilliseconds { get; set; } = 800;
    internal int DuelStartChatDelayMilliseconds { get; set; } = 4000;
    internal int MaxQueuedChatMessages { get; set; } = 6;

    internal void Configure(WindBotRuntimeOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        Random = options.Random ?? Random.Shared;
        UsePreErrataEffects = options.UsePreErrataEffects;
        ServerMode = options.ServerMode;
        Locale = string.IsNullOrWhiteSpace(options.Locale) ? null : options.Locale.Trim();
        ChatIntervalMilliseconds = Math.Max(0, options.ChatIntervalMilliseconds);
        DuelStartChatDelayMilliseconds = Math.Max(0, options.DuelStartChatDelayMilliseconds);
        MaxQueuedChatMessages = Math.Max(1, options.MaxQueuedChatMessages);
        Cards.Initialize(options.CardRepository);
        if (options.LocalizedCardRepositories != null)
        {
            foreach (var pair in options.LocalizedCardRepositories)
            {
                if (!string.IsNullOrWhiteSpace(pair.Key) && pair.Value != null)
                    Cards.RegisterLocaleRepository(pair.Key, pair.Value);
            }
        }

        ConfigureDecks(options);
        ConfigureDialogs(options);
    }

    private void ConfigureDecks(WindBotRuntimeOptions options)
    {
        if (!options.EnableLuaDecks)
        {
            Decks.ResetLua();
            return;
        }

        if (options.LuaRuntime != null || options.LuaScriptProvider != null ||
            options.PreferLuaDecks || options.ThrowOnLuaScriptError)
        {
            Decks.ConfigureLua(
                options.LuaRuntime,
                options.LuaScriptProvider,
                options.PreferLuaDecks,
                options.ThrowOnLuaScriptError);
        }

        if (options.LuaDecks is { Count: > 0 })
            Decks.RegisterLuaDecks(options.LuaDecks);
    }

    private void ConfigureDialogs(WindBotRuntimeOptions options)
    {
        if (!options.EnableLuaDialogs)
        {
            Dialogs.ResetLua();
            return;
        }

        if (options.LuaRuntime != null || options.LuaDialogScriptProvider != null ||
            options.PreferLuaDialogs || options.ThrowOnLuaScriptError)
        {
            Dialogs.ConfigureLua(
                options.LuaRuntime,
                options.LuaDialogScriptProvider,
                options.PreferLuaDialogs,
                options.ThrowOnLuaScriptError);
        }

        if (options.LuaDialogs is { Count: > 0 })
            Dialogs.RegisterLuaDialogs(options.LuaDialogs);
    }
}
