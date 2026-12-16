using WindBot;
using YGOProSharp.EgoOcg.Engine;
using static YGOProSharp.Tests.TestSupport.RealDeckDuel;

namespace YGOProSharp.Tests;

public sealed partial class WindBotRealDeckTests
{
    [Fact]
    public void ShuffledDecksFinishWithoutRetries()
    {
        // 入魔 7 会连锁两张镜反，灰篮 2 检查直攻，影灵衣 5、6 覆盖仪式检索。
        (string Deck, int[] Seeds)[] cases =
        [
            ("OldSchool", [2]), ("CyberDragon", [2]), ("Evilswarm", [1, 4, 7]), ("Graydle", [2]),
            ("Gravekeeper", [8]), ("Blackwing", [2]), ("Nekroz", [2, 5, 6]), ("Voiceless", [2])
        ];
        var decks = cases.ToDictionary(c => c.Deck, c => FixedOrder(c.Deck));
        var seeds = Environment.GetEnvironmentVariable("YGOPROSHARP_SHUFFLE_SEEDS")?
            .Split(',', StringSplitOptions.TrimEntries).Select(int.Parse).Distinct().ToArray();
        using var classic = new NativeOcgRuntime();
        using var ego = new EgoOcgRuntime();
        var native = LoadAssets(classic, decks.Values.ToArray());
        var managed = LoadAssets(ego, decks.Values.ToArray());
        var output = TestContext.Current.TestOutputHelper!;
        int pairs = 0, differences = 0;
        var winnerDifferences = new List<string>();
        foreach (var (deck, regression) in cases)
        foreach (int seed in seeds ?? regression)
        {
            string label = $"{deck} 种子 {seed}";
            output.WriteLine($"开始 {label}");
            var seats = ShuffledSeats(decks, deck, seed);
            var expected = Run(native, seats, $"Classic {label}");
            var actual = Run(managed, seats, $"EgoOcg {label}");
            pairs++;
            if (seats.Length == 4)
                Assert.Equal(expected, actual);

            // 单打保留首个事件分歧用于诊断，跑完所有牌序后一起报告胜方不同的对局。
            if (expected.SequenceEqual(actual))
                continue;
            differences++;
            if (expected[^1].Player != actual[^1].Player)
                winnerDifferences.Add(label);
            int index = expected.Zip(actual).TakeWhile(p => p.First == p.Second).Count();
            output.WriteLine($"{label} 第 {index + 1} 个事件不同，Classic {expected.ElementAtOrDefault(index)}，" +
                $"EgoOcg {actual.ElementAtOrDefault(index)}，胜方 {expected[^1].Player}/{actual[^1].Player}");
        }
        output.WriteLine($"随机起手 {pairs} 组，公开事件差异 {differences} 组，胜方差异 {winnerDifferences.Count} 组。");
        Assert.Empty(winnerDifferences);
    }

    private static WindBotInfo[] ShuffledSeats(IReadOnlyDictionary<string, YdkDeckData> decks, string deck, int seed)
    {
        // 两个内核共用牌序。各席依次洗独立副本，单打的对手固定为 OldSchool，双打使用四席镜像。
        var random = new Random(seed);
        bool tag = deck == "OldSchool";
        WindBotInfo Seat(string name, int index)
        {
            var data = decks[name];
            var main = data.Main.ToArray();
            random.Shuffle(main);
            return new WindBotInfo
            {
                Name = $"{name}-{index}", Deck = "AI_" + name, Chat = false,
                Hand = index < (tag ? 2 : 1) ? 1 : 2,
                DeckData = data with { Main = main }
            };
        }
        return tag
            ? [Seat(deck, 0), Seat(deck, 1), Seat(deck, 2), Seat(deck, 3)]
            : [Seat(deck, 0), Seat("OldSchool", 1)];
    }
}
