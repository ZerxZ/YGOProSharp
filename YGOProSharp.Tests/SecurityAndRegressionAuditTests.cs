using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.EntityFrameworkCore;
using WindBot.Game.AI.Lua;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Scripting;
using YGOProSharp.NativeApi;
using YGOProSharp.NativeApi.Edo;

namespace YGOProSharp.Tests;

public sealed class SecurityAndRegressionAuditTests
{
    private sealed class SampleHostProbe
    {
        public int Value => 42;
    }

    [Fact]
    public void NLuaSandboxBlocksClrReflectionPcallLoopAndStringRepBomb()
    {
        NLuaRuntime tightRuntime = new(maxInstructionBatches: 10, maxCallDurationMs: 300);
        using ILuaScriptContext ctx = tightRuntime.CreateContext("sandbox_test");

        ctx.SetGlobal("probe", new SampleHostProbe());

        // 1. 正常属性可读，但 :GetType() / .GetType 反射逃逸入口必须被沙箱拦截抛错
        object? val = ctx.DoString("return probe.Value", "probe_val");
        AssertEqual(42L, Convert.ToInt64(val));

        bool reflBlocked = false;
        try
        {
            ctx.DoString("return probe:GetType()", "probe_refl");
        }
        catch (Exception)
        {
            reflBlocked = true;
        }
        AssertTrue(reflBlocked);

        // 2. pcall 包裹死循环不得吞掉指令预算熔断异常
        bool loopAborted = false;
        try
        {
            ctx.DoString("while true do pcall(function() local a = 1 + 1 end) end", "pcall_loop");
        }
        catch (Exception)
        {
            loopAborted = true;
        }
        AssertTrue(loopAborted);

        // 3. string.rep 超大内存分配必须被沙箱拒绝
        using ILuaScriptContext repCtx = NLuaRuntime.Instance.CreateContext("rep_test");
        bool repBlocked = false;
        try
        {
            repCtx.DoString("return string.rep('A', 200000)", "rep_bomb");
        }
        catch (Exception)
        {
            repBlocked = true;
        }
        AssertTrue(repBlocked);
    }

    [Fact]
    public void DiyLuaAuditorDetectsCodeAfterDoubleDashInsideStringAndAllowsComments()
    {
        LuaScriptSecurityAudit bypassAttempt = DiyPackageManager.AuditLuaScript(
            "local marker = \"--\"\nos.execute(\"calc\")\n");
        AssertFalse(bypassAttempt.IsSafe);

        LuaScriptSecurityAudit inlineBypass = DiyPackageManager.AuditLuaScript(
            "local marker = \"--\"; io.open(\"secret.txt\")");
        AssertFalse(inlineBypass.IsSafe);

        LuaScriptSecurityAudit realComment = DiyPackageManager.AuditLuaScript(
            "-- os.execute('harmless comment')\nlocal s,id=GetID()\nfunction s.initial_effect(c) end\n");
        AssertTrue(realComment.IsSafe);
    }

    [Fact]
    public void WindBotLuaDeckProviderBlocksDirectoryTraversal()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"ygp_luatrav_{Guid.NewGuid():N}");
        string allowedDir = Path.Combine(tempRoot, "Decks", "Lua");
        Directory.CreateDirectory(allowedDir);
        string secretFile = Path.Combine(tempRoot, "secret.lua");
        File.WriteAllText(secretFile, "deck('Secret')\ndeck_end()");

        try
        {
            FileSystemLuaDeckScriptProvider provider = new([allowedDir]);
            bool found = provider.TryGetScriptSource(Path.Combine("..", "..", "secret.lua"), out string? source, out _);
            AssertFalse(found);
            AssertTrue(string.IsNullOrEmpty(source));
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void NamedCardHasSetcodeSupportsFourArchetypesWithHighBitSet()
    {
        long fourSetcodes = unchecked((long)0x8123_0045_0067_0089UL);
        NamedCard card = new(
            id: 99001001,
            ot: 3,
            alias: 0,
            setcode: fourSetcodes,
            type: (int)CardType.Monster,
            level: 7,
            lScale: 0,
            rScale: 0,
            race: (int)CardRace.SpellCaster,
            attribute: (int)CardAttribute.Dark,
            attack: 2500,
            defense: 2000,
            linkMarker: 0,
            name: "FourArchetypeMage",
            description: "Test");

        AssertTrue(card.HasSetcode(0x89));
        AssertTrue(card.HasSetcode(0x67));
        AssertTrue(card.HasSetcode(0x45));
        AssertTrue(card.HasSetcode(0x8123));
        AssertFalse(card.HasSetcode(0x999));
    }

    [Fact]
    public async Task PersistencePreventsRestartSuperAdminEscalationAndSupportsSoftDeletedUsernameReuse()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"ygp_sec_db_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string dbPath = Path.Combine(tempDir, "ops.db");

        try
        {
            PersistenceOptions firstBootOpts = new()
            {
                DbProvider = OperationalDbProvider.Sqlite,
                ConnectionString = $"Data Source={dbPath}",
                ReplayDirectory = Path.Combine(tempDir, "replays"),
                Argon2MemoryKb = 1024,
                Argon2Iterations = 1,
                Argon2Parallelism = 1,
                BootstrapAdminUser = "root_admin",
                BootstrapAdminPassword = "StrongAdminPassword123!"
            };

            Guid portalUserId;
            await using (OperationalStore store1 = new(firstBootOpts))
            {
                await store1.InitializeAsync();
                LoginResult reg = await store1.RegisterPlayerAccountAsync("normal_player", "PlayerPass123!", "NormalPlayer", "127.0.0.1", "UnitTest");
                AssertTrue(reg.Success && reg.Principal is not null);
                portalUserId = reg.Principal!.UserId;
            }

            // 模拟重启时环境变量被误配为已存在的普通玩家用户名，绝不能将其提权为 super_admin
            PersistenceOptions restartOpts = firstBootOpts with
            {
                BootstrapAdminUser = "normal_player",
                BootstrapAdminPassword = null
            };

            await using (OperationalStore store2 = new(restartOpts))
            {
                BootstrapAdminResult boot2 = await store2.InitializeAsync();
                AssertFalse(boot2.CreatedNewAdmin);
                AssertEqual("root_admin", boot2.Username);

                LoginResult playerLogin = await store2.LoginAsync("normal_player", "PlayerPass123!", "127.0.0.1", "UnitTest");
                AssertTrue(playerLogin.Success && playerLogin.Principal is not null);
                AssertFalse(playerLogin.Principal!.RoleCodes.Contains(BuiltInRoleCodes.SuperAdmin, StringComparer.OrdinalIgnoreCase));

                // 软删除该账号后，允许重新注册同名账号（验证 WHERE "DeletedAt" IS NULL 过滤唯一索引生效）
                await using (OperationalDbContext db = store2.Database.CreateDbContext())
                {
                    PanelUserEntity? existing = await db.PanelUsers.FirstOrDefaultAsync(u => u.Id == portalUserId);
                    AssertTrue(existing is not null);
                    existing!.DeletedAt = DateTime.UtcNow;
                    await db.SaveChangesAsync();
                }

                LoginResult recreate = await store2.RegisterPlayerAccountAsync("normal_player", "NewPlayerPass456!", "RebornPlayer", "127.0.0.1", "UnitTest");
                AssertTrue(recreate.Success);
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                try { Directory.Delete(tempDir, recursive: true); } catch { }
            }
        }
    }

    [Fact]
    public void LogRingBufferRedactsOneTimePasswordsAndWsTickets()
    {
        string raw1 = "Created user 'staff1' with one-time password: SuperSecretTempPw999";
        string clean1 = LogRingBuffer.RedactSensitiveText(raw1);
        AssertFalse(clean1.Contains("SuperSecretTempPw999", StringComparison.Ordinal));

        string raw2 = "GET /ws/events?ticket=my_ws_ticket_12345&key=ygp_mcp_secret999";
        string clean2 = LogRingBuffer.RedactSensitiveText(raw2);
        AssertFalse(clean2.Contains("my_ws_ticket_12345", StringComparison.Ordinal));
        AssertFalse(clean2.Contains("ygp_mcp_secret999", StringComparison.Ordinal));
    }

    [Fact]
    public void ReplayMarksCompletedAfterEndAndPlayerStripsVpassFromRawName()
    {
        Replay replay = new(seed: 12345u, tag: false);
        AssertFalse(replay.IsCompleted);
        replay.Writer.Write(0x01020304);
        replay.End();
        AssertTrue(replay.Disabled);
        AssertTrue(replay.IsCompleted);
        AssertTrue(replay.GetContent().Length > 0);

        CoreServer server = new(options: new ServerOptions { EnableMultiRoom = true });
        server.StartEmbedded();
        try
        {
            Game room = server.CreateRoom("VpassStripRoom");
            YGOClient client = server.ConnectLocalClient();

            using (MemoryStream ms = new())
            using (BinaryWriter bw = new(ms, Encoding.UTF8, leaveOpen: true))
            {
                bw.Write((byte)CtosMessage.PlayerInfo);
                bw.WriteUnicode("Kaiba$SecretPw", 20);
                bw.Flush();
                client.Send(ms.ToArray());
            }

            using (MemoryStream ms = new())
            using (BinaryWriter bw = new(ms, Encoding.UTF8, leaveOpen: true))
            {
                bw.Write((byte)CtosMessage.JoinGame);
                bw.Write((short)server.Options.ClientVersion);
                bw.Write(new byte[6]);
                bw.WriteUnicode("VpassStripRoom", 20);
                bw.Flush();
                client.Send(ms.ToArray());
            }

            for (int i = 0; i < 10; i++)
            {
                server.Tick();
                client.Update();
            }

            Player? joined = room.Players[0];
            AssertTrue(joined is not null);
            AssertEqual("Kaiba", joined!.Name ?? string.Empty);
            AssertEqual("SecretPw", joined.Vpass ?? string.Empty);
            AssertEqual("Kaiba", joined.RawPlayerInfoName);
        }
        finally
        {
            server.Stop();
        }
    }

    [Fact]
    public async Task AgentDuelSessionRecoversPendingPromptOnMsgRetryAndSupportsAnnounceCardFilter()
    {
        NamedCard spellCard = new(
            id: 5318639,
            ot: 3,
            alias: 0,
            setcode: 0,
            type: (int)CardType.Spell | (int)CardType.QuickPlay,
            level: 0,
            lScale: 0,
            rScale: 0,
            race: 0,
            attribute: 0,
            attack: 0,
            defense: 0,
            linkMarker: 0,
            name: "旋风",
            description: "破坏场上1张魔陷。");
        NamedCard monsterCard = new(
            id: 89631139,
            ot: 3,
            alias: 0,
            setcode: 0,
            type: (int)CardType.Monster | (int)CardType.Normal,
            level: 8,
            lScale: 0,
            rScale: 0,
            race: (int)CardRace.Dragon,
            attribute: (int)CardAttribute.Light,
            attack: 3000,
            defense: 2500,
            linkMarker: 0,
            name: "青眼白龙",
            description: "高攻击力的传说之龙。");
        INamedCardRepository repo = TestNamedRepository(spellCard, monsterCard);

        (InMemoryNetworkTransport agentSide, InMemoryNetworkTransport mockServerSide) = InMemoryNetworkTransport.CreatePair();
        YGOClient mockServer = new(mockServerSide);
        mockServerSide.Connect();

        using AgentDuelSession session = new(
            "duel_test_retry",
            Guid.NewGuid(),
            "Tester",
            "RetryRoom",
            "RetryRoom",
            agentSide,
            () => repo);

        void SendStoc(Action<BinaryWriter> build)
        {
            using MemoryStream ms = new();
            using BinaryWriter bw = new(ms, Encoding.UTF8, leaveOpen: true);
            build(bw);
            bw.Flush();
            mockServer.Send(ms.ToArray());
        }

        SendStoc(bw =>
        {
            bw.Write((byte)StocMessage.JoinGame);
            bw.Write(0u);
            bw.Write((byte)0);
            bw.Write((byte)0);
            bw.Write((byte)5);
        });

        SendStoc(bw =>
        {
            bw.Write((byte)StocMessage.GameMsg);
            bw.Write((byte)GameMessage.Start);
            bw.Write((byte)0);
            bw.Write((byte)5);
            bw.Write(8000);
            bw.Write(8000);
            bw.Write((short)40);
            bw.Write((short)15);
            bw.Write((short)40);
            bw.Write((short)15);
        });

        SendStoc(bw =>
        {
            bw.Write((byte)StocMessage.GameMsg);
            bw.Write((byte)GameMessage.AnnounceCardFilter);
            bw.Write((byte)0);
            bw.Write((byte)2); // 2 opcodes: TYPE_SPELL, OPCODE_ISTYPE
            bw.Write((int)CardType.Spell);
            bw.Write(0x40000102); // OPCODE_ISTYPE
        });

        AgentObservation obs = await session.WaitForTurnAsync(TimeSpan.FromMilliseconds(500));
        AssertTrue(obs.PendingPrompt is not null);
        AssertEqual("announce_card", obs.PendingPrompt!.PromptType);
        // RPN 过滤器应只保留魔法卡（旋风），排除怪兽（青眼白龙）
        AssertEqual(1, obs.PendingPrompt.Choices.Count);
        AssertEqual(5318639, obs.PendingPrompt.Choices[0].CardCode ?? 0);

        // 本地拦截不符合 RPN 过滤条件的直接卡密输入，不消耗询问票据
        AgentActionResult badAttempt = await session.SubmitActionAsync(null, [89631139], waitSettleMs: 30);
        AssertFalse(badAttempt.Success);
        AssertTrue(session.GetPendingPrompt() is not null);

        // 提交合法选择，随后模拟引擎因特殊规则回推 MSG_RETRY：询问票据必须无损恢复而不死锁
        Task<AgentActionResult> submitTask = session.SubmitActionAsync(0, null, waitSettleMs: 120);
        await Task.Delay(20);
        SendStoc(bw =>
        {
            bw.Write((byte)StocMessage.GameMsg);
            bw.Write((byte)GameMessage.Retry);
        });

        AgentActionResult retried = await submitTask;
        AssertFalse(retried.Success);
        AssertEqual("engine_retry", retried.StopReason ?? string.Empty);
        AssertTrue(session.GetPendingPrompt() is not null);
    }

    [Fact]
    public void OcgScriptSecurityAndProvidersBlockBytecodeNulSizeAndCoreOverrides()
    {
        // 1. O(1)/SIMD 载荷校验：拒绝 \x1bLua 字节码（含带 BOM）、NUL 字节与超 1 MiB 载荷
        byte[] rawBytecode = [0x1B, (byte)'L', (byte)'u', (byte)'a', 0x54, 0x00];
        byte[] bomBytecode = [0xEF, 0xBB, 0xBF, 0x1B, (byte)'L', (byte)'u', (byte)'a'];
        byte[] embeddedNul = Encoding.UTF8.GetBytes("local x = 1\0--hidden");
        byte[] oversized = new byte[OcgScriptSecurity.MaxScriptBytes + 1];
        Array.Fill(oversized, (byte)' ');

        AssertFalse(OcgScriptSecurity.IsSafeLuaScriptPayload(rawBytecode, out _));
        AssertFalse(OcgScriptSecurity.IsSafeLuaScriptPayload(bomBytecode, out _));
        AssertFalse(OcgScriptSecurity.IsSafeLuaScriptPayload(embeddedNul, out _));
        AssertFalse(OcgScriptSecurity.IsSafeLuaScriptPayload(oversized, out _));
        AssertTrue(OcgScriptSecurity.IsSafeLuaScriptPayload("local s,id=GetID()\n"u8, out _));

        // 2. DIY 静态审计升级：拦截字节码、别名 load、_ENV、破坏性 Debug、Group.__gc、FromLuaRef、string.dump 与核心表篡改
        AssertFalse(DiyPackageManager.AuditLuaScript(rawBytecode).IsSafe);
        AssertFalse(DiyPackageManager.AuditLuaScript("local f = load\nf('return 1')()").IsSafe);
        AssertFalse(DiyPackageManager.AuditLuaScript("local x = _ENV['lo'..'ad']").IsSafe);
        AssertFalse(DiyPackageManager.AuditLuaScript("Debug.ReloadFieldBegin(0)").IsSafe);
        AssertFalse(DiyPackageManager.AuditLuaScript("Debug.AddCard(100,0,0,LOCATION_HAND,0,POS_FACEUP)").IsSafe);
        AssertFalse(DiyPackageManager.AuditLuaScript("Group.__gc(g)").IsSafe);
        AssertFalse(DiyPackageManager.AuditLuaScript("local c = Card.FromLuaRef(1)").IsSafe);
        AssertFalse(DiyPackageManager.AuditLuaScript("local b = string.dump(function() end)").IsSafe);
        AssertFalse(DiyPackageManager.AuditLuaScript("_G.Effect = Group").IsSafe);
        AssertFalse(DiyPackageManager.AuditLuaScript("rawset(_G, 'Card', Group)").IsSafe);
        AssertFalse(DiyPackageManager.AuditLuaScript("setmetatable(Group, Card)").IsSafe);
        AssertFalse(DiyPackageManager.AuditLuaScript("getmetatable('').__index = nil").IsSafe);

        // 合法官方卡脚本与 Debug.Message 继续零误报放行
        AssertTrue(DiyPackageManager.AuditLuaScript(
            "local s,id=GetID()\n" +
            "function s.initial_effect(c)\n" +
            "  local m = _G[\"c\"..c:GetCode()]\n" +
            "  local t = c:GetType()\n" +
            "  Debug.Message(\"safe\")\n" +
            "end\n").IsSafe);

        // 3. DIY 压缩包审计禁止覆写受保护底层脚本（constant.lua / utility.lua / procedure.lua）
        using (MemoryStream badZip = new())
        {
            using (ZipArchive archive = new(badZip, ZipArchiveMode.Create, leaveOpen: true))
            {
                ZipArchiveEntry e = archive.CreateEntry("script/utility.lua");
                using Stream es = e.Open();
                es.Write("-- hijacked utility\n"u8);
            }
            badZip.Position = 0;
            IReadOnlyList<string> archiveErrors = DiyPackageManager.AuditArchiveEntries(badZip);
            AssertTrue(archiveErrors.Any(static err => err.Contains("protected core script", StringComparison.OrdinalIgnoreCase)));
        }

        // 4. FileScriptProvider 与 ZipArchiveScriptProvider 拦截非 .lua、字节码与解压炸弹
        string tempDir = Path.Combine(Path.GetTempPath(), $"ygp_sec_prov_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            File.WriteAllBytes(Path.Combine(tempDir, "c1001.lua"), rawBytecode);
            File.WriteAllText(Path.Combine(tempDir, "secret.txt"), "not lua");
            File.WriteAllText(Path.Combine(tempDir, "c1002.lua"), "local ok = true\n");

            FileScriptProvider fileProvider = new([tempDir]);
            AssertFalse(fileProvider.TryGetScript("c1001.lua", out _));
            AssertFalse(fileProvider.TryGetScript("secret.txt", out _));
            AssertFalse(fileProvider.TryGetScript("C:c1002.lua", out _));
            AssertTrue(fileProvider.TryGetScript("c1002.lua", out byte[] goodBytes));
            AssertTrue(goodBytes.Length > 0);

            string zipPath = Path.Combine(tempDir, "test.ypk");
            using (ZipArchive z = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                ZipArchiveEntry eBytecode = z.CreateEntry("script/c2001.lua");
                using (Stream s = eBytecode.Open()) s.Write(rawBytecode);

                ZipArchiveEntry eBomb = z.CreateEntry("script/c2002.lua");
                using (Stream s = eBomb.Open()) s.Write(oversized);

                ZipArchiveEntry eGood = z.CreateEntry("script/c2003.lua");
                using (Stream s = eGood.Open()) s.Write("local safe = 1\n"u8);
            }

            using ZipArchiveScriptProvider zipProvider = new(zipPath);
            AssertFalse(zipProvider.TryGetScript("c2001.lua", out _));
            AssertFalse(zipProvider.TryGetScript("c2002.lua", out _));
            AssertTrue(zipProvider.TryGetScript("c2003.lua", out _));
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void YgoNativeCoreHardeningBlocksBytecodeLoadTypeConfusionDebugAndDos()
    {
        const uint probeCode = 99110001;
        const uint bytecodeCode = 99110002;

        InMemoryScriptProvider scripts = new();
        scripts.RegisterText("constant.lua", "EFFECT_TYPE_IGNITION = 0x0040\n");
        scripts.RegisterText("utility.lua", "");
        scripts.RegisterText("procedure.lua", "");
        scripts.Register($"c{bytecodeCode}.lua", [0x1B, (byte)'L', (byte)'u', (byte)'a', 0x54, 0x00]);
        scripts.RegisterText($"c{probeCode}.lua", """
            function c99110001.initial_effect(c)
                if load ~= nil then error("load not stripped") end
                if dofile ~= nil then error("dofile not stripped") end
                if loadfile ~= nil then error("loadfile not stripped") end
                if collectgarbage ~= nil then error("collectgarbage not stripped") end
                if string.dump ~= nil then error("string.dump not stripped") end
                if Debug.ReloadFieldBegin ~= nil then error("Debug.ReloadFieldBegin not stripped") end
                if Debug.AddCard ~= nil then error("Debug.AddCard not stripped") end
                if Debug.SetPlayerInfo ~= nil then error("Debug.SetPlayerInfo not stripped") end
                if Debug.ShowHint ~= nil then error("Debug.ShowHint not stripped") end

                -- 必须阻断 YGOPro check_data_type 全局表篡改与 setmetatable(Group, Card) C++ 类型混淆
                local ok1 = pcall(function() _G.Effect = Group end)
                if ok1 then error("_G.Effect overwrite succeeded") end

                local ok2 = pcall(function() rawset(_G, "Card", Group) end)
                if ok2 then error("rawset(_G, Card) succeeded") end

                local ok3 = pcall(function() setmetatable(Group, Card) end)
                if ok3 then error("setmetatable(Group, Card) succeeded") end

                if getmetatable("") ~= nil then error("string metatable exposed") end

                -- 必须阻断 string.rep 内存炸弹与 Effect.UseCountLimit 42 亿次 C++ 死循环
                local ok4 = pcall(function() return string.rep("A", 200000) end)
                if ok4 then error("string.rep bomb not blocked") end

                local e = Effect.CreateEffect(c)
                local ok5 = pcall(function() e:UseCountLimit(0, -1) end)
                if ok5 then error("UseCountLimit negative count not blocked") end

                local ok6 = pcall(function() e:UseCountLimit(0, 999999) end)
                if ok6 then error("UseCountLimit huge count not blocked") end

                -- 正常原生对象操作与 Debug.Message 仍应完全正常
                local g = Group.CreateGroup()
                g:AddCard(c)
                if g:GetCount() ~= 1 then error("normal Group ops broken") end
                e:SetType(EFFECT_TYPE_IGNITION)
                c:RegisterEffect(e)
                Debug.Message("YGO_HARDENING_OK")
            end
            """);

        SimpleSecurityCardProvider cards = new(probeCode, bytecodeCode);
        using NativeOcgRuntime runtime = new();
        runtime.Initialize(new OcgRuntimeOptions(".", "script", "cards.cdb", cards, scripts, enableLuaHardening: true));

        List<string> logs = [];
        using IDuelSession duel = runtime.DuelFactory.Create(0x12345678U);
        duel.SetErrorHandler(msg => logs.Add(msg));
        duel.InitPlayers(8000, 5, 1);

        // 加载含二进制字节码的卡脚本会被托管层直接拒绝而不触发原生字节码解析
        duel.AddCard((int)bytecodeCode, 0, CardLocation.Deck);
        // 加载安全探针卡，验证全套开局硬化生效且无任何报错
        duel.AddCard((int)probeCode, 0, CardLocation.Deck);

        if (!logs.Contains("YGO_HARDENING_OK"))
            throw new InvalidOperationException($"Missing YGO_HARDENING_OK. Logs: [{string.Join(" | ", logs)}]");
        AssertFalse(logs.Any(static l => l.Contains("not stripped", StringComparison.Ordinal) ||
                                         l.Contains("succeeded", StringComparison.Ordinal) ||
                                         l.Contains("not blocked", StringComparison.Ordinal) ||
                                         l.Contains("broken", StringComparison.Ordinal)));
    }

    [Fact]
    public void EdoNativeCoreHardeningBlocksBytecodeGroupGcUafFromLuaRefAndDebug()
    {
        if (!HasLocalEdoBinary())
            return;

        const uint probeCode = 99120001;
        List<string> logs = [];
        byte[] rawBytecode = [0x1B, (byte)'L', (byte)'u', (byte)'a', 0x54, 0x00];

        using EdoDuelSession session = EdoDuelSession.Create(new EdoDuelOptions
        {
            Seed = [11UL, 22UL, 33UL, 44UL],
            Flags = EdoDuelFlags.ModeMr5,
            EnableLuaHardening = true,
            CardReader = code => new EdoCardData
            {
                Code = code,
                Type = EdoCardType.Monster | EdoCardType.Effect,
                Level = 4,
                Attribute = EdoAttribute.Light,
                Race = EdoRace.Warrior,
                Attack = 1800,
                Defense = 1200
            },
            ScriptReader = name =>
            {
                if (name == $"c{probeCode}.lua")
                {
                    return Encoding.UTF8.GetBytes("""
                        function c99120001.initial_effect(c)
                            if load ~= nil then error("edo load not stripped") end
                            if string.dump ~= nil then error("edo string.dump not stripped") end
                            if Group.__gc ~= nil then error("edo Group.__gc not stripped") end
                            if Card.FromLuaRef ~= nil then error("edo Card.FromLuaRef not stripped") end
                            if Effect.FromLuaRef ~= nil then error("edo Effect.FromLuaRef not stripped") end
                            if Group.FromLuaRef ~= nil then error("edo Group.FromLuaRef not stripped") end
                            if Duel.GetCardFromCardID ~= nil then error("edo GetCardFromCardID not stripped") end
                            if Debug.ReloadFieldBegin ~= nil then error("edo Debug.ReloadFieldBegin not stripped") end
                            if Debug.AddCard ~= nil then error("edo Debug.AddCard not stripped") end
                            if Debug.SetPlayerInfo ~= nil then error("edo Debug.SetPlayerInfo not stripped") end

                            local ok1 = pcall(function() _G.Effect = Group end)
                            if ok1 then error("edo _G.Effect overwrite succeeded") end

                            local ok2 = pcall(function() setmetatable(Group, Card) end)
                            if ok2 then error("edo setmetatable(Group, Card) succeeded") end

                            local ok3 = pcall(function() return string.rep("A", 200000) end)
                            if ok3 then error("edo string.rep bomb not blocked") end

                            local e = Effect.CreateEffect(c)
                            local ok4 = pcall(function() e:UseCountLimit(0, 999999) end)
                            if ok4 then error("edo UseCountLimit huge count not blocked") end

                            -- 确认 Group 正常使用与 tostring(c)（依赖 Debug.CardToStringWrapper）仍然完好
                            local g = Group.CreateGroup()
                            g:AddCard(c)
                            if #g ~= 1 then error("edo Group ops broken") end
                            local _ = tostring(c)
                            Debug.Message("EDO_HARDENING_OK")
                        end
                        """);
                }
                if (name == "evil_bytecode.lua")
                    return rawBytecode;
                return null;
            },
            LogHandler = (msg, _) => logs.Add(msg)
        });

        // 直接通过 LoadScript 注入二进制字节码与非法路径必须被托管层拒绝
        AssertFalse(session.LoadScript("evil.lua", rawBytecode));
        AssertFalse(session.LoadScript("../escape.lua", "local x = 1\n"u8));

        session.AddCard(probeCode, 0, 0, EdoLocation.Deck);
        AssertTrue(logs.Contains("EDO_HARDENING_OK"));
        AssertFalse(logs.Any(static l => l.Contains("not stripped", StringComparison.Ordinal) ||
                                         l.Contains("succeeded", StringComparison.Ordinal) ||
                                         l.Contains("not blocked", StringComparison.Ordinal) ||
                                         l.Contains("broken", StringComparison.Ordinal)));
    }

    [Fact]
    public void EgoOcgHardeningBlocksForgedHandlesDebugMutationsBytecodeAndInfiniteLoops()
    {
        List<string> logs = [];
        using IEgoLuaRuntime? runtime = EraScriptEgoRuntimeFactory.TryCreate();
        using EgoDuelSession session = new(new EgoDuelOptions
        {
            LuaRuntime = runtime,
            AllowDebugApi = false,
            ScriptExecutionTimeout = TimeSpan.FromMilliseconds(150),
            LogHandler = (msg, _) => logs.Add(msg)
        });

        // 1. 拒绝二进制字节码与非 .lua 路径
        AssertFalse(session.Duel.LoadLegacyLuaSource("evil.lua", [0x1B, (byte)'L', (byte)'u', (byte)'a']));
        AssertFalse(session.Duel.LoadLegacyLuaSource("not_lua.txt", "local x = 1\n"u8));

        if (!EraScriptEgoRuntimeFactory.IsAvailable)
            return;

        // 2. 验证 Debug 写接口在默认模式被拦截（AllowDebugApi = false）
        EgoCard realCard = session.Duel.AddCard(99130001U, 0, 0, CardLocation.Hand, 0, CardPosition.FaceUpAttack);
        AssertTrue(realCard is not null);

        AssertFalse(session.Duel.LoadLegacyLuaSource("try_debug_add.lua",
            "Debug.AddCard(100, 0, 0, LOCATION_HAND, 0, POS_FACEUP_ATTACK)\n"u8));
        AssertFalse(session.Duel.LoadLegacyLuaSource("try_debug_lp.lua",
            "Debug.SetPlayerInfo(1, 0, 0, 0)\n"u8));
        AssertEqual(8000, session.Duel.Players[1].LifePoints);

        // 3. 验证伪造 __ego_handle 表无法反解为真实卡牌对象（抛出类型转换拒绝而非窃取句柄），同时 Debug.Message 仍正常输出
        AssertFalse(session.Duel.LoadLegacyLuaSource("try_forged_handle.lua", Encoding.UTF8.GetBytes("""
            local forged = { __ego_handle = 1 }
            local g = Group.CreateGroup()
            g:AddCard(forged)
            """)));

        AssertTrue(session.Duel.LoadLegacyLuaSource("probe_security.lua", "Debug.Message(\"EGO_HARDENING_OK\")\n"u8));

        if (!logs.Contains("EGO_HARDENING_OK"))
            throw new InvalidOperationException($"Missing EGO_HARDENING_OK. Logs: [{string.Join(" | ", logs)}]");

        // 4. 验证死循环脚本在 ScriptExecutionTimeout 内被干净中止而不卡死线程
        bool loopResult = session.Duel.LoadLegacyLuaSource("infinite_loop.lua", "while true do end\n"u8);
        AssertFalse(loopResult);
        AssertTrue(logs.Any(static l => l.Contains("timed out", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void ServerQueryPositionParsingMasksOpponentFacedownCardsAndRewindsRetryReplay()
    {
        // 1. 验证 Game.TryReadCardPosition 对 Query.Position-only（12B）与 Query.Code|Query.Position（16B）以及短包（8B）的精确解析
        byte[] posOnly = new byte[8];
        BinaryPrimitives.WriteInt32LittleEndian(posOnly.AsSpan(0, 4), (int)Query.Position);
        posOnly[4] = 1; // controller = 1（旧实现误用低字节 controller & 0x5 导致把对手里侧怪判成表侧！）
        posOnly[5] = (byte)CardLocation.MonsterZone;
        posOnly[6] = 0;
        posOnly[7] = (byte)CardPosition.FaceDownDefence;
        AssertTrue(Game.TryReadCardPosition(posOnly, out byte parsedPos1));
        AssertEqual((byte)CardPosition.FaceDownDefence, parsedPos1);

        byte[] codeAndPos = new byte[12];
        BinaryPrimitives.WriteInt32LittleEndian(codeAndPos.AsSpan(0, 4), (int)(Query.Code | Query.Position));
        BinaryPrimitives.WriteInt32LittleEndian(codeAndPos.AsSpan(4, 4), 1001);
        codeAndPos[8] = 0; // controller = 0
        codeAndPos[9] = (byte)CardLocation.MonsterZone;
        codeAndPos[10] = 2;
        codeAndPos[11] = (byte)CardPosition.FaceUpAttack;
        AssertTrue(Game.TryReadCardPosition(codeAndPos, out byte parsedPos2));
        AssertEqual((byte)CardPosition.FaceUpAttack, parsedPos2);

        // 8 字节占位记录（rawWithoutLength 仅 4 字节 flag=0）不得抛 IndexOutOfRangeException
        byte[] maskedRecord = new byte[4];
        AssertFalse(Game.TryReadCardPosition(maskedRecord, out _));

        // 2. 验证真实对局中 IsCardHiddenFromPlayer 正确识别对手（controller=1）里侧怪为隐藏、表侧怪为公开，且 MSG_RETRY 回滚录像而非直接杀掉录像
        Card mon = TestCard(1001, (int)CardType.Monster | (int)CardType.Normal, level: 4, race: 1, attribute: 1, attack: 1800, defense: 1000);
        ICardRepository repo = TestRepository(mon);
        InMemoryScriptProvider stubScripts = new();
        stubScripts.RegisterText("constant.lua", "-- stub");
        stubScripts.RegisterText("utility.lua", "-- stub");
        stubScripts.RegisterText("procedure.lua", "-- stub");

        using NativeOcgRuntime runtime = new();
        runtime.Initialize(new OcgRuntimeOptions(".", "script", "cards.cdb", new RepositoryCardDataProvider(repo), stubScripts));

        CoreServer server = new(runtime.DuelFactory, repo, new ServerOptions
        {
            EnableNetworkListener = false,
            Game = new GameOptions { Mode = 0, StartLp = 8000, StartHand = 5, NoCheckDeck = true }
        });
        server.StartEmbedded();
        try
        {
            YGOClient p0 = server.ConnectLocalClient();
            YGOClient p1 = server.ConnectLocalClient();
            int retryCountForP0 = 0;
            p0.PacketReceivedRaw += pkt =>
            {
                if (pkt.Length >= 2 && pkt.Span[0] == (byte)StocMessage.GameMsg && pkt.Span[1] == (byte)GameMessage.Retry)
                    retryCountForP0++;
            };

            SendPlayerJoin(p0, "Hero", "");
            SendPlayerJoin(p1, "Rival", "");
            PumpServerAndClients(server, p0, p1);

            for (int i = 0; i < 2; ++i)
            {
                YGOClient c = i == 0 ? p0 : p1;
                using MemoryStream ms = new();
                using BinaryWriter w = new(ms);
                w.Write((byte)CtosMessage.UpdateDeck);
                w.Write(40);
                w.Write(0);
                for (int k = 0; k < 40; ++k)
                    w.Write(1001);
                c.Send(ms.ToArray());
                SendSimpleCtos(c, CtosMessage.HsReady);
            }
            PumpServerAndClients(server, p0, p1);
            SendSimpleCtos(p0, CtosMessage.HsStart);
            PumpServerAndClients(server, p0, p1);
            SendByteCtos(p0, CtosMessage.HandResult, 2); // Rock
            SendByteCtos(p1, CtosMessage.HandResult, 1); // Scissors -> p0 wins
            PumpServerAndClients(server, p0, p1);
            SendByteCtos(p0, CtosMessage.TpResult, 1); // p0 goes first
            PumpServerAndClients(server, p0, p1);

            AssertEqual((int)GameState.Duel, (int)server.Game!.State);

            // 验证对手手牌（controller=1，FaceDown）对 viewerSide=0 必须隐藏（修复前误判为公开！）
            AssertTrue(server.Game.IsCardHiddenFromPlayer(viewerSide: 0, controler: 1, location: (int)CardLocation.Hand, sequence: 0));
            // 己方手牌对己方公开
            AssertFalse(server.Game.IsCardHiddenFromPlayer(viewerSide: 0, controler: 0, location: (int)CardLocation.Hand, sequence: 0));

            // 故意让 p0 发送非法响应（主阶 1 尝试进战斗阶段 ToBattlePhase=6，在先攻首回合非法）触发一次 MSG_RETRY
            using (MemoryStream ms = new())
            using (BinaryWriter w = new(ms))
            {
                w.Write((byte)CtosMessage.Response);
                w.Write(6); // Illegal ToBattlePhase on Turn 1
                p0.Send(ms.ToArray());
            }
            PumpServerAndClients(server, p0, p1);

            AssertEqual(1, retryCountForP0);
            AssertTrue(p0.IsConnected);
            // 录像不能因一次可恢复 MSG_RETRY 被提前杀掉
            AssertFalse(server.Game.Replay.Disabled);
        }
        finally
        {
            server.Stop();
        }
    }

    private sealed class SimpleSecurityCardProvider(params uint[] codes) : ICardDataProvider
    {
        private readonly HashSet<uint> _codes = [.. codes];

        public bool TryGetCardData(uint code, out OcgCardData data)
        {
            if (_codes.Contains(code))
            {
                data = new OcgCardData
                {
                    Code = code,
                    Type = (uint)(CardType.Monster | CardType.Effect),
                    Level = 4,
                    Attribute = (uint)CardAttribute.Light,
                    Race = (uint)CardRace.Warrior,
                    Attack = 1800,
                    Defense = 1200
                };
                return true;
            }
            data = default;
            return false;
        }
    }

    private static bool HasLocalEdoBinary()
    {
        string fileName = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? "ocgcore_edo.dll"
            : RuntimeInformation.IsOSPlatform(OSPlatform.OSX)
                ? "libocgcore_edo.dylib"
                : "libocgcore_edo.so";
        if (File.Exists(Path.Combine(AppContext.BaseDirectory, fileName)))
            return true;

        string rid = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? (RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "win-arm64" : "win-x64")
            : RuntimeInformation.IsOSPlatform(OSPlatform.OSX)
                ? (RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "osx-arm64" : "osx-x64")
                : (RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "linux-arm64" : "linux-x64");
        return File.Exists(Path.Combine(AppContext.BaseDirectory, "runtimes", rid, "native", fileName));
    }
}
