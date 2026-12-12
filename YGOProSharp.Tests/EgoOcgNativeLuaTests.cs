using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Protocol;
using YGOProSharp.EgoOcg.Scripting;
using YGOProSharp.NativeApi.Edo;
using YGOProSharp.NativeApi.Kcg;

namespace YGOProSharp.Tests;

/// <summary>用同一份自包含卡片脚本检验原生与托管内核的注册、回调、克隆及查询结果。</summary>
public sealed class EgoOcgNativeLuaTests
{
    private const int Code = 91239001;
    private const EgoTlvQueryTag Stats = EgoTlvQueryTag.Attack | EgoTlvQueryTag.Defense;

    // 常量在脚本内声明，避免对外部卡库、constant.lua 和 utility.lua 的依赖。
    private const string Script = """
        local SINGLE, UPDATE_ATK, UPDATE_DEF, MZONE = 1, 100, 104, 4
        function c91239001.initial_effect(c)
            local e = Effect.CreateEffect(c)
            e:SetType(SINGLE)
            e:SetCode(UPDATE_ATK)
            e:SetLabel(125)
            e:SetValue(function(effect)
                local handler = effect:GetHandler()
                local g = Group.FromCards(handler)
                local others = Duel.GetMatchingGroupCount(Card.IsLevelAbove,
                    handler:GetControler(), MZONE, MZONE, handler, 4)
                return effect:GetLabel() + g:GetFirst():GetLevel() * 100 + others * 75
            end)
            c:RegisterEffect(e)

            local copy = e:Clone()
            copy:SetCode(UPDATE_DEF)
            copy:SetLabel(25)
            copy:SetValue(function(effect)
                local handler = effect:GetHandler()
                return -effect:GetLabel() * handler:GetLevel() - handler:GetControler() * 50
            end)
            c:RegisterEffect(copy)
        end
        """;

    private static byte[]? ReadScript(string name) =>
        Path.GetFileName(name) == $"c{Code}.lua" ? Encoding.UTF8.GetBytes(Script) : null;

    private static EgoCardData ReadCard(uint code) =>
        EgoCardData.CreateSimpleMonster(code, 1700, 1200, 4, isEffect: true);

    private static EgoDuelSession CreateEgo(EgoApiProfile profile) => new(new EgoDuelOptions
    {
        Profile = profile, CardReader = ReadCard, ScriptReader = ReadScript,
        LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate()
    });

    private static void RequireRuntime(string library)
    {
        string file = OperatingSystem.IsWindows() ? library + ".dll" :
            OperatingSystem.IsMacOS() ? $"lib{library}.dylib" : $"lib{library}.so";
        Assert.SkipUnless(File.Exists(Path.Combine(AppContext.BaseDirectory, file)) ||
            File.Exists(Path.Combine(AppContext.BaseDirectory, "runtimes", RuntimeInformation.RuntimeIdentifier, "native", file)),
            $"当前平台未部署 {file}。");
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
            script = ReadScript(scriptName) ?? [];
            return script.Length != 0;
        }
    }

    [Fact]
    public void ClassicLuaEffectValuesMatchNative()
    {
        RequireRuntime("ocgcore");
        ClassicData data = new();
        using NativeOcgRuntime runtime = new();
        runtime.Initialize(new OcgRuntimeOptions(".", ".", "", data, data));
        using IDuelSession native = runtime.DuelFactory.Create(1234);
        using EgoDuelSession ego = CreateEgo(EgoApiProfile.Classic);
        native.InitPlayers(8000, 0, 1);
        ego.InitPlayers(8000, 0, 1);
        Exercise(Add, Compare);

        void Add(byte player)
        {
            native.AddCard(Code, player, CardLocation.MonsterZone);
            ego.AddCard(Code, player, CardLocation.MonsterZone);
        }

        void Compare(byte player, int attack, int defense)
        {
            byte[] expected = Query(native, player);
            Assert.Equal(16, expected.Length);
            Assert.Equal(attack, BinaryPrimitives.ReadInt32LittleEndian(expected.AsSpan(8)));
            Assert.Equal(defense, BinaryPrimitives.ReadInt32LittleEndian(expected.AsSpan(12)));
            Assert.Equal(expected, Query(ego, player));
        }

        static byte[] Query(IDuelSession session, byte player)
        {
            byte[] buffer = new byte[256];
            int length = session.QueryCard(player, (int)CardLocation.MonsterZone, 0, buffer, (int)Stats, false);
            return buffer[..length];
        }
    }

    [Fact]
    public void EdoLuaEffectValuesMatchNative()
    {
        RequireRuntime("ocgcore_edo");
        using EdoDuelSession native = EdoDuelSession.Create(new EdoDuelOptions
        {
            ScriptReader = ReadScript,
            CardReader = static code =>
            {
                var card = ReadCard(code);
                return new EdoCardData
                {
                    Code = code, Type = (EdoCardType)card.Type, Level = card.Level,
                    Attack = card.Attack, Defense = card.Defense
                };
            }
        });
        CompareModern(EgoApiProfile.Edo,
            player => native.AddCard(Code, player, player, EdoLocation.MZone, 0, EdoPosition.FaceupAttack),
            player => native.QueryCard(new EdoQueryInfo
            {
                Controller = player, Location = EdoLocation.MZone, Flags = (EdoQueryFlags)Stats
            }));
    }

    [Fact]
    public void KcgLuaEffectValuesMatchNative()
    {
        RequireRuntime("ocgcore_kcg");
        using KcgDuelSession native = KcgDuelSession.Create(new KcgDuelOptions
        {
            ScriptReader = ReadScript,
            CardReader = static code =>
            {
                var card = ReadCard(code);
                return new KcgCardData
                {
                    Code = code, Type = (KcgCardType)card.Type, Level = card.SignedLevel,
                    Attack = card.Attack, Defense = card.Defense
                };
            }
        });
        CompareModern(EgoApiProfile.Kcg,
            player => native.AddCard(Code, player, player, KcgLocation.MZone, 0, KcgPosition.FaceupAttack),
            player => native.QueryCard(new KcgQueryInfo
            {
                Controller = player, Location = KcgLocation.MZone, Flags = (KcgQueryFlags)Stats
            }));
    }

    private static void CompareModern(EgoApiProfile profile, Action<byte> add, Func<byte, byte[]> query)
    {
        using EgoDuelSession ego = CreateEgo(profile);
        Exercise(player =>
        {
            add(player);
            Assert.NotNull(ego.AddCard(Code, player, player, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack));
        }, Compare);

        void Compare(byte player, int attack, int defense)
        {
            byte[] expected = query(player);
            var entries = EgoTlvQueryCodec.ParseCardTlv(expected);
            Assert.Equal(attack, Read(EgoTlvQueryTag.Attack));
            Assert.Equal(defense, Read(EgoTlvQueryTag.Defense));
            Assert.Equal(expected, ego.QueryCard(new EgoQueryInfo(Stats, player, CardLocation.MonsterZone)));

            int Read(EgoTlvQueryTag tag) =>
                BinaryPrimitives.ReadInt32LittleEndian(Assert.Single(entries, item => item.Tag == tag).Payload);
        }
    }

    private static void Exercise(Action<byte> add, Action<byte, int, int> compare)
    {
        add(0);
        compare(0, 2225, 1100);
        // 第二张同名卡入场后，双方都需重新求值、排除自身，并读取各自效果的控制者。
        add(1);
        compare(0, 2300, 1100);
        compare(1, 2300, 1050);
    }
}
