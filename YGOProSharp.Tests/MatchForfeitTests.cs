namespace YGOProSharp.Tests;

public sealed class MatchForfeitTests
{
    public static TheoryData<bool, int, GameState, bool> Cases
    {
        get
        {
            TheoryData<bool, int, GameState, bool> cases = new();
            foreach (bool swapped in new[] { false, true })
            foreach (int loser in new[] { 0, 1 })
            foreach (GameState phase in new[] { GameState.Duel, GameState.Side, GameState.Starting })
            foreach (bool timeout in new[] { false, true })
                cases.Add(swapped, loser, phase, timeout);
            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ForfeitScoresLobbyTeamAndBroadcastsCurrentSide(bool swapped, int loser, GameState phase, bool timeout)
    {
        CoreServer server = new(new ServerTestFakeDuelFactory(), TestRepository(TestCard(1001)), new ServerOptions
        {
            EnableNetworkListener = false,
            EnableMultiRoom = true,
            Game = new GameOptions
            {
                Mode = 1, GameTimer = 10, Banlist = -1, StartHand = 1,
                DeckRules = new DeckRules(MainDeckMinSize: 1)
            }
        });
        server.StartEmbedded();
        try
        {
            Game room = server.CreateRoom("Forfeit");
            YGOClient[] clients = [server.ConnectLocalClient(), server.ConnectLocalClient()];
            SendPlayerJoin(clients[0], "PlayerA", "Forfeit");
            SendPlayerJoin(clients[1], "PlayerB", "Forfeit");
            PumpServerAndClients(server, clients);
            foreach (YGOClient client in clients)
            {
                SendSingleCardDeck(client, 1001);
                SendSimpleCtos(client, CtosMessage.HsReady);
            }
            PumpServerAndClients(server, clients);
            SendSimpleCtos(clients[0], CtosMessage.HsStart);
            PumpServerAndClients(server, clients);
            SendByteCtos(clients[0], CtosMessage.HandResult, 2);
            SendByteCtos(clients[1], CtosMessage.HandResult, 1);
            PumpServerAndClients(server, clients);
            SendByteCtos(clients[0], CtosMessage.TpResult, swapped ? (byte)0 : (byte)1);
            PumpServerAndClients(server, clients);
            Assert.Equal(GameState.Duel, room.State);
            Assert.Equal(swapped, room.IsDuelSwapped);

            int winner = 1 - loser;
            if (phase != GameState.Duel)
            {
                // 上局败方选先手。其余场景让本次弃权者先赢一局，检验强制判胜覆盖平分。
                int firstLoser = phase == GameState.Starting && timeout ? loser : winner;
                SendSimpleCtos(clients[firstLoser], CtosMessage.Surrender);
                PumpServerAndClients(server, clients);
                Assert.Equal(GameState.Side, room.State);
                Assert.Equal(1 - firstLoser, room.MatchResults[0]);
                SendSingleCardDeck(clients[winner], 1001);
                if (phase == GameState.Starting)
                    SendSingleCardDeck(clients[loser], 1001);
                PumpServerAndClients(server, clients);
            }
            Assert.Equal(phase, room.State);

            List<byte[]> wins = [];
            clients[winner].PacketReceivedRaw += packet =>
            {
                if (packet.Span is [(byte)StocMessage.GameMsg, (byte)GameMessage.Win, ..])
                    wins.Add(packet.ToArray());
            };
            List<(int Winner, int Reason)> results = [];
            room.OnDuelEnd += (_, _) => results.Add((room.MatchResults[room.DuelCount - 1], room.MatchReasons[room.DuelCount - 1]));

            if (timeout)
            {
                if (phase == GameState.Duel)
                    room.WaitForResponse(swapped ? winner : loser);
                room.TimeTick(phase switch
                {
                    GameState.Duel => DateTime.UtcNow.AddSeconds(room.Timer + 1),
                    GameState.Side => room.SideTimer.AddSeconds(120),
                    _ => room.TpTimer.AddSeconds(30)
                });
            }
            else
                clients[loser].Close();
            PumpServerAndClients(server, clients[winner]);

            int reason = timeout ? 3 : 4;
            int winSide = phase == GameState.Duel && swapped ? loser : winner;
            Assert.Equal(new byte[] { (byte)StocMessage.GameMsg, (byte)GameMessage.Win, (byte)winSide, (byte)reason }, Assert.Single(wins));
            Assert.Equal((winner, reason), Assert.Single(results));
            Assert.Equal(phase == GameState.Duel ? 1 : 2, room.DuelCount);
            // 局内首次超时只输一局，掉线或局间超时直接判负整场。
            bool continues = timeout && phase == GameState.Duel;
            Assert.Equal(continues ? GameState.Side : GameState.End, room.State);
            Assert.Equal(continues ? -1 : winner, room.Winner);
        }
        finally
        {
            server.Stop();
        }
    }
}
