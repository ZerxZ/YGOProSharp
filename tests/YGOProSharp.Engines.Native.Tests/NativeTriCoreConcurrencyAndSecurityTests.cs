using System.Text;
using Xunit;
using YGOProSharp.Contracts.Cards;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Engines.Native;
using YGOProSharp.Engines.Native.Modern;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.Engines.Native.Tests;

public sealed class NativeTriCoreConcurrencyAndSecurityTests
{
    private const byte LocationDeck = 0x01;
    private const byte PositionFaceDownDefense = 0x08;

    [Fact]
    public void ModernAbiStructs_MatchExactPlatformByteLayouts()
    {
        Assert.Equal(12, ModernNativeAbiLayout.PlayerOptionsSize);
        Assert.Equal(24, ModernNativeAbiLayout.NewCardInfoSize);
        Assert.Equal(20, ModernNativeAbiLayout.QueryInfoSize);

        if (Environment.Is64BitProcess)
        {
            Assert.Equal(64, ModernNativeAbiLayout.EdoCardDataSize);
            Assert.Equal(136, ModernNativeAbiLayout.EdoDuelOptionsSize);
            Assert.Equal(64, ModernNativeAbiLayout.KcgCardDataSize);
            Assert.Equal(144, ModernNativeAbiLayout.KcgDuelOptionsSize);
        }
    }

    [Fact]
    public async Task AllThreeNativeCores_ConcurrentlyCreateDuelsDrawHandsAndAdvanceToFirstPrompt()
    {
        IReadOnlyList<IDuelEngineFactory> factories = NativeDuelEngineCatalog.CreateFactories();
        Assert.Equal(3, factories.Count);
        Assert.All(factories, f => Assert.True(f.IsAvailable, $"Native library for {f.CoreKind} was not staged to test output."));

        var catalog = new CardCatalogSnapshot(
        [
            new CardDefinition
            {
                Code = 91001001,
                Type = 0x11, // Normal Monster (TYPE_MONSTER | TYPE_NORMAL)
                Attribute = 0x10,
                Race = 0x2UL,
                Level = 4,
                Attack = 1800,
                Defense = 1200,
                Name = "Vanilla Test Mage",
            },
            new CardDefinition
            {
                Code = 91001099,
                Type = 0x21, // Effect Monster (TYPE_MONSTER | TYPE_EFFECT)
                Attribute = 0x20,
                Race = 0x2000UL,
                Level = -6,
                Ot = 0x4u,
                Attack = 2400,
                Defense = 1500,
                SetCodes = [0x00DD, 0x103B],
                Name = "Bytecode Guard Probe Dragon",
            },
        ]);

        var scripts = new InMemoryTestScriptProvider();

        // 同进程并发启动 6 场对局（每个原生核各 2 场），覆盖 Classic 全局回调门禁、EDO 多线程实例与 KCG payload5 C++ 桥接析构
        Task[] tasks = Enumerable.Range(0, 6)
            .Select(index => Task.Run(() => ExerciseSingleDuel(factories[index % 3], catalog, scripts, (ulong)(index + 101))))
            .ToArray();

        await Task.WhenAll(tasks);
    }

    private static void ExerciseSingleDuel(
        IDuelEngineFactory factory,
        IDuelCardProvider cards,
        InMemoryTestScriptProvider scripts,
        ulong rawSeed)
    {
        var options = new DuelEngineOptions
        {
            CoreKind = factory.CoreKind,
            Seed = Xoshiro256Seed.FromSingleSeed(rawSeed),
            StartLpTeamA = 8000,
            StartLpTeamB = 8000,
            StartHand = 5,
            DrawCount = 1,
        };

        using IDuelEngine engine = factory.Create(options, cards, scripts);

        for (byte side = 0; side < 2; side++)
        {
            // 先塞入 1 张携带恶意 0x1B Lua 字节码脚本的效果怪兽，验证托管层 0x1B 安检门成功拦截且不崩溃
            engine.AddCard(91001099, owner: side, player: side, LocationDeck, sequence: 0, PositionFaceDownDefense);
            for (byte i = 1; i < 15; i++)
            {
                engine.AddCard(91001001, owner: side, player: side, LocationDeck, sequence: i, PositionFaceDownDefense);
            }
        }

        engine.StartDuel();

        DuelStepResult? promptStep = null;
        var observedMessages = new List<DuelMessageId>();

        for (int step = 0; step < 32; step++)
        {
            DuelStepResult res = engine.Process();
            if (!res.RawMessages.IsEmpty)
            {
                IReadOnlyList<DecodedDuelMessage> decoded = engine.WireFormat == DuelWireFormat.Classic
                    ? ClassicMessageReader.ParseAll(res.RawMessages)
                    : ModernTlvFrameReader.ParseAll(res.RawMessages);

                foreach (DecodedDuelMessage m in decoded)
                {
                    observedMessages.Add(m.Id);
                }

                // Classic 核在空连锁窗口会发 SelectChain(count=0)，回填 -1 继续推进到首个主阶段可交互询问
                if (res.Status == DuelStepStatus.AwaitingPrompt &&
                    res.PendingPromptType == (byte)DuelMessageId.SelectChain &&
                    decoded[^1].Body.Length >= 2 && decoded[^1].Body.Span[1] == 0)
                {
                    engine.SetResponse([0xFF, 0xFF, 0xFF, 0xFF]);
                    continue;
                }
            }

            if (res.Status == DuelStepStatus.AwaitingPrompt)
            {
                promptStep = res;
                break;
            }

            Assert.NotEqual(DuelStepStatus.Faulted, res.Status);
            Assert.NotEqual(DuelStepStatus.Completed, res.Status);
        }

        Assert.NotNull(promptStep);
        Assert.Equal(0, promptStep.Value.WaitingPlayer);
        Assert.Contains(DuelMessageId.Draw, observedMessages);
        Assert.Contains(DuelMessageId.NewTurn, observedMessages);
        Assert.False(engine.QueryField().IsEmpty);
        Assert.True(scripts.BytecodeProbeRequested > 0);
    }

    [Fact]
    public void AllThreeNativeCores_LuaHardeningExplicitlyNilsUnsafeGlobalsAndRoutesModernSelectSumPlayer()
    {
        IReadOnlyList<IDuelEngineFactory> factories = NativeDuelEngineCatalog.CreateFactories();
        var catalog = new CardCatalogSnapshot(
        [
            new CardDefinition
            {
                Code = 91003001,
                Type = 0x21,
                Attribute = 0x10,
                Race = 0x2UL,
                Level = 4,
                Attack = 1500,
                Defense = 1000,
                Name = "Sandbox & SelectSum Probe",
            },
        ]);

        var scripts = new SandboxAndSelectSumScriptProvider();

        foreach (IDuelEngineFactory factory in factories)
        {
            using IDuelEngine engine = factory.Create(
                new DuelEngineOptions
                {
                    CoreKind = factory.CoreKind,
                    Seed = Xoshiro256Seed.FromSingleSeed(20261219UL),
                    StartLpTeamA = 8000,
                    StartLpTeamB = 8000,
                    StartHand = 5,
                    DrawCount = 1,
                },
                catalog,
                scripts);

            for (byte side = 0; side < 2; side++)
            {
                for (byte i = 0; i < 15; i++)
                {
                    engine.AddCard(91003001, owner: side, player: side, LocationDeck, sequence: i, PositionFaceDownDefense);
                }
            }

            engine.StartDuel();

            DuelStepResult? selectSumStep = null;
            for (int step = 0; step < 48; step++)
            {
                DuelStepResult res = engine.Process();
                if (res.Status == DuelStepStatus.AwaitingPrompt)
                {
                    if (res.PendingPromptType == (byte)DuelMessageId.SelectChain)
                    {
                        engine.SetResponse([0xFF, 0xFF, 0xFF, 0xFF]);
                        continue;
                    }

                    if (res.PendingPromptType == (byte)DuelMessageId.SelectIdleCmd)
                    {
                        // Activate index 0 ignition effect (actionType = 5, index = 0 => (0 << 16) | 5)
                        engine.SetResponse([5, 0, 0, 0]);
                        continue;
                    }

                    if (res.PendingPromptType == (byte)DuelMessageId.SelectPlace)
                    {
                        engine.SetResponse([0, (byte)0x04, 0]); // MonsterZone slot 0
                        continue;
                    }

                    if (res.PendingPromptType == (byte)DuelMessageId.SelectSum)
                    {
                        selectSumStep = res;
                        break;
                    }
                }
            }

            Assert.NotNull(selectSumStep);
            // Effect asked opponent (player 1) to SelectWithSumEqual (mode = 0) -> WaitingPlayer MUST be 1 across Classic, EDO, and KCG!
            Assert.Equal(1, selectSumStep.Value.WaitingPlayer);
        }
    }

    private sealed class SandboxAndSelectSumScriptProvider : IDuelScriptProvider
    {
        private static readonly byte[] MinimalBootstrapLua = Encoding.UTF8.GetBytes("-- minimal empty core library\n");
        private static readonly byte[] ProbeCardLua = Encoding.UTF8.GetBytes("""
            c91003001 = c91003001 or {}
            local s = c91003001
            function s.initial_effect(c)
                assert(os == nil, "os must be nil")
                assert(io == nil, "io must be nil")
                assert(package == nil, "package must be nil")
                assert(require == nil, "require must be nil")
                assert(debug == nil, "debug must be nil")
                assert(load == nil, "load must be nil")
                assert(loadfile == nil, "loadfile must be nil")
                assert(dofile == nil, "dofile must be nil")
                assert(string.dump == nil, "string.dump must be nil")
                assert(Debug == nil or Debug.AddCard == nil, "Debug.AddCard must be nil")
                local ok = pcall(string.rep, "X", 70000)
                assert(not ok, "string.rep > 64 KiB must fail")

                local e1 = Effect.CreateEffect(c)
                e1:SetType(0x0040) -- EFFECT_TYPE_IGNITION
                e1:SetRange(0x02)  -- LOCATION_HAND
                e1:SetOperation(function(e, tp, eg, ep, ev, re, r, rp)
                    local g = Duel.GetFieldGroup(tp, 0x02, 0x02)
                    g:SelectWithSumEqual(1 - tp, Card.GetLevel, 4, 1, 1)
                end)
                c:RegisterEffect(e1)
            end
            """);

        public ReadOnlyMemory<byte>? TryGetScript(string virtualPath)
        {
            string fileName = Path.GetFileName(virtualPath.Replace('\\', '/'));
            if (fileName.Equals("c91003001.lua", StringComparison.OrdinalIgnoreCase))
            {
                return ProbeCardLua;
            }

            if (fileName.Equals("constant.lua", StringComparison.OrdinalIgnoreCase) ||
                fileName.Equals("utility.lua", StringComparison.OrdinalIgnoreCase) ||
                fileName.Equals("procedure.lua", StringComparison.OrdinalIgnoreCase))
            {
                return MinimalBootstrapLua;
            }

            return null;
        }
    }

    private sealed class InMemoryTestScriptProvider : IDuelScriptProvider
    {
        private static readonly byte[] MinimalBootstrapLua = Encoding.UTF8.GetBytes("-- minimal empty core library\n");
        private static readonly byte[] MaliciousBytecodePayload = [0x1B, (byte)'L', (byte)'u', (byte)'a', 0x54, 0x00, 0x19, 0x93];

        public int BytecodeProbeRequested;

        public ReadOnlyMemory<byte>? TryGetScript(string virtualPath)
        {
            string fileName = Path.GetFileName(virtualPath.Replace('\\', '/'));
            if (fileName.Equals("c91001099.lua", StringComparison.OrdinalIgnoreCase))
            {
                Interlocked.Increment(ref BytecodeProbeRequested);
                return MaliciousBytecodePayload;
            }

            if (fileName.Equals("constant.lua", StringComparison.OrdinalIgnoreCase) ||
                fileName.Equals("utility.lua", StringComparison.OrdinalIgnoreCase) ||
                fileName.Equals("procedure.lua", StringComparison.OrdinalIgnoreCase))
            {
                return MinimalBootstrapLua;
            }

            return null;
        }
    }
}
