using System.Buffers.Binary;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Engines.Managed.Rules;
using YGOProSharp.Engines.Managed.State;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.Engines.Managed.Wire;

/// <summary>
/// 托管微内核线协议投影器（Layer 4: Wire）。
/// 只读消费内部领域事件并编码为 Classic 裸消息流或 Modern TLV 定长帧，严禁反向修改 State。
/// </summary>
public static class DuelEventWireProjector
{
    public static byte[] ProjectBatch(IReadOnlyList<ManagedDuelDomainEvent> events, DuelWireFormat wireFormat)
    {
        if (events.Count == 0)
        {
            return [];
        }

        using var ms = new MemoryStream(events.Count * 24);
        for (int i = 0; i < events.Count; i++)
        {
            byte[] frame = ProjectEvent(events[i], wireFormat);
            ms.Write(frame);
        }

        return ms.ToArray();
    }

    public static byte[] ProjectEvent(ManagedDuelDomainEvent domainEvent, DuelWireFormat wireFormat)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        (DuelMessageId id, byte[] payload) = DuelPromptWireProjector.TryEncodePrompt(domainEvent, wireFormat)
            ?? EncodeNonPromptEvent(domainEvent, wireFormat == DuelWireFormat.ModernTlv);

        if (wireFormat == DuelWireFormat.Classic)
        {
            byte[] classic = new byte[1 + payload.Length];
            classic[0] = (byte)id;
            payload.CopyTo(classic.AsSpan(1));
            return classic;
        }

        // Modern (EDO / KCG) TLV: uint32 payloadLength (含 1 字节 msgId) + byte msgId + body
        byte[] modern = new byte[4 + 1 + payload.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(modern.AsSpan(0, 4), (uint)(1 + payload.Length));
        modern[4] = (byte)id;
        payload.CopyTo(modern.AsSpan(5));
        return modern;
    }

    private static (DuelMessageId Id, byte[] Body) EncodeNonPromptEvent(ManagedDuelDomainEvent domainEvent, bool modern) => domainEvent switch
    {
        TurnStartedDomainEvent turn => (DuelMessageId.NewTurn, [turn.TurnPlayer]),
        PhaseChangedDomainEvent phase => (DuelMessageId.NewPhase, EncodeU16(phase.Phase)),
        CardsDrawnDomainEvent draw => (DuelMessageId.Draw, EncodeDraw(draw, modern)),
        DeckShuffledDomainEvent shuffle => (DuelMessageId.ShuffleDeck, [shuffle.TeamSide]),
        CardMovedDomainEvent move => (DuelMessageId.Move, EncodeMove(move, modern)),
        CardSummoningDomainEvent sum => (DuelMessageId.Summoning, EncodeCardAtLocation(sum.Code, sum.Location, modern)),
        CardSummonedDomainEvent => (DuelMessageId.Summoned, []),
        CardSpSummoningDomainEvent sps => (DuelMessageId.SpSummoning, EncodeCardAtLocation(sps.Code, sps.Location, modern)),
        CardSpSummonedDomainEvent => (DuelMessageId.SpSummoned, []),
        CardSetDomainEvent set => (DuelMessageId.Set, EncodeCardAtLocation(set.Code, set.Location, modern)),
        PositionChangedDomainEvent pos => (DuelMessageId.PosChange, EncodePosChange(pos)),
        EffectChainingDomainEvent ch => (DuelMessageId.Chaining, EncodeChaining(ch, modern)),
        EffectChainedDomainEvent chd => (DuelMessageId.Chained, [(byte)chd.ChainNumber]),
        ChainSolvingDomainEvent slv => (DuelMessageId.ChainSolving, [(byte)slv.ChainNumber]),
        ChainSolvedDomainEvent sld => (DuelMessageId.ChainSolved, [(byte)sld.ChainNumber]),
        ChainEndedDomainEvent => (DuelMessageId.ChainEnd, []),
        ChainNegatedDomainEvent neg => (DuelMessageId.ChainNegated, [(byte)neg.ChainNumber]),
        AttackDeclaredDomainEvent atk => (DuelMessageId.Attack, EncodeAttack(atk, modern)),
        BattleOccurredDomainEvent bat => (DuelMessageId.Battle, EncodeBattle(bat, modern)),
        DamageStepStartedDomainEvent => (DuelMessageId.DamageStepStart, []),
        DamageStepEndedDomainEvent => (DuelMessageId.DamageStepEnd, []),
        DamageInflictedDomainEvent dmg => (DuelMessageId.Damage, EncodePlayerAmount(dmg.TeamSide, dmg.Amount)),
        LifeRecoveredDomainEvent rec => (DuelMessageId.Recover, EncodePlayerAmount(rec.TeamSide, rec.Amount)),
        LifeCostPaidDomainEvent pay => (DuelMessageId.PayLpCost, EncodePlayerAmount(pay.TeamSide, pay.Amount)),
        LifePointsChangedDomainEvent lp => (DuelMessageId.LpUpdate, EncodePlayerAmount(lp.TeamSide, lp.CurrentLp)),
        DuelWonDomainEvent win => (DuelMessageId.Win, [win.Winner, win.Reason]),
        RetryRequestedDomainEvent => (DuelMessageId.Retry, []),
        _ => throw new NotSupportedException($"Unsupported domain event '{domainEvent.GetType().Name}'."),
    };

    private static byte[] EncodeDraw(CardsDrawnDomainEvent draw, bool modern)
    {
        using var ms = new MemoryStream(5 + draw.Cards.Count * 8);
        ms.WriteByte(draw.TeamSide);
        if (modern) WriteU32(ms, (uint)draw.Cards.Count);
        else ms.WriteByte((byte)draw.Cards.Count);

        foreach (var (code, pos) in draw.Cards)
        {
            WriteU32(ms, code);
            if (modern)
            {
                WriteU32(ms, pos);
            }
        }

        return ms.ToArray();
    }

    private static byte[] EncodeMove(CardMovedDomainEvent move, bool modern)
    {
        using var ms = new MemoryStream(modern ? 28 : 16);
        WriteU32(ms, move.Code);
        WriteLocInfo(ms, move.Previous, modern);
        WriteLocInfo(ms, move.Current, modern);
        WriteU32(ms, move.Reason);
        return ms.ToArray();
    }

    private static byte[] EncodeCardAtLocation(uint code, ManagedCardLocation loc, bool modern)
    {
        using var ms = new MemoryStream(modern ? 14 : 8);
        WriteU32(ms, code);
        WriteLocInfo(ms, loc, modern);
        return ms.ToArray();
    }

    private static byte[] EncodePosChange(PositionChangedDomainEvent pos)
    {
        byte[] buf = new byte[9];
        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(0, 4), pos.Code);
        buf[4] = pos.Controller;
        buf[5] = pos.Location;
        buf[6] = (byte)pos.Sequence;
        buf[7] = pos.PreviousPosition;
        buf[8] = pos.CurrentPosition;
        return buf;
    }

    private static byte[] EncodeChaining(EffectChainingDomainEvent ch, bool modern)
    {
        using var ms = new MemoryStream(modern ? 32 : 16);
        WriteU32(ms, ch.Code);
        WriteLocInfo(ms, ch.HandlerLocation, modern);
        ms.WriteByte(ch.TriggeringController);
        ms.WriteByte(ch.TriggeringLocation);
        if (modern)
        {
            WriteU32(ms, (uint)ch.TriggeringSequence);
            WriteU64(ms, ch.Description);
            WriteU32(ms, (uint)ch.ChainNumber);
        }
        else
        {
            ms.WriteByte((byte)ch.TriggeringSequence);
            WriteU32(ms, (uint)ch.Description);
            ms.WriteByte((byte)ch.ChainNumber);
        }

        return ms.ToArray();
    }

    private static byte[] EncodeAttack(AttackDeclaredDomainEvent atk, bool modern)
    {
        using var ms = new MemoryStream(modern ? 20 : 8);
        WriteLocInfo(ms, atk.Attacker, modern);
        WriteLocInfo(ms, atk.Target ?? default, modern);
        return ms.ToArray();
    }

    private static byte[] EncodeBattle(BattleOccurredDomainEvent bat, bool modern)
    {
        using var ms = new MemoryStream(modern ? 38 : 26);
        WriteLocInfo(ms, bat.Attacker, modern);
        WriteU32(ms, (uint)Math.Max(0, bat.AttackerAttack));
        WriteU32(ms, (uint)Math.Max(0, bat.AttackerDefense));
        ms.WriteByte(bat.AttackerDestroyed ? (byte)1 : (byte)0);
        WriteLocInfo(ms, bat.Target ?? default, modern);
        WriteU32(ms, (uint)Math.Max(0, bat.TargetAttack));
        WriteU32(ms, (uint)Math.Max(0, bat.TargetDefense));
        ms.WriteByte(bat.TargetDestroyed ? (byte)1 : (byte)0);
        return ms.ToArray();
    }

    private static byte[] EncodePlayerAmount(byte player, int amount)
    {
        byte[] bytes = new byte[5];
        bytes[0] = player;
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(1, 4), Math.Max(0, amount));
        return bytes;
    }

    private static byte[] EncodeU16(ushort value)
    {
        byte[] bytes = new byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, value);
        return bytes;
    }

    private static void WriteLocInfo(MemoryStream ms, ManagedCardLocation loc, bool modern)
    {
        ms.WriteByte(loc.Controller);
        ms.WriteByte(loc.Location);
        if (modern)
        {
            WriteU32(ms, (uint)loc.Sequence);
            WriteU32(ms, loc.Position);
        }
        else
        {
            ms.WriteByte((byte)loc.Sequence);
            ms.WriteByte(loc.Position);
        }
    }

    private static void WriteU32(MemoryStream ms, uint value)
    {
        Span<byte> buf = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(buf, value);
        ms.Write(buf);
    }

    private static void WriteU64(MemoryStream ms, ulong value)
    {
        Span<byte> buf = stackalloc byte[8];
        BinaryPrimitives.WriteUInt64LittleEndian(buf, value);
        ms.Write(buf);
    }
}
