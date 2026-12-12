using System.Buffers;
using System.Text;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

/// <summary>
/// 单局 EgoOcg 托管会话：
/// 1) 完整实现 <see cref="IDuelSession"/>，可直接无缝注入 <c>YGOProSharp.Server</c>；
/// 2) 同时暴露现代 EDO 风格 API（<see cref="Create"/>、<see cref="Duel"/>、<see cref="GetMessageFrames"/>、<see cref="LoadScriptSource(string, string)"/>）。
/// </summary>
public sealed partial class EgoDuelSession : IDuelSession
{
    private DuelMessageAnalyzer? _analyzer;
    private Action<string>? _errorHandler;
    private bool _disposed;

    public EgoDuel Duel { get; }

    public EgoDuelSession(EgoDuelOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        EgoDuelOptions wired = options with
        {
            PromptZoneSelection = options.PromptZoneSelection ?? true,
            LogHandler = (msg, type) =>
            {
                options.LogHandler?.Invoke(msg, type);
                if (type == EgoLogType.Error)
                    _errorHandler?.Invoke(msg);
            }
        };
        Duel = new EgoDuel(wired);
    }

    public static EgoDuelSession Create(EgoDuelOptions options) => new(options);

    public void SetAnalyzer(DuelMessageAnalyzer analyzer) => _analyzer = analyzer;

    public void SetErrorHandler(Action<string> errorHandler) => _errorHandler = errorHandler;

    public void InitPlayers(int startLp, int startHand, int drawCount)
    {
        ThrowIfDisposed();
        Duel.SetPlayerInfo(0, startLp, startHand, drawCount);
        Duel.SetPlayerInfo(1, startLp, startHand, drawCount);
    }

    public void AddCard(int cardId, int owner, CardLocation location)
    {
        ThrowIfDisposed();
        AddCard((uint)cardId, owner, owner, location, 0, CardPosition.FaceDownDefence);
    }

    public void AddTagCard(int cardId, int owner, CardLocation location)
    {
        ThrowIfDisposed();
        if ((uint)owner < 2)
            AddCard(new EgoNewCardInfo((byte)owner, 1, (uint)cardId, (byte)owner, location));
    }

    public void Start(int options)
    {
        ThrowIfDisposed();
        Duel.StartClassic((uint)options);
    }

    public void Start(EgoDuelFlags flags)
    {
        ThrowIfDisposed();
        int rule = EgoDuelRuleset.InferMasterRule(flags);
        if (Duel.Options.Profile == EgoApiProfile.Classic)
            Duel.Start(flags, rule);
        else
            Duel.QueueStart(flags, rule);
    }

    public EgoDuelStatus StepDirect()
    {
        ThrowIfDisposed();
        _modernBatch = null;
        return Duel.Step();
    }

    public IReadOnlyList<EgoMessageFrame> GetMessageFrames()
    {
        ThrowIfDisposed();
        if (Duel.Options.Profile == EgoApiProfile.Classic)
            return DrainBatch();
        CaptureModernMessages();
        return _modernBatch!.Select(static frame => new EgoMessageFrame(frame.MessageType, [.. frame.RawMessage])).ToArray();
    }

    public byte[] GetFramedMessageBytes()
    {
        ThrowIfDisposed();
        if (Duel.Options.Profile == EgoApiProfile.Classic)
            return EgoMessageBuffer.EncodeFramedBytes(DrainBatch());
        CaptureModernMessages();
        return EgoMessageBuffer.EncodeFramedBytes(_modernBatch!);
    }

    public int Process()
    {
        ThrowIfDisposed();

        while (true)
        {
            EgoDuelStatus status = Duel.Step();
            byte[] raw = Duel.Messages.DrainRawBytes();
            _ = Duel.Messages.DrainFrames();

            bool isEnd = status == EgoDuelStatus.End || Duel.IsEnded;
            if (raw.Length > 0)
            {
                if (_analyzer is null)
                    return isEnd ? 2 : 1;

                int result = HandleMessages(raw);
                if (result != 0)
                    return isEnd && result == 1 ? 2 : result;
                if (isEnd)
                    return 2;
            }
            else if (isEnd)
            {
                return 2;
            }
            else if (status == EgoDuelStatus.Awaiting)
            {
                return 1;
            }
        }
    }

    public void SetResponse(int response)
    {
        ThrowIfDisposed();
        Duel.SetResponse(response);
    }

    public void SetResponse(ReadOnlySpan<byte> response)
    {
        ThrowIfDisposed();
        Duel.SetResponse(response);
    }

    public int QueryFieldCount(int player, CardLocation location)
    {
        ThrowIfDisposed();
        return Duel.QueryFieldCount(player, location);
    }

    public int QueryFieldCard(int player, CardLocation location, Span<byte> destination, int flag = 0xFFFFFF & ~(int)Query.ReasonCard, bool useCache = false)
    {
        ThrowIfDisposed();
        return Duel.QueryFieldCard(player, location, destination, (uint)flag, useCache);
    }

    public int QueryCard(int player, int location, int sequence, Span<byte> destination, int flag = 0xFFFFFF & ~(int)Query.ReasonCard, bool useCache = false)
    {
        ThrowIfDisposed();
        return Duel.QueryCard(player, (CardLocation)location, sequence, destination, (uint)flag, useCache);
    }

    public int QueryFieldInfo(Span<byte> destination)
    {
        ThrowIfDisposed();
        return Duel.QueryFieldInfo(destination);
    }

    public byte[] QueryCardTlv(
        int player,
        CardLocation location,
        int sequence,
        Protocol.EgoTlvQueryTag mask = Protocol.EgoTlvQueryTag.All,
        Protocol.EgoQueryViewer viewer = Protocol.EgoQueryViewer.OmniscientReplay)
    {
        ThrowIfDisposed();
        return Duel.QueryCardTlv(player, location, sequence, mask, viewer);
    }

    public int PreloadScript(string scriptName)
    {
        ThrowIfDisposed();
        return Duel.LoadScript(scriptName) ? 1 : 0;
    }

    public bool LoadScriptSource(string scriptName, string sourceText)
    {
        ThrowIfDisposed();
        return Duel.LoadScriptSource(scriptName, Encoding.UTF8.GetBytes(sourceText));
    }

    public void End() => Dispose();

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _modernBatch = null;
        Duel.Dispose();
    }

    private int HandleMessages(ReadOnlyMemory<byte> raw)
    {
        SequenceReader<byte> reader = new(new ReadOnlySequence<byte>(raw));
        while (!reader.End)
        {
            if (!reader.TryRead(out byte messageId))
                throw new EndOfStreamException("EgoOcg message ended before message id.");

            GameMessage message = (GameMessage)messageId;
            ReadOnlyMemory<byte> body = raw[(int)reader.Consumed..];

            int result = _analyzer?.Invoke(message, ref reader, body) ?? -1;
            if (result != 0)
                return result;
        }
        return 0;
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
