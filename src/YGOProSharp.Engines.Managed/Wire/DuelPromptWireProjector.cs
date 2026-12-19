using System.Buffers.Binary;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Engines.Managed.Rules;
using YGOProSharp.Engines.Managed.State;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.Engines.Managed.Wire;

/// <summary>
/// 托管微内核交互询问类事件投影器（Layer 4: Wire）。
/// 输出字节布局与 DuelPromptDecoder / EphemeralCardSelectionPrompt 完全对齐。
/// </summary>
internal static class DuelPromptWireProjector
{
    public static (DuelMessageId Id, byte[] Body)? TryEncodePrompt(ManagedDuelDomainEvent domainEvent, DuelWireFormat wireFormat)
    {
        bool modern = wireFormat == DuelWireFormat.ModernTlv;
        return domainEvent switch
        {
            SelectIdleCmdPromptEvent idle => (DuelMessageId.SelectIdleCmd, EncodeIdleCmd(idle, modern)),
            SelectBattleCmdPromptEvent battle => (DuelMessageId.SelectBattleCmd, EncodeBattleCmd(battle, modern)),
            SelectChainPromptEvent chain => (DuelMessageId.SelectChain, EncodeChain(chain, modern)),
            SelectPlacePromptEvent place => (DuelMessageId.SelectPlace, EncodePlace(place)),
            SelectPositionPromptEvent pos => (DuelMessageId.SelectPosition, EncodePosition(pos)),
            SelectCardPromptEvent card => (DuelMessageId.SelectCard, EncodeSelectCard(card, modern)),
            SelectTributePromptEvent trib => (DuelMessageId.SelectTribute, EncodeSelectTribute(trib, modern)),
            SelectYesNoPromptEvent yn => (DuelMessageId.SelectYesNo, EncodeYesNo(yn, modern)),
            SelectEffectYnPromptEvent eyn => (DuelMessageId.SelectEffectYn, EncodeEffectYn(eyn, modern)),
            SelectOptionPromptEvent opt => (DuelMessageId.SelectOption, EncodeOption(opt, modern)),
            _ => null,
        };
    }

    private static byte[] EncodeIdleCmd(SelectIdleCmdPromptEvent idle, bool modern)
    {
        using var ms = new MemoryStream(128);
        ms.WriteByte(idle.Player);
        WriteIdleCardGroup(ms, idle.Summonable, modern, byteSeqInModern: false);
        WriteIdleCardGroup(ms, idle.SpSummonable, modern, byteSeqInModern: false);
        WriteIdleCardGroup(ms, idle.Reposable, modern, byteSeqInModern: true);
        WriteIdleCardGroup(ms, idle.MonsterSetable, modern, byteSeqInModern: false);
        WriteIdleCardGroup(ms, idle.SpellSetable, modern, byteSeqInModern: false);
        WriteActivatableGroup(ms, idle.Activatable, modern);
        ms.WriteByte(idle.CanEnterBattlePhase ? (byte)1 : (byte)0);
        ms.WriteByte(idle.CanEndTurn ? (byte)1 : (byte)0);
        ms.WriteByte(idle.CanShuffleHand ? (byte)1 : (byte)0);
        return ms.ToArray();
    }

    private static byte[] EncodeBattleCmd(SelectBattleCmdPromptEvent battle, bool modern)
    {
        using var ms = new MemoryStream(96);
        ms.WriteByte(battle.Player);
        WriteActivatableGroup(ms, battle.Activatable, modern);
        WriteCount(ms, battle.Attackable.Count, modern);
        foreach (var (card, canDirect) in battle.Attackable)
        {
            WriteU32(ms, card.PrintedCode);
            ms.WriteByte(card.Controller);
            ms.WriteByte(card.Location);
            ms.WriteByte((byte)card.Sequence);
            ms.WriteByte(canDirect ? (byte)1 : (byte)0);
        }

        ms.WriteByte(battle.CanEnterMain2 ? (byte)1 : (byte)0);
        ms.WriteByte(battle.CanEndTurn ? (byte)1 : (byte)0);
        return ms.ToArray();
    }

    private static byte[] EncodeChain(SelectChainPromptEvent chain, bool modern)
    {
        using var ms = new MemoryStream(64);
        ms.WriteByte(chain.Player);
        if (!modern)
        {
            ms.WriteByte((byte)chain.Options.Count);
        }

        ms.WriteByte(0); // speCount
        if (modern)
        {
            ms.WriteByte(chain.Forced ? (byte)1 : (byte)0);
        }

        WriteU32(ms, 0u); // hint0
        WriteU32(ms, 0u); // hint1
        if (modern)
        {
            WriteU32(ms, (uint)chain.Options.Count);
        }

        foreach (ManagedEffectInstance eff in chain.Options)
        {
            ManagedCardInstance handler = eff.HandlerCard;
            if (!modern)
            {
                ms.WriteByte(0); // flag
                ms.WriteByte(eff.IsForced ? (byte)1 : (byte)0);
            }

            WriteU32(ms, handler.PrintedCode);
            ms.WriteByte(handler.Controller);
            ms.WriteByte(handler.Location);
            if (modern)
            {
                WriteU32(ms, (uint)handler.Sequence);
                WriteU32(ms, handler.Position);
                WriteU64(ms, eff.Description);
                ms.WriteByte(1); // client_mode = normal
            }
            else
            {
                ms.WriteByte((byte)handler.Sequence);
                ms.WriteByte(handler.Position);
                WriteU32(ms, (uint)eff.Description);
            }
        }

        return ms.ToArray();
    }

    private static byte[] EncodePlace(SelectPlacePromptEvent place)
    {
        byte[] buf = new byte[6];
        buf[0] = place.Player;
        buf[1] = place.Count;
        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(2, 4), place.UnavailableZoneMask);
        return buf;
    }

    private static byte[] EncodePosition(SelectPositionPromptEvent pos)
    {
        byte[] buf = new byte[6];
        buf[0] = pos.Player;
        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(1, 4), pos.Code);
        buf[5] = pos.AllowedPositionsMask;
        return buf;
    }

    private static byte[] EncodeSelectCard(SelectCardPromptEvent card, bool modern)
    {
        using var ms = new MemoryStream(64);
        ms.WriteByte(card.Player);
        ms.WriteByte(card.Cancelable ? (byte)1 : (byte)0);
        WriteCount(ms, card.MinCount, modern);
        WriteCount(ms, card.MaxCount, modern);
        WriteCount(ms, card.Candidates.Count, modern);

        foreach (ManagedCardInstance c in card.Candidates)
        {
            WriteU32(ms, c.PrintedCode);
            ms.WriteByte(c.Controller);
            ms.WriteByte(c.Location);
            if (modern)
            {
                WriteU32(ms, (uint)c.Sequence);
                WriteU32(ms, c.Position);
            }
            else
            {
                ms.WriteByte((byte)c.Sequence);
                ms.WriteByte(c.Position);
            }
        }

        return ms.ToArray();
    }

    private static byte[] EncodeSelectTribute(SelectTributePromptEvent trib, bool modern)
    {
        using var ms = new MemoryStream(64);
        ms.WriteByte(trib.Player);
        ms.WriteByte(trib.Cancelable ? (byte)1 : (byte)0);
        WriteCount(ms, trib.MinCount, modern);
        WriteCount(ms, trib.MaxCount, modern);
        WriteCount(ms, trib.Candidates.Count, modern);

        foreach (ManagedCardInstance c in trib.Candidates)
        {
            WriteU32(ms, c.PrintedCode);
            ms.WriteByte(c.Controller);
            ms.WriteByte(c.Location);
            if (modern) WriteU32(ms, (uint)c.Sequence);
            else ms.WriteByte((byte)c.Sequence);
            ms.WriteByte(1); // release_param = 1 tribute unit
        }

        return ms.ToArray();
    }

    private static byte[] EncodeYesNo(SelectYesNoPromptEvent yn, bool modern)
    {
        byte[] buf = new byte[modern ? 9 : 5];
        buf[0] = yn.Player;
        if (modern) BinaryPrimitives.WriteUInt64LittleEndian(buf.AsSpan(1, 8), yn.Description);
        else BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(1, 4), (uint)yn.Description);
        return buf;
    }

    private static byte[] EncodeEffectYn(SelectEffectYnPromptEvent eyn, bool modern)
    {
        ManagedCardInstance c = eyn.Effect.HandlerCard;
        using var ms = new MemoryStream(modern ? 23 : 13);
        ms.WriteByte(eyn.Player);
        WriteU32(ms, c.PrintedCode);
        ms.WriteByte(c.Controller);
        ms.WriteByte(c.Location);
        if (modern)
        {
            WriteU32(ms, (uint)c.Sequence);
            WriteU32(ms, c.Position);
            WriteU64(ms, eyn.Effect.Description);
        }
        else
        {
            ms.WriteByte((byte)c.Sequence);
            ms.WriteByte(c.Position);
            WriteU32(ms, (uint)eyn.Effect.Description);
        }

        return ms.ToArray();
    }

    private static byte[] EncodeOption(SelectOptionPromptEvent opt, bool modern)
    {
        using var ms = new MemoryStream(2 + opt.Options.Count * (modern ? 8 : 4));
        ms.WriteByte(opt.Player);
        ms.WriteByte((byte)opt.Options.Count);
        foreach (ulong desc in opt.Options)
        {
            if (modern) WriteU64(ms, desc);
            else WriteU32(ms, (uint)desc);
        }

        return ms.ToArray();
    }

    private static void WriteIdleCardGroup(MemoryStream ms, IReadOnlyList<ManagedCardInstance> cards, bool modern, bool byteSeqInModern)
    {
        WriteCount(ms, cards.Count, modern);
        foreach (ManagedCardInstance c in cards)
        {
            WriteU32(ms, c.PrintedCode);
            ms.WriteByte(c.Controller);
            ms.WriteByte(c.Location);
            if (modern && !byteSeqInModern) WriteU32(ms, (uint)c.Sequence);
            else ms.WriteByte((byte)c.Sequence);
        }
    }

    private static void WriteActivatableGroup(MemoryStream ms, IReadOnlyList<ManagedEffectInstance> effects, bool modern)
    {
        WriteCount(ms, effects.Count, modern);
        foreach (ManagedEffectInstance eff in effects)
        {
            ManagedCardInstance c = eff.HandlerCard;
            WriteU32(ms, c.PrintedCode);
            ms.WriteByte(c.Controller);
            ms.WriteByte(c.Location);
            if (modern)
            {
                WriteU32(ms, (uint)c.Sequence);
                WriteU64(ms, eff.Description);
                ms.WriteByte(1); // client_mode
            }
            else
            {
                ms.WriteByte((byte)c.Sequence);
                WriteU32(ms, (uint)eff.Description);
            }
        }
    }

    private static void WriteCount(MemoryStream ms, int count, bool modern)
    {
        if (modern) WriteU32(ms, (uint)count);
        else ms.WriteByte((byte)count);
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
