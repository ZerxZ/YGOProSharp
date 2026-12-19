using System.Buffers.Binary;
using Xunit;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Protocol.FogOfWar;
using YGOProSharp.Protocol.Prompts;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.Protocol.Tests;

public sealed class AuditFogOfWarAndPromptRegressionTests
{
    private static readonly SeatVisibilityContext Team0Holder =
        new(ViewerRole.Duelist, LogicalTeamSide: 0, IsActiveTeamHolder: true, IsTagDuel: false);

    private static readonly SeatVisibilityContext Team1Holder =
        new(ViewerRole.Duelist, LogicalTeamSide: 1, IsActiveTeamHolder: true, IsTagDuel: false);

    private static readonly SeatVisibilityContext Spectator =
        new(ViewerRole.Spectator, LogicalTeamSide: 0, IsActiveTeamHolder: false, IsTagDuel: false);

    [Fact]
    public void F1_AllowListBlocksUnknownAndInternalMessages_AndMasksDeckTopSwapCardHintRandomSelectedAndReloadField()
    {
        // 1. Unknown message ID and internal MSG_CARD_SELECTED must be dropped (strict allow-list)
        Assert.Null(SeatViewProjector.ProjectMessageBody((DuelMessageId)250, [1, 2, 3, 4], DuelWireFormat.Classic, Team0Holder));
        Assert.Null(SeatViewProjector.ProjectMessageBody(DuelMessageId.CardSelected, [0, 1, 1, SeatVisibilityContext.LocationDeck, 12, 0], DuelWireFormat.Classic, Team0Holder));

        // 2. MSG_DECK_TOP: face-down deck top must mask code -> 0; face-up reversed deck top preserves code
        byte[] classicHiddenDeckTop = new byte[6];
        classicHiddenDeckTop[0] = 1;
        classicHiddenDeckTop[1] = 0;
        BinaryPrimitives.WriteUInt32LittleEndian(classicHiddenDeckTop.AsSpan(2, 4), 89631139u);
        byte[] projectedClassicTop = SeatViewProjector.ProjectMessageBody(DuelMessageId.DeckTop, classicHiddenDeckTop, DuelWireFormat.Classic, Team0Holder)!;
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(projectedClassicTop.AsSpan(2, 4)));

        byte[] modernHiddenDeckTop = new byte[13];
        modernHiddenDeckTop[0] = 1;
        BinaryPrimitives.WriteUInt32LittleEndian(modernHiddenDeckTop.AsSpan(5, 4), 89631139u);
        BinaryPrimitives.WriteUInt32LittleEndian(modernHiddenDeckTop.AsSpan(9, 4), 0x08u); // POS_FACEDOWN_DEFENSE
        byte[] projectedModernTop = SeatViewProjector.ProjectMessageBody(DuelMessageId.DeckTop, modernHiddenDeckTop, DuelWireFormat.ModernTlv, Team0Holder)!;
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(projectedModernTop.AsSpan(5, 4)));

        byte[] modernPublicDeckTop = (byte[])modernHiddenDeckTop.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(modernPublicDeckTop.AsSpan(9, 4), 0x04u); // POS_FACEUP_DEFENSE
        byte[] projectedPublicTop = SeatViewProjector.ProjectMessageBody(DuelMessageId.DeckTop, modernPublicDeckTop, DuelWireFormat.ModernTlv, Team0Holder)!;
        Assert.Equal(89631139u, BinaryPrimitives.ReadUInt32LittleEndian(projectedPublicTop.AsSpan(5, 4)));

        // 3. MSG_SWAP (Modern 28B): Card 1 face-up Team 0 (#91001001), Card 2 face-down Team 1 (#91001002)
        byte[] modernSwap = new byte[28];
        BinaryPrimitives.WriteUInt32LittleEndian(modernSwap.AsSpan(0, 4), 91001001u);
        modernSwap[4] = 0;
        modernSwap[5] = SeatVisibilityContext.LocationMonsterZone;
        BinaryPrimitives.WriteUInt32LittleEndian(modernSwap.AsSpan(10, 4), 0x01u); // FaceUpAttack
        BinaryPrimitives.WriteUInt32LittleEndian(modernSwap.AsSpan(14, 4), 91001002u);
        modernSwap[18] = 1;
        modernSwap[19] = SeatVisibilityContext.LocationMonsterZone;
        BinaryPrimitives.WriteUInt32LittleEndian(modernSwap.AsSpan(24, 4), 0x08u); // FaceDownDefense

        byte[] swapForTeam0 = SeatViewProjector.ProjectMessageBody(DuelMessageId.Swap, modernSwap, DuelWireFormat.ModernTlv, Team0Holder)!;
        Assert.Equal(91001001u, BinaryPrimitives.ReadUInt32LittleEndian(swapForTeam0.AsSpan(0, 4)));
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(swapForTeam0.AsSpan(14, 4)));

        // 4. MSG_RANDOM_SELECTED (Classic): opponent deck card sequence must be scrubbed to 0
        byte[] randomSelected = [1, 1, 1, SeatVisibilityContext.LocationDeck, 29, SeatVisibilityContext.PositionFaceDownMask];
        byte[] randomForTeam0 = SeatViewProjector.ProjectMessageBody(DuelMessageId.RandomSelected, randomSelected, DuelWireFormat.Classic, Team0Holder)!;
        Assert.Equal(0, randomForTeam0[4]);

        // 5. MSG_CARD_HINT (Modern 19B): hint on opponent face-down card must be suppressed
        byte[] hiddenCardHint = new byte[19];
        hiddenCardHint[0] = 1;
        hiddenCardHint[1] = SeatVisibilityContext.LocationSpellZone;
        BinaryPrimitives.WriteUInt32LittleEndian(hiddenCardHint.AsSpan(6, 4), 0x0Au);
        hiddenCardHint[10] = 6; // CHINT_CARD
        BinaryPrimitives.WriteUInt64LittleEndian(hiddenCardHint.AsSpan(11, 8), 89631139UL);
        Assert.Null(SeatViewProjector.ProjectMessageBody(DuelMessageId.CardHint, hiddenCardHint, DuelWireFormat.ModernTlv, Team0Holder));

        // 6. MSG_RELOAD_FIELD (Modern): trailing chain entry on opponent hidden deck card masks code, deck seq, and description
        using var reload = new MemoryStream();
        WriteU32(reload, 0u); // duel_options
        for (int p = 0; p < 2; p++)
        {
            WriteU32(reload, 8000u);
            for (int m = 0; m < 7; m++) reload.WriteByte(0);
            for (int sz = 0; sz < 8; sz++) reload.WriteByte(0);
            for (int pile = 0; pile < 6; pile++) WriteU32(reload, 0u);
        }

        WriteU32(reload, 1u); // 1 chain link
        int chainStart = (int)reload.Position;
        WriteU32(reload, 89631139u);
        reload.Write([1, SeatVisibilityContext.LocationDeck]);
        WriteU32(reload, 22u); // handler physical deck seq
        WriteU32(reload, SeatVisibilityContext.PositionFaceDownMask);
        reload.Write([1, SeatVisibilityContext.LocationDeck]);
        WriteU32(reload, 22u); // triggering physical deck seq
        Span<byte> desc8 = stackalloc byte[8];
        BinaryPrimitives.WriteUInt64LittleEndian(desc8, (89631139UL << 4) | 1UL);
        reload.Write(desc8);

        byte[] maskedReload = SeatViewProjector.ProjectMessageBody(DuelMessageId.ReloadField, reload.ToArray(), DuelWireFormat.ModernTlv, Team0Holder)!;
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(maskedReload.AsSpan(chainStart, 4)));
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(maskedReload.AsSpan(chainStart + 6, 4)));
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(maskedReload.AsSpan(chainStart + 16, 4)));
        Assert.Equal(0UL, BinaryPrimitives.ReadUInt64LittleEndian(maskedReload.AsSpan(chainStart + 20, 8)));
    }

    [Fact]
    public void F2_SelectSum_RoutesPlayerAtOffset0InModernAndOffset1InClassic()
    {
        // Modern MSG_SELECT_SUM: player(1)=1, select_mode(1)=0, target_sum(4)=8, min(4)=1, max(4)=2, mustCount(4)=0, optCount(4)=0
        byte[] modernSelectSum = new byte[22];
        modernSelectSum[0] = 1; // Team 1 is responder!
        modernSelectSum[1] = 0; // mode = 0 (exact sum)
        BinaryPrimitives.WriteUInt32LittleEndian(modernSelectSum.AsSpan(2, 4), 8u);
        BinaryPrimitives.WriteUInt32LittleEndian(modernSelectSum.AsSpan(6, 4), 1u);
        BinaryPrimitives.WriteUInt32LittleEndian(modernSelectSum.AsSpan(10, 4), 2u);

        Assert.Null(SeatViewProjector.ProjectMessageBody(DuelMessageId.SelectSum, modernSelectSum, DuelWireFormat.ModernTlv, Team0Holder));
        Assert.NotNull(SeatViewProjector.ProjectMessageBody(DuelMessageId.SelectSum, modernSelectSum, DuelWireFormat.ModernTlv, Team1Holder));
        Assert.Null(SeatViewProjector.ProjectMessageBody(DuelMessageId.SelectSum, modernSelectSum, DuelWireFormat.ModernTlv, Spectator));
    }

    [Fact]
    public void F3_And_F6_ModernTlvQuerySanitizer_RespectsThreeByteUpdateCardHeaderAndActualIsPublicValue()
    {
        // Modern MSG_UPDATE_CARD has a 3-byte header (con=0, loc=LocationHand, seq=0) + TLV chunks
        byte[] privateHandCard = BuildModernUpdateCard(
            controller: 0,
            location: SeatVisibilityContext.LocationHand,
            sequence: 0,
            code: 89631139u,
            position: SeatVisibilityContext.PositionFaceDownMask,
            isPublic: 0);

        byte[] sanitizedPrivateForOpponent = SeatViewProjector.ProjectMessageBody(
            DuelMessageId.UpdateCard,
            privateHandCard,
            DuelWireFormat.ModernTlv,
            Team1Holder)!;
        Assert.False(ContainsUint32LittleEndian(sanitizedPrivateForOpponent.AsSpan(3), 89631139u));

        // Same hand card when QUERY_IS_PUBLIC == 1 (e.g. Eye of Truth / revealed in hand) MUST remain visible to opponent
        byte[] revealedHandCard = BuildModernUpdateCard(
            controller: 0,
            location: SeatVisibilityContext.LocationHand,
            sequence: 0,
            code: 89631139u,
            position: SeatVisibilityContext.PositionFaceDownMask,
            isPublic: 1);

        byte[] sanitizedPublicForOpponent = SeatViewProjector.ProjectMessageBody(
            DuelMessageId.UpdateCard,
            revealedHandCard,
            DuelWireFormat.ModernTlv,
            Team1Holder)!;
        Assert.True(ContainsUint32LittleEndian(sanitizedPublicForOpponent.AsSpan(3), 89631139u));

        // Modern MSG_UPDATE_DATA QueryStream: [con=0, loc=MonsterZone][uint32 innerSize][Slot0 FaceUp #91001001][Slot1 FaceDown #91001002][Slot2 Empty uint16(0)]
        using var innerSlots = new MemoryStream();
        WriteModernTlvU32(innerSlots, 0x01u, 91001001u);
        WriteModernTlvU32(innerSlots, 0x02u, 0x01u); // FaceUpAttack
        WriteModernTlvU8(innerSlots, 0x100000u, 1);
        WriteModernTlvEnd(innerSlots);

        WriteModernTlvU32(innerSlots, 0x01u, 91001002u);
        WriteModernTlvU32(innerSlots, 0x02u, 0x08u); // FaceDownDefense
        WriteModernTlvU8(innerSlots, 0x100000u, 0);
        WriteModernTlvEnd(innerSlots);

        innerSlots.Write([0, 0]); // Empty slot (uint16 = 0)
        byte[] rawSlots = innerSlots.ToArray();

        using var updateData = new MemoryStream();
        updateData.Write([0, SeatVisibilityContext.LocationMonsterZone]);
        WriteU32(updateData, (uint)rawSlots.Length);
        updateData.Write(rawSlots);

        byte[] sanitizedStream = SeatViewProjector.ProjectMessageBody(
            DuelMessageId.UpdateData,
            updateData.ToArray(),
            DuelWireFormat.ModernTlv,
            Team1Holder)!;

        uint rewrittenSize = BinaryPrimitives.ReadUInt32LittleEndian(sanitizedStream.AsSpan(2, 4));
        Assert.Equal((uint)(sanitizedStream.Length - 6), rewrittenSize);
        Assert.True(ContainsUint32LittleEndian(sanitizedStream.AsSpan(6), 91001001u));
        Assert.False(ContainsUint32LittleEndian(sanitizedStream.AsSpan(6), 91001002u));
    }

    [Fact]
    public void F7_EphemeralCardSelectionPrompt_AcceptsExact14ByteModernHeader()
    {
        byte[] modernEmptySelectCard = new byte[14];
        modernEmptySelectCard[0] = 0; // player 0
        modernEmptySelectCard[1] = 1; // cancelable
        BinaryPrimitives.WriteUInt32LittleEndian(modernEmptySelectCard.AsSpan(2, 4), 1u);
        BinaryPrimitives.WriteUInt32LittleEndian(modernEmptySelectCard.AsSpan(6, 4), 1u);
        BinaryPrimitives.WriteUInt32LittleEndian(modernEmptySelectCard.AsSpan(10, 4), 0u);

        EphemeralCardSelectionPrompt prompt = EphemeralCardSelectionPrompt.DecodeSelectCard(modernEmptySelectCard, DuelWireFormat.ModernTlv);
        Assert.Equal(0, prompt.Player);
        Assert.True(prompt.Cancelable);
        Assert.Empty(prompt.Candidates);
        Assert.Equal([0xFF, 0xFF, 0xFF, 0xFF], prompt.BuildCancelResponse());

        // F5: Modern SelectCard with 2 deck cards (#91009999 at engineIdx 0, #91001111 at engineIdx 1) normalizes order and encodes Modern response [type=0, count=1, engineIdx=0]
        byte[] modernTwoCards = new byte[14 + 28];
        modernTwoCards[0] = 0;
        modernTwoCards[1] = 0;
        BinaryPrimitives.WriteUInt32LittleEndian(modernTwoCards.AsSpan(2, 4), 1u);
        BinaryPrimitives.WriteUInt32LittleEndian(modernTwoCards.AsSpan(6, 4), 1u);
        BinaryPrimitives.WriteUInt32LittleEndian(modernTwoCards.AsSpan(10, 4), 2u);

        BinaryPrimitives.WriteUInt32LittleEndian(modernTwoCards.AsSpan(14, 4), 91009999u);
        modernTwoCards[18] = 0;
        modernTwoCards[19] = SeatVisibilityContext.LocationDeck;
        BinaryPrimitives.WriteInt32LittleEndian(modernTwoCards.AsSpan(20, 4), 31);

        BinaryPrimitives.WriteUInt32LittleEndian(modernTwoCards.AsSpan(28, 4), 91001111u);
        modernTwoCards[32] = 0;
        modernTwoCards[33] = SeatVisibilityContext.LocationDeck;
        BinaryPrimitives.WriteInt32LittleEndian(modernTwoCards.AsSpan(34, 4), 4);

        EphemeralCardSelectionPrompt twoCardPrompt = EphemeralCardSelectionPrompt.DecodeSelectCard(modernTwoCards, DuelWireFormat.ModernTlv);
        Assert.Equal(91001111u, twoCardPrompt.Candidates[0].Code);
        Assert.Equal(91009999u, twoCardPrompt.Candidates[1].Code);
        Assert.Equal(0, twoCardPrompt.Candidates[1].MaskedSequence);

        byte[] modernResp = twoCardPrompt.BuildResponse(DuelWireFormat.ModernTlv, [1]);
        Assert.Equal(12, modernResp.Length);
        Assert.Equal(0, BinaryPrimitives.ReadInt32LittleEndian(modernResp.AsSpan(0, 4)));
        Assert.Equal(1u, BinaryPrimitives.ReadUInt32LittleEndian(modernResp.AsSpan(4, 4)));
        Assert.Equal(0, BinaryPrimitives.ReadInt32LittleEndian(modernResp.AsSpan(8, 4))); // Ephemeral [1] (#91009999) maps back to original engine index 0!
    }

    [Fact]
    public void F8_SelectBattleCmd_PreservesOpponentFaceUpOnFieldSharedEffectWhileMaskingHiddenDeckEffect()
    {
        // Classic MSG_SELECT_BATTLECMD: player=0, actCount=2 (item0: opponent face-up SpellZone shared effect, item1: opponent hidden Deck effect), atkCount=0, m2=1, ep=1
        using var ms = new MemoryStream();
        ms.WriteByte(0); // player 0
        ms.WriteByte(2); // 2 activatable effects

        // Item 0: Opponent face-up Field Spell (Chicken Game-like BOTH_SIDE effect)
        WriteU32(ms, 67616300u);
        ms.Write([1, SeatVisibilityContext.LocationSpellZone, 5]);
        WriteU32(ms, (67616300u << 4) | 0u);

        // Item 1: Opponent hidden Deck effect
        WriteU32(ms, 89631139u);
        ms.Write([1, SeatVisibilityContext.LocationDeck, 19]);
        WriteU32(ms, (89631139u << 4) | 1u);

        ms.Write([0, 1, 1]); // 0 attackable, canM2=1, canEp=1

        byte[] projected = SeatViewProjector.ProjectMessageBody(DuelMessageId.SelectBattleCmd, ms.ToArray(), DuelWireFormat.Classic, Team0Holder)!;
        var decoded = Assert.IsType<BattleCmdPrompt>(DuelPromptDecoder.Decode(DuelMessageId.SelectBattleCmd, projected, DuelWireFormat.Classic));

        Assert.Equal(67616300u, decoded.Activatable[0].Code);
        Assert.NotEqual(0UL, decoded.Activatable[0].Description);

        Assert.Equal(0u, decoded.Activatable[1].Code);
        Assert.Equal(0, decoded.Activatable[1].Sequence);
        Assert.Equal(0UL, decoded.Activatable[1].Description);
    }

    private static byte[] BuildModernUpdateCard(byte controller, byte location, byte sequence, uint code, uint position, byte isPublic)
    {
        using var ms = new MemoryStream();
        ms.Write([controller, location, sequence]);
        WriteModernTlvU32(ms, 0x01u, code);       // QUERY_CODE
        WriteModernTlvU32(ms, 0x02u, position);   // QUERY_POSITION
        WriteModernTlvU8(ms, 0x100000u, isPublic); // QUERY_IS_PUBLIC
        WriteModernTlvEnd(ms);                    // QUERY_END
        return ms.ToArray();
    }

    private static void WriteModernTlvU32(MemoryStream ms, uint flag, uint value)
    {
        Span<byte> chunk = stackalloc byte[10];
        BinaryPrimitives.WriteUInt16LittleEndian(chunk[..2], 8);
        BinaryPrimitives.WriteUInt32LittleEndian(chunk.Slice(2, 4), flag);
        BinaryPrimitives.WriteUInt32LittleEndian(chunk.Slice(6, 4), value);
        ms.Write(chunk);
    }

    private static void WriteModernTlvU8(MemoryStream ms, uint flag, byte value)
    {
        Span<byte> chunk = stackalloc byte[7];
        BinaryPrimitives.WriteUInt16LittleEndian(chunk[..2], 5);
        BinaryPrimitives.WriteUInt32LittleEndian(chunk.Slice(2, 4), flag);
        chunk[6] = value;
        ms.Write(chunk);
    }

    private static void WriteModernTlvEnd(MemoryStream ms)
    {
        Span<byte> chunk = stackalloc byte[6];
        BinaryPrimitives.WriteUInt16LittleEndian(chunk[..2], 4);
        BinaryPrimitives.WriteUInt32LittleEndian(chunk.Slice(2, 4), 0x80000000u);
        ms.Write(chunk);
    }

    private static void WriteU32(MemoryStream ms, uint value)
    {
        Span<byte> buf = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(buf, value);
        ms.Write(buf);
    }

    private static bool ContainsUint32LittleEndian(ReadOnlySpan<byte> data, uint needle)
    {
        Span<byte> target = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(target, needle);
        return data.IndexOf(target) >= 0;
    }
}
