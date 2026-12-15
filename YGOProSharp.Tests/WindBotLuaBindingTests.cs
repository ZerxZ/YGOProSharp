using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Lua;

namespace YGOProSharp.Tests;

public sealed partial class WindBotLuaAndDialogTests
{
    private static void VerifyRuleBindings(GameAI ai)
    {
        int optional = -1;
        void OnTurn(LuaDeckExecutor self, int value = 17) => optional = value;
        var runtime = new FakeLuaRuntime(ctx =>
        {
            var add = (LuaDslAction3)ctx.Globals["add_executors"]!;
            add("Summon", new[] { 7101, 7102, 7103 }, new FakeRawLuaClosure(_ => true));
            ((LuaDslAction1)ctx.Globals["on_new_turn"]!)((Action<LuaDeckExecutor, int>)OnTurn);
        });
        using var executor = new LuaDeckExecutor(ai, ai.Duel, runtime, "-- rules", throwOnScriptError: true);
        executor.OnNewTurn();
        Assert.Equal(17, optional);
        Assert.Single(Assert.Single(runtime.CreatedContexts).TrackedFunctions);
        var rules = executor.Executors.Where(rule => rule.CardId is >= 7101 and <= 7103).ToArray();
        Assert.Equal([7101, 7102, 7103], rules.Select(rule => rule.CardId));
        Assert.All(rules, rule => Assert.True(rule.Func()));
        int before = executor.Executors.Count;
        Assert.Throws<ArgumentException>(() => executor.Dsl.AddExecutorsRule("Summon", new object[] { 7104, 7105.5 }));
        Assert.Throws<ArgumentException>(() => executor.Dsl.AddExecutorsRule("Summon", new object[] { 7104, "bad" }));
        Assert.Equal(before, executor.Executors.Count);

        // 清空 DSL 覆盖后先取返回模块，再回退到全局函数。具名规则允许在声明后定义。
        using var real = new LuaDeckExecutor(ai, ai.Duel, NLuaRuntime.Instance, """
            on_select_yesno(function() return true end)
            on_select_yesno()
            on_summon(7120, " can_summon ")
            function OnSelectYesNo() return true end
            return {
                OnSelectYesNo = function() return false end,
                can_summon = function() return true end
            }
            """, throwOnScriptError: true);
        Assert.False(real.OnSelectYesNo(0));
        Assert.True(real.Executors.Single(rule => rule.CardId == 7120).Func());
        // NLua 将 C# 异常包在脚本异常中。核对内层参数，避免脚本语法错误也让测试通过。
        var batch = Assert.ThrowsAny<Exception>(() => new LuaDeckExecutor(ai, ai.Duel, NLuaRuntime.Instance,
            "add_executors('Summon', { 1001, 1002.5 })"));
        var invalidId = Assert.IsType<ArgumentException>(batch.GetBaseException());
        Assert.Equal("cardIds", invalidId.ParamName);
        Assert.Contains("第 2 个", invalidId.Message);
        var single = Assert.ThrowsAny<Exception>(() => new LuaDeckExecutor(ai, ai.Duel, NLuaRuntime.Instance,
            "on_summon(1001.8)"));
        Assert.Equal("cardIdOrCallback", Assert.IsType<ArgumentException>(single.GetBaseException()).ParamName);
    }

    private static void VerifyDialogHookSelection()
    {
        var provider = new InMemoryLuaDialogScriptProvider().Add("Hooks", """
            on_welcome(" speak ")
            on_newturn(function() return "unused" end)
            on_newturn()
            function OnNewTurn() return "global" end
            return {
                speak = function() return "named" end,
                OnWelcome = function() return "module" end
            }
            """);
        using var service = new WindBotService(new WindBotRuntimeOptions
        {
            LuaRuntime = NLuaRuntime.Instance, LuaDialogScriptProvider = provider,
            ThrowOnLuaScriptError = true
        });
        using var bot = service.CreateDirectClient(new WindBotInfo { Dialog = "Hooks.lua" });
        using var dialog = new Dialogs(bot.Client);
        Assert.True(dialog.LuaScript.TryResolveEventMessage("welcome", [], out _, out var named));
        Assert.Equal("named", named);
        Assert.True(dialog.LuaScript.TryResolveEventMessage("newturn", [], out _, out var global));
        Assert.Equal("global", global);
    }

    private static void VerifyLuaResourceOwnership(GameClient client)
    {
        List<string> released = [];
        var shared = new CallbackProbe(() => released.Add("first"));
        var other = new CallbackProbe(() => released.Add("second"));
        var module = new ModuleProbe(name => name switch
        {
            "OnNewTurn" or "OnNewPhase" => shared,
            "OnSelectYesNo" => other,
            _ => null
        }, () => released.Add("module"));
        var runtime = new FakeLuaRuntime(ctx => ctx.ModuleResult = module);
        using var ai = new GameAI(client, new Duel());
        using (var deck = new LuaDeckExecutor(ai, ai.Duel, runtime, "-- module"))
            deck.Dispose();
        Assert.Equal(["second", "first", "module"], released);
        Assert.True(Assert.Single(runtime.CreatedContexts).Disposed);

        // 提前交给 DSL 的回调在装载中断时也必须释放。卡组缺失钩子保留原有异常类型。
        released.Clear();
        var aborted = new FakeLuaRuntime(ctx =>
        {
            ((LuaDslAction2)ctx.Globals["on_summon"]!)(7101, shared);
            throw new InvalidDataException("load");
        });
        Assert.Throws<InvalidDataException>(() => new LuaDeckExecutor(ai, ai.Duel, aborted, "-- interrupted"));
        Assert.Equal(["first"], released);
        Assert.True(Assert.Single(aborted.CreatedContexts).Disposed);
        var missing = new FakeLuaRuntime(ctx => ((LuaDslAction1)ctx.Globals["on_new_turn"]!)("absent"));
        Assert.Throws<InvalidOperationException>(() => new LuaDeckExecutor(ai, ai.Duel, missing, "-- missing"));

        VerifySkillCleanup();
        VerifyReentrantDispose(ai);
    }

    private static void VerifySkillCleanup()
    {
        // 评分入口可以共享同一对象。清理中途报错仍须释放模块和上下文并保留原始失败。
        List<string> released = [];
        var scorer = new CallbackProbe(() => released.Add("first"));
        var original = new InvalidDataException("lookup");
        var broken = new CallbackProbe(() =>
        {
            released.Add("broken");
            throw new IOException("cleanup");
        });
        var skillRuntime = new FakeLuaRuntime(ctx => ctx.ModuleResult = new ModuleProbe(name => name switch
        {
            "score" or "score_chain" => scorer,
            "score_card" => broken,
            _ => throw original
        }, () => released.Add("module")));
        Assert.Same(original, Assert.Throws<InvalidDataException>(() => new LuaBotSkill(skillRuntime, "-- skill")));
        Assert.Equal(["broken", "first", "module"], released);
        Assert.True(Assert.Single(skillRuntime.CreatedContexts).Disposed);

        released.Clear();
        var direct = new FakeLuaRuntime(ctx => ctx.ModuleResult = new ModuleProbe(_ => broken, () => released.Add("module")));
        var skill = new LuaBotSkill(direct, "-- active");
        Assert.Throws<IOException>(() => skill.Dispose());
        skill.Dispose();
        Assert.Equal(["broken", "module"], released);
        Assert.True(Assert.Single(direct.CreatedContexts).Disposed);
    }

    private static void VerifyReentrantDispose(GameAI ai)
    {
        // 回调可能经宿主关闭自己。在当前 Lua 调用退出前不能释放正在运行的虚拟机。
        bool closedInside = true;
        var reentrant = new FakeLuaRuntime(ctx =>
        {
            ctx.Functions["OnNewTurn"] = new FakeLuaFunction(args =>
            {
                ((LuaDeckExecutor)args[0]!).Dispose();
                closedInside = ctx.Disposed;
                return null;
            });
        });
        using var active = new LuaDeckExecutor(ai, ai.Duel, reentrant, "-- close");
        active.OnNewTurn();
        Assert.False(closedInside);
        Assert.True(active.IsDisposed);
        Assert.True(Assert.Single(reentrant.CreatedContexts).Disposed);

        bool releasedModule = false;
        var closing = new FakeLuaRuntime(ctx =>
        {
            ((LuaDeckExecutor)ctx.Globals["Self"]!).Dispose();
            closedInside = ctx.Disposed;
            ctx.ModuleResult = new ModuleProbe(_ => null, () => releasedModule = true);
        });
        Assert.Throws<ObjectDisposedException>(() => new LuaDeckExecutor(ai, ai.Duel, closing, "-- close"));
        Assert.False(closedInside);
        Assert.True(releasedModule);
        Assert.True(Assert.Single(closing.CreatedContexts).Disposed);

        using var native = new LuaDeckExecutor(ai, ai.Duel, NLuaRuntime.Instance, """
            on_new_turn(function(self)
                self:Dispose()
                assert(self.IsDisposed)
            end)
            """, throwOnScriptError: true);
        native.OnNewTurn();
        Assert.True(native.IsDisposed);
    }

    // 两个回调的值相等，但各自拥有独立资源。
    private sealed class CallbackProbe(Action released) : ILuaFunction
    {
        public object? Call(params object?[] args) => null;
        public void Dispose() => released();
        public override bool Equals(object? other) => other is CallbackProbe;
        public override int GetHashCode() => 0;
    }

    private sealed class ModuleProbe(Func<string, ILuaFunction?> resolve, Action released) : ILuaTable
    {
        public bool TryGet(string key, out object? value) { value = null; return false; }
        public bool TryGetFunction(string key, out ILuaFunction? function) => (function = resolve(key)) != null;
        public void Dispose() => released();
    }
}
