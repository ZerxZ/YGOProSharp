using System.Buffers.Binary;
using Xunit;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Protocol.FogOfWar;
using YGOProSharp.Protocol.Prompts;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.Protocol.Tests;

public sealed class PromptDecoderAndQueryMaskingTests
{
    [Fact]
    public void DuelPromptDecoder_DecodesCorePromptsAndEncodesResponses()
    {
        // 1. SelectIdleCmd (Classic): player=0, 1 summonable (#91001001), 0 others, 1 activatable (#91002001, desc=1456032016), canBp=1, canEp=1, shuffle=0
        using var idleStream = new MemoryStream();
        idleStream.WriteByte(0); // player
        idleStream.WriteByte(1); // summon count = 1
        WriteU32(idleStream, 91001001u);
        idleStream.Write([0, SeatVisibilityContext.LocationHand, 2]);
        idleStream.Write([0, 0, 0, 0]); // spsummon, repos, mset, sset counts = 0
        idleStream.WriteByte(1); // activate count = 1
        WriteU32(idleStream, 91002001u);
        idleStream.Write([0, SeatVisibilityContext.LocationMonsterZone, 0]);
        WriteU32(idleStream, (91002001u << 4) | 0u);
        idleStream.Write([1, 1, 0]); // bp, ep, shuffle

        var idle = Assert.IsType<IdleCmdPrompt>(DuelPromptDecoder.Decode(DuelMessageId.SelectIdleCmd, idleStream.ToArray(), DuelWireFormat.Classic));
        Assert.Equal(0, idle.WaitingTeamSide);
        Assert.Single(idle.Summonable);
        Assert.Equal(91001001u, idle.Summonable[0].Code);
        Assert.Single(idle.Activatable);
        Assert.True(idle.CanEnterBattlePhase);
        Assert.True(idle.CanEndTurn);
        Assert.Equal([7, 0, 0, 0], IdleCmdPrompt.BuildResponse(actionType: 7, index: 0));

        // 2. SelectYesNo (Modern 64-bit description)
        byte[] modernYesNo = new byte[9];
        modernYesNo[0] = 1;
        BinaryPrimitives.WriteUInt64LittleEndian(modernYesNo.AsSpan(1, 8), 0x1_0000_0099UL);
        var yesNo = Assert.IsType<YesNoPrompt>(DuelPromptDecoder.Decode(DuelMessageId.SelectYesNo, modernYesNo, DuelWireFormat.ModernTlv));
        Assert.Equal(1, yesNo.WaitingTeamSide);
        Assert.Equal(0x1_0000_0099UL, yesNo.Description);
        Assert.Equal([1, 0, 0, 0], YesNoPrompt.BuildResponse(true));

        // 3. RockPaperScissors bounds check
        var rps = Assert.IsType<RockPaperScissorsPrompt>(DuelPromptDecoder.Decode(DuelMessageId.RockPaperScissors, [0], DuelWireFormat.Classic));
        Assert.Equal(0, rps.WaitingTeamSide);
        Assert.Throws<ArgumentOutOfRangeException>(() => RockPaperScissorsPrompt.BuildResponse(0));
    }

    [Fact]
    public void QueryAndPromptSanitizers_WipeHiddenCardStatsDescriptionsAndPrivateHandConfirms()
    {
        var activeA0 = new SeatVisibilityContext(ViewerRole.Duelist, LogicalTeamSide: 0, IsActiveTeamHolder: true, IsTagDuel: true);
        var inactiveA1 = new SeatVisibilityContext(ViewerRole.Duelist, LogicalTeamSide: 0, IsActiveTeamHolder: false, IsTagDuel: true);
        var opponentB0 = new SeatVisibilityContext(ViewerRole.Duelist, LogicalTeamSide: 1, IsActiveTeamHolder: true, IsTagDuel: true);
        var spectator = new SeatVisibilityContext(ViewerRole.Spectator, LogicalTeamSide: 0, IsActiveTeamHolder: false, IsTagDuel: true);

        // 1. MSG_UPDATE_DATA on Team 0 MonsterZone: Slot 0 Face-Up (#91001001), Slot 1 Face-Down (#91001002), Slot 2 Empty (len=4)
        using var updateBody = new MemoryStream();
        updateBody.Write([0, SeatVisibilityContext.LocationMonsterZone]);
        WriteClassicQueryRecord(updateBody, code: 91001001u, position: 0x01); // FaceUpAttack
        WriteClassicQueryRecord(updateBody, code: 91001002u, position: 0x08); // FaceDownDefense
        WriteU32(updateBody, 4u); // Empty slot

        byte[] rawUpdate = updateBody.ToArray();

        // Team 0 inactive Tag partner CAN see own team's face-down field monster
        byte[] teamPartnerView = SeatViewProjector.ProjectMessageBody(DuelMessageId.UpdateData, rawUpdate, DuelWireFormat.Classic, inactiveA1)!;
        Assert.Equal(rawUpdate, teamPartnerView);

        // Opponent & Spectator MUST receive len=8, flags=0 for Slot 1 face-down monster, while keeping Slot 0 face-up & Slot 2 len=4
        foreach (SeatVisibilityContext outsider in new[] { opponentB0, spectator })
        {
            byte[] masked = SeatViewProjector.ProjectMessageBody(DuelMessageId.UpdateData, rawUpdate, DuelWireFormat.Classic, outsider)!;
            Assert.Equal(16, BinaryPrimitives.ReadInt32LittleEndian(masked.AsSpan(2, 4))); // Slot 0 preserved (16 bytes)
            Assert.Equal(91001001u, BinaryPrimitives.ReadUInt32LittleEndian(masked.AsSpan(10, 4)));
            Assert.Equal(8, BinaryPrimitives.ReadInt32LittleEndian(masked.AsSpan(18, 4)));  // Slot 1 shrunk to 8-byte empty mask
            Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(masked.AsSpan(22, 4))); // flags = 0
            Assert.Equal(4, BinaryPrimitives.ReadInt32LittleEndian(masked.AsSpan(26, 4)));  // Slot 2 empty preserved
        }

        // 2. MSG_SELECT_CHAIN (Classic 11-byte header + 14-byte entry) delivered to Player 0 containing an opponent dark deck trigger
        byte[] chainBody = new byte[11 + 14];
        chainBody[0] = 0; // player 0
        chainBody[1] = 1; // 1 option
        int itemOff = 11;
        chainBody[itemOff + 0] = 0; // flag
        chainBody[itemOff + 1] = 0; // forced
        BinaryPrimitives.WriteUInt32LittleEndian(chainBody.AsSpan(itemOff + 2, 4), 89631139u);
        chainBody[itemOff + 6] = 1; // controller = opponent Team 1
        chainBody[itemOff + 7] = SeatVisibilityContext.LocationDeck;
        chainBody[itemOff + 8] = 27; // physical deck index 27
        chainBody[itemOff + 9] = SeatVisibilityContext.PositionFaceDownMask;
        BinaryPrimitives.WriteUInt32LittleEndian(chainBody.AsSpan(itemOff + 10, 4), (89631139u << 4) | 1u);

        byte[] sanitizedChain = SeatViewProjector.ProjectMessageBody(DuelMessageId.SelectChain, chainBody, DuelWireFormat.Classic, activeA0)!;
        var decodedChain = Assert.IsType<ChainPrompt>(DuelPromptDecoder.Decode(DuelMessageId.SelectChain, sanitizedChain, DuelWireFormat.Classic));
        Assert.Equal(0u, decodedChain.Options[0].Code);
        Assert.Equal(0UL, decodedChain.Options[0].Description);
        Assert.Equal(0, decodedChain.Options[0].Sequence);

        // 3. MSG_CONFIRM_CARDS revealing a Hand card: active table duelists (activeA0, opponentB0) see it; spectator & inactiveA1 receive null!
        byte[] confirmHand = new byte[3 + 7];
        confirmHand[0] = 0;
        confirmHand[1] = 0;
        confirmHand[2] = 1;
        BinaryPrimitives.WriteUInt32LittleEndian(confirmHand.AsSpan(3, 4), 91001001u);
        confirmHand[7] = 1;
        confirmHand[8] = SeatVisibilityContext.LocationHand;
        confirmHand[9] = 0;

        Assert.NotNull(SeatViewProjector.ProjectMessageBody(DuelMessageId.ConfirmCards, confirmHand, DuelWireFormat.Classic, activeA0));
        Assert.NotNull(SeatViewProjector.ProjectMessageBody(DuelMessageId.ConfirmCards, confirmHand, DuelWireFormat.Classic, opponentB0));
        Assert.Null(SeatViewProjector.ProjectMessageBody(DuelMessageId.ConfirmCards, confirmHand, DuelWireFormat.Classic, inactiveA1));
        Assert.Null(SeatViewProjector.ProjectMessageBody(DuelMessageId.ConfirmCards, confirmHand, DuelWireFormat.Classic, spectator));

        // M4-F3: MSG_CONFIRM_CARDS 确认己方自己手牌（targetPlayer=0, controller=0）绝不广播给对手 opponentB0
        byte[] confirmOwnHand = (byte[])confirmHand.Clone();
        confirmOwnHand[7] = 0; // controller = Team 0
        Assert.NotNull(SeatViewProjector.ProjectMessageBody(DuelMessageId.ConfirmCards, confirmOwnHand, DuelWireFormat.Classic, activeA0));
        Assert.Null(SeatViewProjector.ProjectMessageBody(DuelMessageId.ConfirmCards, confirmOwnHand, DuelWireFormat.Classic, opponentB0));

        // 4. MSG_HINT routing: HintType 3 (private select message) only to target active holder; HintType 6 only to non-target viewers
        byte[] hintPrivate = [3, 0, 10, 0, 0, 0];
        Assert.NotNull(SeatViewProjector.ProjectMessageBody(DuelMessageId.Hint, hintPrivate, DuelWireFormat.Classic, activeA0));
        Assert.Null(SeatViewProjector.ProjectMessageBody(DuelMessageId.Hint, hintPrivate, DuelWireFormat.Classic, opponentB0));
        Assert.Null(SeatViewProjector.ProjectMessageBody(DuelMessageId.Hint, hintPrivate, DuelWireFormat.Classic, spectator));
    }

    private static void WriteClassicQueryRecord(MemoryStream ms, uint code, byte position)
    {
        WriteU32(ms, 16u);          // len = 4(len) + 4(flags) + 4(code) + 4(pos)
        WriteU32(ms, 0x01u | 0x02u); // QUERY_CODE | QUERY_POSITION
        WriteU32(ms, code);
        WriteU32(ms, (uint)position << 24);
    }

    private static void WriteU32(MemoryStream ms, uint value)
    {
        Span<byte> buf = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(buf, value);
        ms.Write(buf);
    }
}
