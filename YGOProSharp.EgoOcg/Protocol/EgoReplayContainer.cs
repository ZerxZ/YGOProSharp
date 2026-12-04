using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Protocol;

/// <summary>
/// 扩展双层回放头能力标志（对齐 EDOPro <c>REPLAY_*</c> 语义）。
/// </summary>
[Flags]
public enum EgoReplayFlags : uint
{
    None = 0,
    Compressed = 0x1U,
    Tag = 0x2U,
    SingleMode = 0x8U,
    Lua64 = 0x10U,
    NewReplay = 0x20U,
    HandTest = 0x40U,
    DirectSeed = 0x80U,
    DuelFlag64 = 0x100U,
    ExtendedHeader = 0x200U
}

/// <summary>
/// 72 字节扩展回放文件头（32 字节兼容基头 + 40 字节 256-bit Xoshiro256** 种子扩展头）。
/// </summary>
public sealed record EgoExtendedReplayHeader
{
    public const uint YrpxMagic = 0x58707279U; // "yrpX"
    public const uint Yrp1Magic = 0x31707279U; // "yrp1"
    public const byte EmbeddedYrp1MessageId = 231; // OLD_REPLAY_MODE
    public const ulong CurrentExtendedHeaderVersion = 1UL;

    public uint Magic { get; init; } = YrpxMagic;
    public uint Version { get; init; } = 0x1360U;
    public EgoReplayFlags Flags { get; init; } = EgoReplayFlags.NewReplay | EgoReplayFlags.Lua64 | EgoReplayFlags.DuelFlag64 | EgoReplayFlags.ExtendedHeader;
    public uint Timestamp { get; init; }
    public uint UncompressedSize { get; init; }
    public uint Hash { get; init; }
    public byte[] Props { get; init; } = new byte[8];
    public ulong HeaderVersion { get; init; } = CurrentExtendedHeaderVersion;
    public ulong[] Seed { get; init; } = [0, 0, 0, 0];
}

public sealed record EgoReplayDeckEntry(
    string PlayerName,
    IReadOnlyList<uint> MainDeck,
    IReadOnlyList<uint> ExtraDeck);

/// <summary>
/// 嵌于 <c>YRPX</c> 尾部的确定性输入层 <c>YRP1</c> 载荷：保留开局规则、任意人数队伍卡组与玩家响应，
/// 用于脱离对局回放时的卡组导出与回归重放仿真。
/// </summary>
public sealed record EgoYrp1Payload(
    IReadOnlyList<EgoReplayDeckEntry> Team0,
    IReadOnlyList<EgoReplayDeckEntry> Team1,
    int StartLp,
    int StartHand,
    int DrawCount,
    EgoDuelFlags DuelFlags,
    IReadOnlyList<uint> CustomRuleCards,
    IReadOnlyList<byte[]> Responses);

/// <summary>
/// 双层混合回放容器（参考 EDOPro <c>YRPX</c> + 内嵌 <c>YRP1</c> 架构 clean-room 实现）：
/// - 外层 <c>YRPX</c> 记录全知消息流 <c>[u8 msg][u32 len][payload]</c>，回放播放不依赖脚本/引擎版本，永不同步失真；
/// - 内层以合成帧 <c>OLD_REPLAY_MODE (231)</c> 嵌入 <see cref="EgoYrp1Payload"/>，完整保留种子、双方多队员卡组与输入响应；
/// - 压缩使用标准 .NET <see cref="DeflateStream"/>，保持零原生 / 零第三方压缩库依赖，并内置防解压炸弹上限校验。
/// </summary>
public sealed class EgoYrpxReplay
{
    private const int BaseHeaderSize = 32;
    private const int ExtendedTailSize = 40; // u64 headerVersion + 4 * u64 seed
    private const int MaxUncompressedBytes = 16 * 1024 * 1024; // 16 MiB 防 Zip-Bomb 上限
    private const byte DeflateCodecTag = 0xDF;

    public EgoExtendedReplayHeader Header { get; }
    public IReadOnlyList<EgoMessageFrame> StreamFrames { get; }
    public EgoYrp1Payload? EmbeddedYrp1 { get; }

    public EgoYrpxReplay(
        EgoExtendedReplayHeader header,
        IReadOnlyList<EgoMessageFrame> streamFrames,
        EgoYrp1Payload? embeddedYrp1 = null)
    {
        Header = header ?? throw new ArgumentNullException(nameof(header));
        StreamFrames = streamFrames ?? throw new ArgumentNullException(nameof(streamFrames));
        EmbeddedYrp1 = embeddedYrp1;
    }

    /// <summary>预统计消息流中的 <c>MSG_NEW_TURN (40)</c> 回合总数（供进度条与回合跳转使用）。</summary>
    public int CountTurns()
    {
        int turns = 0;
        for (int i = 0; i < StreamFrames.Count; i++)
        {
            if (StreamFrames[i].MessageType == GameMessage.NewTurn)
                turns++;
        }
        return turns;
    }

    public byte[] Encode(bool compress = true)
    {
        byte[] rawStream = BuildRawStream(StreamFrames, EmbeddedYrp1);
        byte[] body;
        EgoReplayFlags finalFlags = Header.Flags | EgoReplayFlags.ExtendedHeader | EgoReplayFlags.DuelFlag64 | EgoReplayFlags.NewReplay;
        byte[] props = new byte[8];

        if (compress)
        {
            finalFlags |= EgoReplayFlags.Compressed;
            props[0] = DeflateCodecTag;
            using MemoryStream compMs = new();
            using (DeflateStream deflate = new(compMs, CompressionLevel.Optimal, leaveOpen: true))
                deflate.Write(rawStream, 0, rawStream.Length);
            body = compMs.ToArray();
        }
        else
        {
            finalFlags &= ~EgoReplayFlags.Compressed;
            body = rawStream;
        }

        ulong[] seed = Header.Seed.Length == 4 ? Header.Seed : [0, 0, 0, 0];
        byte[] output = new byte[BaseHeaderSize + ExtendedTailSize + body.Length];
        Span<byte> dst = output.AsSpan();

        BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(0, 4), Header.Magic);
        BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(4, 4), Header.Version);
        BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(8, 4), (uint)finalFlags);
        BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(12, 4), Header.Timestamp);
        BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(16, 4), (uint)rawStream.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(20, 4), ComputeFnv1a32(rawStream));
        props.CopyTo(dst.Slice(24, 8));

        BinaryPrimitives.WriteUInt64LittleEndian(dst.Slice(32, 8), Header.HeaderVersion);
        for (int i = 0; i < 4; i++)
            BinaryPrimitives.WriteUInt64LittleEndian(dst.Slice(40 + i * 8, 8), seed[i]);

        body.CopyTo(dst.Slice(BaseHeaderSize + ExtendedTailSize));
        return output;
    }

    public static EgoYrpxReplay Decode(ReadOnlySpan<byte> data)
    {
        if (data.Length < BaseHeaderSize)
            throw new FormatException("Replay buffer shorter than 32-byte base header.");

        uint magic = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(0, 4));
        if (magic != EgoExtendedReplayHeader.YrpxMagic)
            throw new FormatException($"Unexpected replay magic 0x{magic:X8}; expected YRPX (0x{EgoExtendedReplayHeader.YrpxMagic:X8}).");

        uint version = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(4, 4));
        EgoReplayFlags flags = (EgoReplayFlags)BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(8, 4));
        uint timestamp = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(12, 4));
        uint uncompressedSize = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(16, 4));
        uint expectedHash = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(20, 4));
        byte[] props = data.Slice(24, 8).ToArray();

        int offset = BaseHeaderSize;
        ulong headerVersion = 0;
        ulong[] seed = [0, 0, 0, 0];

        if ((flags & EgoReplayFlags.ExtendedHeader) != 0)
        {
            if (data.Length < BaseHeaderSize + ExtendedTailSize)
                throw new FormatException("Replay buffer truncated inside extended header.");
            headerVersion = BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(offset, 8));
            offset += 8;
            for (int i = 0; i < 4; i++)
            {
                seed[i] = BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(offset, 8));
                offset += 8;
            }
        }

        if (uncompressedSize > MaxUncompressedBytes)
            throw new FormatException($"Replay uncompressed size {uncompressedSize} exceeds safety cap {MaxUncompressedBytes}.");

        ReadOnlySpan<byte> body = data[offset..];
        byte[] rawStream;
        if ((flags & EgoReplayFlags.Compressed) != 0)
        {
            if (props[0] != DeflateCodecTag)
                throw new FormatException($"Unsupported replay compression tag 0x{props[0]:X2}.");

            using MemoryStream compMs = new(body.ToArray());
            using DeflateStream inflate = new(compMs, CompressionMode.Decompress);
            using MemoryStream outMs = new((int)Math.Min(uncompressedSize, 65536));
            byte[] chunk = new byte[4096];
            int total = 0;
            int read;
            while ((read = inflate.Read(chunk, 0, chunk.Length)) > 0)
            {
                total += read;
                if (total > MaxUncompressedBytes)
                    throw new FormatException("Decompressed replay stream exceeds safety limit.");
                outMs.Write(chunk, 0, read);
            }
            rawStream = outMs.ToArray();
        }
        else
        {
            rawStream = body.ToArray();
        }

        if (expectedHash != 0 && ComputeFnv1a32(rawStream) != expectedHash)
            throw new FormatException("Replay payload checksum mismatch.");

        (List<EgoMessageFrame> frames, EgoYrp1Payload? yrp1) = ParseRawStream(rawStream);

        EgoExtendedReplayHeader header = new()
        {
            Magic = magic,
            Version = version,
            Flags = flags,
            Timestamp = timestamp,
            UncompressedSize = (uint)rawStream.Length,
            Hash = expectedHash,
            Props = props,
            HeaderVersion = headerVersion,
            Seed = seed
        };

        return new EgoYrpxReplay(header, frames, yrp1);
    }

    private static byte[] BuildRawStream(IReadOnlyList<EgoMessageFrame> frames, EgoYrp1Payload? yrp1)
    {
        using MemoryStream ms = new();
        Span<byte> hdr = stackalloc byte[5];

        for (int i = 0; i < frames.Count; i++)
        {
            EgoMessageFrame frame = frames[i];
            byte[] body = frame.RawMessage.Length > 1 ? frame.RawMessage[1..] : [];
            hdr[0] = (byte)frame.MessageType;
            BinaryPrimitives.WriteUInt32LittleEndian(hdr[1..5], (uint)body.Length);
            ms.Write(hdr);
            if (body.Length > 0)
                ms.Write(body);
        }

        if (yrp1 is not null)
        {
            byte[] yrp1Bytes = EncodeYrp1Payload(yrp1);
            hdr[0] = EgoExtendedReplayHeader.EmbeddedYrp1MessageId;
            BinaryPrimitives.WriteUInt32LittleEndian(hdr[1..5], (uint)yrp1Bytes.Length);
            ms.Write(hdr);
            ms.Write(yrp1Bytes);
        }

        return ms.ToArray();
    }

    private static (List<EgoMessageFrame> Frames, EgoYrp1Payload? Yrp1) ParseRawStream(ReadOnlySpan<byte> raw)
    {
        List<EgoMessageFrame> frames = [];
        EgoYrp1Payload? yrp1 = null;
        int pos = 0;

        while (pos < raw.Length)
        {
            if (pos + 5 > raw.Length)
                throw new FormatException("Truncated YRPX frame header.");
            byte msgId = raw[pos];
            uint len = BinaryPrimitives.ReadUInt32LittleEndian(raw.Slice(pos + 1, 4));
            pos += 5;
            if ((long)pos + len > raw.Length)
                throw new FormatException($"Truncated YRPX frame payload (msg={msgId}, len={len}).");

            ReadOnlySpan<byte> body = raw.Slice(pos, (int)len);
            pos += (int)len;

            if (msgId == EgoExtendedReplayHeader.EmbeddedYrp1MessageId)
            {
                yrp1 = DecodeYrp1Payload(body);
                continue;
            }

            byte[] fullPayload = new byte[1 + body.Length];
            fullPayload[0] = msgId;
            body.CopyTo(fullPayload.AsSpan(1));
            frames.Add(new EgoMessageFrame((GameMessage)msgId, fullPayload));
        }

        return (frames, yrp1);
    }

    private static byte[] EncodeYrp1Payload(EgoYrp1Payload payload)
    {
        using MemoryStream ms = new();
        using BinaryWriter bw = new(ms, Encoding.UTF8, leaveOpen: true);

        bw.Write(EgoExtendedReplayHeader.Yrp1Magic);
        WriteTeam(bw, payload.Team0);
        WriteTeam(bw, payload.Team1);
        bw.Write(payload.StartLp);
        bw.Write(payload.StartHand);
        bw.Write(payload.DrawCount);
        bw.Write((ulong)payload.DuelFlags);

        bw.Write(payload.CustomRuleCards.Count);
        for (int i = 0; i < payload.CustomRuleCards.Count; i++)
            bw.Write(payload.CustomRuleCards[i]);

        bw.Write(payload.Responses.Count);
        for (int i = 0; i < payload.Responses.Count; i++)
        {
            byte[] resp = payload.Responses[i] ?? [];
            bw.Write(resp.Length);
            bw.Write(resp);
        }

        return ms.ToArray();

        static void WriteTeam(BinaryWriter writer, IReadOnlyList<EgoReplayDeckEntry> team)
        {
            writer.Write(team.Count);
            for (int i = 0; i < team.Count; i++)
            {
                EgoReplayDeckEntry entry = team[i];
                byte[] nameBytes = Encoding.UTF8.GetBytes(entry.PlayerName ?? string.Empty);
                writer.Write((ushort)nameBytes.Length);
                writer.Write(nameBytes);

                writer.Write(entry.MainDeck.Count);
                for (int m = 0; m < entry.MainDeck.Count; m++)
                    writer.Write(entry.MainDeck[m]);

                writer.Write(entry.ExtraDeck.Count);
                for (int e = 0; e < entry.ExtraDeck.Count; e++)
                    writer.Write(entry.ExtraDeck[e]);
            }
        }
    }

    private static EgoYrp1Payload DecodeYrp1Payload(ReadOnlySpan<byte> data)
    {
        using MemoryStream ms = new(data.ToArray());
        using BinaryReader br = new(ms, Encoding.UTF8);

        uint magic = br.ReadUInt32();
        if (magic != EgoExtendedReplayHeader.Yrp1Magic)
            throw new FormatException($"Invalid embedded YRP1 magic 0x{magic:X8}.");

        List<EgoReplayDeckEntry> team0 = ReadTeam(br);
        List<EgoReplayDeckEntry> team1 = ReadTeam(br);
        int startLp = br.ReadInt32();
        int startHand = br.ReadInt32();
        int drawCount = br.ReadInt32();
        EgoDuelFlags duelFlags = (EgoDuelFlags)br.ReadUInt64();

        int ruleCount = br.ReadInt32();
        if ((uint)ruleCount > 256U)
            throw new FormatException($"Invalid custom rule card count {ruleCount}.");
        uint[] ruleCards = new uint[ruleCount];
        for (int i = 0; i < ruleCount; i++)
            ruleCards[i] = br.ReadUInt32();

        int respCount = br.ReadInt32();
        if ((uint)respCount > 100_000U)
            throw new FormatException($"Invalid replay response count {respCount}.");
        List<byte[]> responses = new(respCount);
        for (int i = 0; i < respCount; i++)
        {
            int len = br.ReadInt32();
            if ((uint)len > 65536U)
                throw new FormatException($"Invalid response length {len}.");
            responses.Add(br.ReadBytes(len));
        }

        return new EgoYrp1Payload(team0, team1, startLp, startHand, drawCount, duelFlags, ruleCards, responses);

        static List<EgoReplayDeckEntry> ReadTeam(BinaryReader reader)
        {
            int count = reader.ReadInt32();
            if ((uint)count > 16U)
                throw new FormatException($"Invalid replay team size {count}.");
            List<EgoReplayDeckEntry> list = new(count);
            for (int i = 0; i < count; i++)
            {
                ushort nameLen = reader.ReadUInt16();
                string name = Encoding.UTF8.GetString(reader.ReadBytes(nameLen));

                int mainCount = reader.ReadInt32();
                if ((uint)mainCount > 256U)
                    throw new FormatException($"Invalid replay main deck count {mainCount}.");
                uint[] main = new uint[mainCount];
                for (int m = 0; m < mainCount; m++)
                    main[m] = reader.ReadUInt32();

                int extraCount = reader.ReadInt32();
                if ((uint)extraCount > 256U)
                    throw new FormatException($"Invalid replay extra deck count {extraCount}.");
                uint[] extra = new uint[extraCount];
                for (int e = 0; e < extraCount; e++)
                    extra[e] = reader.ReadUInt32();

                list.Add(new EgoReplayDeckEntry(name, main, extra));
            }
            return list;
        }
    }

    private static uint ComputeFnv1a32(ReadOnlySpan<byte> bytes)
    {
        uint hash = 2166136261U;
        for (int i = 0; i < bytes.Length; i++)
        {
            hash ^= bytes[i];
            hash *= 16777619U;
        }
        return hash;
    }
}
