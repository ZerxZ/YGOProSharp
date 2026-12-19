using System.Buffers.Binary;
using Xunit;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Protocol.FogOfWar;
using YGOProSharp.Protocol.Prompts;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.Protocol.Tests;

public sealed class FogOfWarAndWireTests
{
    [Fact]
    public void ClassicAndModernReaders_SplitMultiMessageBatchesAndRejectTruncatedFrames()
    {
        // Classic: NewTurn(0) + NewPhase(Main1=4) + SelectYesNo(player=1, desc=99)
        byte[] classicBatch =
        [
            (byte)DuelMessageId.NewTurn, 0,
            (byte)DuelMessageId.NewPhase, 4, 0,
            (byte)DuelMessageId.SelectYesNo, 1, 99, 0, 0, 0,
        ];

        IReadOnlyList<DecodedDuelMessage> classicMsgs = ClassicMessageReader.ParseAll(classicBatch);
        Assert.Equal(3, classicMsgs.Count);
        Assert.Equal(DuelMessageId.NewTurn, classicMsgs[0].Id);
        Assert.Equal(DuelMessageId.NewPhase, classicMsgs[1].Id);
        Assert.Equal(DuelMessageId.SelectYesNo, classicMsgs[2].Id);
        Assert.True(DuelMessageClassifier.IsPlayerPrompt(classicMsgs[2].Id));

        Assert.Throws<InvalidDataException>(() => ClassicMessageReader.ParseAll(classicBatch.AsMemory(0, classicBatch.Length - 2)));

        // Modern TLV: frame1 = NewTurn(1 byte body), frame2 = Win(2 bytes body)
        byte[] modernBatch = new byte[4 + 2 + 4 + 3];
        BinaryPrimitives.WriteUInt32LittleEndian(modernBatch.AsSpan(0, 4), 2u);
        modernBatch[4] = (byte)DuelMessageId.NewTurn;
        modernBatch[5] = 0;
        BinaryPrimitives.WriteUInt32LittleEndian(modernBatch.AsSpan(6, 4), 3u);
        modernBatch[10] = (byte)DuelMessageId.Win;
        modernBatch[11] = 1;
        modernBatch[12] = 2;

        IReadOnlyList<DecodedDuelMessage> modernMsgs = ModernTlvFrameReader.ParseAll(modernBatch);
        Assert.Equal(2, modernMsgs.Count);
        Assert.Equal(DuelMessageId.Win, modernMsgs[1].Id);
        Assert.Throws<InvalidDataException>(() => ModernTlvFrameReader.ParseAll(modernBatch.AsMemory(0, 8)));
    }

    [Fact]
    public void SeatViewProjector_MasksOpponentSpectatorInactiveTagTeammateAndCrossDeckShuffle()
    {
        var activeA0 = new SeatVisibilityContext(ViewerRole.Duelist, LogicalTeamSide: 0, IsActiveTeamHolder: true, IsTagDuel: true);
        var inactiveA1 = new SeatVisibilityContext(ViewerRole.Duelist, LogicalTeamSide: 0, IsActiveTeamHolder: false, IsTagDuel: true);
        var opponentB0 = new SeatVisibilityContext(ViewerRole.Duelist, LogicalTeamSide: 1, IsActiveTeamHolder: true, IsTagDuel: true);
        var spectator = new SeatVisibilityContext(ViewerRole.Spectator, LogicalTeamSide: 0, IsActiveTeamHolder: false, IsTagDuel: true);

        // 1. MSG_DRAW: Team 0 draws 2 cards (1 hidden 89631139, 1 publicly revealed 46986414 | 0x80000000)
        byte[] drawBody = new byte[2 + 8];
        drawBody[0] = 0;
        drawBody[1] = 2;
        BinaryPrimitives.WriteUInt32LittleEndian(drawBody.AsSpan(2, 4), 89631139u);
        BinaryPrimitives.WriteUInt32LittleEndian(drawBody.AsSpan(6, 4), 46986414u | 0x80000000u);

        byte[] forActiveA0 = SeatViewProjector.ProjectMessageBody(DuelMessageId.Draw, drawBody, DuelWireFormat.Classic, activeA0)!;
        Assert.Equal(89631139u, BinaryPrimitives.ReadUInt32LittleEndian(forActiveA0.AsSpan(2, 4)));

        foreach (SeatVisibilityContext maskedViewer in new[] { inactiveA1, opponentB0, spectator })
        {
            byte[] projected = SeatViewProjector.ProjectMessageBody(DuelMessageId.Draw, drawBody, DuelWireFormat.Classic, maskedViewer)!;
            Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(projected.AsSpan(2, 4)));
            Assert.Equal(46986414u | 0x80000000u, BinaryPrimitives.ReadUInt32LittleEndian(projected.AsSpan(6, 4)));
        }

        // 2. MSG_MOVE: Team 1 hidden hand card shuffled into Team 0 Deck -> EVEN Team 0 active holder cannot see card code!
        byte[] crossDeckMove = new byte[16];
        BinaryPrimitives.WriteUInt32LittleEndian(crossDeckMove.AsSpan(0, 4), 5318639u);
        crossDeckMove[4] = 1; // prevController = Team 1
        crossDeckMove[5] = SeatVisibilityContext.LocationHand;
        crossDeckMove[8] = 0; // currController = Team 0
        crossDeckMove[9] = SeatVisibilityContext.LocationDeck;
        crossDeckMove[11] = SeatVisibilityContext.PositionFaceDownMask;

        byte[] moveForDeckOwner = SeatViewProjector.ProjectMessageBody(DuelMessageId.Move, crossDeckMove, DuelWireFormat.Classic, activeA0)!;
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(moveForDeckOwner.AsSpan(0, 4)));

        // 3. MSG_SELECT_SUM (player at body[1] = 0): only activeA0 receives it; inactiveA1, opponentB0, spectator receive null
        byte[] selectSum = [0, 0, 8, 0, 0, 0, 1, 2, 0, 0];
        Assert.NotNull(SeatViewProjector.ProjectMessageBody(DuelMessageId.SelectSum, selectSum, DuelWireFormat.Classic, activeA0));
        Assert.Null(SeatViewProjector.ProjectMessageBody(DuelMessageId.SelectSum, selectSum, DuelWireFormat.Classic, inactiveA1));
        Assert.Null(SeatViewProjector.ProjectMessageBody(DuelMessageId.SelectSum, selectSum, DuelWireFormat.Classic, opponentB0));
        Assert.Null(SeatViewProjector.ProjectMessageBody(DuelMessageId.SelectSum, selectSum, DuelWireFormat.Classic, spectator));
    }

    [Fact]
    public void EphemeralCardSelectionPrompt_NormalizesDeckOrderAndHidesPhysicalIndices()
    {
        // 3 deck cards in physical deck sequences [28, 4, 17] with codes [9003, 9001, 9002]
        byte[] body = new byte[5 + 3 * 8];
        body[0] = 0; // player
        body[1] = 0; // not cancelable
        body[2] = 1; // min
        body[3] = 1; // max
        body[4] = 3; // count

        WriteCandidate(body.AsSpan(5, 8), code: 9003u, con: 0, loc: SeatVisibilityContext.LocationDeck, seq: 28, pos: 2);
        WriteCandidate(body.AsSpan(13, 8), code: 9001u, con: 0, loc: SeatVisibilityContext.LocationDeck, seq: 4, pos: 2);
        WriteCandidate(body.AsSpan(21, 8), code: 9002u, con: 0, loc: SeatVisibilityContext.LocationDeck, seq: 17, pos: 2);

        EphemeralCardSelectionPrompt prompt = EphemeralCardSelectionPrompt.DecodeSelectCard(body, DuelWireFormat.Classic);
        Assert.Equal([9001u, 9002u, 9003u], prompt.Candidates.Select(c => c.Code).ToArray());
        Assert.All(prompt.Candidates, c => Assert.Equal(0, c.MaskedSequence));

        // Choosing normalized option 0 (code 9001) maps back to original engine index 1
        byte[] response = prompt.BuildClassicResponse([0]);
        Assert.Equal([1, 1], response);
    }

    private static void WriteCandidate(Span<byte> dest, uint code, byte con, byte loc, byte seq, byte pos)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(dest[..4], code);
        dest[4] = con;
        dest[5] = loc;
        dest[6] = seq;
        dest[7] = pos;
    }
}
