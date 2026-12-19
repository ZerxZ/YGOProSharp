using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Lua;

namespace YGOProSharp.Tests;

public sealed partial class WindBotLuaAndDialogTests
{
    private static void VerifyDialogFallbacks(string root)
    {
        Assert.True(LuaDialogDsl.MatchesLocale("zh-TW", "zh"));
        Assert.False(LuaDialogDsl.MatchesLocale("zh-TW", "zh-CN"));
        File.WriteAllText(Path.Combine(root, "Dialogs", "zh-TW.json"),
            """{"welcome":["base"],"summon":["generic"],"endturn":["end"]}""");
        File.WriteAllText(Path.Combine(root, "Dialogs", "actor.zh-TW.json"),
            """{"welcome":["actor"],"endturn":[]}""");
        var provider = new InMemoryLuaDialogScriptProvider()
            .Add("pack", "error('wrong language')")
            .Add("pack.zh", """
                dialog("Voice")
                    locale("zh")
                        set_fallback("actor")
                        clear_lines("deckerror")
                        add_newturn("new")
                    locale_end()
                dialog_end()
                """)
            .Add("actor", "set_welcome('override')")
            .Add("default", "set_fallback('auto') set_newturn('lua')");
        Assert.False(provider.TryGetScriptSource("missing/actor.lua", out _, out _));
        provider.Add("wrong.lua", "dialog('Other') set_welcome('wrong') dialog_end()");
        provider.Add("folder/zh-TW.lua", "-- localized");
        Assert.True(provider.TryGetScriptSource("folder.zh-TW", out _, out var chunk));
        Assert.Equal("folder/zh-TW.lua", chunk);
        DialogsManager.ResetLua();
        DialogsManager.ConfigureLua(NLuaRuntime.Instance, provider, throwOnScriptError: true);
        DialogsManager.RegisterLuaDialog(new("Voice", "pack", locale: "zh_tw"));
        using var client = new GameClient(new WindBotInfo { Dialog = "Voice" }, TestNamedRepository());
        using var voice = new Dialogs(client);
        Assert.Equal("zh-TW", voice.Locale);
        Assert.Equal("pack.zh.lua", voice.ResolvedDialogName);
        Assert.Equal("actor", Assert.Single(voice.GetLines("welcome")));
        Assert.Equal("generic", Assert.Single(voice.GetLines("summon")));
        Assert.Equal("new", Assert.Single(voice.GetLines("new_turn")));
        Assert.Empty(voice.GetLines("endturn"));
        Assert.Empty(voice.GetLines("deck_error"));

        client.Locale = "zh-TW";
        client.Dialog = "actor";
        using var json = new Dialogs(client);
        Assert.Null(json.LuaScript);
        Assert.Equal(voice.GetLines("summon"), json.GetLines("summon"));
        DialogsManager.ConfigureLua(NLuaRuntime.Instance, provider, preferLuaDialogs: true);
        using var lua = new Dialogs(client);
        Assert.Equal("override", Assert.Single(lua.GetLines("welcome")));
        client.Dialog = "actor.zh-TW.json";
        using var explicitJson = new Dialogs(client);
        Assert.Null(explicitJson.LuaScript);
        Assert.Equal("actor", Assert.Single(explicitJson.GetLines("welcome")));
        client.Dialog = "default";
        using var automatic = new Dialogs(client);
        Assert.Equal("base", Assert.Single(automatic.GetLines("welcome")));
        Assert.Equal("lua", Assert.Single(automatic.GetLines("newturn")));
        client.Dialog = "wrong.lua";
        Assert.Throws<InvalidOperationException>(() => new Dialogs(client));
    }

    private static void VerifyDialogLifecycle()
    {
        static IEnumerable<LuaDialogDescriptor> BrokenBatch()
        {
            yield return new("partial");
            throw new InvalidDataException();
        }
        DialogsManager.ResetLua();
        Assert.Throws<InvalidDataException>(() => DialogsManager.RegisterLuaDialogs(BrokenBatch()));
        Assert.Empty(DialogsManager.GetRegisteredLuaDialogs());

        int initialized = 0, disposed = 0;
        var runtime = new FakeLuaRuntime(ctx =>
        {
            bool top = ctx.Name == "root.lua";
            ((LuaDslAction1)ctx.Globals["set_fallback"]!)(top ? "base" : "root.lua");
            if (top)
                DialogsManager.ResetLua(); // 本次加载仍使用同一份注册表快照。
            ctx.Functions["OnInit"] = new FakeLuaFunction(_ =>
            {
                initialized++;
                throw new InvalidDataException("init");
            });
            ctx.Functions["OnDispose"] = new FakeLuaFunction(_ =>
            {
                disposed++;
                throw new IOException("dispose");
            });
        });
        var scripts = new InMemoryLuaDialogScriptProvider().Add("root", "-- root").Add("nested", "-- nested");
        DialogsManager.ConfigureLua(runtime, scripts, throwOnScriptError: true);
        DialogsManager.RegisterLuaDialog(new("base", "nested"));
        using var client = new GameClient(new WindBotInfo { Dialog = "root" }, TestNamedRepository());
        Assert.Throws<InvalidDataException>(() => new Dialogs(client));
        Assert.Equal(2, runtime.CreatedContexts.Count);
        Assert.Equal(1, initialized);
        Assert.Equal(1, disposed);
        Assert.All(runtime.CreatedContexts, ctx =>
        {
            Assert.True(ctx.Disposed);
            Assert.All(ctx.TrackedFunctions, hook => Assert.True(hook.Disposed));
        });
        Assert.False(DialogsManager.HasLuaRuntime);

        // 不依赖静态作用域，脚本描述符的语言同时用于台词、I18n 和卡名。
        using var service = new WindBotService(new WindBotRuntimeOptions
        {
            LuaRuntime = NLuaRuntime.Instance, ThrowOnLuaScriptError = true,
            LuaDialogs = [new("local", locale: "zh_tw")],
            LuaDialogScriptProvider = new InMemoryLuaDialogScriptProvider().Add("local", """
                return {
                    welcome = { I18n.Locale, I18n:CardName(1001) },
                    OnNewTurn = function(ctx) return { "first", "last" } end
                }
                """),
            CardRepository = TestNamedRepository(TestNamedCard(1001, name: "original")),
            LocalizedCardRepositories = new Dictionary<string, INamedCardRepository>
            {
                ["zh-TW"] = TestNamedRepository(TestNamedCard(1001, name: "本地卡名"))
            },
            Random = new LastChoice()
        });
        using var bot = service.CreateDirectClient(new WindBotInfo { Dialog = "local" });
        using var dialog = new Dialogs(bot.Client);
        Assert.Equal(["zh-TW", "本地卡名"], dialog.GetLines("welcome"));
        Assert.True(dialog.LuaScript.TryResolveEventMessage("newturn", [], out _, out var result));
        Assert.Equal("last", result);
    }

    private static void VerifyBundledDialogScripts(string directory)
    {
        var provider = new FileSystemLuaDialogScriptProvider(Path.GetRelativePath(
            Environment.CurrentDirectory, Path.Combine(directory, "Lua")));
        using var service = new WindBotService(new WindBotRuntimeOptions
        {
            LuaRuntime = NLuaRuntime.Instance, LuaDialogScriptProvider = provider,
            LuaDialogs = provider.DiscoverDialogs(), ThrowOnLuaScriptError = true,
            Random = new LastChoice()
        });
        using var bot = service.CreateDirectClient(new WindBotInfo { Dialog = "ExampleBlueEyes", Locale = "zh-TW" });
        using var dialog = new Dialogs(bot.Client, new Duel { Turn = 1 });
        Assert.Equal("ExampleBlueEyes.zh-TW.lua", dialog.ResolvedDialogName);
        Assert.Equal("ExampleBlueEyes", dialog.LuaScript.Dsl.DeclaredDialogName);
        Assert.Equal("YGOProSharp", dialog.LuaScript.Dsl.DeclaredAuthor);
        Assert.Equal("last", dialog.LuaScript.Context.Pick(new[] { "first", "last" }));
        Assert.True(dialog.LuaScript.TryResolveEventMessage("newturn", [], out _, out var message));
        Assert.Contains("第一回合", message);

        bot.Client.Locale = null;
        bot.Client.Dialog = "ExampleBlueEyes.zh-TW.lua";
        using var explicitScript = new Dialogs(bot.Client);
        Assert.Equal("zh-TW", explicitScript.Locale);
        Assert.Equal(dialog.GetLines("welcome"), explicitScript.GetLines("welcome"));
        bot.Client.Locale = "ja-JP";
        using var forcedFile = new Dialogs(bot.Client);
        Assert.Equal("ja-JP", forcedFile.Locale);
        Assert.Equal(dialog.GetLines("welcome"), forcedFile.GetLines("welcome"));
    }
}
