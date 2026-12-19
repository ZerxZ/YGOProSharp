using System.Runtime.CompilerServices;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.Tests;

public sealed class NLuaLifetimeTests
{
    [Fact]
    public void ShutdownWithPendingLuaReferencesDoesNotRetainEitherRuntime()
    {
        var owners = CreateAndCloseRuntimes();
        // 仅在测试中等待终结器。首轮处理未显式释放的 Lua 表和函数，后续轮次回收宿主。
        for (int i = 0; i < 3 && owners.Any(owner => owner.IsAlive); i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        Assert.All(owners, owner => Assert.False(owner.IsAlive));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference[] CreateAndCloseRuntimes()
    {
        var owners = new List<WeakReference>();
        for (int i = 0; i < 8; i++)
        {
            var game = new EraScriptEgoRuntime();
            var bot = NLuaRuntime.Instance.CreateContext();
            owners.Add(new(game));
            owners.Add(new(bot));
            try
            {
                for (int j = 0; j < 32; j++)
                    bot.DoString("return { f = function() return 1 end }");
                Assert.True(bot.DoString("function test() return 1 end return true") is true);
                Assert.True(bot.TryGetFunction("test", out var function));
                bot.Dispose();
                // 调用方可能在上下文关闭后才释放最后一个函数。
                function!.Dispose();
                Assert.Throws<ObjectDisposedException>(() => bot.DoString("return 1"));
            }
            finally
            {
                game.Dispose();
                bot.Dispose();
            }
        }
        return [.. owners];
    }
}
