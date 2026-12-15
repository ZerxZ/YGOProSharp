using WindBot;
using WindBot.Game.AI.Lua;

namespace YGOProSharp.Tests;

public sealed class WindBotPlayerTests
{
    private static WindBotService Service(string name, int attack) => new(new WindBotRuntimeOptions
    {
        CardRepository = TestNamedRepository(TestNamedCard(1001, attack: attack, name: name)),
        LocalizedCardRepositories = new Dictionary<string, INamedCardRepository>
        {
            ["zh-CN"] = TestNamedRepository(TestNamedCard(1001, name: name + "-中文"))
        },
        Locale = "zh-CN",
        LuaDecks = [new LuaDeckDescriptor(name)]
    });

    private static WindBotDirectClient Client(WindBotService service, BotSkill skill)
    {
        var bot = service.CreateDirectClient(new WindBotInfo
        {
            Name = "Local", Deck = "AI_Yubel", DeckData = new("memory", [1001], [], [], []),
            Strategy = new WindBotPlayer(skill)
        });
        bot.Start();
        bot.DrainCtosPackets();
        bot.FeedStocPacket(StocMessage.GameMsg, [(byte)GameMessage.Start, 0, 5,
            0x40, 0x1f, 0, 0, 0x40, 0x1f, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0]);
        bot.FeedStocPacket(StocMessage.GameMsg, [(byte)GameMessage.Draw, 0, 1, 0xe9, 3, 0, 0]);
        return bot;
    }

    private static int Ask(WindBotDirectClient bot)
    {
        bot.FeedStocPacket(StocMessage.GameMsg, [(byte)GameMessage.SelectIdleCmd, 0, 1,
            0xe9, 3, 0, 0, 0, (byte)CardLocation.Hand, 0, 0, 0, 0, 0, 0, 0, 1, 0]);
        var response = Assert.Single(bot.DrainCtosPackets(), p => p[0] == (byte)CtosMessage.Response);
        return BinaryPrimitives.ReadInt32LittleEndian(response.AsSpan(1));
    }

    [Fact]
    public void BrokenSkillFallsBackToTheSameReplyAsAbstention()
    {
        using var service = Service("backup", 500);
        using var baseline = Client(service, (_, _) => null);
        int calls = 0;
        using var faulted = Client(service, (_, _) =>
        {
            calls++;
            throw new InvalidOperationException("test");
        });
        Assert.Equal(Ask(baseline), Ask(faulted));
        Assert.Equal(1, calls);
    }
}
