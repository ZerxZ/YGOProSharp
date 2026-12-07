using System.Buffers.Binary;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using YGOProSharp.NativeApi.Edo;
using YGOProSharp.NativeApi.Kcg;

namespace YGOProSharp.Tests;

public sealed class EdoNativeApiTests
{
    [Fact]
    public void EdoNativeAbiLayoutAndMessageFramingMatchSpec()
    {
        AssertEqual(12, EdoNativeAbiLayout.PlayerSize);
        AssertEqual(24, EdoNativeAbiLayout.NewCardInfoSize);
        AssertEqual(20, EdoNativeAbiLayout.QueryInfoSize);
        AssertEqual(IntPtr.Size == 8 ? 64 : 56, EdoNativeAbiLayout.CardDataSize);
        AssertEqual(IntPtr.Size == 8 ? 136 : 104, EdoNativeAbiLayout.DuelOptionsSize);

        ushort[] unpacked = EdoCardData.UnpackSetCodes(0x0000123400DD0001UL);
        AssertEqual(3, unpacked.Length);
        AssertEqual((ushort)0x0001, unpacked[0]);
        AssertEqual((ushort)0x00DD, unpacked[1]);
        AssertEqual((ushort)0x1234, unpacked[2]);
        AssertEqual(0, EdoCardData.UnpackSetCodes(0).Length);

        // 构造两条 EDOPro 长度前缀消息帧 + 尾部不完整截断，验证解析准确且不越界
        byte[] framed = new byte[4 + 3 + 4 + 2 + 2];
        BinaryPrimitives.WriteUInt32LittleEndian(framed.AsSpan(0, 4), 3);
        framed[4] = (byte)EdoMessageType.NewTurn;
        framed[5] = 0;
        framed[6] = 1;
        BinaryPrimitives.WriteUInt32LittleEndian(framed.AsSpan(7, 4), 2);
        framed[11] = (byte)EdoMessageType.Draw;
        framed[12] = 5;
        framed[13] = 0xFF;
        framed[14] = 0xEE;

        IReadOnlyList<EdoMessageFrame> frames = EdoMessageFrame.ParseFrames(framed);
        AssertEqual(2, frames.Count);
        AssertEqual((int)EdoMessageType.NewTurn, (int)frames[0].MessageType);
        AssertSequenceEqual(new byte[] { (byte)EdoMessageType.NewTurn, 0, 1 }, frames[0].RawPayload);
        AssertEqual((int)EdoMessageType.Draw, (int)frames[1].MessageType);
        AssertSequenceEqual(new byte[] { (byte)EdoMessageType.Draw, 5 }, frames[1].RawPayload);

        // 种子校验在进入 native 前即拦截非法输入
        AssertThrows<ArgumentException>(() => EdoDuelSession.Create(new EdoDuelOptions
        {
            Seed = [1, 2, 3],
            CardReader = static _ => null,
            ScriptReader = static _ => null
        }));

        AssertThrows<ArgumentException>(() => EdoDuelSession.Create(new EdoDuelOptions
        {
            Seed = [0, 0, 0, 0],
            CardReader = static _ => null,
            ScriptReader = static _ => null
        }));
    }

    [Fact]
    public void EdoNativeWasmTargetsAndWrapperMatchAbiSpec()
    {
        string repoRoot = FindRepoRoot();
        string nativeEdoDir = Path.Combine(repoRoot, "YGOProSharp.Native.Edo");
        string wasmDir = Path.Combine(nativeEdoDir, "wasm");

        string csprojXml = File.ReadAllText(Path.Combine(nativeEdoDir, "YGOProSharp.Native.Edo.csproj"));
        string xmakeLua = File.ReadAllText(Path.Combine(nativeEdoDir, "xmake.lua"));
        string targetsXml = File.ReadAllText(Path.Combine(nativeEdoDir, "msbuild", "YGOProSharp.Native.Edo.targets"));
        string entryCpp = File.ReadAllText(Path.Combine(wasmDir, "ocgcore_edo_wasm_entry.cpp"));
        string wrapperMjs = File.ReadAllText(Path.Combine(wasmDir, "index.mjs"));

        AssertTrue(csprojXml.Contains("buildTransitive", StringComparison.Ordinal));
        AssertTrue(xmakeLua.Contains("target(\"ocgcore_edo\")", StringComparison.Ordinal));
        AssertTrue(xmakeLua.Contains("target(\"ocgcore_edo-wasm\")", StringComparison.Ordinal));
        AssertTrue(targetsXml.Contains("libocgcore_edo.a", StringComparison.Ordinal));
        AssertTrue(targetsXml.Contains("NativeFileReference", StringComparison.Ordinal));
        AssertTrue(File.Exists(Path.Combine(wasmDir, "index.d.ts")));
        AssertTrue(entryCpp.Contains("sizeof(OCG_CardData) == 56", StringComparison.Ordinal));
        AssertTrue(wrapperMjs.Contains("createEdoOcgCoreRuntime", StringComparison.Ordinal));
        AssertTrue(wrapperMjs.Contains("parseEdoMessageFrames", StringComparison.Ordinal));
    }

    [Fact]
    public void EdoNativeLiveDuelSupportsStringLoadScript64BitRaceAndConcurrentSessions()
    {
        if (!TryLocateLocalEdoBinary())
            return;

        (int major, int minor) = EdoDuelSession.GetVersion();
        AssertTrue(major >= 11);
        AssertTrue(minor >= 0);

        Dictionary<uint, EdoCardData> cardsA = new()
        {
            [89631139] = new EdoCardData
            {
                Code = 89631139,
                SetCodes = [0x00DD, 0x1234],
                Type = EdoCardType.Monster | EdoCardType.Effect,
                Level = 8,
                Attribute = EdoAttribute.Light,
                Race = EdoRace.Yokai | EdoRace.Dragon,
                Attack = 3000,
                Defense = 2500
            }
        };

        List<string> logsA = new();
        List<string> logsB = new();
        bool helperALoaded = false;
        bool helperBLoaded = false;

        using EdoDuelSession duelA = EdoDuelSession.Create(new EdoDuelOptions
        {
            Seed = [0x1111111111111111UL, 0x2222222222222222UL, 0x3333333333333333UL, 0x4444444444444444UL],
            Flags = EdoDuelFlags.ModeMr5,
            Team1 = new EdoPlayerOptions(8000, 5, 1),
            Team2 = new EdoPlayerOptions(8000, 5, 1),
            CardReader = code => cardsA.TryGetValue(code, out EdoCardData? c) ? c : null,
            ScriptReader = name =>
            {
                if (name == "edo_custom_helper_a.lua")
                {
                    helperALoaded = true;
                    return Encoding.UTF8.GetBytes("HELPER_A_OK = true\n");
                }
                if (name == "c89631139.lua")
                {
                    return Encoding.UTF8.GetBytes(
                        "Duel.LoadScript(\"edo_custom_helper_a.lua\")\n" +
                        "function c89631139.initial_effect(c)\n" +
                        "  if not HELPER_A_OK then error(\"missing helper A\") end\n" +
                        "end\n");
                }
                return null;
            },
            LogHandler = (msg, type) => logsA.Add($"{type}:{msg}")
        });

        using EdoDuelSession duelB = EdoDuelSession.Create(new EdoDuelOptions
        {
            Seed = [0x5555555555555555UL, 0x6666666666666666UL, 0x7777777777777777UL, 0x8888888888888888UL],
            Flags = EdoDuelFlags.ModeRush,
            Team1 = new EdoPlayerOptions(8000, 4, 1),
            Team2 = new EdoPlayerOptions(8000, 4, 1),
            CardReader = code => cardsA.TryGetValue(code, out EdoCardData? c) ? c : null,
            ScriptReader = name =>
            {
                if (name == "edo_custom_helper_b.lua")
                {
                    helperBLoaded = true;
                    return Encoding.UTF8.GetBytes("HELPER_B_OK = true\n");
                }
                if (name == "c89631139.lua")
                {
                    return Encoding.UTF8.GetBytes(
                        "Duel.LoadScript(\"edo_custom_helper_b.lua\")\n" +
                        "function c89631139.initial_effect(c)\n" +
                        "  if not HELPER_B_OK then error(\"missing helper B\") end\n" +
                        "end\n");
                }
                return null;
            },
            LogHandler = (msg, type) => logsB.Add($"{type}:{msg}")
        });

        for (byte team = 0; team < 2; team++)
        {
            for (int i = 0; i < 40; i++)
            {
                duelA.AddCard(89631139, team, team, EdoLocation.Deck);
                duelB.AddCard(89631139, team, team, EdoLocation.Deck);
            }
        }

        AssertTrue(helperALoaded);
        AssertTrue(helperBLoaded);
        AssertEqual(40U, duelA.QueryCount(0, EdoLocation.Deck));
        AssertEqual(40U, duelB.QueryCount(0, EdoLocation.Deck));

        duelA.Start();
        duelB.Start();

        int framesA = PumpUntilWaiting(duelA);
        int framesB = PumpUntilWaiting(duelB);

        AssertTrue(framesA > 0);
        AssertTrue(framesB > 0);
        AssertEqual(5U, duelA.QueryCount(0, EdoLocation.Hand));
        AssertEqual(5U, duelA.QueryCount(1, EdoLocation.Hand));
        AssertTrue(duelB.QueryCount(0, EdoLocation.Hand) >= 4U);
        AssertTrue(duelB.QueryCount(1, EdoLocation.Hand) >= 4U);
        AssertTrue(duelA.QueryField().Length > 0);
        AssertEqual(0, logsA.Count);
        AssertEqual(0, logsB.Count);
    }

    [Fact]
    public void KcgNativeAbiLayoutWasmWrapperAndNuGetPackagePathsMatchSpec()
    {
        AssertEqual(12, KcgNativeAbiLayout.PlayerSize);
        AssertEqual(24, KcgNativeAbiLayout.NewCardInfoSize);
        AssertEqual(20, KcgNativeAbiLayout.QueryInfoSize);
        AssertEqual(IntPtr.Size == 8 ? 64 : 56, KcgNativeAbiLayout.CardDataSize);
        // KCG OCG_DuelOptions 新增 void* payload5，64 位下为 144 字节（EDO 为 136 字节），wasm32 下对齐后为 104 字节
        AssertEqual(IntPtr.Size == 8 ? 144 : 104, KcgNativeAbiLayout.DuelOptionsSize);

        string repoRoot = FindRepoRoot();
        AssertTrue(File.Exists(Path.Combine(repoRoot, "COPYING")));
        string licenseText = File.ReadAllText(Path.Combine(repoRoot, "LICENSE"));
        AssertTrue(licenseText.Contains("SPDX-License-Identifier: AGPL-3.0-or-later", StringComparison.Ordinal));
        AssertTrue(licenseText.Contains("knight00/ocgcore-KCG", StringComparison.Ordinal));

        // 校验全仓所有 .csproj 的 PackagePath 均不使用反斜杠，杜绝 Linux ubuntu-latest CI 打包出损坏路径的 .nupkg
        foreach (string csproj in EnumerateRepositoryCsprojFiles(repoRoot))
        {
            foreach (string line in File.ReadLines(csproj))
            {
                int idx = line.IndexOf("PackagePath=\"", StringComparison.Ordinal);
                if (idx < 0)
                    continue;
                int start = idx + "PackagePath=\"".Length;
                int end = line.IndexOf('"', start);
                if (end > start)
                {
                    string pkgPath = line.Substring(start, end - start);
                    AssertFalse(pkgPath.Contains('\\'));
                }
            }
        }

        string nativeKcgDir = Path.Combine(repoRoot, "YGOProSharp.Native.Kcg");
        string wasmDir = Path.Combine(nativeKcgDir, "wasm");
        string csprojXml = File.ReadAllText(Path.Combine(nativeKcgDir, "YGOProSharp.Native.Kcg.csproj"));
        string xmakeLua = File.ReadAllText(Path.Combine(nativeKcgDir, "xmake.lua"));
        string targetsXml = File.ReadAllText(Path.Combine(nativeKcgDir, "msbuild", "YGOProSharp.Native.Kcg.targets"));
        string entryCpp = File.ReadAllText(Path.Combine(wasmDir, "ocgcore_kcg_wasm_entry.cpp"));
        string wrapperMjs = File.ReadAllText(Path.Combine(wasmDir, "index.mjs"));

        AssertTrue(csprojXml.Contains("buildTransitive/YGOProSharp.Native.Kcg.targets", StringComparison.Ordinal));
        AssertTrue(xmakeLua.Contains("target(\"ocgcore_kcg\")", StringComparison.Ordinal));
        AssertTrue(xmakeLua.Contains("target(\"ocgcore_kcg-wasm\")", StringComparison.Ordinal));
        AssertTrue(targetsXml.Contains("libocgcore_kcg.a", StringComparison.Ordinal));
        AssertTrue(entryCpp.Contains("sizeof(OCG_CardData) == 56", StringComparison.Ordinal));
        AssertTrue(entryCpp.Contains("sizeof(OCG_DuelOptions) == 104", StringComparison.Ordinal));
        AssertTrue(wrapperMjs.Contains("createKcgOcgCoreRuntime", StringComparison.Ordinal));
        AssertTrue(wrapperMjs.Contains("_OCG_KcgCreateCardsData", StringComparison.Ordinal));

        AssertThrows<ArgumentException>(() => KcgDuelSession.Create(new KcgDuelOptions
        {
            Seed = [1, 2, 3],
            CardReader = static _ => null,
            ScriptReader = static _ => null
        }));
    }

    [Fact]
    public void KcgNativeLiveDuelSupportsNegativeLevelOtHadesAndGetRandomGroup()
    {
        if (!TryLocateLocalNativeBinary("ocgcore_kcg"))
            return;

        (int major, int minor) = KcgDuelSession.GetVersion();
        AssertTrue(major >= 11);
        AssertTrue(minor >= 0);

        KcgCardData kcgCard = new()
        {
            Code = 89631139,
            SetCodes = [0x00DD, 0x1234],
            Type = KcgCardType.Monster | KcgCardType.Effect,
            Level = -8,
            Attribute = KcgAttribute.Hades,
            Race = KcgRace.Yokai | KcgRace.Dragon,
            Attack = 3000,
            Defense = 2500,
            Ot = 0x05
        };

        List<string> logs = new();
        bool initialEffectVerified = false;

        using KcgDuelSession duel = KcgDuelSession.Create(new KcgDuelOptions
        {
            Seed = [0x123456789ABCDEF0UL, 0x0FEDCBA987654321UL, 0x13579BDF2468ACE0UL, 0x0ECA8642FDB97531UL],
            Flags = KcgDuelFlags.ModeMr5 | KcgDuelFlags.TagNoSwap,
            Team1 = new KcgPlayerOptions(8000, 5, 1),
            Team2 = new KcgPlayerOptions(8000, 5, 1),
            RandomCardPool = [kcgCard],
            CardReader = code => code == kcgCard.Code ? kcgCard : null,
            ScriptReader = name =>
            {
                if (name == "c89631139.lua")
                {
                    initialEffectVerified = true;
                    return Encoding.UTF8.GetBytes(
                        "function c89631139.initial_effect(c)\n" +
                        "  if c:GetOriginalLevel() ~= -8 then error('expected negative level -8, got ' .. tostring(c:GetOriginalLevel())) end\n" +
                        "  if c:GetOriginalAttribute() ~= 0x80 then error('expected ATTRIBUTE_HADES 0x80, got ' .. tostring(c:GetOriginalAttribute())) end\n" +
                        "  if Duel.GetMasterRule() ~= 5 then error('expected KCG Duel.GetMasterRule() == 5') end\n" +
                        "  local e1 = Effect.CreateEffect(c)\n" +
                        "  e1:SetType(0x0800 + 0x0002)\n" + // EFFECT_TYPE_FIELD | EFFECT_TYPE_CONTINUOUS
                        "  e1:SetCode(1040)\n" +            // EVENT_ADJUST
                        "  e1:SetRange(0x04)\n" +           // LOCATION_MZONE
                        "  e1:SetOperation(function(e, tp, eg, ep, ev, re, r, rp)\n" +
                        "    if not KCG_RANDOM_GROUP_OK then\n" +
                        "      local picked = Duel.GetRandomGroup(0, 1, 0x1, 0x80, 0, 0x05)\n" +
                        "      if picked ~= 89631139 then error('Duel.GetRandomGroup expected 89631139, got ' .. tostring(picked)) end\n" +
                        "      KCG_RANDOM_GROUP_OK = true\n" +
                        "    end\n" +
                        "  end)\n" +
                        "  c:RegisterEffect(e1)\n" +
                        "end\n");
                }
                return null;
            },
            LogHandler = (msg, type) => logs.Add($"{type}:{msg}")
        });

        for (byte team = 0; team < 2; team++)
        {
            for (int i = 0; i < 40; i++)
                duel.AddCard(89631139, team, team, KcgLocation.Deck);
        }
        duel.AddCard(89631139, 0, 0, KcgLocation.MZone, 0, KcgPosition.FaceupAttack);

        AssertTrue(initialEffectVerified);
        AssertEqual(40U, duel.QueryCount(0, KcgLocation.Deck));

        duel.Start();
        int totalFrames = 0;
        for (int i = 0; i < 32; i++)
        {
            KcgDuelStatus status = duel.Process();
            totalFrames += duel.GetMessageFrames().Count;
            if (status != KcgDuelStatus.Continue)
                break;
        }

        AssertTrue(totalFrames > 0);
        AssertEqual(5U, duel.QueryCount(0, KcgLocation.Hand));
        AssertEqual(5U, duel.QueryCount(1, KcgLocation.Hand));
        AssertTrue(duel.QueryField().Length > 0);
        AssertTrue(duel.LoadScript("kcg_assert_pool.lua", "if not KCG_RANDOM_GROUP_OK then error('KCG Duel.GetRandomGroup operation did not run') end\n"));
        AssertEqual(0, logs.Count);
    }

    private static int PumpUntilWaiting(EdoDuelSession session)
    {
        int totalFrames = 0;
        for (int i = 0; i < 32; i++)
        {
            EdoDuelStatus status = session.Process();
            totalFrames += session.GetMessageFrames().Count;
            if (status != EdoDuelStatus.Continue)
                break;
        }
        return totalFrames;
    }

    private static bool TryLocateLocalEdoBinary() => TryLocateLocalNativeBinary("ocgcore_edo");

    private static bool TryLocateLocalNativeBinary(string baseLibName)
    {
        string fileName = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? $"{baseLibName}.dll"
            : RuntimeInformation.IsOSPlatform(OSPlatform.OSX)
                ? $"lib{baseLibName}.dylib"
                : $"lib{baseLibName}.so";

        if (File.Exists(Path.Combine(AppContext.BaseDirectory, fileName)))
            return true;

        string rid = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? (RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "win-arm64" : "win-x64")
            : RuntimeInformation.IsOSPlatform(OSPlatform.OSX)
                ? (RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "osx-arm64" : "osx-x64")
                : (RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "linux-arm64" : "linux-x64");

        return File.Exists(Path.Combine(AppContext.BaseDirectory, "runtimes", rid, "native", fileName));
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "YGOProSharp.slnx")))
                return current.FullName;
            current = current.Parent;
        }
        throw new InvalidOperationException("Cannot locate YGOProSharp.slnx root.");
    }

    private static string? TryFindExecutableOnPath(string exeName)
    {
        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(pathEnv))
            return null;
        string[] exts = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? [".exe", ".cmd", ".bat", ""] : [""];
        foreach (string dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (string ext in exts)
            {
                string candidate = Path.Combine(dir.Trim(), exeName + ext);
                if (File.Exists(candidate))
                    return candidate;
            }
        }
        return null;
    }
}
