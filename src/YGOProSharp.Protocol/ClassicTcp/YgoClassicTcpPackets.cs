using System.Buffers.Binary;
using System.Text;
using YGOProSharp.Protocol.Framing;

namespace YGOProSharp.Protocol.ClassicTcp;

/// <summary>经典 YGOPro / MDPro3 / KoishiPro 客户端上行操作码。</summary>
public enum CtosMessage : byte
{
    Response = 0x01,
    UpdateDeck = 0x02,
    HandResult = 0x03,
    TpResult = 0x04,
    PlayerInfo = 0x10,
    CreateGame = 0x11,
    JoinGame = 0x12,
    LeaveGame = 0x13,
    Surrender = 0x14,
    TimeConfirm = 0x15,
    Chat = 0x16,
    HsToDuelist = 0x20,
    HsToObserver = 0x21,
    HsReady = 0x22,
    HsNotReady = 0x23,
    HsKick = 0x24,
    HsStart = 0x25,
    RequestField = 0x30,
}

/// <summary>经典 YGOPro / MDPro3 / KoishiPro 服务端下行操作码。</summary>
public enum StocMessage : byte
{
    GameMsg = 0x01,
    ErrorMsg = 0x02,
    SelectHand = 0x03,
    SelectTp = 0x04,
    HandResult = 0x05,
    TpResult = 0x06,
    ChangeSide = 0x07,
    WaitingSide = 0x08,
    DeckCount = 0x09,
    CreateGame = 0x11,
    JoinGame = 0x12,
    TypeChange = 0x13,
    LeaveGame = 0x14,
    DuelStart = 0x15,
    DuelEnd = 0x16,
    Replay = 0x17,
    TimeLimit = 0x18,
    Chat = 0x19,
    HsPlayerEnter = 0x20,
    HsPlayerChange = 0x21,
    HsWatchChange = 0x22,
    FieldFinish = 0x30,
}

public enum ClassicPlayerChange : byte
{
    Observe = 0x08,
    Ready = 0x09,
    NotReady = 0x0A,
    Leave = 0x0B,
}

public static class ClassicPlayerType
{
    public const byte Observer = 0x07;
    public const byte HostFlag = 0x10;
    public const short YellowSystemChat = 16;
}

public readonly record struct ClassicJoinGameRequest(short ClientVersion, uint GameId, string Password);

public readonly record struct ClassicDeckPayload(uint[] MainAndExtra, uint[] Side);

/// <summary>
/// 经典 YGOPro / MDPro3 二进制 TCP 协议编解码器（复用全仓唯一 PacketFramer）。
/// 字段布局与字节填充严格对照原版 ygopro / MDPro3 协议。
/// </summary>
public static class YgoClassicTcpPackets
{
    private static readonly Encoding Utf16Le = new UnicodeEncoding(bigEndian: false, byteOrderMark: false);

    public static string DecodeFixedUtf16(ReadOnlySpan<byte> bytes, int maxChars)
    {
        int maxBytes = Math.Min(bytes.Length, maxChars * 2);
        int end = maxBytes - (maxBytes % 2);
        for (int i = 0; i + 1 < end; i += 2)
        {
            if (bytes[i] == 0 && bytes[i + 1] == 0)
            {
                end = i;
                break;
            }
        }

        return end <= 0 ? string.Empty : Utf16Le.GetString(bytes[..end]);
    }

    public static bool TryDecodePlayerInfo(ReadOnlySpan<byte> body, out string playerName)
    {
        playerName = string.Empty;
        if (body.Length < 2) return false;
        string raw = DecodeFixedUtf16(body, maxChars: 20).Trim();
        int dollar = raw.IndexOf('$');
        if (dollar > 0) raw = raw[..dollar].Trim();
        playerName = string.IsNullOrWhiteSpace(raw) ? "Duelist" : raw;
        return true;
    }

    public static bool TryDecodeJoinGame(ReadOnlySpan<byte> body, out ClassicJoinGameRequest request)
    {
        request = default;
        if (body.Length < 8) return false;
        short version = BinaryPrimitives.ReadInt16LittleEndian(body[..2]);
        uint gameId = BinaryPrimitives.ReadUInt32LittleEndian(body.Slice(2, 4));
        // 2 字节 C++ 结构体对齐填充（body[6..8]）
        string pass = body.Length > 8 ? DecodeFixedUtf16(body[8..], maxChars: 30).Trim() : string.Empty;
        request = new ClassicJoinGameRequest(version, gameId, pass);
        return true;
    }

    public static bool TryDecodeUpdateDeck(ReadOnlySpan<byte> body, out ClassicDeckPayload deck)
    {
        deck = default;
        if (body.Length < 8) return false;
        int mainCount = BinaryPrimitives.ReadInt32LittleEndian(body[..4]);
        int sideCount = BinaryPrimitives.ReadInt32LittleEndian(body.Slice(4, 4));
        if (mainCount < 0 || mainCount > 120 || sideCount < 0 || sideCount > 30) return false;
        if (body.Length < 8 + (mainCount + sideCount) * 4) return false;

        uint[] main = new uint[mainCount];
        uint[] side = new uint[sideCount];
        int offset = 8;
        for (int i = 0; i < mainCount; i++, offset += 4)
        {
            main[i] = BinaryPrimitives.ReadUInt32LittleEndian(body.Slice(offset, 4));
        }

        for (int i = 0; i < sideCount; i++, offset += 4)
        {
            side[i] = BinaryPrimitives.ReadUInt32LittleEndian(body.Slice(offset, 4));
        }

        deck = new ClassicDeckPayload(main, side);
        return true;
    }

    public static byte[] EncodeJoinGame(
        uint lfListHash,
        byte region,
        byte mode,
        byte masterRule,
        bool noCheckDeck,
        bool noShuffleDeck,
        int startLp,
        byte startHand,
        byte drawCount,
        short timeLimit)
    {
        Span<byte> body = stackalloc byte[20];
        BinaryPrimitives.WriteUInt32LittleEndian(body[..4], lfListHash);
        body[4] = region;
        body[5] = mode;
        body[6] = masterRule;
        body[7] = noCheckDeck ? (byte)1 : (byte)0;
        body[8] = noShuffleDeck ? (byte)1 : (byte)0;
        // body[9..12] = 3 字节 C++ 结构体对齐填充
        BinaryPrimitives.WriteInt32LittleEndian(body.Slice(12, 4), startLp);
        body[16] = startHand;
        body[17] = drawCount;
        BinaryPrimitives.WriteInt16LittleEndian(body.Slice(18, 2), timeLimit);
        return PacketFramer.Encode((byte)StocMessage.JoinGame, body);
    }

    public static byte[] EncodeTypeChange(byte seatOrObserver, bool isHost)
    {
        Span<byte> body = [(byte)(seatOrObserver | (isHost ? ClassicPlayerType.HostFlag : 0))];
        return PacketFramer.Encode((byte)StocMessage.TypeChange, body);
    }

    public static byte[] EncodePlayerEnter(string playerName, byte seatIndex)
    {
        Span<byte> body = stackalloc byte[42]; // 40B UTF-16LE + 1B pos + 1B padding
        WriteFixedUtf16(body[..40], playerName, maxChars: 19);
        body[40] = seatIndex;
        body[41] = 0;
        return PacketFramer.Encode((byte)StocMessage.HsPlayerEnter, body);
    }

    public static byte[] EncodePlayerChange(byte seatIndex, ClassicPlayerChange change)
    {
        Span<byte> body = [(byte)((seatIndex << 4) | (byte)change)];
        return PacketFramer.Encode((byte)StocMessage.HsPlayerChange, body);
    }

    public static byte[] EncodeWatchChange(short spectatorCount)
    {
        Span<byte> body = stackalloc byte[2];
        BinaryPrimitives.WriteInt16LittleEndian(body, spectatorCount);
        return PacketFramer.Encode((byte)StocMessage.HsWatchChange, body);
    }

    public static byte[] EncodeDuelStart() => PacketFramer.Encode((byte)StocMessage.DuelStart, []);

    public static byte[] EncodeDuelEnd() => PacketFramer.Encode((byte)StocMessage.DuelEnd, []);

    public static byte[] EncodeGameMsg(byte messageId, ReadOnlySpan<byte> messageBody)
    {
        byte[] payload = new byte[1 + messageBody.Length];
        payload[0] = messageId;
        messageBody.CopyTo(payload.AsSpan(1));
        return PacketFramer.Encode((byte)StocMessage.GameMsg, payload);
    }

    public static byte[] EncodeMsgStart(
        byte viewerPlayerType,
        byte masterRule,
        int startLp0,
        int startLp1,
        short deck0,
        short extra0,
        short deck1,
        short extra1)
    {
        Span<byte> body = stackalloc byte[18];
        body[0] = viewerPlayerType;
        body[1] = masterRule;
        BinaryPrimitives.WriteInt32LittleEndian(body.Slice(2, 4), startLp0);
        BinaryPrimitives.WriteInt32LittleEndian(body.Slice(6, 4), startLp1);
        BinaryPrimitives.WriteInt16LittleEndian(body.Slice(10, 2), deck0);
        BinaryPrimitives.WriteInt16LittleEndian(body.Slice(12, 2), extra0);
        BinaryPrimitives.WriteInt16LittleEndian(body.Slice(14, 2), deck1);
        BinaryPrimitives.WriteInt16LittleEndian(body.Slice(16, 2), extra1);
        return EncodeGameMsg(4, body); // MSG_START = 4
    }

    public static byte[] EncodeUpdateDataMsg(byte playerTeam, byte location, ReadOnlySpan<byte> sanitizedQueryStream)
    {
        byte[] body = new byte[2 + sanitizedQueryStream.Length];
        body[0] = playerTeam;
        body[1] = location;
        sanitizedQueryStream.CopyTo(body.AsSpan(2));
        return EncodeGameMsg(6, body); // MSG_UPDATE_DATA = 6
    }

    public static byte[] EncodeTimeLimit(byte playerTeam, short secondsLeft)
    {
        Span<byte> body = stackalloc byte[4];
        body[0] = playerTeam;
        body[1] = 0;
        BinaryPrimitives.WriteInt16LittleEndian(body.Slice(2, 2), secondsLeft);
        return PacketFramer.Encode((byte)StocMessage.TimeLimit, body);
    }

    public static byte[] EncodeChat(short senderType, string message)
    {
        string safe = message.Length > 255 ? message[..255] : message;
        int charBytes = Utf16Le.GetByteCount(safe);
        byte[] body = new byte[2 + charBytes + 2];
        BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(0, 2), senderType);
        Utf16Le.GetBytes(safe, 0, safe.Length, body, 2);
        return PacketFramer.Encode((byte)StocMessage.Chat, body);
    }

    public static byte[] EncodeSystemChat(string message) => EncodeChat(ClassicPlayerType.YellowSystemChat, message);

    public static byte[] EncodeErrorMsg(byte errorType, uint code = 0)
    {
        Span<byte> body = stackalloc byte[5];
        body[0] = errorType;
        BinaryPrimitives.WriteUInt32LittleEndian(body.Slice(1, 4), code);
        return PacketFramer.Encode((byte)StocMessage.ErrorMsg, body);
    }

    private static void WriteFixedUtf16(Span<byte> dest, string text, int maxChars)
    {
        dest.Clear();
        if (string.IsNullOrEmpty(text)) return;
        ReadOnlySpan<char> slice = text.Length > maxChars ? text.AsSpan(0, maxChars) : text.AsSpan();
        Utf16Le.GetBytes(slice, dest);
    }
}
