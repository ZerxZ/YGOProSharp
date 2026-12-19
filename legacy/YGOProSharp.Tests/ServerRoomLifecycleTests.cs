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
}
