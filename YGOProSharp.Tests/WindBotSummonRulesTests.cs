using WindBot.Game;
using WindBot.Game.AI;
using ClientCard = WindBot.Game.ClientCard;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotSummonRulesTests
{
    private static ClientCard Monster(Duel duel, int slot, int rating = 0, CardLinkMarker markers = 0,
        CardType kind = 0, int level = 4)
    {
        var card = new ClientCard(Source, CardLocation.MonsterZone, slot, (int)CardPosition.FaceUpAttack);
        var type = CardType.Monster | kind | (rating == 0 ? 0 : CardType.Link);
        using var packet = new BinaryReader(new MemoryStream([
            .. Code((int)(Query.Type | Query.Level | Query.Link)), .. Code((int)type),
            .. Code(rating == 0 ? level : 0), .. Code(rating), .. Code((int)markers)]));
        card.Update(packet, duel);
        return card;
    }

    [Fact]
    public void MaterialSearchKeepsDistinctCopiesAndStableCombinationOrder()
    {
        var duel = new Duel();
        var util = new AIUtil(duel);
        var pool = Enumerable.Range(0, 33).Select(i => Monster(duel, i)).ToList();
        var pairs = util.GetLinkMaterials([.. pool, pool[0]], 2, 2);
        Assert.Equal(528, pairs.Count);
        Assert.Equal([pool[31], pool[32]], pairs[^1]);
        Assert.False(util.CanMakeLinkRating([pool[0], pool[0]], 2));
        Assert.Empty(util.GetLinkMaterials(pool, 31, 1, 30));
        var high = Monster(duel, 0, 65);
        Assert.True(util.CanMakeLinkRating([high, pool[0]], 66));
        Assert.False(util.CanMakeLinkRating([high, pool[0]], 65));

        var link = Monster(duel, 0, 2);
        var a = pool[1];
        var b = pool[2];
        var c = pool[3];

        // 生成器只需枚举一次，通用组合与超量素材保持相同的候选顺序。
        int visits = 0;
        var candidates = new[] { a, b, c }.Select(card => { visits++; return card; });
        Assert.Collection(candidates.GetCombinations(2),
            pair => Assert.Equal([a, b], pair),
            pair => Assert.Equal([a, c], pair),
            pair => Assert.Equal([b, c], pair));
        Assert.Equal(3, visits);
        Assert.Empty(Assert.Single(pool.GetCombinations(0)));
        Assert.Empty(pool.GetCombinations(-1));
        Assert.Empty(pool.GetCombinations(34));

        var tuner = Monster(duel, 4, kind: CardType.Tuner, level: 2);
        var token = Monster(duel, 5, kind: CardType.Token);
        Assert.Equal([a, b], Assert.Single(util.GetXyzMaterials([link, token, a, a, b], 4, 2)));
        Assert.Collection(util.GetSynchroMaterials([a, b, a, tuner], 6, 1, 1),
            group => Assert.Equal([tuner, a], group),
            group => Assert.Equal([tuner, b], group));

        Assert.Collection(util.GetLinkMaterials([link, a, b, c], 3, 2),
            pair => Assert.Equal([link, a], pair),
            pair => Assert.Equal([link, b], pair),
            group => Assert.Equal([link, a, b], group),
            pair => Assert.Equal([link, c], pair),
            group => Assert.Equal([link, a, c], group),
            group => Assert.Equal([link, b, c], group),
            group => Assert.Equal([a, b, c], group));
    }

    [Fact]
    public void ExtraDeckZonesAccountForReleasedMaterialsAndSharedSlotsWithoutChangingBoard()
    {
        var duel = new Duel { IsNewRule = true, IsNewRule2020 = true };
        var util = new AIUtil(duel);
        Assert.Equal(0, util.GetBotAvailZonesForLink());
        util.Bot.Init(0, 0, 0);
        util.Enemy.Init(0, 0, 1);
        var mine = util.Bot.MonsterZone;
        for (int i = 0; i < 5; i++)
            mine[i] = Monster(duel, i);
        var opposite = util.Enemy.MonsterZone[6] = Monster(duel, 6, 1, CardLinkMarker.Top);
        Assert.Equal(Zones.z6, util.GetBotAvailZonesFromExtraDeck());
        var link = mine[6] = Monster(duel, 6, 1, CardLinkMarker.Bottom);
        Assert.Equal(0, util.GetBotAvailZonesFromExtraDeck());
        Assert.Equal(Zones.z3, util.GetBotAvailZonesFromExtraDeck(mine[3]));

        Assert.Equal(Zones.z0, util.GetBotAvailZonesFromExtraDeck(mine[0]));
        Assert.Equal(0, util.GetBotAvailZonesForLink([mine[0]]));
        Assert.Equal(Zones.z1 | Zones.z3, util.GetBotAvailZonesForLink([mine[0], mine[1], mine[3]]));

        duel.IsNewRule2020 = false;
        Assert.Equal(Zones.z1 | Zones.z3, util.GetBotAvailZonesFromExtraDeck([mine[0], mine[1], mine[3]]));
        Assert.Equal(Zones.z6, util.GetBotAvailZonesFromExtraDeck([link, mine[3]]));
        Assert.Equal(0, util.GetBotAvailZonesFromExtraDeck([opposite, mine[1]]));
        Assert.Same(opposite, util.Enemy.MonsterZone[6]);
        Assert.Same(link, mine[6]);

        duel.IsNewRule = false;
        Assert.Equal(Zones.z2, util.GetBotAvailZonesFromExtraDeck(mine[2]));
    }
}
