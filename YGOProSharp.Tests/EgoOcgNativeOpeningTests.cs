using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.NativeApi.Edo;
using YGOProSharp.NativeApi.Kcg;

namespace YGOProSharp.Tests;

public sealed class EgoOcgNativeOpeningTests
{
    // 比较实际原生输出。没有相应平台的库时，托管协议布局由独立的固定向量测试覆盖。
    [Fact]
    public void EdoOpeningAndTurnAgreeWithLocalCore()
    {
        Assert.SkipUnless(HasRuntime("ocgcore_edo"), "当前平台未部署 EDO 内核。");
        using var native = EdoDuelSession.Create(new EdoDuelOptions
        {
            Seed = [1, 2, 3, 4], Flags = EdoDuelFlags.ModeMr5,
            ScriptReader = _ => null,
            CardReader = id => new EdoCardData
            {
                Code = id, Type = EdoCardType.Monster | EdoCardType.Normal, Level = 4,
                Attack = 1000, Defense = 1000
            }
        });
        CheckOpening(EgoApiProfile.Edo, (code, p) => native.AddCard(code, p, p, EdoLocation.Deck),
            native.Start, () => (int)native.Process(), native.GetMessageBytes, native.SetResponseInt32);
    }

    [Fact]
    public void KcgOpeningAndTurnAgreeWithLocalCore()
    {
        Assert.SkipUnless(HasRuntime("ocgcore_kcg"), "当前平台未部署 KCG 内核。");
        using var native = KcgDuelSession.Create(new KcgDuelOptions
        {
            Seed = [1, 2, 3, 4], Flags = KcgDuelFlags.ModeMr5,
            ScriptReader = _ => null,
            CardReader = id => new KcgCardData
            {
                Code = id, Type = KcgCardType.Monster | KcgCardType.Normal, Level = 4,
                Attack = 1000, Defense = 1000
            }
        });
        CheckOpening(EgoApiProfile.Kcg, (code, p) => native.AddCard(code, p, p, KcgLocation.Deck),
            native.Start, () => (int)native.Process(), native.GetMessageBytes, native.SetResponseInt32);
    }

    private static bool HasRuntime(string name) =>
        File.Exists(Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? name + ".dll" :
            "lib" + name + (OperatingSystem.IsMacOS() ? ".dylib" : ".so")));

    private static void CheckOpening(EgoApiProfile profile, Action<uint, byte> add, Action start,
        Func<int> step, Func<byte[]> read, Action<int> respond)
    {
        using var runtime = new EgoOcgRuntime(() => null);
        using var managed = profile == EgoApiProfile.Edo
            ? runtime.CreateEdoStyle([1, 2, 3, 4]) : runtime.CreateKcgStyle([1, 2, 3, 4]);
        for (byte p = 0; p < 2; p++)
        {
            for (uint i = 1; i <= 12; i++)
            {
                uint id = 98500000U + 100U * p + i;
                add(id, p);
                managed.AddCard((int)id, p, CardLocation.Deck);
            }
        }
        start();
        managed.Start();
        List<string> errors = [];
        for (int action = 0; action < 4; action++)
        {
            int turn = Math.Max(1, action);
            List<string> nativeSteps = [], managedSteps = [];
            List<byte[]> expected = [];
            for (int guard = 0; guard < 100; guard++)
            {
                int status = step();
                var received = EdoMessageFrame.ParseFrames(read());
                nativeSteps.Add($"{status}/{string.Join(',', received.Select(f => f.RawPayload[0]))}");
                expected.AddRange(received.Select(f => f.RawPayload));
                if (status != (int)EgoDuelStatus.Continue)
                {
                    Assert.Equal((int)EgoDuelStatus.Awaiting, status);
                    if (expected[^1][0] == (byte)GameMessage.SelectChain)
                    {
                        respond(-1);
                        continue;
                    }
                    break;
                }
            }
            List<byte[]> actual = [];
            for (int guard = 0; guard < 100; guard++)
            {
                EgoDuelStatus status = managed.ProcessModern();
                var received = managed.GetMessageFrames();
                managedSteps.Add($"{(int)status}/{string.Join(',', received.Select(f => f.RawMessage[0]))}");
                actual.AddRange(received.Select(f => f.RawMessage));
                if (status == EgoDuelStatus.Continue) continue;
                Assert.Equal(EgoDuelStatus.Awaiting, status);
                if (managed.Duel.CurrentPrompt is not EgoChainPrompt chain) break;
                Assert.Empty(chain.Candidates);
                managed.SetResponse(-1);
            }
            Assert.Equal(turn, managed.Duel.TurnCount);
            Assert.Equal((byte)GameMessage.SelectIdleCmd, expected[^1][0]);
            string left = string.Join(" ", expected.Select(f => Convert.ToHexString(f)));
            string right = string.Join(" ", actual.Select(f => Convert.ToHexString(f)));
            if (left != right) errors.Add($"Turn {turn} {profile}\nNative {left}\nEgo    {right}");
            if (!nativeSteps.SequenceEqual(managedSteps)) errors.Add($"Action {action}: {string.Join(" ", nativeSteps)} vs {string.Join(" ", managedSteps)}");
            int end = EgoResponseDecoder.EncodeIdleCommand(action == 0 ? EgoIdleCommand.ShuffleHand : EgoIdleCommand.ToEndPhase);
            respond(end);
            managed.SetResponse(end);
        }
        Assert.True(errors.Count == 0, string.Join("\n", errors));
    }
}
