using Xunit;
using YGOProSharp.Contracts.Cards;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Data.Decks;
using YGOProSharp.Data.Sqlite;
using YGOProSharp.Engines.Managed.Scripting;
using YGOProSharp.Engines.Managed.State;
using YGOProSharp.Engines.Native.Interop;
using YGOProSharp.Protocol.FogOfWar;
using YGOProSharp.Protocol.Framing;
using YGOProSharp.RoomServer.Duel;
using YGOProSharp.RoomServer.Topology;

namespace YGOProSharp.Architecture.Tests;

public sealed class M0CoreContractSmokeTests
{
    [Fact]
    public void CardDefinition_SupportsNegativeLevels64BitRaceAndMultiArchetypeSetCodes()
    {
        ulong packedSetCodes = 0x0000_103B_0097_00DDUL;
        var card = new CardDefinition
        {
            Code = 12345678,
            Level = -8,
            Race = 1UL << 42,
            SetCodes = SqliteCardCatalogLoader.UnpackSetCodes(packedSetCodes),
            Name = "Dark Synchro Prototype",
        };

        Assert.Equal(-8, card.Level);
        Assert.Equal(1UL << 42, card.Race);
        Assert.Equal(3, card.SetCodes.Count);
        Assert.True(card.MatchesSetCode(0x00DD));
        Assert.True(card.MatchesSetCode(0x003B));
        Assert.True(card.MatchesSetCode(0x103B));
        Assert.False(card.MatchesSetCode(0x203B));
    }

    [Fact]
    public void PacketFramer_HandlesPartialAndStickyConcatenatedFrames()
    {
        byte[] frame1 = PacketFramer.Encode(0x10, [1, 2, 3]);
        byte[] frame2 = PacketFramer.Encode(0x22, [9, 8]);
        byte[] combined = [.. frame1, .. frame2];

        Assert.False(PacketFramer.TryReadFrame(frame1.AsSpan(0, 3), out _, out _, out int partialConsumed));
        Assert.Equal(0, partialConsumed);

        Assert.True(PacketFramer.TryReadFrame(combined, out byte id1, out ReadOnlySpan<byte> body1, out int c1));
        Assert.Equal(0x10, id1);
        Assert.Equal([1, 2, 3], body1.ToArray());

        Assert.True(PacketFramer.TryReadFrame(combined.AsSpan(c1), out byte id2, out ReadOnlySpan<byte> body2, out int c2));
        Assert.Equal(0x22, id2);
        Assert.Equal([9, 8], body2.ToArray());
        Assert.Equal(combined.Length, c1 + c2);
    }

    [Fact]
    public void FogOfWarAndTagTopology_EnforceOpponentAndInactiveTeammatePrivacy()
    {
        var tag = new SeatTopology(RoomMatchMode.Tag2v2);
        SeatVisibilityContext activeA0 = tag.CreateVisibilityForSeat(0);
        SeatVisibilityContext inactiveA1 = tag.CreateVisibilityForSeat(1);
        SeatVisibilityContext spectator = tag.CreateSpectatorVisibility();

        Assert.False(activeA0.CanSeeCardIdentity(0, SeatVisibilityContext.LocationDeck, 0));
        Assert.True(activeA0.CanSeeCardIdentity(0, SeatVisibilityContext.LocationHand, SeatVisibilityContext.PositionFaceDownMask));
        Assert.False(activeA0.CanSeeCardIdentity(1, SeatVisibilityContext.LocationMonsterZone, SeatVisibilityContext.PositionFaceDownMask));

        // 2v2 非执子队友不能透视当前执子队友未公开手牌或里侧额外卡组，但可见己方场上盖卡
        Assert.False(inactiveA1.CanSeeCardIdentity(0, SeatVisibilityContext.LocationHand, SeatVisibilityContext.PositionFaceDownMask));
        Assert.False(inactiveA1.CanSeeCardIdentity(0, SeatVisibilityContext.LocationExtra, SeatVisibilityContext.PositionFaceDownMask));
        Assert.True(inactiveA1.CanSeeCardIdentity(0, SeatVisibilityContext.LocationSpellZone, SeatVisibilityContext.PositionFaceDownMask));

        Assert.False(spectator.CanSeeCardIdentity(0, SeatVisibilityContext.LocationSpellZone, SeatVisibilityContext.PositionFaceDownMask));
        Assert.True(spectator.CanSeeCardIdentity(0, SeatVisibilityContext.LocationMonsterZone, 0x01));

        // 对齐 tag_duel.cpp：Turn 1 B 队由席位 3 持手牌待命，Turn 2 TagSwap(1) 轮换至席位 2，Turn 3 TagSwap(0) 轮换至席位 1（0 -> 2 -> 1 -> 3）
        Assert.Equal(0, tag.GetActiveSeatForTeam(0));
        Assert.Equal(3, tag.GetActiveSeatForTeam(1));
        Assert.Equal(2, tag.RotateTeamHolder(1));
        Assert.Equal(1, tag.RotateTeamHolder(0));
        Assert.Equal(3, tag.RotateTeamHolder(1));
    }

    [Fact]
    public void PromptTicketGate_RejectsStaleDuplicateAndCrossSeatReplies()
    {
        var gate = new PromptTicketGate(Guid.NewGuid());
        PromptTicket t1 = gate.Issue(seatIndex: 0, promptType: 15);
        PromptTicket forgedSeat = t1 with { SeatIndex = 1 };

        Assert.False(gate.TryConsume(forgedSeat));
        Assert.True(gate.TryConsume(t1));
        Assert.False(gate.TryConsume(t1));
    }

    [Fact]
    public void DeterministicRngBytecodeGuardSandboxAndYdkCodec_BehaveDeterministically()
    {
        Xoshiro256Seed seed = Xoshiro256Seed.FromSingleSeed(20261219UL);
        var rngA = new Xoshiro256StarStar(seed);
        var rngB = new Xoshiro256StarStar(seed);
        for (int i = 0; i < 16; i++)
        {
            Assert.Equal(rngA.NextUInt64(), rngB.NextUInt64());
        }

        Assert.True(LuaBytecodeGuard.ContainsBytecodeHeader([0x1B, (byte)'L', (byte)'u', (byte)'a', 0x54]));
        Assert.False(LuaBytecodeGuard.ContainsBytecodeHeader("local s,id=GetID() return s"u8));

        using var lua = ManagedLuaSandboxPolicy.CreateHardenedState();
        foreach (string forbidden in ManagedLuaSandboxPolicy.ForbiddenGlobals)
        {
            Assert.Null(lua[forbidden]);
        }

        var parsed = YdkCodec.Parse("#main\n89631139\n89631139\n#extra\n23995346\n!side\n5318639\n", "blue-eyes", "Blue-Eyes");
        var roundTrip = YdkCodec.Parse(YdkCodec.Format(parsed), parsed.Id, parsed.Name);
        Assert.Equal(parsed.Main, roundTrip.Main);
        Assert.Equal(parsed.Extra, roundTrip.Extra);
        Assert.Equal(parsed.Side, roundTrip.Side);
    }
}
