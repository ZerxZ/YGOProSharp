namespace YGOProSharp.Tests;

public sealed class ReplayDuelOptionsTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AddonOptionsMatchTheEngineAndLeaveDecksAndResponsesIntact(bool tag)
    {
        ServerTestFakeDuelFactory factory = new();
        int? original = null;
        CoreServer server = new(factory, TestRepository(TestCard(1001)), new ServerOptions
        {
            EnableNetworkListener = false,
            Game = new GameOptions
            {
                Mode = tag ? 2 : 0, Banlist = -1, StartHand = 1, DeckRules = new DeckRules(MainDeckMinSize: 1)
            },
            AddonFactories =
            [
                game => new ServerTestRecordingAddon(game, () => { }, () => { }, context =>
                {
                    original = context.DuelOptions;
                    context.DuelOptions ^= 0x08;
                })
            ]
        });
        server.StartEmbedded();
        try
        {
            Game game = server.Game!;
            var clients = Enumerable.Range(0, tag ? 4 : 2).Select(_ => server.ConnectLocalClient()).ToArray();
            for (int i = 0; i < clients.Length; i++)
                SendPlayerJoin(clients[i], $"Player{i}", "");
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
            SendByteCtos(clients[tag ? 2 : 1], CtosMessage.HandResult, 1);
            PumpServerAndClients(server, clients);
            SendByteCtos(clients[0], CtosMessage.TpResult, 1);
            PumpServerAndClients(server, clients);
            Assert.Equal(GameState.Duel, game.State);
            Assert.NotNull(original);
            int engineOptions = Assert.IsType<int>(factory.LastSession!.StartOptions);
            Assert.Equal(original.Value ^ 0x08, engineOptions);

            game.SetResponse(0x12345678);
            game.EndDuel(force: true);
            byte[] yrp = game.Replay.GetContent();
            int size = BinaryPrimitives.ReadInt32LittleEndian(yrp.AsSpan(16));
            SevenZip.Compression.LZMA.Decoder decoder = new();
            decoder.SetDecoderProperties(yrp[24..29]);
            using MemoryStream payload = new(yrp, 32, yrp.Length - 32);
            using MemoryStream raw = new();
            decoder.Code(payload, raw, payload.Length, size, null);
            Assert.Equal(size, raw.Length);
            using BinaryReader reader = new(raw);
            raw.Position = clients.Length * 40 + 3 * sizeof(int);
            Assert.Equal(engineOptions, reader.ReadInt32());
            foreach (var _ in clients)
            {
                Assert.Equal(1, reader.ReadInt32());
                Assert.Equal(1001, reader.ReadInt32());
                Assert.Equal(0, reader.ReadInt32());
            }
            Assert.Equal(sizeof(int), reader.ReadByte());
            Assert.Equal(0x12345678, reader.ReadInt32());
            Assert.Equal(raw.Length, raw.Position);
        }
        finally
        {
            server.Stop();
        }
    }
}
