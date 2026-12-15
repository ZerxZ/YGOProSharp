namespace YGOProSharp.Tests;

public sealed class ServerAndRoomTests
{
    [Fact]
    public async Task EmbeddedServerHostConnectsLocalWindBotSessionAndClientInMemoryAsync()
    {
        string previousDirectory = Environment.CurrentDirectory;
        string temporaryDirectory = Path.Combine(Path.GetTempPath(), "YGOProSharpInMemDuel_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(temporaryDirectory, "Decks"));

        try
        {
            File.WriteAllLines(Path.Combine(temporaryDirectory, "Decks", "AI_Yubel.ydk"),
            [
                "1",
                "!side",
                "2"
            ]);
            Environment.CurrentDirectory = temporaryDirectory;

            ICardRepository serverCards = TestRepository(TestCard(1), TestCard(2));
            INamedCardRepository botCards = TestNamedRepository(TestNamedCard(1), TestNamedCard(2));

            ServerOptions serverOptions = new()
            {
                EnableNetworkListener = false,
                ClientVersion = 0x1362,
                Game = new GameOptions
                {
                    MasterRule = 5,
                    NoCheckDeck = true
                }
            };

            await using YGOProSharpServerHost serverHost = new(duelFactory: null, cardRepository: serverCards, options: serverOptions);
            serverHost.StartBackgroundLoop(tickDelayMilliseconds: 2, embedded: true);

            AssertTrue(serverHost.IsRunning);
            AssertFalse(serverHost.IsListening);

            // 先接入一个纯内存本地 C# 客户端，观察房间状态与聊天广播
            YGOClient observerClient = serverHost.ConnectLocalClient();
            List<byte[]> observerPackets = new();
            observerClient.PacketReceivedRaw += p => observerPackets.Add(p.ToArray());

            using (MemoryStream infoStream = new())
            using (BinaryWriter writer = new(infoStream, Encoding.UTF8, leaveOpen: true))
            {
                writer.Write((byte)CtosMessage.PlayerInfo);
                writer.WriteUnicode("LocalHost", 20);
                observerClient.Send(infoStream.ToArray());
            }
            using (MemoryStream joinStream = new())
            using (BinaryWriter writer = new(joinStream, Encoding.UTF8, leaveOpen: true))
            {
                writer.Write((byte)CtosMessage.JoinGame);
                writer.Write((short)0x1362);
                writer.Write(0);
                writer.Write((short)0);
                writer.WriteUnicode("", 20);
                observerClient.Send(joinStream.ToArray());
            }

            // 启动进程内托管 WindBot 会话并直接连入嵌入式服务端
            await using WindBot.WindBotService windBotService = new(new WindBot.WindBotRuntimeOptions
            {
                CardRepository = botCards,
                TickDelayMilliseconds = 5
            });

            AssertTrue(windBotService.GetAvailableDecks().Count > 0);

            bool sessionStarted = false;
            bool sessionStopped = false;

            using WindBot.WindBotSession botSession = windBotService.StartBot(
                new WindBot.WindBotInfo
                {
                    Name = "InMemBot",
                    Deck = "AI_Yubel",
                    Chat = false,
                    Version = 0x1362
                },
                serverHost.CreateLocalTransport());

            botSession.Started += _ => sessionStarted = true;
            botSession.Stopped += (_, _) => sessionStopped = true;

            AssertTrue(windBotService.TryGetSession(botSession.InstanceId, out WindBot.WindBotSession found));
            AssertTrue(ReferenceEquals(botSession, found));
            AssertEqual(2, serverHost.ClientCount);

            // 等待本地客户端收到 Bot 进入房间及准备状态变更（玩家 1 进入 + Ready）
            DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
            bool sawBotReady = false;
            while (DateTime.UtcNow < deadline && !sawBotReady)
            {
                observerClient.Update();
                sawBotReady = observerPackets.Any(p =>
                    p.Length >= 2 &&
                    p[0] == (byte)StocMessage.HsPlayerChange &&
                    p[1] == ((1 << 4) | (byte)PlayerChange.Ready));
                if (!sawBotReady)
                    await Task.Delay(10);
            }

            AssertTrue(sawBotReady);
            AssertTrue(sessionStarted || botSession.IsConnected);

            // 通过 C# 会话句柄直接发送聊天，验证本地客户端收到 StocMessage.Chat
            botSession.Chat("hello in-memory");
            bool sawChat = false;
            deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
            while (DateTime.UtcNow < deadline && !sawChat)
            {
                observerClient.Update();
                sawChat = observerPackets.Any(p => p.Length > 3 && p[0] == (byte)StocMessage.Chat);
                if (!sawChat)
                    await Task.Delay(10);
            }
            AssertTrue(sawChat);

            // 停止所有 Bot 会话并确认清理干净
            await windBotService.StopAllAsync();
            AssertTrue(sessionStopped);
            AssertFalse(botSession.IsRunning);
            AssertTrue(botSession.LastError is null);
            AssertEqual(0, windBotService.GetActiveSessions().Count);

            deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
            while (DateTime.UtcNow < deadline && serverHost.ClientCount > 1)
                await Task.Delay(10);
            AssertEqual(1, serverHost.ClientCount);

            observerClient.Close();
        }
        finally
        {
            Environment.CurrentDirectory = previousDirectory;
            Directory.Delete(temporaryDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task CoreServerMultiRoomRoutesConcurrentRoomsAndCleansUpAsync()
    {
        ServerOptions options = new()
        {
            EnableNetworkListener = false,
            EnableMultiRoom = true,
            EnableChatCommands = true
        };

        CoreServer server = new(options: options);
        server.StartEmbedded();

        List<string> createdRooms = new();
        List<string> removedRooms = new();
        server.OnRoomCreated += g => createdRooms.Add(g.RoomName);
        server.OnRoomRemoved += g => removedRooms.Add(g.RoomName);

        YGOClient p1 = server.ConnectLocalClient();
        YGOClient p2 = server.ConnectLocalClient();
        YGOClient p3 = server.ConnectLocalClient();

        List<string> p1Messages = new();
        p1.PacketReceivedRaw += pkt =>
        {
            PacketReader r = new(pkt.Span);
            if (r.Remaining > 0 && (StocMessage)r.ReadByte() == StocMessage.Chat)
            {
                r.ReadInt16();
                p1Messages.Add(r.ReadUnicodeAutoLength(256));
            }
        };

        SendPlayerJoin(p1, "Alice", "DIY,LP4000#Alpha");
        SendPlayerJoin(p2, "Bob", "Alpha");
        SendPlayerJoin(p3, "Charlie", "T#Beta");
        PumpServerAndClients(server, p1, p2, p3);

        AssertEqual(2, server.RoomCount);
        AssertTrue(createdRooms.Contains("Alpha"));
        AssertTrue(createdRooms.Contains("Beta"));
        AssertTrue(server.TryGetRoom("Alpha", out Game? alpha));
        AssertTrue(server.TryGetRoom("Beta", out Game? beta));
        AssertEqual(4000, alpha!.StartLp);
        AssertEqual(3, alpha.Region);
        AssertEqual(2, alpha.CreateSnapshot().DuelistCount);
        AssertEqual(2, beta!.Mode);
        AssertEqual(16000, beta.StartLp);
        AssertEqual(1, beta.CreateSnapshot().DuelistCount);

        SendChat(p1, "/rooms");
        PumpServerAndClients(server, p1, p2, p3);
        AssertTrue(p1Messages.Any(m => m.Contains("Alpha") && m.Contains("Beta")));

        // 房主 Charlie 离开 Beta，只关闭 Beta，不关闭整个服务器也不影响 Alpha
        SendSimpleCtos(p3, CtosMessage.LeaveGame);
        PumpServerAndClients(server, p1, p2, p3);

        AssertTrue(server.IsRunning);
        AssertEqual(1, server.RoomCount);
        AssertTrue(removedRooms.Contains("Beta"));
        AssertTrue(server.TryGetRoom("Alpha", out _));
        AssertFalse(server.TryGetRoom("Beta", out _));

        server.Stop();
        AssertEqual(0, server.RoomCount);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task ChatCommandAddonSupportsLiveRuleEditsAndPermissionsAsync()
    {
        BanlistManager.Init([]);
        Banlist b1 = new("TestLF1");
        b1.Add(1001, 1);
        BanlistManager.AddBanlist(b1);

        CoreServer server = new(options: new ServerOptions
        {
            EnableNetworkListener = false,
            EnableChatCommands = true
        });
        server.StartEmbedded();

        YGOClient hostClient = server.ConnectLocalClient();
        YGOClient guestClient = server.ConnectLocalClient();

        List<string> hostChats = new();
        List<string> guestChats = new();
        int hostJoinGamePackets = 0;

        hostClient.PacketReceivedRaw += pkt =>
        {
            PacketReader r = new(pkt.Span);
            if (r.Remaining == 0) return;
            StocMessage msg = (StocMessage)r.ReadByte();
            if (msg == StocMessage.Chat)
            {
                r.ReadInt16();
                hostChats.Add(r.ReadUnicodeAutoLength(256));
            }
            else if (msg == StocMessage.JoinGame)
            {
                hostJoinGamePackets++;
            }
        };
        guestClient.PacketReceivedRaw += pkt =>
        {
            PacketReader r = new(pkt.Span);
            if (r.Remaining == 0) return;
            if ((StocMessage)r.ReadByte() == StocMessage.Chat)
            {
                r.ReadInt16();
                guestChats.Add(r.ReadUnicodeAutoLength(256));
            }
        };

        SendPlayerJoin(hostClient, "Host", "");
        SendPlayerJoin(guestClient, "Guest", "");
        PumpServerAndClients(server, hostClient, guestClient);
        int initialJoinCount = hostJoinGamePackets;

        // 非房主尝试修改规则应被拒绝
        SendChat(guestClient, "/lp 4000");
        PumpServerAndClients(server, hostClient, guestClient);
        AssertEqual(Game.DEFAULT_LIFEPOINTS, server.Game!.StartLp);
        AssertTrue(guestChats.Any(m => m.Contains("仅房主")));

        // 房主实时修改各项规则与 DIY 脚本，并同步 StocMessage.JoinGame 到客户端
        SendChat(hostClient, "/lp 12000");
        SendChat(hostClient, "/mr 4");
        SendChat(hostClient, "/region diy");
        SendChat(hostClient, "/nocheck on");
        SendChat(hostClient, "/noshuffle on");
        SendChat(hostClient, "/hand 6");
        SendChat(hostClient, "/draw 2");
        SendChat(hostClient, "/timer 180");
        SendChat(hostClient, "/banlist none");
        SendChat(hostClient, "/script add ./script/custom_boss.lua");
        SendChat(hostClient, "/roll 20");
        SendChat(hostClient, "/coin");
        SendChat(hostClient, "/help lp");
        PumpServerAndClients(server, hostClient, guestClient);

        AssertEqual(12000, server.Game.StartLp);
        AssertEqual(4, server.Game.MasterRule);
        AssertEqual(3, server.Game.Region);
        AssertTrue(server.Game.NoCheckDeck);
        AssertTrue(server.Game.NoShuffleDeck);
        AssertEqual(6, server.Game.StartHand);
        AssertEqual(2, server.Game.DrawCount);
        AssertEqual(180, server.Game.Timer);
        AssertTrue(server.Game.Banlist is null);
        AssertTrue(server.Game.ExtraScripts.Contains("./script/custom_boss.lua"));
        AssertTrue(hostJoinGamePackets > initialJoinCount);
        AssertTrue(guestChats.Any(m => m.Contains("[Roll]") && m.Contains("1~20")));
        AssertTrue(guestChats.Any(m => m.Contains("[Coin]")));
        AssertTrue(hostChats.Any(m => m.Contains("[Help]") && m.Contains("/lp")));

        // 房主一键 /preset 套用规则 + 切回禁限表 + 踢人
        SendChat(hostClient, "/preset M,OT,LP8000,MR5");
        SendChat(hostClient, "/banlist TestLF1");
        SendChat(hostClient, "/kick Guest");
        PumpServerAndClients(server, hostClient, guestClient);

        AssertEqual(1, server.Game.Mode);
        AssertEqual(2, server.Game.Region);
        AssertEqual(8000, server.Game.StartLp);
        AssertEqual(5, server.Game.MasterRule);
        AssertTrue(server.Game.Banlist is not null);
        AssertEqual("TestLF1", server.Game.Banlist!.Name);
        AssertEqual(1, server.Game.CreateSnapshot().DuelistCount);

        server.Stop();
        await Task.CompletedTask;
    }

    [Fact]
    public async Task ServerRandomDeckMatchSidingSuddenDeathAndMaintenanceModeWorkAsync()
    {
        List<Card> cards = new();
        for (int i = 1; i <= 20; i++)
            cards.Add(TestCard(1000 + i, (int)CardType.Monster | (int)CardType.Normal, level: 4, race: 1, attribute: 1, attack: 1900, defense: 1000));
        ICardRepository repo = TestRepository(cards.ToArray());

        InMemoryScriptProvider stubScripts = new();
        stubScripts.RegisterText("constant.lua", "-- stub");
        stubScripts.RegisterText("utility.lua", "-- stub");
        stubScripts.RegisterText("procedure.lua", "-- stub");

        using NativeOcgRuntime runtime = new();
        runtime.Initialize(new OcgRuntimeOptions(".", "script", "cards.cdb", new RepositoryCardDataProvider(repo), stubScripts));

        CoreServer server = new(runtime.DuelFactory, repo, new ServerOptions
        {
            EnableNetworkListener = false,
            EnableMultiRoom = true,
            EnableChatCommands = true,
            Game = new GameOptions
            {
                Banlist = -1,
                DeckRules = new DeckRules(MainDeckMinSize: 10, MainDeckMaxSize: 40)
            }
        });
        server.StartEmbedded();

        // 1. 控制面预创建 BO3 + 镜像混沌随机 + 额外回合猝死（ED）房间
        ParsedRoomPassword parsed = server.PasswordParser.Parse("M,RDM,ED#RandomMatch01");
        AssertEqual((int)RandomDeckMode.MirrorRandom, (int)parsed.Overrides.RandomDeck!.Value);
        AssertTrue(parsed.Overrides.SuddenDeath == true);

        Game room = server.CreateRoom("RandomMatch01", parsed.ApplyTo(server.Options.Game) with { ChaosMainDeckSize = 15 });
        AssertEqual((int)RandomDeckMode.MirrorRandom, (int)room.RandomDeckMode);
        AssertTrue(room.IsSuddenDeath);

        YGOClient p0 = server.ConnectLocalClient();
        YGOClient p1 = server.ConnectLocalClient();
        List<string> p0Chats = new();
        int suddenDeathWins = 0;

        p0.PacketReceivedRaw += pkt =>
        {
            if (pkt.Length == 0)
                return;
            PacketReader r = new(pkt.Span);
            StocMessage stoc = (StocMessage)r.ReadByte();
            if (stoc == StocMessage.Chat)
            {
                r.ReadInt16();
                p0Chats.Add(r.ReadUnicodeAutoLength(256));
            }
            else if (stoc == StocMessage.GameMsg && r.Remaining >= 3)
            {
                GameMessage gm = (GameMessage)r.ReadByte();
                if (gm == GameMessage.Win)
                {
                    r.ReadByte();
                    int reason = r.ReadByte();
                    if (reason == Game.WIN_REASON_SUDDEN_DEATH)
                        suddenDeathWins++;
                }
            }
        };

        SendPlayerJoin(p0, "PlayerA", "RandomMatch01");
        SendPlayerJoin(p1, "PlayerB", "RandomMatch01");
        PumpServerAndClients(server, p0, p1);

        // 2. 双方不上传任何本地卡组直接点准备并开局（服务端随机卡组自动放行并注入对称镜像构筑）
        SendSimpleCtos(p0, CtosMessage.HsReady);
        SendSimpleCtos(p1, CtosMessage.HsReady);
        PumpServerAndClients(server, p0, p1);
        AssertTrue(room.IsReady[0] && room.IsReady[1]);

        SendSimpleCtos(p0, CtosMessage.HsStart);
        PumpServerAndClients(server, p0, p1);
        SendByteCtos(p0, CtosMessage.HandResult, 2);
        SendByteCtos(p1, CtosMessage.HandResult, 1);
        PumpServerAndClients(server, p0, p1);
        SendByteCtos(p0, CtosMessage.TpResult, 1);
        PumpServerAndClients(server, p0, p1);

        AssertEqual((int)GameState.Duel, (int)room.State);
        AssertEqual(15, room.Players[0].Deck.Main.Count);
        AssertTrue(room.Players[0].Deck.Check(room.Players[1].Deck));
        AssertTrue(p0Chats.Any(c => c.Contains("[RandomDeck] 本局镜像随机卡组")));

        // 3. Game 1 投降进入 Match 换副阶段（GameState.Side），客户端提交任意本地 1 张卡包不报 ErrorMsg(3)，无缝进入 Game 2
        SendSimpleCtos(p0, CtosMessage.Surrender);
        PumpServerAndClients(server, p0, p1);
        AssertEqual((int)GameState.Side, (int)room.State);

        SendSingleCardDeck(p0, 1001);
        SendSingleCardDeck(p1, 1001);
        PumpServerAndClients(server, p0, p1);
        AssertEqual((int)GameState.Starting, (int)room.State);

        SendByteCtos(p0, CtosMessage.TpResult, 1);
        PumpServerAndClients(server, p0, p1);
        AssertEqual((int)GameState.Duel, (int)room.State);

        // 4. 在对局中触发 /death 额外回合猝死规则，制造 LP 差并推进回合，验证自动按 LP 高低判胜 (reason = 0x11)
        SendChat(p0, "/death on 1");
        PumpServerAndClients(server, p0, p1);
        room.LifePoints[0] = 6000;
        room.LifePoints[1] = 8000;

        using (MemoryStream endTurn = new())
        using (BinaryWriter w = new(endTurn))
        {
            w.Write((byte)CtosMessage.Response);
            w.Write(7); // End Turn -> 进入下一回合触发 SuddenDeath 结算
            p0.Send(endTurn.ToArray());
        }
        PumpServerAndClients(server, p0, p1);

        AssertEqual(1, suddenDeathWins);
        AssertEqual((int)GameState.End, (int)room.State);
        AssertEqual(1, room.Winner);

        // 5. 开启停服维护开关（stop），新玩家入房收到维护黄字提示并被安全拦截
        server.SetMaintenanceMode(true, "例行维护");
        YGOClient lateClient = server.ConnectLocalClient();
        List<string> lateChats = new();
        lateClient.PacketReceivedRaw += pkt =>
        {
            PacketReader r = new(pkt.Span);
            if (r.Remaining > 0 && (StocMessage)r.ReadByte() == StocMessage.Chat)
            {
                r.ReadInt16();
                lateChats.Add(r.ReadUnicodeAutoLength(256));
            }
        };
        SendPlayerJoin(lateClient, "LateUser", "NewRoomAfterStop");
        PumpServerAndClients(server, lateClient);
        AssertTrue(lateChats.Any(m => m.Contains("维护模式") && m.Contains("例行维护")));
        AssertFalse(server.TryGetRoom("NewRoomAfterStop", out _));

        server.Stop();
        await Task.CompletedTask;
    }
}
