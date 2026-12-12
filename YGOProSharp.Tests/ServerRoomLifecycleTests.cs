namespace YGOProSharp.Tests;

public sealed class ServerRoomLifecycleTests
{
    [Fact]
    public void DelayedDisconnectAfterKickCannotRemoveReplacementOrResetReady()
    {
        CoreServer server = new(null, TestRepository(TestCard(1)), new ServerOptions
        {
            EnableMultiRoom = true,
            Game = new GameOptions { Banlist = -1, DeckRules = new DeckRules(MainDeckMinSize: 1) }
        });
        server.StartEmbedded();
        try
        {
            var room = server.CreateRoom("seat");
            int leaves = 0;
            room.OnPlayerLeave += (_, _) => leaves++;
            var old = server.ConnectLocalClient();
            var host = server.ConnectLocalClient();
            SendPlayerJoin(host, "First", "seat");
            server.Tick();
            SendPlayerJoin(old, "Old", "seat");
            server.Tick();
            var oldPlayer = room.Players[1];
            var next = server.ConnectLocalClient();
            SendByteCtos(host, CtosMessage.HsKick, 1);
            SendPlayerJoin(next, "Replacement", "seat");
            SendSingleCardDeck(next, 1);
            SendSimpleCtos(next, CtosMessage.HsReady);
            server.Tick();
            Assert.Equal("Replacement", room.Players[1].Name);
            Assert.True(room.IsReady[1]);
            oldPlayer.Parse([(byte)CtosMessage.HsNotReady]);
            server.Tick();
            room.RemovePlayer(oldPlayer);
            Assert.Equal("Replacement", room.Players[1]?.Name);
            Assert.True(room.IsReady[1]);
            Assert.Equal(1, leaves);
            SendPlayerJoin(server.ConnectLocalClient(), "Observer", "seat");
            server.Tick();
            var observer = Assert.Single(room.Observers);
            room.RemovePlayer(observer);
            server.Tick();
            Assert.Empty(room.Observers);
            Assert.Equal(2, leaves);
        }
        finally { server.Stop(); }
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void RecreatingRoomKeepsNewInstanceAndRetiresOldExactlyOnce(bool createViaApi, bool stopImmediately)
    {
        List<Game> disposed = [], removed = [];
        using OperationalStore store = new();
        using OperationalServerCoordinator coordinator = new(store);
        CoreServer server = new(options: new ServerOptions
        {
            EnableMultiRoom = true, MaxRooms = 1,
            AddonFactories = [coordinator.CreateRoomAddonFactory(),
                game => new ServerTestRecordingAddon(game, () => { }, () => disposed.Add(game), _ => { })]
        });
        server.OnRoomRemoved += removed.Add;
        server.StartEmbedded();
        var old = server.CreateRoom("reuse");
        var oldState = coordinator.GetOrCreateRoomState("reuse");
        oldState.AddChat("old", 0, "old chat");
        int stopped = 0;
        old.OnNetworkEnd += (_, _) => stopped++;
        var previousClient = server.ConnectLocalClient();
        SendPlayerJoin(previousClient, "old", "reuse");
        server.Tick();
        old.End();
        var nextClient = server.ConnectLocalClient();
        Game? fresh = createViaApi ? server.CreateRoom("REUSE") : null;
        SendPlayerJoin(nextClient, "fresh", "REUSE");
        if (!stopImmediately)
        {
            server.Tick();
            Assert.True(server.TryGetRoom("reuse", out var current));
            Assert.NotSame(old, current);
            if (fresh is not null) Assert.Same(fresh, current);
            Assert.Equal("fresh", current!.Players[0].Name);
            server.CloseGameRoom(old);
            server.Tick();
            previousClient.Update();
            nextClient.Update();
            Assert.False(previousClient.IsConnected);
            Assert.True(nextClient.IsConnected);
            var freshState = coordinator.TryGetRoomState("reuse");
            Assert.NotNull(freshState);
            Assert.NotSame(oldState, freshState);
            Assert.Empty(freshState.GetChats());
            Assert.Equal(1, server.RoomCount);
            Assert.Same(old, Assert.Single(removed));
            Assert.Same(old, Assert.Single(disposed));
        }
        server.Stop();
        Assert.Null(coordinator.TryGetRoomState("reuse"));
        Assert.Equal(1, stopped);
        Assert.Equal(2, disposed.Distinct().Count());
        Assert.Equal(2, disposed.Count);
        Assert.Equal(2, removed.Distinct().Count());
        Assert.Equal(2, removed.Count);
    }

    [Theory]
    [InlineData("T#tag", 2)]
    [InlineData("M,LP3000#match", 1)]
    public void FirstJoinAppliesOnlyRequestedRules(string password, int mode)
    {
        var tags = new Dictionary<string, string> { ["lang"] = "zh" };
        CoreServer server = new(options: new ServerOptions
        {
            Game = new GameOptions
            {
                RandomDeck = RandomDeckMode.MirrorRandom, ChaosMainDeckSize = 15, SuddenDeath = true,
                ExtraScripts = ["first.lua"], CustomTags = tags, DeckRules = new DeckRules(MainDeckMinSize: 15)
            }
        });
        server.StartEmbedded();
        try
        {
            var room = server.Game!;
            var custom = new Banlist("custom");
            room.SetBanlist(custom);
            room.AddExtraScript("second.lua");
            room.Timer = 123;
            room.ChaosMainDeckSize = 16;
            SendPlayerJoin(server.ConnectLocalClient(), "First", password);
            server.Tick();
            Assert.Equal(mode, room.Mode);
            Assert.Equal(mode == 2 ? 16000 : 3000, room.StartLp);
            Assert.Equal(123, room.Timer);
            Assert.Equal(RandomDeckMode.MirrorRandom, room.RandomDeckMode);
            Assert.Equal(16, room.ChaosMainDeckSize);
            Assert.True(room.IsSuddenDeath);
            Assert.Same(custom, room.Banlist);
            Assert.Equal("zh", room.CustomTags["lang"]);
            Assert.Equal(["first.lua", "second.lua"], room.ExtraScripts);
        }
        finally { server.Stop(); }
    }
}
