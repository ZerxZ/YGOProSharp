using Microsoft.EntityFrameworkCore;
using WindBot.Game.AI.Lua;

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
                Argon2MemoryKb = 4096,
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
}
