using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Protocol;
using YGOProSharp.EgoOcg.Scripting;
using YGOProSharp.NativeApi.Edo;
using YGOProSharp.NativeApi.Kcg;

namespace YGOProSharp.Tests.TestSupport;

/// <summary>用同一张脚本卡和相同牌序驱动两个内核，每次处理后立即核对消息、场面与指定区域。</summary>
internal sealed class NativeLuaDuel
{
    private readonly EgoDuelSession ego;
    private readonly Driver native;
    private readonly CardLocation[] zones;

    public EgoDuel Managed => ego.Duel;

    private sealed record Driver(Action<uint, byte> Add, Action Start, Func<EgoDuelStatus> Process,
        Func<IEnumerable<byte[]>> Read, Action<byte[]> Respond, Func<byte[]> Field, Func<EgoQueryInfo, byte[]> Region);

    private NativeLuaDuel(EgoDuelSession ego, Driver native, CardLocation[] zones)
    {
        this.ego = ego;
        this.native = native;
        this.zones = zones;
    }

    public static void Run(EgoApiProfile profile, EgoCardData scriptedCard, string script,
        CardLocation[] zones, Action<NativeLuaDuel> play)
    {
        uint code = scriptedCard.Code;
        byte[]? ReadScript(string name) =>
            Path.GetFileName(name) == $"c{code}.lua" ? Encoding.UTF8.GetBytes(script) : null;
        EgoCardData ReadCard(uint id) =>
            id == code ? scriptedCard.Clone() : EgoCardData.CreateSimpleMonster(id, 1700, 1100);

        if (profile == EgoApiProfile.Edo)
        {
            RequireRuntime("ocgcore_edo");
            using var native = EdoDuelSession.Create(new EdoDuelOptions
            {
                Seed = [1, 2, 3, 4], Flags = EdoDuelFlags.ModeMr5, ScriptReader = ReadScript,
                CardReader = id =>
                {
                    var c = ReadCard(id);
                    return new EdoCardData
                    {
                        Code = id, Type = (EdoCardType)c.Type, Race = (EdoRace)c.Race,
                        Attribute = (EdoAttribute)c.Attribute, Level = c.Level, Attack = c.Attack, Defense = c.Defense
                    };
                }
            });
            Compare(new Driver((id, p) => native.AddCard(id, p, p, EdoLocation.Deck),
                native.Start, () => (EgoDuelStatus)native.Process(),
                () => native.GetMessageFrames().Select(f => f.RawPayload), bytes => native.SetResponse(bytes), native.QueryField,
                q => native.QueryLocation(new EdoQueryInfo
                {
                    Controller = q.Controller, Location = (EdoLocation)q.Location, Flags = (EdoQueryFlags)q.Flags
                })));
        }
        else
        {
            Assert.Equal(EgoApiProfile.Kcg, profile);
            RequireRuntime("ocgcore_kcg");
            using var native = KcgDuelSession.Create(new KcgDuelOptions
            {
                Seed = [1, 2, 3, 4], Flags = KcgDuelFlags.ModeMr5, ScriptReader = ReadScript,
                CardReader = id =>
                {
                    var c = ReadCard(id);
                    return new KcgCardData
                    {
                        Code = id, Type = (KcgCardType)c.Type, Race = (KcgRace)c.Race,
                        Attribute = (KcgAttribute)c.Attribute, Level = c.SignedLevel, Attack = c.Attack, Defense = c.Defense
                    };
                }
            });
            Compare(new Driver((id, p) => native.AddCard(id, p, p, KcgLocation.Deck),
                native.Start, () => (EgoDuelStatus)native.Process(),
                () => native.GetMessageFrames().Select(f => f.RawPayload), bytes => native.SetResponse(bytes), native.QueryField,
                q => native.QueryLocation(new KcgQueryInfo
                {
                    Controller = q.Controller, Location = (KcgLocation)q.Location, Flags = (KcgQueryFlags)q.Flags
                })));
        }

        void Compare(Driver native)
        {
            using var ego = new EgoDuelSession(new EgoDuelOptions
            {
                Profile = profile, Rng = new EgoXoshiro256Rng([1, 2, 3, 4]),
                CardReader = ReadCard, ScriptReader = ReadScript, LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate()
            });
            for (byte p = 0; p < 2; p++)
            {
                for (uint i = 1; i <= 12; i++)
                {
                    uint id = p == 0 && i == 12 ? code : 98500000U + 100U * p + i;
                    native.Add(id, p);
                    ego.AddCard((int)id, p, CardLocation.Deck);
                }
            }
            native.Start();
            ego.Start();
            var duel = new NativeLuaDuel(ego, native, zones);
            duel.OpenMainPhase();
            Assert.Equal(code, ego.Duel.Players[0].Hand[0].OriginalCode);
            play(duel);
        }
    }

    private static void RequireRuntime(string library)
    {
        string file = OperatingSystem.IsWindows() ? library + ".dll" :
            OperatingSystem.IsMacOS() ? $"lib{library}.dylib" : $"lib{library}.so";
        Assert.SkipUnless(File.Exists(Path.Combine(AppContext.BaseDirectory, file)) ||
            File.Exists(Path.Combine(AppContext.BaseDirectory, "runtimes", RuntimeInformation.RuntimeIdentifier, "native", file)),
            $"当前平台未部署 {file}。");
    }

    private void OpenMainPhase()
    {
        for (int batch = 0; batch < 32; batch++)
        {
            var (status, frames) = Advance();
            if (status == EgoDuelStatus.Continue) continue;
            Assert.Equal(EgoDuelStatus.Awaiting, status);
            Assert.Equal(GameMessage.SelectIdleCmd, (GameMessage)Assert.Single(frames)[0]);
            Assert.Equal(DuelPhase.Main1, Managed.CurrentPhase);
            return;
        }
        Assert.Fail("开局未进入主要阶段。");
    }

    public void Send(int value)
    {
        byte[] response = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(response, value);
        Send(response);
    }

    public void Send(byte[] response)
    {
        native.Respond(response);
        ego.SetResponse(response);
    }

    public void PassChain(byte player, EgoTiming ownTiming = 0, EgoTiming otherTiming = 0)
    {
        var prompt = Expect(GameMessage.SelectChain, EgoDuelStatus.Awaiting);
        Assert.Equal(player, prompt[1]);
        Assert.Equal(ownTiming, (EgoTiming)BinaryPrimitives.ReadUInt32LittleEndian(prompt.AsSpan(4)));
        Assert.Equal(otherTiming, (EgoTiming)BinaryPrimitives.ReadUInt32LittleEndian(prompt.AsSpan(8)));
        Assert.Equal(0, BinaryPrimitives.ReadInt32LittleEndian(prompt.AsSpan(12)));
        Send(-1);
    }

    public byte[] Expect(GameMessage message, EgoDuelStatus status = EgoDuelStatus.Continue)
    {
        var (actual, frames) = Advance();
        Assert.Equal(status, actual);
        var frame = Assert.Single(frames);
        Assert.Equal(message, (GameMessage)frame[0]);
        return frame;
    }

    private (EgoDuelStatus Status, byte[][] Frames) Advance()
    {
        var expected = native.Process();
        Assert.Equal(expected, ego.ProcessModern());
        var frames = native.Read().ToArray();
        var managed = ego.GetMessageFrames();
        Assert.Equal(frames.Length, managed.Count);
        for (int i = 0; i < frames.Length; i++)
        {
            Assert.NotEqual((byte)GameMessage.Retry, frames[i][0]);
            Assert.Equal(frames[i], managed[i].RawMessage);
        }
        Assert.Equal(native.Field(), ego.QueryField());
        foreach (var location in zones)
        {
            var query = new EgoQueryInfo(EgoTlvQueryTag.All, 0, location);
            Assert.Equal(native.Region(query), ego.QueryLocation(query));
        }
        return (expected, frames);
    }
}
