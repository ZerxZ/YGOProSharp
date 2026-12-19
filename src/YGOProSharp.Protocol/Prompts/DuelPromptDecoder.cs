using System.Buffers.Binary;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.Protocol.Prompts;

/// <summary>
/// 全套决斗玩家询问强类型解码器（覆盖 Classic 32 位与 Modern EDO/KCG 64 位扩展布局）。
/// </summary>
public static class DuelPromptDecoder
{
    public static DuelPrompt Decode(DuelMessageId id, ReadOnlySpan<byte> body, DuelWireFormat format)
    {
        bool modern = format == DuelWireFormat.ModernTlv;
        return id switch
        {
            DuelMessageId.SelectIdleCmd => DecodeIdleCmd(body, modern),
            DuelMessageId.SelectBattleCmd => DecodeBattleCmd(body, modern),
            DuelMessageId.SelectChain => DecodeChain(body, modern),
            DuelMessageId.SelectYesNo => DecodeYesNo(body, modern),
            DuelMessageId.SelectEffectYn => DecodeEffectYn(body, modern),
            DuelMessageId.SelectOption => DecodeOption(body, modern),
            DuelMessageId.SelectPlace or DuelMessageId.SelectDisfield => DecodePlace(body),
            DuelMessageId.SelectPosition => DecodePosition(body),
            DuelMessageId.SelectSum => DecodeSum(body, modern),
            DuelMessageId.SelectUnselectCard => DecodeUnselect(body, modern),
            DuelMessageId.SelectCounter => DecodeCounter(body, modern),
            DuelMessageId.SortCard => DecodeSort(body, modern, isChain: false),
            DuelMessageId.SortChain => DecodeSort(body, modern, isChain: true),
            DuelMessageId.AnnounceRace => DecodeAnnounceMask(body, modern, isRace: true),
            DuelMessageId.AnnounceAttrib => DecodeAnnounceMask(body, false, isRace: false),
            DuelMessageId.AnnounceNumber => DecodeAnnounceNumber(body, modern),
            DuelMessageId.AnnounceCard => DecodeAnnounceCard(body, modern),
            DuelMessageId.RockPaperScissors => new RockPaperScissorsPrompt(RequireBytes(body, 1)[0]),
            _ => throw new NotSupportedException($"Message {id} is not decoded via {nameof(DuelPromptDecoder)} (use {nameof(EphemeralCardSelectionPrompt)} for SelectCard/SelectTribute)."),
        };
    }

    private static IdleCmdPrompt DecodeIdleCmd(ReadOnlySpan<byte> s, bool modern)
    {
        int pos = 0;
        byte player = ReadByte(s, ref pos);
        var summon = ReadIdleGroup(s, ref pos, modern, hasDesc: false, byteSeqInModern: false);
        var spsummon = ReadIdleGroup(s, ref pos, modern, hasDesc: false, byteSeqInModern: false);
        var repos = ReadIdleGroup(s, ref pos, modern, hasDesc: false, byteSeqInModern: true);
        var mset = ReadIdleGroup(s, ref pos, modern, hasDesc: false, byteSeqInModern: false);
        var sset = ReadIdleGroup(s, ref pos, modern, hasDesc: false, byteSeqInModern: false);
        var activate = ReadIdleGroup(s, ref pos, modern, hasDesc: true, byteSeqInModern: false);
        bool bp = ReadByte(s, ref pos) != 0;
        bool ep = ReadByte(s, ref pos) != 0;
        bool shuffle = ReadByte(s, ref pos) != 0;
        return new IdleCmdPrompt(player, summon, spsummon, repos, mset, sset, activate, bp, ep, shuffle);
    }

    private static BattleCmdPrompt DecodeBattleCmd(ReadOnlySpan<byte> s, bool modern)
    {
        int pos = 0;
        byte player = ReadByte(s, ref pos);
        int actCount = ReadCount(s, ref pos, modern);
        var activatable = new BattleActionEntry[actCount];
        for (int i = 0; i < actCount; i++)
        {
            uint code = ReadU32(s, ref pos);
            byte con = ReadByte(s, ref pos);
            byte loc = ReadByte(s, ref pos);
            int seq = modern ? ReadI32(s, ref pos) : ReadByte(s, ref pos);
            ulong desc = modern ? ReadU64(s, ref pos) : ReadU32(s, ref pos);
            if (modern) _ = ReadByte(s, ref pos); // client_mode
            activatable[i] = new BattleActionEntry(i, code, con, loc, seq, desc, CanDirectAttack: false);
        }

        int atkCount = ReadCount(s, ref pos, modern);
        var attackable = new BattleActionEntry[atkCount];
        for (int i = 0; i < atkCount; i++)
        {
            uint code = ReadU32(s, ref pos);
            byte con = ReadByte(s, ref pos);
            byte loc = ReadByte(s, ref pos);
            int seq = ReadByte(s, ref pos); // 现代协议攻击候选场上格位同样固定为单字节
            bool dir = ReadByte(s, ref pos) != 0;
            attackable[i] = new BattleActionEntry(i, code, con, loc, seq, 0UL, dir);
        }

        bool m2 = ReadByte(s, ref pos) != 0;
        bool ep = ReadByte(s, ref pos) != 0;
        return new BattleCmdPrompt(player, activatable, attackable, m2, ep);
    }

    private static ChainPrompt DecodeChain(ReadOnlySpan<byte> s, bool modern)
    {
        int pos = 0;
        byte player = ReadByte(s, ref pos);
        int count = modern ? 0 : ReadByte(s, ref pos);
        byte speCount = ReadByte(s, ref pos);
        bool forced = modern && ReadByte(s, ref pos) != 0;
        uint hint0 = ReadU32(s, ref pos);
        uint hint1 = ReadU32(s, ref pos);
        if (modern)
        {
            count = ReadI32(s, ref pos);
        }

        var options = new ChainOptionEntry[count];
        bool anyForced = forced;
        for (int i = 0; i < count; i++)
        {
            byte flag = modern ? (byte)0 : ReadByte(s, ref pos);
            bool itemForced = modern ? forced : ReadByte(s, ref pos) != 0;
            anyForced |= itemForced;
            uint code = ReadU32(s, ref pos);
            byte con = ReadByte(s, ref pos);
            byte loc = ReadByte(s, ref pos);
            int seq = modern ? ReadI32(s, ref pos) : ReadByte(s, ref pos);
            int subSeq = modern ? ReadI32(s, ref pos) : ReadByte(s, ref pos);
            ulong desc = modern ? ReadU64(s, ref pos) : ReadU32(s, ref pos);
            if (modern)
            {
                flag = ReadByte(s, ref pos); // client_mode
            }

            options[i] = new ChainOptionEntry(i, flag, itemForced, code, con, loc, seq, subSeq, desc);
        }

        return new ChainPrompt(player, speCount, anyForced, hint0, hint1, options);
    }

    private static YesNoPrompt DecodeYesNo(ReadOnlySpan<byte> s, bool modern)
    {
        int pos = 0;
        byte player = ReadByte(s, ref pos);
        ulong desc = modern ? ReadU64(s, ref pos) : ReadU32(s, ref pos);
        return new YesNoPrompt(player, desc);
    }

    private static EffectYesNoPrompt DecodeEffectYn(ReadOnlySpan<byte> s, bool modern)
    {
        int pos = 0;
        byte player = ReadByte(s, ref pos);
        uint code = ReadU32(s, ref pos);
        byte con = ReadByte(s, ref pos);
        byte loc = ReadByte(s, ref pos);
        int seq = modern ? ReadI32(s, ref pos) : ReadByte(s, ref pos);
        int cardPos = modern ? ReadI32(s, ref pos) : ReadByte(s, ref pos);
        ulong desc = modern ? ReadU64(s, ref pos) : ReadU32(s, ref pos);
        return new EffectYesNoPrompt(player, code, con, loc, seq, cardPos, desc);
    }

    private static OptionPrompt DecodeOption(ReadOnlySpan<byte> s, bool modern)
    {
        int pos = 0;
        byte player = ReadByte(s, ref pos);
        int count = ReadByte(s, ref pos);
        var opts = new ulong[count];
        for (int i = 0; i < count; i++)
        {
            opts[i] = modern ? ReadU64(s, ref pos) : ReadU32(s, ref pos);
        }

        return new OptionPrompt(player, opts);
    }

    private static PlacePrompt DecodePlace(ReadOnlySpan<byte> s)
    {
        RequireBytes(s, 6);
        return new PlacePrompt(s[0], s[1], BinaryPrimitives.ReadUInt32LittleEndian(s.Slice(2, 4)));
    }

    private static PositionPrompt DecodePosition(ReadOnlySpan<byte> s)
    {
        RequireBytes(s, 6);
        return new PositionPrompt(s[0], BinaryPrimitives.ReadUInt32LittleEndian(s.Slice(1, 4)), s[5]);
    }

    private static SumSelectionPrompt DecodeSum(ReadOnlySpan<byte> s, bool modern)
    {
        int pos = 0;
        byte mode = modern ? (byte)0 : ReadByte(s, ref pos);
        byte player = ReadByte(s, ref pos);
        if (modern) mode = ReadByte(s, ref pos);
        uint target = ReadU32(s, ref pos);
        int min = modern ? ReadI32(s, ref pos) : ReadByte(s, ref pos);
        int max = modern ? ReadI32(s, ref pos) : ReadByte(s, ref pos);
        var must = ReadSumGroup(s, ref pos, modern);
        var selectable = ReadSumGroup(s, ref pos, modern);
        return new SumSelectionPrompt(player, mode, target, min, max, must, selectable);
    }

    private static UnselectCardPrompt DecodeUnselect(ReadOnlySpan<byte> s, bool modern)
    {
        int pos = 0;
        byte player = ReadByte(s, ref pos);
        bool finish = ReadByte(s, ref pos) != 0;
        bool cancel = ReadByte(s, ref pos) != 0;
        int min = modern ? ReadI32(s, ref pos) : ReadByte(s, ref pos);
        int max = modern ? ReadI32(s, ref pos) : ReadByte(s, ref pos);
        var sel1 = ReadCandidateGroup(s, ref pos, modern);
        var sel2 = ReadCandidateGroup(s, ref pos, modern);
        return new UnselectCardPrompt(player, finish, cancel, min, max, sel1, sel2);
    }

    private static CounterPrompt DecodeCounter(ReadOnlySpan<byte> s, bool modern)
    {
        int pos = 0;
        byte player = ReadByte(s, ref pos);
        ushort type = BinaryPrimitives.ReadUInt16LittleEndian(SliceAdvance(s, ref pos, 2));
        ushort qty = BinaryPrimitives.ReadUInt16LittleEndian(SliceAdvance(s, ref pos, 2));
        int count = ReadCount(s, ref pos, modern);
        var list = new CounterCandidateEntry[count];
        for (int i = 0; i < count; i++)
        {
            uint code = ReadU32(s, ref pos);
            byte con = ReadByte(s, ref pos);
            byte loc = ReadByte(s, ref pos);
            byte seq = ReadByte(s, ref pos);
            ushort amt = BinaryPrimitives.ReadUInt16LittleEndian(SliceAdvance(s, ref pos, 2));
            list[i] = new CounterCandidateEntry(i, code, con, loc, seq, amt);
        }

        return new CounterPrompt(player, type, qty, list);
    }

    private static SortPrompt DecodeSort(ReadOnlySpan<byte> s, bool modern, bool isChain)
    {
        int pos = 0;
        byte player = ReadByte(s, ref pos);
        int count = ReadCount(s, ref pos, modern);
        var list = new SortCandidateEntry[count];
        for (int i = 0; i < count; i++)
        {
            uint code = ReadU32(s, ref pos);
            byte con = ReadByte(s, ref pos);
            byte loc = modern ? (byte)ReadU32(s, ref pos) : ReadByte(s, ref pos);
            int seq = modern ? ReadI32(s, ref pos) : ReadByte(s, ref pos);
            list[i] = new SortCandidateEntry(i, code, con, loc, seq);
        }

        return new SortPrompt(player, isChain, list);
    }

    private static AnnounceMaskPrompt DecodeAnnounceMask(ReadOnlySpan<byte> s, bool modern64, bool isRace)
    {
        int pos = 0;
        byte player = ReadByte(s, ref pos);
        byte count = ReadByte(s, ref pos);
        ulong mask = modern64 ? ReadU64(s, ref pos) : ReadU32(s, ref pos);
        return new AnnounceMaskPrompt(player, count, mask, isRace);
    }

    private static AnnounceNumberPrompt DecodeAnnounceNumber(ReadOnlySpan<byte> s, bool modern)
    {
        int pos = 0;
        byte player = ReadByte(s, ref pos);
        int count = ReadByte(s, ref pos);
        var nums = new ulong[count];
        for (int i = 0; i < count; i++)
        {
            nums[i] = modern ? ReadU64(s, ref pos) : ReadU32(s, ref pos);
        }

        return new AnnounceNumberPrompt(player, nums);
    }

    private static AnnounceCardPrompt DecodeAnnounceCard(ReadOnlySpan<byte> s, bool modern)
    {
        int pos = 0;
        byte player = ReadByte(s, ref pos);
        int count = ReadByte(s, ref pos);
        var opcodes = new ulong[count];
        for (int i = 0; i < count; i++)
        {
            opcodes[i] = modern ? ReadU64(s, ref pos) : ReadU32(s, ref pos);
        }

        return new AnnounceCardPrompt(player, opcodes);
    }

    private static IdleActionEntry[] ReadIdleGroup(ReadOnlySpan<byte> s, ref int pos, bool modern, bool hasDesc, bool byteSeqInModern)
    {
        int count = ReadCount(s, ref pos, modern);
        var entries = new IdleActionEntry[count];
        for (int i = 0; i < count; i++)
        {
            uint code = ReadU32(s, ref pos);
            byte con = ReadByte(s, ref pos);
            byte loc = ReadByte(s, ref pos);
            int seq = modern && !byteSeqInModern ? ReadI32(s, ref pos) : ReadByte(s, ref pos);
            ulong desc = 0;
            if (hasDesc)
            {
                desc = modern ? ReadU64(s, ref pos) : ReadU32(s, ref pos);
                if (modern) _ = ReadByte(s, ref pos);
            }

            entries[i] = new IdleActionEntry(i, code, con, loc, seq, desc);
        }

        return entries;
    }

    private static SumCandidateEntry[] ReadSumGroup(ReadOnlySpan<byte> s, ref int pos, bool modern)
    {
        int count = ReadCount(s, ref pos, modern);
        var list = new SumCandidateEntry[count];
        for (int i = 0; i < count; i++)
        {
            uint code = ReadU32(s, ref pos);
            byte con = ReadByte(s, ref pos);
            byte loc = ReadByte(s, ref pos);
            int seq = modern ? ReadI32(s, ref pos) : ReadByte(s, ref pos);
            uint param = ReadU32(s, ref pos);
            list[i] = new SumCandidateEntry(i, code, con, loc, seq, param);
        }

        return list;
    }

    private static CardSelectionCandidate[] ReadCandidateGroup(ReadOnlySpan<byte> s, ref int pos, bool modern)
    {
        int count = ReadCount(s, ref pos, modern);
        var list = new CardSelectionCandidate[count];
        for (int i = 0; i < count; i++)
        {
            uint code = ReadU32(s, ref pos);
            byte con = ReadByte(s, ref pos);
            byte loc = ReadByte(s, ref pos);
            int seq = modern ? ReadI32(s, ref pos) : ReadByte(s, ref pos);
            int p = modern ? ReadI32(s, ref pos) : ReadByte(s, ref pos);
            list[i] = new CardSelectionCandidate(i, code, con, loc, seq, p);
        }

        return list;
    }

    private static ReadOnlySpan<byte> RequireBytes(ReadOnlySpan<byte> s, int min)
    {
        if (s.Length < min)
        {
            throw new InvalidDataException($"Truncated prompt payload (expected >= {min} bytes, got {s.Length}).");
        }

        return s;
    }

    private static ReadOnlySpan<byte> SliceAdvance(ReadOnlySpan<byte> s, ref int pos, int len)
    {
        if (pos + len > s.Length)
        {
            throw new InvalidDataException($"Truncated prompt field at offset {pos} (need {len}, remaining {s.Length - pos}).");
        }

        ReadOnlySpan<byte> slice = s.Slice(pos, len);
        pos += len;
        return slice;
    }

    private static byte ReadByte(ReadOnlySpan<byte> s, ref int pos) => SliceAdvance(s, ref pos, 1)[0];
    private static int ReadCount(ReadOnlySpan<byte> s, ref int pos, bool modern) => modern ? ReadI32(s, ref pos) : ReadByte(s, ref pos);
    private static uint ReadU32(ReadOnlySpan<byte> s, ref int pos) => BinaryPrimitives.ReadUInt32LittleEndian(SliceAdvance(s, ref pos, 4));
    private static int ReadI32(ReadOnlySpan<byte> s, ref int pos) => BinaryPrimitives.ReadInt32LittleEndian(SliceAdvance(s, ref pos, 4));
    private static ulong ReadU64(ReadOnlySpan<byte> s, ref int pos) => BinaryPrimitives.ReadUInt64LittleEndian(SliceAdvance(s, ref pos, 8));
}
