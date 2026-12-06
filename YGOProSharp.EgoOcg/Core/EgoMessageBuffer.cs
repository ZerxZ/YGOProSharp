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
public readonly ref struct EgoBinaryWriter(ArrayBufferWriter<byte> buffer)
{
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

    public void WriteBytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty)
            return;
        bytes.CopyTo(buffer.GetSpan(bytes.Length));
        buffer.Advance(bytes.Length);
    }

    public void WriteCardRefList(IReadOnlyList<EgoCard> cards)
    {
        WriteByte((byte)cards.Count);
        for (int i = 0; i < cards.Count; i++)
        {
            EgoCard card = cards[i];
            WriteUInt32(card.Code);
            WriteByte((byte)card.Controller);
            WriteByte((byte)card.Location);
            WriteByte((byte)card.Sequence);
        }
    }

    public void WriteEffectRefList(IReadOnlyList<EgoEffect> effects)
    {
        WriteByte((byte)effects.Count);
        for (int i = 0; i < effects.Count; i++)
        {
            EgoEffect eff = effects[i];
            WriteUInt32(eff.Handler.Code);
            WriteByte((byte)eff.Handler.Controller);
            WriteByte((byte)eff.Handler.Location);
            WriteByte((byte)eff.Handler.Sequence);
            WriteUInt32(eff.Description);
        }
    }
}

/// <summary>
/// 双模式线协议编码器：固定结构消息统一走 Roslyn 生成的 <see cref="IEgoWireMessage"/> 泛型零分配编解码；
/// 同步维护经典 YGOPro 原始字节流与 EDO 风格分帧列表。
/// </summary>
public sealed class EgoMessageBuffer
{
    private readonly ArrayBufferWriter<byte> _rawStream = new(1024);
    private readonly ArrayBufferWriter<byte> _scratchFrame = new(128);
    private readonly List<EgoMessageFrame> _frames = [];

    public int ByteLength => _rawStream.WrittenCount;
    public bool HasMessages => _rawStream.WrittenCount > 0;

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

    public void WriteWireMessage<T>(in T message) where T : struct, IEgoWireMessage
    {
        _scratchFrame.Clear();
        EgoBinaryWriter writer = new(_scratchFrame);
        writer.WriteByte((byte)message.MessageType);
        message.WriteBody(writer);
        CommitScratchFrame(message.MessageType);
    }

    public void WriteMessage(GameMessage message, BodyWriter writeBody)
    {
        _scratchFrame.Clear();
        EgoBinaryWriter writer = new(_scratchFrame);
        writer.WriteByte((byte)message);
        writeBody(writer);
        CommitScratchFrame(message);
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

    public void WriteShuffleHand(int player, IReadOnlyList<EgoCard> handCards) => WriteMessage(GameMessage.ShuffleHand, w =>
    {
        w.WriteByte((byte)player);
        w.WriteByte((byte)handCards.Count);
        for (int i = 0; i < handCards.Count; i++)
            w.WriteUInt32(handCards[i].Code);
    });

    public void WriteShuffleExtra(int player, IReadOnlyList<EgoCard> extraCards) => WriteMessage(GameMessage.ShuffleExtra, w =>
    {
        w.WriteByte((byte)player);
        w.WriteByte((byte)extraCards.Count);
        for (int i = 0; i < extraCards.Count; i++)
            w.WriteUInt32(extraCards[i].Code);
    });

    public void WriteHint(byte hintType, int player, uint data) =>
        WriteWireMessage(new EgoHintWireMessage(hintType, (byte)player, data));

    public void WriteConfirmCards(int player, IReadOnlyList<EgoCard> cards, bool skipPanel = false) => WriteMessage(GameMessage.ConfirmCards, w =>
    {
        w.WriteByte((byte)player);
        w.WriteBool(skipPanel);
        w.WriteCardRefList(cards);
    });

    public void WriteEquip(EgoCard equipCard, EgoCard targetCard) =>
        WriteWireMessage(new EgoEquipWireMessage(equipCard.GetInfoLocation(), targetCard.GetInfoLocation()));

    public void WriteBecomeTarget(IReadOnlyList<EgoCard> targets) => WriteMessage(GameMessage.BecomeTarget, w =>
    {
        w.WriteByte((byte)targets.Count);
        for (int i = 0; i < targets.Count; i++)
            w.WriteUInt32(targets[i].GetInfoLocation());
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
        WriteMessage(GameMessage.TagSwap, w =>
        {
            w.WriteByte((byte)player);
            w.WriteByte((byte)Math.Min(255, mainCount));
            w.WriteByte((byte)Math.Min(255, extraCards.Count));
            w.WriteByte((byte)Math.Min(255, pendulumCount));
            w.WriteByte((byte)Math.Min(255, handCards.Count));
            w.WriteUInt32(topDeckCode);
            for (int i = 0; i < handCards.Count; i++)
                w.WriteUInt32(handCards[i].Code | (handCards[i].IsFaceUp ? 0x80000000U : 0U));
            for (int i = 0; i < extraCards.Count; i++)
                w.WriteUInt32(extraCards[i].Code | (extraCards[i].IsFaceUp ? 0x80000000U : 0U));
        });

    public void WriteDraw(int player, IReadOnlyList<EgoCard> drawnCards) => WriteMessage(GameMessage.Draw, w =>
    {
        w.WriteByte((byte)player);
        w.WriteByte((byte)drawnCards.Count);
        for (int i = 0; i < drawnCards.Count; i++)
            w.WriteUInt32(drawnCards[i].Code | (drawnCards[i].IsFaceUp ? 0x80000000U : 0U));
    });

    public void WriteMove(EgoCard card, uint prevInfoLoc, uint currInfoLoc, EgoReason reason) =>
        WriteWireMessage(new EgoMoveWireMessage(card.Code, prevInfoLoc, currInfoLoc, reason));

    public void WritePosChange(EgoCard card, CardPosition prevPos, CardPosition newPos) =>
        WriteWireMessage(new EgoPosChangeWireMessage(card.Code, (byte)card.Controller, (byte)card.Location, (byte)card.Sequence, (byte)prevPos, (byte)newPos));

    public void WriteSet(EgoCard card) =>
        WriteWireMessage(new EgoSetWireMessage(card.Code, card.GetInfoLocation()));

    public void WriteSummoning(GameMessage summonMsg, EgoCard card)
    {
        switch (summonMsg)
        {
            case GameMessage.SpSummoning:
                WriteWireMessage(new EgoSpSummoningWireMessage(card.Code, card.GetInfoLocation()));
                break;
            case GameMessage.FlipSummoning:
                WriteWireMessage(new EgoFlipSummoningWireMessage(card.Code, card.GetInfoLocation()));
                break;
            default:
                WriteWireMessage(new EgoSummoningWireMessage(card.Code, card.GetInfoLocation()));
                break;
        }
    }

    public void WriteDamage(int player, int amount) =>
        WriteWireMessage(new EgoDamageWireMessage((byte)player, amount));

    public void WriteRecover(int player, int amount) =>
        WriteWireMessage(new EgoRecoverWireMessage((byte)player, amount));

    public void WriteLpUpdate(int player, int newLp) =>
        WriteWireMessage(new EgoLpUpdateWireMessage((byte)player, newLp));

    public void WritePayLpCost(int player, int cost) =>
        WriteWireMessage(new EgoPayLpCostWireMessage((byte)player, cost));

    public void WriteAttack(EgoCard attacker, EgoCard? target) =>
        WriteWireMessage(new EgoAttackWireMessage(attacker.GetInfoLocation(), target?.GetInfoLocation() ?? 0U));

    public void WriteBattle(EgoCard attacker, int atkA, int defA, bool attackerDestroyed, EgoCard? target, int atkD, int defD, bool defenderDestroyed) =>
        WriteWireMessage(new EgoBattleWireMessage(
            attacker.GetInfoLocation(),
            atkA,
            defA,
            attackerDestroyed,
            target?.GetInfoLocation() ?? 0U,
            target is not null ? atkD : 0,
            target is not null ? defD : 0,
            target is not null && defenderDestroyed));

    public void WriteChaining(EgoChainLink link) =>
        WriteWireMessage(new EgoChainingWireMessage(
            link.TriggerCode != 0 ? link.TriggerCode : link.Handler.Code,
            link.Handler.GetInfoLocation(),
            (byte)link.TriggerController,
            (byte)link.TriggerLocation,
            (byte)link.TriggerSequence,
            link.Effect.Description,
            (byte)link.ChainNumber));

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

    public void WriteSelectOption(int player, IReadOnlyList<uint> optionDescriptions) => WriteMessage(GameMessage.SelectOption, w =>
    {
        w.WriteByte((byte)player);
        w.WriteByte((byte)optionDescriptions.Count);
        for (int i = 0; i < optionDescriptions.Count; i++)
            w.WriteUInt32(optionDescriptions[i]);
    });

    public void WriteSelectPosition(int player, uint code, CardPosition allowedPositions) =>
        WriteWireMessage(new EgoSelectPositionWireMessage((byte)player, code, (byte)allowedPositions));

    public void WriteSelectPlace(int player, byte count, uint disabledZoneMask, bool isDisableField = false) =>
        WriteMessage(isDisableField ? GameMessage.SelectDisfield : GameMessage.SelectPlace, w =>
        {
            w.WriteByte((byte)player);
            w.WriteByte(count);
            w.WriteUInt32(disabledZoneMask);
        });

    public void WriteSelectIdleCmd(EgoIdlePrompt prompt) => WriteMessage(GameMessage.SelectIdleCmd, w =>
    {
        w.WriteByte((byte)prompt.Player);
        w.WriteCardRefList(prompt.Summonable);
        w.WriteCardRefList(prompt.SpSummonable);
        w.WriteCardRefList(prompt.Reposable);
        w.WriteCardRefList(prompt.MonsterSetable);
        w.WriteCardRefList(prompt.SpellTrapSetable);
        w.WriteEffectRefList(prompt.Activatable);
        w.WriteBool(prompt.CanEnterBattle);
        w.WriteBool(prompt.CanEnterEnd);
        w.WriteByte(0);
    });

    public void WriteSelectBattleCmd(EgoBattlePrompt prompt) => WriteMessage(GameMessage.SelectBattleCmd, w =>
    {
        w.WriteByte((byte)prompt.Player);
        w.WriteEffectRefList(prompt.Activatable);

        w.WriteByte((byte)prompt.Attackable.Count);
        for (int i = 0; i < prompt.Attackable.Count; i++)
        {
            EgoAttackCandidate candidate = prompt.Attackable[i];
            EgoCard card = candidate.Card;
            w.WriteUInt32(card.Code);
            w.WriteByte((byte)card.Controller);
            w.WriteByte((byte)card.Location);
            w.WriteByte((byte)card.Sequence);
            w.WriteBool(candidate.CanDirectAttack);
        }

        w.WriteBool(prompt.CanEnterMain2);
        w.WriteBool(prompt.CanEnterEnd);
    });

    public void WriteSelectChain(int player, IReadOnlyList<EgoEffect> chainable) => WriteMessage(GameMessage.SelectChain, w =>
    {
        w.WriteByte((byte)player);
        w.WriteByte((byte)chainable.Count);
        w.WriteByte(0);
        w.WriteUInt32(0U);
        w.WriteUInt32(0U);
        for (int i = 0; i < chainable.Count; i++)
        {
            EgoEffect eff = chainable[i];
            w.WriteByte(0);
            w.WriteByte((eff.Type & (EgoEffectType.TriggerForced | EgoEffectType.QuickForced)) != 0 ? (byte)1 : (byte)0);
            w.WriteUInt32(eff.Handler.Code);
            w.WriteUInt32(eff.Handler.GetInfoLocation());
            w.WriteUInt32(eff.Description);
        }
    });

    public void WriteSelectCard(int player, bool cancelable, byte min, byte max, IReadOnlyList<EgoCard> candidates, GameMessage message = GameMessage.SelectCard) =>
        WriteMessage(message, w =>
        {
            w.WriteByte((byte)player);
            w.WriteBool(cancelable);
            w.WriteByte(min);
            w.WriteByte(max);
            w.WriteByte((byte)candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                EgoCard c = candidates[i];
                w.WriteUInt32(c.Code);
                w.WriteUInt32(c.GetInfoLocation());
            }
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
        WriteMessage(GameMessage.SelectUnselect, w =>
        {
            int c1 = Math.Min(byte.MaxValue, selectCards.Count);
            int c2 = Math.Min(byte.MaxValue, unselectCards.Count);
            w.WriteByte((byte)player);
            w.WriteBool(finishable);
            w.WriteBool(cancelable);
            w.WriteByte(min);
            w.WriteByte(max);
            w.WriteByte((byte)c1);
            for (int i = 0; i < c1; i++)
            {
                EgoCard c = selectCards[i];
                w.WriteUInt32(c.Data.Code != 0 ? c.Data.Code : c.Code);
                w.WriteUInt32(c.GetInfoLocation());
            }
            w.WriteByte((byte)c2);
            for (int i = 0; i < c2; i++)
            {
                EgoCard c = unselectCards[i];
                w.WriteUInt32(c.Data.Code != 0 ? c.Data.Code : c.Code);
                w.WriteUInt32(c.GetInfoLocation());
            }
        });

    /// <summary>
    /// 按 <c>playerop.cpp:534</c> 格式写出 <c>MSG_SELECT_TRIBUTE</c>：尾字节为 <c>release_param</c>（1 或 2），而非表示形式位掩码。
    /// </summary>
    public void WriteSelectTribute(int player, bool cancelable, byte min, byte max, IReadOnlyList<EgoCard> candidates) =>
        WriteMessage(GameMessage.SelectTribute, w =>
        {
            w.WriteByte((byte)player);
            w.WriteBool(cancelable);
            w.WriteByte(min);
            w.WriteByte(max);
            w.WriteByte((byte)candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                EgoCard c = candidates[i];
                byte releaseParam = c.HasActiveEffect(EgoEffectCode.DoubleTribute) ? (byte)2 : (byte)1;
                w.WriteUInt32(c.Code);
                w.WriteByte((byte)c.Controller);
                w.WriteByte((byte)c.Location);
                w.WriteByte((byte)c.Sequence);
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

    private void CommitScratchFrame(GameMessage message)
    {
        ReadOnlySpan<byte> frameSpan = _scratchFrame.WrittenSpan;
        byte[] raw = frameSpan.ToArray();
        _rawStream.Write(frameSpan);
        _frames.Add(new EgoMessageFrame(message, raw));
    }
}
