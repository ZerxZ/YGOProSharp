using System.Buffers;
using System.Buffers.Binary;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Protocol;

namespace YGOProSharp.EgoOcg.Core;

/// <summary>
/// EDO 风格单条消息帧（[MessageType] + 完整原始消息体）。
/// </summary>
public readonly record struct EgoMessageFrame(GameMessage MessageType, byte[] RawMessage);

/// <summary>
/// 轻量零堆包装小端写入器（基于 <see cref="ArrayBufferWriter{T}"/> 与 <see cref="BinaryPrimitives"/>）。
/// </summary>
public readonly ref partial struct EgoBinaryWriter(ArrayBufferWriter<byte> buffer)
{
    internal EgoBinaryWriter(ArrayBufferWriter<byte> buffer, EgoApiProfile profile) : this(buffer) => Profile = profile;
    internal EgoApiProfile Profile { get; }
    internal bool IsModern => Profile != EgoApiProfile.Classic;

    public void WriteByte(byte value)
    {
        Span<byte> span = buffer.GetSpan(1);
        span[0] = value;
        buffer.Advance(1);
    }

    public void WriteBool(bool value) => WriteByte(value ? (byte)1 : (byte)0);

    public void WriteUInt16(ushort value)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.GetSpan(2), value);
        buffer.Advance(2);
    }

    public void WriteInt32(int value)
    {
        BinaryPrimitives.WriteInt32LittleEndian(buffer.GetSpan(4), value);
        buffer.Advance(4);
    }

    public void WriteUInt32(uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.GetSpan(4), value);
        buffer.Advance(4);
    }

    public void WriteUInt64(ulong value)
    {
        BinaryPrimitives.WriteUInt64LittleEndian(buffer.GetSpan(8), value);
        buffer.Advance(8);
    }

    internal void WriteCount(int count)
    {
        if (IsModern) WriteInt32(count);
        else WriteByte((byte)count);
    }

    internal void WriteDescription(ulong description)
    {
        if (IsModern) WriteUInt64(description);
        else WriteUInt32(unchecked((uint)description));
    }

    public void WriteBytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty)
            return;
        bytes.CopyTo(buffer.GetSpan(bytes.Length));
        buffer.Advance(bytes.Length);
    }

    public void WriteCardRefList(IReadOnlyList<EgoCard> cards)
    {
        WriteCount(cards.Count);
        for (int i = 0; i < cards.Count; i++)
            WriteCardRef(cards[i]);
    }

    internal void WriteCardRef(EgoCard card, bool byteSequence = false, bool fieldOnly = false)
    {
        // Classic 将场外效果标记放在卡号最高位。现代帧由 WriteEffectDetails 单独写标记。
        WriteUInt32(IsModern ? card.Data.Code : card.Code | (fieldOnly ? 0x80000000u : 0u));
        WriteByte((byte)card.Controller);
        WriteByte((byte)card.Location);
        // 表示形式变更与攻击对象列表的场上格位在现代协议中也只有一个字节。
        if (byteSequence) WriteByte((byte)card.Sequence);
        else WriteCount(card.Sequence);
    }

    public void WriteEffectRefList(IReadOnlyList<EgoEffect> effects)
    {
        WriteCount(effects.Count);
        for (int i = 0; i < effects.Count; i++)
        {
            EgoEffect eff = effects[i];
            WriteCardRef(eff.Handler, fieldOnly: eff.IsHasProperty(EgoEffectFlag.FieldOnly));
            if (IsModern) WriteEffectDetails(eff);
            else WriteUInt32(eff.Description);
        }
    }
}

/// <summary>
/// 双模式线协议编码器：固定结构消息统一走 Roslyn 生成的 <see cref="IEgoWireMessage"/> 泛型零分配编解码；
/// 原始流始终供经典解析器消费。独立帧按会话的 Classic、Edo 或 Kcg 布局编码。
/// </summary>
public sealed partial class EgoMessageBuffer
{
    private readonly ArrayBufferWriter<byte> _rawStream = new(1024);
    private readonly ArrayBufferWriter<byte> _scratchFrame = new(128);
    private readonly List<EgoMessageFrame> _frames = [];
    private ArrayBufferWriter<byte>? _modernFrame;
    private byte _turnPlayer;

    public EgoApiProfile Profile { get; internal set; }

    public int ByteLength => _rawStream.WrittenCount;
    public bool HasMessages => _rawStream.WrittenCount > 0 || (Profile != EgoApiProfile.Classic && _frames.Count > 0);

    public byte[] DrainRawBytes()
    {
        if (_rawStream.WrittenCount == 0)
            return [];
        byte[] result = _rawStream.WrittenSpan.ToArray();
        _rawStream.Clear();
        return result;
    }

    public IReadOnlyList<EgoMessageFrame> DrainFrames()
    {
        if (_frames.Count == 0)
            return [];
        EgoMessageFrame[] result = [.. _frames];
        _frames.Clear();
        return result;
    }

    public void Clear()
    {
        _rawStream.Clear();
        _frames.Clear();
    }

    public delegate void BodyWriter(EgoBinaryWriter writer);

    public void WriteWireMessage<T>(in T message) where T : struct, IEgoWireMessage => WriteFixedMessage(in message);

    // 固定消息由生成器写出经典布局，同时保留现代布局需要的完整卡片和效果信息。
    private void WriteFixedMessage<T>(in T message, EgoCard? card = null, EgoCard? other = null,
        EgoChainLink? link = null, ulong? wideValue = null, bool firstInBatch = true) where T : struct, IEgoWireMessage
    {
        _scratchFrame.Clear();
        EgoBinaryWriter writer = new(_scratchFrame);
        writer.WriteByte((byte)message.MessageType);
        message.WriteBody(writer);
        if (message is EgoNewTurnWireMessage newTurn)
            _turnPlayer = newTurn.Player;
        bool modern = Profile != EgoApiProfile.Classic &&
            BeginModernFrame(message.MessageType).TryWriteFixedBody(message, _turnPlayer, card, other, link, wideValue, firstInBatch);
        CommitScratchFrame(message.MessageType, modern);
    }

    // 外部自定义消息只调用一次委托，原样分发到两个输出。
    public void WriteMessage(GameMessage message, BodyWriter writeBody) => WriteBody(message, writeBody, false);

    // 仅内部的无副作用变长布局可按两种格式分别写出。
    private void WriteProfiledMessage(GameMessage message, BodyWriter writeBody) => WriteBody(message, writeBody, true);

    private void WriteBody(GameMessage message, BodyWriter writeBody, bool profiled)
    {
        _scratchFrame.Clear();
        EgoBinaryWriter writer = new(_scratchFrame);
        writer.WriteByte((byte)message);
        writeBody(writer);
        bool modern = profiled && Profile != EgoApiProfile.Classic;
        if (modern) writeBody(BeginModernFrame(message));
        CommitScratchFrame(message, modern);
    }

    private EgoBinaryWriter BeginModernFrame(GameMessage message)
    {
        _modernFrame ??= new(128);
        _modernFrame.Clear();
        EgoBinaryWriter writer = new(_modernFrame, Profile);
        writer.WriteByte((byte)message);
        return writer;
    }

    public void WriteEmpty(GameMessage message) => WriteMessage(message, static _ => { });
    public void WriteRetry() => WriteEmpty(GameMessage.Retry);

    public void WriteWin(int winnerPlayer, EgoWinReason reason) =>
        WriteWireMessage(new EgoWinWireMessage((byte)winnerPlayer, reason));

    public void WriteNewTurn(int player) =>
        WriteWireMessage(new EgoNewTurnWireMessage((byte)player));

    public void WriteNewPhase(DuelPhase phase) =>
        WriteWireMessage(new EgoNewPhaseWireMessage((ushort)phase));

    public void WriteShuffleDeck(int player) =>
        WriteWireMessage(new EgoShuffleDeckWireMessage((byte)player));

    public void WriteShuffleHand(int player, IReadOnlyList<EgoCard> handCards) => WriteProfiledMessage(GameMessage.ShuffleHand, w =>
    {
        w.WriteByte((byte)player);
        w.WriteCount(handCards.Count);
        for (int i = 0; i < handCards.Count; i++)
            w.WriteUInt32(w.IsModern ? handCards[i].Data.Code : handCards[i].Code);
    });

    public void WriteShuffleExtra(int player, IReadOnlyList<EgoCard> extraCards) => WriteProfiledMessage(GameMessage.ShuffleExtra, w =>
    {
        w.WriteByte((byte)player);
        w.WriteCount(extraCards.Count);
        for (int i = 0; i < extraCards.Count; i++)
            w.WriteUInt32(w.IsModern ? extraCards[i].Data.Code : extraCards[i].Code);
    });

    public void WriteHint(byte hintType, int player, uint data) =>
        WriteWireMessage(new EgoHintWireMessage(hintType, (byte)player, data));

    public void WriteHint(byte hintType, int player, ulong data) =>
        WriteFixedMessage(new EgoHintWireMessage(hintType, (byte)player, unchecked((uint)data)), wideValue: data);

    public void WriteCardHint(EgoCard card, byte hintType, ulong value) => WriteProfiledMessage(GameMessage.CardHint, w =>
    {
        w.WriteLocation(card);
        w.WriteByte(hintType);
        w.WriteDescription(value);
    });

    public void WriteConfirmCards(int player, IReadOnlyList<EgoCard> cards, bool skipPanel = false) => WriteProfiledMessage(GameMessage.ConfirmCards, w =>
    {
        w.WriteByte((byte)player);
        if (!w.IsModern) w.WriteBool(skipPanel);
        w.WriteCardRefList(cards);
    });

    public void WriteEquip(EgoCard equipCard, EgoCard targetCard) =>
        WriteFixedMessage(new EgoEquipWireMessage(equipCard.GetInfoLocation(), targetCard.GetInfoLocation()), equipCard, targetCard);

    public void WriteBecomeTarget(IReadOnlyList<EgoCard> targets) => WriteProfiledMessage(GameMessage.BecomeTarget, w =>
    {
        w.WriteCount(targets.Count);
        for (int i = 0; i < targets.Count; i++)
            w.WriteLocation(targets[i]);
    });

    public void WriteTossCoin(int player, IReadOnlyList<byte> results, bool isDice = false) =>
        WriteMessage(isDice ? GameMessage.TossDice : GameMessage.TossCoin, w =>
        {
            w.WriteByte((byte)player);
            w.WriteByte((byte)results.Count);
            for (int i = 0; i < results.Count; i++)
                w.WriteByte(results[i]);
        });

    public void WriteTagSwap(int player, int mainCount, IReadOnlyList<EgoCard> extraCards, int pendulumCount, IReadOnlyList<EgoCard> handCards, uint topDeckCode) =>
        WriteProfiledMessage(GameMessage.TagSwap, w =>
        {
            w.WriteByte((byte)player);
            w.WriteCount(w.IsModern ? mainCount : Math.Min(255, mainCount));
            w.WriteCount(w.IsModern ? extraCards.Count : Math.Min(255, extraCards.Count));
            w.WriteCount(w.IsModern ? pendulumCount : Math.Min(255, pendulumCount));
            w.WriteCount(w.IsModern ? handCards.Count : Math.Min(255, handCards.Count));
            w.WriteUInt32(topDeckCode);
            w.WriteCardsWithPositions(handCards);
            w.WriteCardsWithPositions(extraCards);
        });

    public void WriteDraw(int player, IReadOnlyList<EgoCard> drawnCards) => WriteProfiledMessage(GameMessage.Draw, w =>
    {
        w.WriteByte((byte)player);
        w.WriteCount(drawnCards.Count);
        w.WriteCardsWithPositions(drawnCards);
    });

    public void WriteMove(EgoCard card, uint prevInfoLoc, uint currInfoLoc, EgoReason reason) =>
        WriteMove(card, prevInfoLoc, currInfoLoc, reason, true);

    internal void WriteMove(EgoCard card, uint prevInfoLoc, uint currInfoLoc, EgoReason reason, bool firstInBatch) =>
        WriteFixedMessage(new EgoMoveWireMessage(card.Code, prevInfoLoc, currInfoLoc, reason), card, firstInBatch: firstInBatch);

    public void WritePosChange(EgoCard card, CardPosition prevPos, CardPosition newPos) =>
        WriteFixedMessage(new EgoPosChangeWireMessage(card.Code, (byte)card.Controller, (byte)card.Location, (byte)card.Sequence, (byte)prevPos, (byte)newPos), card);

    public void WriteSet(EgoCard card) =>
        WriteFixedMessage(new EgoSetWireMessage(card.Code, card.GetInfoLocation()), card);

    public void WriteSummoning(GameMessage summonMsg, EgoCard card)
    {
        switch (summonMsg)
        {
            case GameMessage.SpSummoning:
                WriteFixedMessage(new EgoSpSummoningWireMessage(card.Code, card.GetInfoLocation()), card);
                break;
            case GameMessage.FlipSummoning:
                WriteFixedMessage(new EgoFlipSummoningWireMessage(card.Code, card.GetInfoLocation()), card);
                break;
            default:
                WriteFixedMessage(new EgoSummoningWireMessage(card.Code, card.GetInfoLocation()), card);
                break;
        }
    }

    public void WriteDamage(int player, int amount) =>
        WriteWireMessage(new EgoDamageWireMessage((byte)player, amount));

    public void WriteDamage(int player, int amount, EgoReason reason) =>
        WriteFixedMessage(new EgoDamageWireMessage((byte)player, amount), wideValue: (uint)reason);

    public void WriteRecover(int player, int amount) =>
        WriteWireMessage(new EgoRecoverWireMessage((byte)player, amount));

    public void WriteLpUpdate(int player, int newLp) =>
        WriteWireMessage(new EgoLpUpdateWireMessage((byte)player, newLp));

    public void WritePayLpCost(int player, int cost) =>
        WriteWireMessage(new EgoPayLpCostWireMessage((byte)player, cost));

    public void WriteAttack(EgoCard attacker, EgoCard? target) =>
        WriteFixedMessage(new EgoAttackWireMessage(attacker.GetInfoLocation(), target?.GetInfoLocation() ?? 0U), attacker, target);

    public void WriteBattle(EgoCard attacker, int atkA, int defA, bool attackerDestroyed, EgoCard? target, int atkD, int defD, bool defenderDestroyed) =>
        WriteFixedMessage(new EgoBattleWireMessage(
            attacker.GetInfoLocation(),
            atkA,
            defA,
            attackerDestroyed,
            target?.GetInfoLocation() ?? 0U,
            target is not null ? atkD : 0,
            target is not null ? defD : 0,
            target is not null && defenderDestroyed), attacker, target);

    public void WriteChaining(EgoChainLink link) =>
        WriteFixedMessage(new EgoChainingWireMessage(
            link.TriggerCode != 0 ? link.TriggerCode : link.Handler.Code,
            link.Handler.GetInfoLocation(),
            (byte)link.TriggerController,
            (byte)link.TriggerLocation,
            (byte)link.TriggerSequence,
            link.Effect.Description,
            (byte)link.ChainNumber), link.Handler, link: link);

    public void WriteChainByte(GameMessage msg, byte chainNumber)
    {
        switch (msg)
        {
            case GameMessage.Chained:
                WriteWireMessage(new EgoChainedWireMessage(chainNumber));
                break;
            case GameMessage.ChainSolving:
                WriteWireMessage(new EgoChainSolvingWireMessage(chainNumber));
                break;
            case GameMessage.ChainSolved:
                WriteWireMessage(new EgoChainSolvedWireMessage(chainNumber));
                break;
            case GameMessage.ChainNegated:
                WriteWireMessage(new EgoChainNegatedWireMessage(chainNumber));
                break;
            case GameMessage.ChainDisabled:
                WriteWireMessage(new EgoChainDisabledWireMessage(chainNumber));
                break;
            default:
                WriteMessage(msg, w => w.WriteByte(chainNumber));
                break;
        }
    }

    public void WriteSelectYesNo(int player, uint description = 0) =>
        WriteWireMessage(new EgoSelectYesNoWireMessage((byte)player, description));

    public void WriteSelectYesNo(int player, ulong description) =>
        WriteFixedMessage(new EgoSelectYesNoWireMessage((byte)player, unchecked((uint)description)), wideValue: description);

    public void WriteSelectEffectYesNo(int player, EgoCard card, ulong description) =>
        WriteProfiledMessage(GameMessage.SelectEffectYn, w =>
        {
            w.WriteByte((byte)player);
            w.WriteUInt32(card.Data.Code);
            w.WriteLocation(card);
            w.WriteDescription(description);
        });

    public void WriteSelectOption(int player, IReadOnlyList<uint> optionDescriptions) => WriteProfiledMessage(GameMessage.SelectOption, w =>
    {
        w.WriteByte((byte)player);
        w.WriteByte((byte)optionDescriptions.Count);
        for (int i = 0; i < optionDescriptions.Count; i++)
            w.WriteDescription(optionDescriptions[i]);
    });

    public void WriteSelectOption64(int player, IReadOnlyList<ulong> optionDescriptions) => WriteProfiledMessage(GameMessage.SelectOption, w =>
    {
        w.WriteByte((byte)player);
        w.WriteByte((byte)optionDescriptions.Count);
        for (int i = 0; i < optionDescriptions.Count; i++)
            w.WriteDescription(optionDescriptions[i]);
    });

    public void WriteSelectPosition(int player, uint code, CardPosition allowedPositions) =>
        WriteWireMessage(new EgoSelectPositionWireMessage((byte)player, code, (byte)allowedPositions));

    public void WriteSelectPosition(int player, EgoCard card, CardPosition allowedPositions) =>
        WriteFixedMessage(new EgoSelectPositionWireMessage((byte)player, card.Code, (byte)allowedPositions), card);

    public void WriteSelectPlace(int player, byte count, uint disabledZoneMask, bool isDisableField = false) =>
        WriteMessage(isDisableField ? GameMessage.SelectDisfield : GameMessage.SelectPlace, w =>
        {
            w.WriteByte((byte)player);
            w.WriteByte(count);
            w.WriteUInt32(disabledZoneMask);
        });

    public void WriteSelectIdleCmd(EgoIdlePrompt prompt) => WriteProfiledMessage(GameMessage.SelectIdleCmd, w =>
    {
        w.WriteByte((byte)prompt.Player);
        w.WriteCardRefList(prompt.Summonable);
        w.WriteCardRefList(prompt.SpSummonable);
        w.WriteCount(prompt.Reposable.Count);
        foreach (EgoCard card in prompt.Reposable)
            w.WriteCardRef(card, byteSequence: true);
        w.WriteCardRefList(prompt.MonsterSetable);
        w.WriteCardRefList(prompt.SpellTrapSetable);
        w.WriteEffectRefList(prompt.Activatable);
        w.WriteBool(prompt.CanEnterBattle);
        w.WriteBool(prompt.CanEnterEnd);
        w.WriteBool(prompt.CanShuffle);
    });

    public void WriteSelectBattleCmd(EgoBattlePrompt prompt) => WriteProfiledMessage(GameMessage.SelectBattleCmd, w =>
    {
        w.WriteByte((byte)prompt.Player);
        w.WriteEffectRefList(prompt.Activatable);

        w.WriteCount(prompt.Attackable.Count);
        for (int i = 0; i < prompt.Attackable.Count; i++)
        {
            EgoAttackCandidate candidate = prompt.Attackable[i];
            w.WriteCardRef(candidate.Card, byteSequence: true);
            w.WriteBool(candidate.CanDirectAttack);
        }

        w.WriteBool(prompt.CanEnterMain2);
        w.WriteBool(prompt.CanEnterEnd);
    });

    public void WriteSelectChain(int player, IReadOnlyList<EgoEffect> chainable) =>
        WriteSelectChain(new EgoChainPrompt(player, chainable, EgoChainContinuation.IdleMainPhase));

    public void WriteSelectChain(EgoChainPrompt prompt) => WriteProfiledMessage(GameMessage.SelectChain, w =>
    {
        var chainable = prompt.Candidates;
        w.WriteByte((byte)prompt.Player);
        if (w.IsModern)
        {
            w.WriteByte(prompt.SpecialCount ?? CountHighlightedEffects(prompt));
            w.WriteBool(prompt.IsForcedSegoc || chainable.Any(IsForced));
        }
        else
        {
            w.WriteByte((byte)chainable.Count);
            w.WriteByte(prompt.SpecialCount ?? 0);
        }
        w.WriteUInt32(prompt.HintTimingSelf);
        w.WriteUInt32(prompt.HintTimingOpponent);
        if (w.IsModern) w.WriteInt32(chainable.Count);
        for (int i = 0; i < chainable.Count; i++)
        {
            EgoEffect eff = chainable[i];
            if (w.IsModern)
            {
                w.WriteUInt32(eff.Handler.Data.Code);
                w.WriteLocation(eff.Handler);
                w.WriteEffectDetails(eff);
                continue;
            }
            w.WriteByte(0);
            w.WriteBool(IsForced(eff));
            w.WriteUInt32(eff.Handler.Code);
            w.WriteUInt32(eff.Handler.GetInfoLocation());
            w.WriteUInt32(eff.Description);
        }

        static bool IsForced(EgoEffect effect) =>
            (effect.Type & (EgoEffectType.TriggerForced | EgoEffectType.QuickForced)) != 0;
    });

    private static byte CountHighlightedEffects(EgoChainPrompt prompt)
    {
        if (prompt.IsSegocPrompt) return 0x7f;
        if (prompt.Candidates.Count == 0) return 0;
        // 响应已有连锁或攻击宣言时全部高亮。自由时点只提示匹配当前时机的效果。
        if (((prompt.HintTimingSelf | prompt.HintTimingOpponent) & (uint)EgoTiming.Attack) != 0 ||
            prompt.Candidates[0].Handler.Duel?.CurrentChain.Count > 0)
            return (byte)prompt.Candidates.Count;
        int count = 0;
        foreach (EgoEffect effect in prompt.Candidates)
        {
            if (effect.Code is not (EgoEffectCode.None or EgoEffectCode.FreeChain) ||
                (effect.HintTimingSelf & prompt.HintTimingSelf) != 0 ||
                (effect.HintTimingOpp & prompt.HintTimingOpponent) != 0)
                count++;
        }
        return (byte)count;
    }

    internal void WriteAnnounceCard(int player, IReadOnlyList<ulong> filter) =>
        WriteProfiledMessage(GameMessage.AnnounceCard, w =>
        {
            w.WriteByte((byte)player);
            w.WriteByte(checked((byte)filter.Count));
            foreach (ulong value in filter)
                w.WriteDescription(EgoDeclaration.WireValue(value, w.IsModern));
        });

    internal void WriteDeckReorder(EgoDeckReorderedEvent e) =>
        WriteProfiledMessage(GameMessage.Move, w =>
        {
            w.WriteUInt32(0);
            for (int i = 0; i < 2; i++)
            {
                w.WriteByte((byte)e.Player);
                w.WriteByte((byte)CardLocation.Deck);
                w.WriteCount(i == 0 ? e.PreviousSequence : e.CurrentSequence);
                w.WriteCount((int)e.Position);
            }
            w.WriteUInt32((uint)e.Reason);
            if (w.Profile == EgoApiProfile.Kcg)
            {
                w.WriteByte((byte)e.ReasonPlayer);
                w.WriteBool(false);
                w.WriteBool(e.FirstInBatch);
                w.WriteBool(false);
            }
        });

    internal void WriteSortCard(int player, IReadOnlyList<EgoCard> candidates) =>
        WriteProfiledMessage(GameMessage.SortCard, w =>
        {
            w.WriteByte((byte)player);
            w.WriteCount(candidates.Count);
            foreach (var card in candidates)
            {
                w.WriteUInt32(card.Data.Code);
                w.WriteByte((byte)card.Controller);
                w.WriteCount((int)card.Location);
                w.WriteCount(card.Sequence);
            }
        });

    public void WriteSelectCard(int player, bool cancelable, byte min, byte max, IReadOnlyList<EgoCard> candidates, GameMessage message = GameMessage.SelectCard) =>
        WriteSelectCard(player, cancelable, (int)min, max, candidates, message);

    public void WriteSelectCard(int player, bool cancelable, int min, int max, IReadOnlyList<EgoCard> candidates, GameMessage message = GameMessage.SelectCard) =>
        WriteProfiledMessage(message, w =>
        {
            w.WriteByte((byte)player);
            w.WriteBool(cancelable || (w.IsModern && min == 0));
            w.WriteCount(min);
            w.WriteCount(max);
            w.WriteSelectionList(candidates);
        });

    /// <summary>
    /// 按 <c>playerop.cpp:301</c> 格式写出 <c>MSG_SELECT_UNSELECT_CARD</c>，严格区分待选组与已选反选组。
    /// </summary>
    public void WriteSelectUnselectCard(
        int player,
        bool finishable,
        bool cancelable,
        byte min,
        byte max,
        IReadOnlyList<EgoCard> selectCards,
        IReadOnlyList<EgoCard> unselectCards) =>
        WriteSelectUnselectCard(player, finishable, cancelable, (int)min, max, selectCards, unselectCards);

    public void WriteSelectUnselectCard(
        int player,
        bool finishable,
        bool cancelable,
        int min,
        int max,
        IReadOnlyList<EgoCard> selectCards,
        IReadOnlyList<EgoCard> unselectCards) =>
        WriteProfiledMessage(GameMessage.SelectUnselect, w =>
        {
            w.WriteByte((byte)player);
            w.WriteBool(finishable);
            w.WriteBool(cancelable);
            w.WriteCount(min);
            w.WriteCount(max);
            w.WriteSelectionList(selectCards, unselect: true);
            w.WriteSelectionList(unselectCards, unselect: true);
        });

    /// <summary>
    /// 按 <c>playerop.cpp:534</c> 格式写出 <c>MSG_SELECT_TRIBUTE</c>：尾字节为 <c>release_param</c>（1 或 2），而非表示形式位掩码。
    /// </summary>
    public void WriteSelectTribute(int player, bool cancelable, byte min, byte max, IReadOnlyList<EgoCard> candidates) =>
        WriteSelectTribute(player, cancelable, (int)min, max, candidates);

    public void WriteSelectTribute(int player, bool cancelable, int min, int max, IReadOnlyList<EgoCard> candidates) =>
        WriteProfiledMessage(GameMessage.SelectTribute, w =>
        {
            w.WriteByte((byte)player);
            w.WriteBool(cancelable || (w.IsModern && min == 0));
            w.WriteCount(min);
            w.WriteCount(max);
            w.WriteCount(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                EgoCard c = candidates[i];
                byte releaseParam = c.HasActiveEffect(EgoEffectCode.TripleTribute) ? (byte)3 :
                    c.HasActiveEffect(EgoEffectCode.DoubleTribute) ? (byte)2 : (byte)1;
                w.WriteCardRef(c);
                w.WriteByte(releaseParam);
            }
        });

    public static byte[] EncodeFramedBytes(IReadOnlyList<EgoMessageFrame> frames)
    {
        int total = 0;
        for (int i = 0; i < frames.Count; i++)
            total += 4 + frames[i].RawMessage.Length;

        byte[] output = new byte[total];
        int offset = 0;
        for (int i = 0; i < frames.Count; i++)
        {
            byte[] raw = frames[i].RawMessage;
            BinaryPrimitives.WriteUInt32LittleEndian(output.AsSpan(offset, 4), (uint)raw.Length);
            offset += 4;
            raw.CopyTo(output.AsSpan(offset));
            offset += raw.Length;
        }
        return output;
    }

    private void CommitScratchFrame(GameMessage message, bool modern = false)
    {
        ReadOnlySpan<byte> frameSpan = _scratchFrame.WrittenSpan;
        byte[] raw = modern ? _modernFrame!.WrittenSpan.ToArray() : frameSpan.ToArray();
        _rawStream.Write(frameSpan);
        _frames.Add(new EgoMessageFrame(message, raw));
    }
}
