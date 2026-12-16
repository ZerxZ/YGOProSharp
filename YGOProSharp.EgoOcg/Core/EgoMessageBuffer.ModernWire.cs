using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Protocol;

namespace YGOProSharp.EgoOcg.Core;

public sealed partial class EgoMessageBuffer
{
    // KCG 私有编号 200 与经典 DuelWinner 重叠，禁止写到经典消息流。
    private const GameMessage KcgChange = (GameMessage)200;
    private const GameMessage KcgPicChange = (GameMessage)201;

    private void CommitKcgFrame(GameMessage message) =>
        _frames.Add(new EgoMessageFrame(message, _modernFrame!.WrittenSpan.ToArray()));

    /// <summary>KCG 计数通知只存在于现代流，不能被旧版分析器误读成换人。</summary>
    public void WriteMoveTurnCount(int player)
    {
        if (Profile != EgoApiProfile.Kcg) return;
        var writer = BeginModernFrame(GameMessage.NewTurn);
        writer.WriteInt32(player | 2);
        CommitKcgFrame(GameMessage.NewTurn);
    }

    /// <summary>KCG 的卡面数据变更与实体替换共享前缀，只有实体替换携带额外关联信息。</summary>
    public void WriteEntityChange(EgoCard card, bool dataOnly = true, EgoCard? realCard = null)
    {
        if (Profile != EgoApiProfile.Kcg) return;
        var writer = BeginModernFrame(KcgChange);
        EgoCardData data = card.Data;
        writer.WriteUInt32(data.Code);
        writer.WriteLocation(card);
        // KCG 内部为有序集合。此消息只容纳最小的四个不同系列码。
        ulong packed = 0;
        int shift = 0;
        foreach (ushort code in data.SetCodes.Distinct().Order().Take(4))
        {
            packed |= (ulong)code << shift;
            shift += 16;
        }
        writer.WriteUInt64(packed);
        writer.WriteUInt32(data.Type);
        writer.WriteUInt32(data.Level);
        writer.WriteUInt32(data.Attribute);
        writer.WriteUInt64((ulong)data.Race);
        writer.WriteInt32(data.Attack);
        writer.WriteInt32(data.Defense);
        writer.WriteUInt32(data.LScale);
        writer.WriteUInt32(data.RScale);
        writer.WriteUInt32(data.LinkMarker);
        writer.WriteBool(dataOnly);
        if (!dataOnly)
        {
            writer.WriteUInt32(data.RealCode);
            writer.WriteUInt32(data.EffCode);
            writer.WriteUInt32(data.NameCode);
            if (realCard is not null) writer.WriteLocation(realCard);
        }
        CommitKcgFrame(KcgChange);
    }

    public void WritePictureChange(EgoCard card)
    {
        if (Profile != EgoApiProfile.Kcg) return;
        var writer = BeginModernFrame(KcgPicChange);
        writer.WriteUInt32(card.Data.PicCode);
        writer.WriteLocation(card);
        CommitKcgFrame(KcgPicChange);
    }

    public void WriteReloadField(EgoDuel duel)
    {
        // 经典查询含消息 ID，现代查询只返回消息体。
        _scratchFrame.Clear();
        int length = duel.QueryFieldInfo(_scratchFrame.GetSpan(checked(128 + 15 * duel.CurrentChain.Count)));
        _scratchFrame.Advance(length);
        if (Profile != EgoApiProfile.Classic)
            BeginModernFrame(GameMessage.ReloadField).WriteBytes(duel.QueryField());
        CommitScratchFrame(GameMessage.ReloadField, Profile != EgoApiProfile.Classic);
    }
}

public readonly ref partial struct EgoBinaryWriter
{
    /// <summary>经典位置是压缩的 4 字节。现代位置以 32 位保存槽号与表示形式或素材序号。</summary>
    internal void WriteLocation(EgoCard? card)
    {
        if (!IsModern)
        {
            WriteUInt32(card?.GetInfoLocation() ?? 0);
            return;
        }
        EgoCard? host = card?.OverlayTarget;
        EgoCard? source = host ?? card;
        WriteByte((byte)(source?.Controller ?? 0));
        WriteByte((byte)((source?.Location ?? 0) | (host is null ? 0 : CardLocation.Overlay)));
        WriteInt32(source?.Sequence ?? 0);
        WriteInt32(host is null ? (int)(card?.Position ?? 0) : card!.Sequence);
    }

    // 移动事件包含历史位置，生成器的低层消息也可能只有压缩位置。
    // 仅当实例与快照吻合时，从实例补全经典单字节序号丢失的高位。
    private void WriteSnapshot(uint packed, EgoCard? card, bool previous = false)
    {
        if (!previous && card is not null && card.GetInfoLocation() == packed)
        {
            WriteLocation(card);
            return;
        }
        byte controller = (byte)packed;
        byte location = (byte)(packed >> 8);
        int sequence = (byte)(packed >> 16);
        int position = (byte)(packed >> 24);
        if (previous && card is not null && packed != 0)
        {
            if ((location & (byte)CardLocation.Overlay) != 0)
            {
                if (card.PreviousLocation == CardLocation.Overlay && (byte)card.PreviousSequence == position)
                    position = card.PreviousSequence;
            }
            else if (card.PreviousController == controller && (byte)card.PreviousLocation == location &&
                     (byte)card.PreviousSequence == sequence)
                sequence = card.PreviousSequence;
        }
        WriteByte(controller);
        WriteByte(location);
        WriteInt32(sequence);
        WriteInt32(position);
    }

    internal void WriteCardsWithPositions(IReadOnlyList<EgoCard> cards)
    {
        for (int i = 0; i < cards.Count; i++)
        {
            EgoCard card = cards[i];
            if (IsModern)
            {
                WriteUInt32(card.Data.Code);
                WriteUInt32((uint)card.Position);
            }
            else
                WriteUInt32(card.Data.Code | (card.IsFaceUp ? 0x80000000U : 0U));
        }
    }

    internal int WriteSelectionList(IReadOnlyList<EgoCard> cards, int player, int deckIndex = 0)
    {
        int count = IsModern ? cards.Count : Math.Min(byte.MaxValue, cards.Count);
        WriteCount(count);
        for (int i = 0; i < count; i++)
        {
            EgoCard card = cards[i];
            WriteUInt32(card.Data.Code);
            if (!IsModern && EgoClassicSelection.HideSequence(card, player))
            {
                WriteByte((byte)card.Controller);
                WriteByte((byte)CardLocation.Deck);
                WriteByte((byte)deckIndex++);
                WriteByte((byte)card.Position);
            }
            else
                WriteLocation(card);
        }
        return deckIndex;
    }

    private static ulong Description(EgoEffect effect) =>
        effect.ExtendedDescription != 0 ? effect.ExtendedDescription : effect.Description;

    internal void WriteEffectDetails(EgoEffect effect)
    {
        WriteUInt64(Description(effect));
        // 0 正常发动，1 场外效果直接结算，2 重置非动作效果。
        // 手写 C# 效果可能没有经过 SetOfficialType，需补认该方法自动设置的 Actions 位。
        bool action = ((uint)effect.Type & 0x0ff8U) != 0;
        WriteByte(effect.IsHasProperty(EgoEffectFlag.FieldOnly) ? (byte)1 : action ? (byte)0 : (byte)2);
    }

    /// <summary>只编码布局不同的固定消息。返回 false 时直接复用生成器产物。</summary>
    internal bool TryWriteFixedBody<T>(in T message, byte turnPlayer, EgoCard? card, EgoCard? other,
        EgoChainLink? link, ulong? wideValue, bool firstInBatch) where T : struct, IEgoWireMessage
    {
        bool kcg = Profile == EgoApiProfile.Kcg;
        switch (message)
        {
            case EgoNewPhaseWireMessage phase when kcg:
                WriteUInt16(phase.Phase);
                WriteByte(turnPlayer);
                break;
            case EgoHintWireMessage hint:
                WriteByte(hint.HintType);
                WriteByte(hint.Player);
                WriteUInt64(wideValue ?? hint.Data);
                break;
            case EgoDamageWireMessage damage when kcg:
                WriteByte(damage.Player);
                WriteInt32(damage.Amount);
                WriteUInt32((uint)(wideValue ?? 0));
                break;
            case EgoSelectYesNoWireMessage yesNo:
                WriteByte(yesNo.Player);
                WriteUInt64(wideValue ?? yesNo.Description);
                break;
            case EgoSelectPositionWireMessage position:
                WriteByte(position.Player);
                WriteUInt32(card?.Data.Code ?? position.Code);
                WriteByte(position.AllowedPositions);
                if (kcg) WriteLocation(card);
                break;
            case EgoEquipWireMessage equip:
                WriteSnapshot(equip.EquipInfoLocation, card);
                WriteSnapshot(equip.TargetInfoLocation, other);
                break;
            case EgoMoveWireMessage move:
                WriteUInt32(card?.Data.Code ?? move.Code);
                WriteSnapshot(move.PreviousInfoLocation, card, previous: true);
                WriteSnapshot(move.CurrentInfoLocation, card);
                WriteUInt32((uint)move.Reason);
                if (kcg)
                {
                    WriteByte((byte)(card?.ReasonPlayer ?? 2));
                    WriteBool(card is { IsInPendulumZone: true, PreviousInPendulumZone: false });
                    WriteBool(firstInBatch);
                    const EgoEffectCode oricaSpellZone = (EgoEffectCode)2006;
                    const EgoEffectCode sanctMonsterZone = (EgoEffectCode)2008;
                    bool spellZone = (byte)(move.CurrentInfoLocation >> 8) == (byte)CardLocation.SpellZone;
                    WriteBool((spellZone && card?.HasActiveEffect(oricaSpellZone) != true) ||
                              card?.HasActiveEffect(sanctMonsterZone) == true);
                }
                break;
            case EgoPosChangeWireMessage change:
                // 表示形式变更的序号、新旧表示仍然是单字节。
                WriteUInt32(card?.Data.Code ?? change.Code);
                WriteByte(change.Controller);
                WriteByte(change.Location);
                WriteByte(change.Sequence);
                WriteByte(change.PreviousPosition);
                WriteByte(change.CurrentPosition);
                break;
            case EgoSetWireMessage set:
                WriteUInt32(card?.Data.Code ?? set.Code);
                WriteSnapshot(set.InfoLocation, card);
                if (kcg)
                {
                    WriteByte((byte)set.InfoLocation);
                    WriteByte((byte)(set.InfoLocation >> 8) == (byte)CardLocation.MonsterZone ? (byte)1 : (byte)2);
                }
                break;
            case EgoSummoningWireMessage summon:
                WriteSummon(summon.Code, summon.InfoLocation, card, false);
                break;
            case EgoFlipSummoningWireMessage flip:
                WriteSummon(flip.Code, flip.InfoLocation, card, false);
                break;
            case EgoSpSummoningWireMessage special:
                WriteSummon(special.Code, special.InfoLocation, card, true);
                break;
            case EgoAttackWireMessage attack:
                WriteSnapshot(attack.AttackerInfoLocation, card);
                WriteSnapshot(attack.TargetInfoLocation, other);
                break;
            case EgoBattleWireMessage battle:
                WriteSnapshot(battle.AttackerInfoLocation, card);
                WriteInt32(battle.AttackerAttack);
                WriteInt32(battle.AttackerDefense);
                WriteBool(battle.AttackerDestroyed);
                WriteSnapshot(battle.DefenderInfoLocation, other);
                WriteInt32(battle.DefenderAttack);
                WriteInt32(battle.DefenderDefense);
                WriteBool(battle.DefenderDestroyed);
                break;
            case EgoChainingWireMessage chain:
                WriteUInt32(card?.Data.Code ?? chain.Code);
                WriteSnapshot(chain.InfoLocation, card);
                WriteByte(chain.TriggerPlayer);
                WriteByte(chain.Location);
                WriteInt32(link?.TriggerSequence ?? chain.Sequence);
                WriteUInt64(link is null ? chain.Description : Description(link.Effect));
                WriteInt32(link?.ChainNumber ?? chain.ChainNumber);
                if (kcg) WriteBool(card?.IsInPendulumZone == true);
                break;
            default:
                return false;
        }
        return true;
    }

    private void WriteSummon(uint code, uint location, EgoCard? card, bool special)
    {
        bool hidden = special && ((location >> 24) & (uint)CardPosition.FaceDown) != 0;
        WriteUInt32(hidden ? 0U : card?.Data.Code ?? code);
        WriteSnapshot(location, card);
        if (Profile != EgoApiProfile.Kcg) return;
        if (special) WriteUInt32((uint)(card?.SummonType ?? EgoSummonType.Special));
        WriteByte((byte)(card?.SummonPlayer ?? (byte)location));
        if (special) WriteBool(card?.GetFlagEffect(1295111) > 0);
    }
}
