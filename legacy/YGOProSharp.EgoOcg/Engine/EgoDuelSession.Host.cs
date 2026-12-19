using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

/// <summary>队伍和控制者独立。Duelist 为零表示当前席位，正数表示该队的后备席位。</summary>
public readonly record struct EgoNewCardInfo(byte Team, byte Duelist, uint Code, byte Controller,
    CardLocation Location, uint Sequence = 0, CardPosition Position = CardPosition.FaceDownDefence);

public sealed partial class EgoDuelSession
{
    public const uint ProcessorLengthMask = 0x0FFFFFFF;
    public const uint ProcessorWaiting = 0x10000000;
    public const uint ProcessorEnd = 0x20000000;

    private IReadOnlyList<EgoMessageFrame>? _modernBatch;

    public void SetPlayerInfo(int player, int lp, int startingDraw, int drawPerTurn)
    {
        ThrowIfDisposed();
        if (player is 0 or 1)
            Duel.SetPlayerInfo(player, lp, startingDraw, drawPerTurn);
    }

    public string GetLogMessage()
    {
        ThrowIfDisposed();
        return Duel.LastLogMessage;
    }

    public EgoCard? AddCard(uint code, int owner, int controller, CardLocation location, int sequence, CardPosition position)
    {
        ThrowIfDisposed();
        if ((uint)owner > 1 || (uint)controller > 1 || sequence < 0)
            return null;
        return AddCard(new EgoNewCardInfo((byte)owner, 0, code, (byte)controller, location, (uint)sequence, position));
    }

    /// <summary>宿主指定确切位置时，目标不可用则拒绝放入，不自动改选别的格位。</summary>
    public EgoCard? AddCard(in EgoNewCardInfo info)
    {
        ThrowIfDisposed();
        if (info.Team > 1 || info.Controller > 1 || info.Sequence > int.MaxValue)
            return null;
        CardLocation location = info.Location;
        if (info.Duelist > 0)
            return location is CardLocation.Deck or CardLocation.Extra
                ? Duel.AddTeamCard(info.Code, info.Team, info.Duelist, location) : null;

        int sequence = (int)info.Sequence;
        if (location is CardLocation.MonsterZone or CardLocation.SpellZone)
        {
            if (!Duel.CheckLocation(info.Controller, location, sequence))
                return null;
            if (location == CardLocation.MonsterZone && sequence >= 5 &&
                ((Duel.Flags & EgoDuelFlags.EmZone) == 0 || !Duel.CheckLocation(1 - info.Controller, location, 11 - sequence)))
                return null;
        }
        else if (location is not (CardLocation.Deck or CardLocation.Hand or CardLocation.Grave or CardLocation.Removed or CardLocation.Extra))
            return null;

        EgoCard card = Duel.AddCard(info.Code, info.Team, info.Controller, location, sequence, info.Position);
        // new_card / OCG_DuelNewCard 原样保留宿主指定的初始表示形式，后续移动才按区域归一化。
        card.Position = info.Position;
        // 直接入场的表侧卡与场外卡启用效果。KCG 的 OCG_DuelNewCard 不赋予怪兽手续完成标记。
        if (!card.IsOnField || card.IsFaceUp)
            card.Status |= EgoCardStatus.EffectEnabled;
        if (location == CardLocation.MonsterZone && Duel.Options.Profile != EgoApiProfile.Kcg)
            card.Status |= EgoCardStatus.ProcComplete;
        return card;
    }

    public void Start()
    {
        ThrowIfDisposed();
        if (Duel.Options.Profile == EgoApiProfile.Classic)
            Duel.Start();
        else
            Duel.QueueStart();
    }

    /// <summary>经典 process 返回高位处理状态及低 28 位可读长度。GetMessageBytes 取走本批数据。</summary>
    public uint ProcessClassic()
    {
        ThrowIfDisposed();
        if (Duel.Options.Profile != EgoApiProfile.Classic)
            throw new InvalidOperationException("现代会话请使用 ProcessModern。");
        Duel.UsesClassicProcessor = true;
        EgoDuelStatus status = ProcessUntilOutput();
        uint flags = status switch
        {
            EgoDuelStatus.Awaiting => ProcessorWaiting,
            EgoDuelStatus.End => ProcessorEnd,
            _ => 0U
        };
        return flags | (uint)Duel.Messages.ByteLength;
    }

    /// <summary>现代处理状态独立于帧长度。本次输出可重复读取，下一次处理时替换。</summary>
    public EgoDuelStatus ProcessModern()
    {
        ThrowIfDisposed();
        if (Duel.Options.Profile == EgoApiProfile.Classic)
            throw new InvalidOperationException("经典会话请使用 ProcessClassic 或 Process。");
        _modernBatch = null;
        EgoDuelStatus status = ProcessUntilOutput();
        CaptureModernMessages();
        return status;
    }

    private EgoDuelStatus ProcessUntilOutput()
    {
        EgoDuelStatus status;
        do { status = Duel.StepCore(stopOnOutput: Duel.Options.Profile != EgoApiProfile.Classic); }
        while (status == EgoDuelStatus.Continue && !Duel.Messages.HasMessages);
        return status;
    }

    public byte[] GetMessageBytes()
    {
        ThrowIfDisposed();
        if (Duel.Options.Profile != EgoApiProfile.Classic)
            return GetFramedMessageBytes();
        byte[] raw = Duel.Messages.DrainRawBytes();
        Duel.Messages.Clear();
        return raw;
    }

    private IReadOnlyList<EgoMessageFrame> DrainBatch()
    {
        var frames = Duel.Messages.DrainFrames();
        Duel.Messages.Clear();
        return frames;
    }

    private void CaptureModernMessages()
    {
        var pending = DrainBatch();
        if (_modernBatch is null || _modernBatch.Count == 0)
            _modernBatch = pending;
        else if (pending.Count != 0)
            _modernBatch = [.. _modernBatch, .. pending];
    }

    public bool LoadScriptSource(string scriptName, ReadOnlySpan<byte> utf8Source)
    {
        ThrowIfDisposed();
        return Duel.LoadScriptSource(scriptName, utf8Source);
    }

    public uint QueryCount(byte team, CardLocation location) => (uint)QueryFieldCount(team, location);
}
