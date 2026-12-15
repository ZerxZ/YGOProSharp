using WindBot.Game.AI.Lua;

namespace WindBot.Game.AI;

/// <summary>将对局事件转成聊天消息，动态钩子未处理的事件使用静态台词。</summary>
public class Dialogs : IDisposable
{
    private readonly GameClient _game;
    private readonly DialogLines _lines = new();
    private bool _disposed;

    public string FacedownMonsterName => _lines.FacedownName ?? WindBotLocalization.GetFacedownMonsterName(Locale);
    public string Locale { get; }
    public string ResolvedDialogName { get; }
    public LuaDialogScript LuaScript { get; private set; }

    public Dialogs(GameClient game) : this(game, null) { }

    public Dialogs(GameClient game, Duel duel)
    {
        ArgumentNullException.ThrowIfNull(game);
        _game = game;
        var loader = new DialogLoader(game, duel, this);
        string name = string.IsNullOrWhiteSpace(game.Dialog) ? "default" : game.Dialog.Trim();
        Locale = loader.ResolveLocale(name);
        LuaScript = loader.Load(name, _lines, out string resolved);
        ResolvedDialogName = resolved;
        // 所有继承和覆盖都生效后，主脚本才能在 OnInit 里读取最终台词。
        LuaScript?.RunInitAndFinalizeLoad();
    }

    public IReadOnlyList<string> GetLines(string eventName) =>
        LuaDialogHookNames.TryNormalizeEventKey(eventName, out string key) ? _lines[key] : Array.Empty<string>();

    public void SendSorry()
    {
        if (!_disposed)
            _game.Chat(WindBotLocalization.GetSorryMessage(Locale));
    }

    public void SendDeckSorry(string card)
    {
        if (_disposed)
            return;
        if (card == "DECK")
            _game.Chat(WindBotLocalization.GetDeckIllegalMessage(Locale));
        else
            DispatchEvent(LuaDialogHookNames.DeckError, forced: true, card);
    }

    public void SendWelcome() => DispatchEvent(LuaDialogHookNames.Welcome, forced: false);

    public void SendDuelStart() => DispatchEvent(LuaDialogHookNames.DuelStart, forced: false);

    public void SendNewTurn() => DispatchEvent(LuaDialogHookNames.NewTurn, forced: false);

    public void SendEndTurn() => DispatchEvent(LuaDialogHookNames.EndTurn, forced: false);

    public void SendDirectAttack(string attacker) => DispatchEvent(LuaDialogHookNames.DirectAttack, forced: false, attacker);

    public void SendAttack(string attacker, string defender)
    {
        if (defender == "monster")
        {
            defender = FacedownMonsterName;
        }
        DispatchEvent(LuaDialogHookNames.Attack, forced: false, attacker, defender);
    }

    public void SendOnDirectAttack(string attacker)
    {
        if (string.IsNullOrEmpty(attacker))
        {
            attacker = FacedownMonsterName;
        }
        DispatchEvent(LuaDialogHookNames.OnDirectAttack, forced: false, attacker);
    }

    public void SendOnDirectAttack() => DispatchEvent(LuaDialogHookNames.OnDirectAttack, forced: false);

    public void SendActivate(string spell) => DispatchEvent(LuaDialogHookNames.Activate, forced: false, spell);

    public void SendSummon(string monster) => DispatchEvent(LuaDialogHookNames.Summon, forced: false, monster);

    public void SendSetMonster() => DispatchEvent(LuaDialogHookNames.SetMonster, forced: false);

    public void SendChaining(string card) => DispatchEvent(LuaDialogHookNames.Chaining, forced: false, card);

    public void SendSurrender() => DispatchEvent(LuaDialogHookNames.Surrender, forced: false);

    public void SendCustomChat(int index, params object[] opts)
    {
        if (_disposed || !_game._chat)
            return;

        const string key = LuaDialogHookNames.Custom;
        if (LuaScript != null && TryDispatchHook(key, BuildCustomHookArgs(index, opts)))
            return;

        var lines = _lines[key];
        if (index >= 0 && index < lines.Count)
            EmitChatMessage(key, FormatMessage(lines[index], opts));
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        LuaScript?.Dispose();
        LuaScript = null;
    }

    private void DispatchEvent(string key, bool forced, params object[] args)
    {
        if (_disposed || (!forced && !_game._chat) || TryDispatchHook(key, args))
            return;

        var lines = _lines[key];
        if (lines.Count != 0)
            EmitChatMessage(key, FormatMessage(lines[_game.Runtime.Random.Next(lines.Count)], args));
    }

    private bool TryDispatchHook(string key, object[] args)
    {
        if (LuaScript == null || !LuaScript.TryResolveEventMessage(key, args, out bool suppress, out string message))
            return false;

        if (!suppress)
            EmitChatMessage(key, message);
        return true;
    }

    private void EmitChatMessage(string key, string message)
    {
        if (string.IsNullOrEmpty(message))
            return;
        if (LuaScript != null && !LuaScript.TryTransformOutgoingMessage(key, message, out message))
            return;
        if (!string.IsNullOrEmpty(message))
            _game.Chat(message);
    }

    private static string FormatMessage(string template, object[] opts)
    {
        if (string.IsNullOrEmpty(template))
            return string.Empty;

        if (opts == null || opts.Length == 0)
            return template;

        try
        {
            return string.Format(template, opts);
        }
        catch (FormatException)
        {
            return template;
        }
    }

    private static object[] BuildCustomHookArgs(int index, object[] opts)
    {
        if (opts == null || opts.Length == 0)
            return [index];

        object[] args = new object[opts.Length + 1];
        args[0] = index;
        Array.Copy(opts, 0, args, 1, opts.Length);
        return args;
    }
}
