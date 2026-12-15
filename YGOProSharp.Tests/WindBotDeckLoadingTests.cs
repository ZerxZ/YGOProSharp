using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Lua;

namespace YGOProSharp.Tests;

public sealed partial class WindBotLuaAndDialogTests
{
    private static void VerifyDeckRegistrations()
    {
        var provider = new InMemoryLuaDeckScriptProvider()
            .Add("first.lua", "-- first").Add("second.lua", "-- second");
        DecksManager.ResetLua();
        DecksManager.ConfigureLua(new FakeLuaRuntime(_ => { }), provider);

        using var client = new GameClient(new WindBotInfo(), TestNamedRepository());
        string Resolve(string name)
        {
            client.Deck = name;
            using var ai = new GameAI(client, new Duel());
            ai.Executor = DecksManager.Instantiate(ai, ai.Duel);
            return (ai.Executor as LuaDeckExecutor)?.ScriptChunkName ?? ai.Executor.GetType().Name;
        }

        // 脚本换绑卡组文件后，原别名应恢复内置执行器。
        DecksManager.RegisterLuaDeck(new("one", "AI_Yubel", "first.lua", allowOverride: true));
        Assert.Equal("first.lua", Resolve("AI_Yubel"));
        DecksManager.RegisterLuaDeck(new("ONE", "shared", "second.lua"));
        Assert.Equal(nameof(WindBot.Game.AI.Decks.YubelExecutor), Resolve("AI_Yubel"));
        Assert.Equal("second.lua", Resolve("  one "));
        Assert.Equal("second.lua", Resolve("SHARED"));

        // 多个脚本共用一个卡组文件时，注销最后的注册项应恢复前一项。
        DecksManager.RegisterLuaDecks([new("two", "shared", "first.lua")]);
        var snapshot = DecksManager.GetRegisteredDeckNames();
        Assert.Equal("first.lua", Resolve("shared"));
        Assert.True(DecksManager.UnregisterLuaDeck(" TWO "));
        Assert.Equal("second.lua", Resolve("shared"));
        Assert.Contains("two", snapshot);
        Assert.DoesNotContain("two", DecksManager.GetRegisteredDeckNames());

        static IEnumerable<LuaDeckDescriptor> BrokenBatch()
        {
            yield return new("partial");
            throw new InvalidDataException("invalid batch");
        }
        Assert.Throws<InvalidDataException>(() => DecksManager.RegisterLuaDecks(BrokenBatch()));
        Assert.DoesNotContain("partial", DecksManager.GetRegisteredDeckNames());

        DecksManager.RegisterLuaDeck(new("Yubel", "custom", "first.lua"));
        Assert.Equal(nameof(WindBot.Game.AI.Decks.YubelExecutor), Resolve("Yubel"));
        DecksManager.ConfigureLua(new FakeLuaRuntime(_ => { }), provider, preferLuaDecks: true);
        Assert.Equal("first.lua", Resolve("AI_Yubel"));
        DecksManager.ClearLuaDecks();
        Assert.True(DecksManager.HasLuaRuntime);
        Assert.Equal(nameof(WindBot.Game.AI.Decks.YubelExecutor), Resolve("Yubel"));
        Assert.Throws<FileNotFoundException>(() => Resolve("missing.ers"));
        Assert.Throws<FileNotFoundException>(() => Resolve("missing.lua"));

        provider.Add("nested/first.ers", "-- nested");
        Assert.Throws<FileNotFoundException>(() => Resolve("nested/first.lua"));
        Assert.Throws<NotSupportedException>(() => Resolve(@"nested\first"));
        Assert.True(provider.Remove("nested/first"));
        Assert.Equal("first.lua", Resolve("first"));

        // 调试用块名不应改变显式请求的脚本语言。
        var runtime = new FakeLuaRuntime(_ => { });
        DecksManager.ConfigureLua(runtime, new ResourceScript());
        Assert.Throws<NotSupportedException>(() => Resolve("first.ers"));
        Assert.True(Assert.Single(runtime.CreatedContexts).Disposed);
        DecksManager.ResetLua();
        Assert.Throws<InvalidOperationException>(() => Resolve("first.lua"));
        VerifyRandomSelection(provider);
    }

    private sealed class ResourceScript : ILuaScriptSourceProvider
    {
        public bool TryGetScriptSource(string scriptName, out string source, out string chunkName)
        {
            source = "-- resource";
            chunkName = "resource";
            return true;
        }
    }

    private sealed class LastChoice : Random
    {
        public override int Next(int maxValue) => maxValue - 1;
    }

    private static void VerifyRandomSelection(InMemoryLuaDeckScriptProvider provider)
    {
        // 固定取最后一项，排在可用脚本后面的缺编译器脚本和非 Normal 卡组均不能入选。
        string? defaultFile = null;
        var runtime = new FakeLuaRuntime(context =>
        {
            context.Functions["OnInit"] = new FakeLuaFunction(args =>
            {
                defaultFile = ((LuaDeckExecutor)args[0]!).Deck;
                return null;
            });
        });
        using var service = new WindBotService(new WindBotRuntimeOptions
        {
            CardRepository = TestNamedRepository(TestNamedCard(1001)),
            Random = new LastChoice(),
            LuaRuntime = runtime,
            LuaScriptProvider = provider,
            LuaDecks = [
                new("zzzz_playable", "SharedDeck", "first.lua"),
                new("zzzz_unavailable", scriptName: "missing.ers"),
                new("zzzz_unfinished", scriptName: "second.lua", level: "Unfinished")
            ]
        });
        using var bot = service.CreateDirectClient(new WindBotInfo
        {
            Deck = "random", DeckData = new("test", [1001], [], [], []), Chat = false
        });
        bot.Start();
        Assert.Equal("first.lua", Assert.Single(runtime.CreatedContexts).Name);
        Assert.Equal("SharedDeck", defaultFile);
    }

    private static void VerifyLoadFailures(GameClient aiClient)
    {
        using var ai = new GameAI(aiClient, new Duel());
        var failure = new InvalidDataException("init failed");
        int cleanups = 0;
        var runtime = new FakeLuaRuntime(context =>
        {
            context.Functions["OnInit"] = new FakeLuaFunction(_ => throw failure);
            context.Functions["OnDispose"] = new FakeLuaFunction(args =>
            {
                if (++cleanups == 1)
                    ((LuaDeckExecutor)args[0]!).Dispose();
                throw new IOException("dispose failed");
            });
        });
        var error = Assert.Throws<InvalidDataException>(() =>
            new LuaDeckExecutor(ai, ai.Duel, runtime, "-- init", "broken.lua", throwOnScriptError: true));
        Assert.Same(failure, error);
        Assert.Equal(1, cleanups);
        var context = Assert.Single(runtime.CreatedContexts);
        Assert.True(context.Disposed);
        Assert.All(context.TrackedFunctions, hook => Assert.True(hook.Disposed));
    }
}
