using System.Buffers.Binary;

namespace YGOProSharp.Protocol.Wire;

/// <summary>
/// 传统（Classic）无长度头 OCG 消息流切分器，将原生 ocgcore 单次返回的紧凑字节流拆为强类型 DecodedDuelMessage 列表。
/// </summary>
public static class ClassicMessageReader
{
    public static IReadOnlyList<DecodedDuelMessage> ParseAll(ReadOnlyMemory<byte> rawBuffer)
    {
        if (rawBuffer.IsEmpty)
        {
            return [];
        }

        var list = new List<DecodedDuelMessage>();
        ReadOnlySpan<byte> span = rawBuffer.Span;
        int offset = 0;

        while (offset < span.Length)
        {
            var id = (DuelMessageId)span[offset++];
            int bodyStart = offset;
            int bodyLen = MeasureBodyLength(id, span[bodyStart..]);
            if (bodyLen > span.Length - bodyStart)
            {
                throw new InvalidDataException($"Truncated Classic message {id} at offset {bodyStart} (needed {bodyLen}, remaining {span.Length - bodyStart}).");
            }

            list.Add(new DecodedDuelMessage(id, rawBuffer.Slice(bodyStart, bodyLen)));
            offset = bodyStart + bodyLen;
        }

        return list;
    }

    private static int MeasureBodyLength(DuelMessageId id, ReadOnlySpan<byte> s) => id switch
    {
        DuelMessageId.Retry or DuelMessageId.Waiting or DuelMessageId.ReverseDeck or
        DuelMessageId.Summoned or DuelMessageId.SpSummoned or DuelMessageId.FlipSummoned or
        DuelMessageId.ChainEnd or DuelMessageId.AttackDisabled or
        DuelMessageId.DamageStepStart or DuelMessageId.DamageStepEnd => 0,

        DuelMessageId.ShuffleDeck or (DuelMessageId)34 or DuelMessageId.SwapGraveDeck or
        DuelMessageId.NewTurn or DuelMessageId.Chained or DuelMessageId.ChainSolving or
        DuelMessageId.ChainSolved or DuelMessageId.ChainNegated or DuelMessageId.ChainDisabled or
        DuelMessageId.RockPaperScissors or DuelMessageId.HandRes => RequireMin(s, 1),

        DuelMessageId.Win or DuelMessageId.NewPhase => RequireMin(s, 2),
        DuelMessageId.FieldDisabled or DuelMessageId.MatchKill or (DuelMessageId)95 => RequireMin(s, 4),

        DuelMessageId.Damage or DuelMessageId.Recover or DuelMessageId.LpUpdate or
        DuelMessageId.PayLpCost or DuelMessageId.SelectYesNo => RequireMin(s, 5),

        DuelMessageId.Hint or DuelMessageId.DeckTop or DuelMessageId.SelectPosition or
        DuelMessageId.SelectPlace or DuelMessageId.SelectDisfield or
        DuelMessageId.AnnounceRace or DuelMessageId.AnnounceAttrib or DuelMessageId.PlayerHint => RequireMin(s, 6),

        DuelMessageId.AddCounter or DuelMessageId.RemoveCounter => RequireMin(s, 7),

        DuelMessageId.Set or DuelMessageId.Summoning or DuelMessageId.SpSummoning or
        DuelMessageId.FlipSummoning or DuelMessageId.Equip or DuelMessageId.CardTarget or
        DuelMessageId.CancelTarget or DuelMessageId.Attack or DuelMessageId.MissedEffect => RequireMin(s, 8),

        DuelMessageId.PosChange or DuelMessageId.CardHint => RequireMin(s, 9),
        DuelMessageId.SelectEffectYn => RequireMin(s, 13),
        DuelMessageId.Move or DuelMessageId.Swap or DuelMessageId.Chaining => RequireMin(s, 16),
        DuelMessageId.Start => RequireMin(s, 18),
        DuelMessageId.Battle => RequireMin(s, 26),

        DuelMessageId.SelectOption or DuelMessageId.Draw or DuelMessageId.ShuffleHand or
        DuelMessageId.ShuffleExtra or DuelMessageId.CardSelected or DuelMessageId.RandomSelected or
        DuelMessageId.AnnounceCard or DuelMessageId.AnnounceNumber => RequireCounted(s, headerBytes: 2, countIndex: 1, itemBytes: 4),

        DuelMessageId.BecomeTarget => RequireCounted(s, headerBytes: 1, countIndex: 0, itemBytes: 4),
        DuelMessageId.TossCoin or DuelMessageId.TossDice => RequireCounted(s, headerBytes: 2, countIndex: 1, itemBytes: 1),
        DuelMessageId.SortCard or DuelMessageId.SortChain or DuelMessageId.ConfirmDecktop or DuelMessageId.ConfirmExtratop => RequireCounted(s, headerBytes: 2, countIndex: 1, itemBytes: 7),
        DuelMessageId.ConfirmCards => RequireCounted(s, headerBytes: 3, countIndex: 2, itemBytes: 7),
        DuelMessageId.ShuffleSetCard => RequireCounted(s, headerBytes: 2, countIndex: 1, itemBytes: 8),
        DuelMessageId.SelectCard or DuelMessageId.SelectTribute => RequireCounted(s, headerBytes: 5, countIndex: 4, itemBytes: 8),
        DuelMessageId.SelectCounter => RequireCounted(s, headerBytes: 6, countIndex: 5, itemBytes: 9),
        DuelMessageId.SelectChain => RequireCounted(s, headerBytes: 11, countIndex: 1, itemBytes: 14),

        DuelMessageId.SelectBattleCmd => MeasureBattleCmd(s),
        DuelMessageId.SelectIdleCmd => MeasureIdleCmd(s),
        DuelMessageId.SelectUnselectCard => MeasureSelectUnselect(s),
        DuelMessageId.SelectSum => MeasureSelectSum(s),
        DuelMessageId.TagSwap => MeasureTagSwap(s),
        DuelMessageId.ReloadField => MeasureReloadField(s),
        DuelMessageId.AiName or DuelMessageId.ShowHint => MeasureDebugString(s),

        // 未知变长尾包消费剩余缓冲区，避免单帧未知扩展导致死循环
        _ => s.Length,
    };

    private static int RequireMin(ReadOnlySpan<byte> s, int length) =>
        s.Length >= length ? length : throw new InvalidDataException($"Truncated Classic fixed message body (expected {length}, got {s.Length}).");

    private static int RequireCounted(ReadOnlySpan<byte> s, int headerBytes, int countIndex, int itemBytes)
    {
        RequireMin(s, headerBytes);
        return headerBytes + s[countIndex] * itemBytes;
    }

    private static int MeasureBattleCmd(ReadOnlySpan<byte> s)
    {
        int pos = 1; // player
        RequireMin(s, pos + 1);
        pos += 1 + s[pos] * 11; // activatable (code:4, con:1, loc:1, seq:1, desc:4)
        RequireMin(s, pos + 1);
        pos += 1 + s[pos] * 8;  // attackable (code:4, con:1, loc:1, seq:1, diratt:1)
        return RequireMin(s, pos + 2); // to_m2, to_ep
    }

    private static int MeasureIdleCmd(ReadOnlySpan<byte> s)
    {
        int pos = 1; // player
        int[] strides = [7, 7, 7, 7, 7, 11]; // summon, spsummon, repos, mset, sset, activate
        for (int g = 0; g < strides.Length; g++)
        {
            RequireMin(s, pos + 1);
            pos += 1 + s[pos] * strides[g];
        }

        return RequireMin(s, pos + 3); // to_bp, to_ep, shuffle
    }

    private static int MeasureSelectUnselect(ReadOnlySpan<byte> s)
    {
        RequireMin(s, 6);
        int pos = 6 + s[5] * 8;
        RequireMin(s, pos + 1);
        return RequireMin(s, pos + 1 + s[pos] * 8);
    }

    private static int MeasureSelectSum(ReadOnlySpan<byte> s)
    {
        RequireMin(s, 9);
        int pos = 9 + s[8] * 11;
        RequireMin(s, pos + 1);
        return RequireMin(s, pos + 1 + s[pos] * 11);
    }

    private static int MeasureTagSwap(ReadOnlySpan<byte> s)
    {
        RequireMin(s, 9);
        return RequireMin(s, 9 + (s[2] + s[4]) * 4);
    }

    private static int MeasureReloadField(ReadOnlySpan<byte> s)
    {
        int pos = 1;
        for (int p = 0; p < 2; p++)
        {
            RequireMin(s, pos + 4);
            pos += 4;
            for (int m = 0; m < 7; m++)
            {
                RequireMin(s, pos + 1);
                pos += s[pos] != 0 ? 3 : 1;
            }

            for (int sz = 0; sz < 8; sz++)
            {
                RequireMin(s, pos + 1);
                pos += s[pos] != 0 ? 2 : 1;
            }

            pos += 6;
        }

        RequireMin(s, pos + 1);
        return RequireMin(s, pos + 1 + s[pos] * 15);
    }

    private static int MeasureDebugString(ReadOnlySpan<byte> s)
    {
        RequireMin(s, 2);
        ushort len = BinaryPrimitives.ReadUInt16LittleEndian(s[..2]);
        return RequireMin(s, 2 + len + 1);
    }
}
