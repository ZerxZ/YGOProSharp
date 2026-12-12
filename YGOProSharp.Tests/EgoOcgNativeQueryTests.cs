using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Protocol;
using YGOProSharp.NativeApi.Edo;
using YGOProSharp.NativeApi.Kcg;

namespace YGOProSharp.Tests;

/// <summary>仅在相应运行库存在时，用相同卡片数据、位置和掩码逐字节比对原生查询。</summary>
public sealed class EgoOcgNativeQueryTests
{
    private static void RequireRuntime(string library)
    {
        string file = OperatingSystem.IsWindows() ? library + ".dll" :
            OperatingSystem.IsMacOS() ? $"lib{library}.dylib" : $"lib{library}.so";
        Assert.SkipUnless(File.Exists(Path.Combine(AppContext.BaseDirectory, file)) ||
            File.Exists(Path.Combine(AppContext.BaseDirectory, "runtimes", RuntimeInformation.RuntimeIdentifier, "native", file)),
            $"当前平台未部署 {file}。");
    }

    private static EgoCardData ReadCard(uint code)
    {
        if (code == 100016)
            return EgoCardData.CreateSimpleSpell(code);
        var card = EgoCardData.CreateSimpleMonster(code, 1970, 1230, 5, CardAttribute.Light, EgoRace.Yokai | EgoRace.Dragon);
        switch (code)
        {
            case 100017:
                card.Type |= (uint)CardType.Link;
                card.Level = 2;
                card.Defense = 0;
                card.LinkMarker = (uint)(EgoLinkMarker.Top | EgoLinkMarker.Bottom);
                break;
            case 100018:
                card.Type |= (uint)CardType.Xyz;
                break;
            case 100020:
                card.SignedLevel = -7;
                break;
        }
        return card;
    }

    private sealed class ClassicData : ICardDataProvider, IScriptProvider
    {
        public bool TryGetCardData(uint code, out OcgCardData data)
        {
            data = ReadCard(code).ToOcgCardData();
            return true;
        }

        public bool TryGetScript(string scriptName, out byte[] script)
        {
            script = [];
            return false;
        }
    }

    [Fact]
    public void ClassicQueriesMatchNativeIncludingRepeatedDeltaReads()
    {
        RequireRuntime("ocgcore");
        ClassicData data = new();
        using NativeOcgRuntime runtime = new();
        runtime.Initialize(new OcgRuntimeOptions(".", ".", "", data, data));
        using IDuelSession native = runtime.DuelFactory.Create(1234);
        using EgoDuelSession ego = new(new EgoDuelOptions { CardReader = ReadCard });
        foreach (IDuelSession session in new IDuelSession[] { native, ego })
        {
            session.InitPlayers(7400, 0, 1);
            session.AddCard(100011, 0, CardLocation.MonsterZone);
            session.AddCard(100012, 1, CardLocation.Deck);
            session.AddCard(100013, 1, CardLocation.Deck);
            session.AddCard(100015, 1, CardLocation.Hand);
            session.AddCard(100016, 1, CardLocation.SpellZone);
            session.Start((5 << 16) | 0x10);
        }

        byte[] expected = new byte[2048];
        byte[] actual = new byte[2048];
        const int flags = 0xEFFFFF;
        foreach (bool cached in new[] { false, true })
        {
            Compare(native.QueryCard(0, 4, 0, expected, flags, cached), ego.QueryCard(0, 4, 0, actual, flags, cached));
            Compare(native.QueryFieldCard(0, CardLocation.MonsterZone, expected, flags, cached),
                ego.QueryFieldCard(0, CardLocation.MonsterZone, actual, flags, cached));
            Compare(native.QueryFieldCard(1, CardLocation.Deck, expected, flags, cached),
                ego.QueryFieldCard(1, CardLocation.Deck, actual, flags, cached));
        }
        Compare(native.QueryFieldInfo(expected), ego.QueryFieldInfo(actual));
        Compare(native.QueryCard(0, 4, 0, expected), ego.QueryCard(0, 4, 0, actual));
        Compare(native.QueryFieldCard(1, CardLocation.Hand, expected), ego.QueryFieldCard(1, CardLocation.Hand, actual));
        Compare(native.QueryFieldCard(1, CardLocation.SpellZone, expected), ego.QueryFieldCard(1, CardLocation.SpellZone, actual));

        void Compare(int expectedLength, int actualLength)
        {
            Assert.True(expectedLength > 0);
            Assert.Equal(expected[..expectedLength], actual[..actualLength]);
        }
    }

    [Fact]
    public void EdoQueriesMatchNative()
    {
        RequireRuntime("ocgcore_edo");
        using EdoDuelSession native = EdoDuelSession.Create(new EdoDuelOptions
        {
            ScriptReader = static _ => null,
            CardReader = static code =>
            {
                var data = ReadCard(code);
                return new EdoCardData
                {
                    Code = code, Type = (EdoCardType)data.Type, Race = (EdoRace)data.Race,
                    Attribute = (EdoAttribute)data.Attribute, Level = data.Level, Attack = data.Attack, Defense = data.Defense,
                    LinkMarker = data.LinkMarker
                };
            }
        });
        static EdoQueryInfo ConvertQuery(EgoQueryInfo query) => new()
        {
            Controller = query.Controller, Location = (EdoLocation)query.Location,
            Sequence = query.Sequence, Flags = (EdoQueryFlags)query.Flags
        };
        CompareModern(EgoApiProfile.Edo,
            c => native.AddCard(c.Code, c.Team, c.Controller, (EdoLocation)c.Location, c.Sequence, (EdoPosition)c.Position),
            q => native.QueryCard(ConvertQuery(q)), q => native.QueryLocation(ConvertQuery(q)), native.QueryField);
    }

    [Fact]
    public void KcgQueriesMatchNative()
    {
        RequireRuntime("ocgcore_kcg");
        using KcgDuelSession native = KcgDuelSession.Create(new KcgDuelOptions
        {
            ScriptReader = static _ => null,
            CardReader = static code =>
            {
                var data = ReadCard(code);
                return new KcgCardData
                {
                    Code = code, Type = (KcgCardType)data.Type, Race = (KcgRace)data.Race,
                    Attribute = (KcgAttribute)data.Attribute, Level = data.SignedLevel, Attack = data.Attack, Defense = data.Defense,
                    LinkMarker = data.LinkMarker
                };
            }
        });
        static KcgQueryInfo ConvertQuery(EgoQueryInfo query) => new()
        {
            Controller = query.Controller, Location = (KcgLocation)query.Location,
            Sequence = query.Sequence, Flags = (KcgQueryFlags)query.Flags
        };
        CompareModern(EgoApiProfile.Kcg,
            c => native.AddCard(c.Code, c.Team, c.Controller, (KcgLocation)c.Location, c.Sequence, (KcgPosition)c.Position),
            q => native.QueryCard(ConvertQuery(q)), q => native.QueryLocation(ConvertQuery(q)), native.QueryField);
    }

    private static void CompareModern(EgoApiProfile profile, Action<EgoNewCardInfo> add,
        Func<EgoQueryInfo, byte[]> single, Func<EgoQueryInfo, byte[]> region, Func<byte[]> field)
    {
        using EgoDuelSession ego = new(new EgoDuelOptions { Profile = profile, CardReader = ReadCard });
        List<EgoNewCardInfo> cards =
        [
            new(0, 0, 100011, 1, CardLocation.MonsterZone, 2, CardPosition.FaceUpAttack),
            new(1, 0, 100012, 1, CardLocation.MonsterZone, 4, CardPosition.FaceDownDefence),
            new(0, 0, 100013, 0, CardLocation.Deck),
            new(0, 0, 100014, 0, CardLocation.Deck),
            new(1, 0, 100015, 1, CardLocation.Hand),
            new(0, 0, 100016, 0, CardLocation.SpellZone, 3),
            new(1, 0, 100017, 1, CardLocation.MonsterZone, 5, CardPosition.FaceUpAttack),
            new(1, 0, 100018, 1, CardLocation.Extra),
            new(1, 0, 100019, 1, CardLocation.Removed, 0, CardPosition.FaceDown),
            new(0, 0, 100021, 0, CardLocation.Grave, 0, CardPosition.FaceUp)
        ];
        if (profile == EgoApiProfile.Kcg)
            cards.Add(new(0, 0, 100020, 0, CardLocation.MonsterZone, 1, CardPosition.FaceUpDefence));
        foreach (var card in cards)
        {
            add(card);
            Assert.NotNull(ego.AddCard(card));
        }
        Assert.Equal(field(), ego.QueryField());
        foreach (var card in cards)
        {
            EgoQueryInfo q = new(EgoTlvQueryTag.All, card.Controller, card.Location, card.Sequence);
            byte[] expected = single(q);
            Assert.NotEmpty(expected);
            Assert.Equal(expected, ego.QueryCard(q));
            Assert.Equal(region(q), ego.QueryLocation(q));
        }
        EgoQueryInfo empty = new(EgoTlvQueryTag.Code, 0, CardLocation.SpellZone);
        Assert.Equal(single(empty), ego.QueryCard(empty));
        Assert.Equal(region(empty), ego.QueryLocation(empty));
    }
}
