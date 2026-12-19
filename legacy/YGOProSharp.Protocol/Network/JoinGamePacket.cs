using System.Buffers.Binary;
using System.Text;
using YGOProSharp.Protocol.Enums;

namespace YGOProSharp.Protocol;

/// <summary>CTOS_JOIN_GAME 的房间参数包含规则前缀和房名，不能像显示文本一样截断。</summary>
public static class JoinGamePacket
{
    private const int LegacyUnits = 20;
    private const int ExtendedUnits = 30;
    private const int HeaderSize = 9;
    private static readonly UnicodeEncoding Utf16 = new(false, false, throwOnInvalidBytes: true);

    public static string? GetJoinSpecError(string? joinSpec, bool extended)
    {
        if (string.IsNullOrEmpty(joinSpec))
            return null;
        if (joinSpec.Length >= (extended ? ExtendedUnits : LegacyUnits))
            return extended
                ? $"房间参数（含规则前缀）最多允许 {ExtendedUnits - 1} 个 UTF-16 单元。"
                : $"旧版握手的房间参数（含规则前缀）最多允许 {LegacyUnits - 1} 个 UTF-16 单元。仅在服务端支持时启用 ExtendedJoinGame。";
        if (joinSpec.Contains('\0'))
            return "房间参数中不能包含空字符。";
        try
        {
            Utf16.GetByteCount(joinSpec);
            return null;
        }
        catch (EncoderFallbackException)
        {
            return "房间参数中包含不完整的 UTF-16 代理对。";
        }
    }

    public static byte[] Create(short version, string? joinSpec, bool extended)
    {
        if (GetJoinSpecError(joinSpec, extended) is { } error)
            throw new ArgumentException(error, nameof(joinSpec));

        // 短房名保持原有 49 字节包。两个布局的字段均预留结尾 NUL，其余补零。
        int units = joinSpec is { Length: >= LegacyUnits } ? ExtendedUnits : LegacyUnits;
        byte[] packet = new byte[HeaderSize + units * sizeof(char)];
        packet[0] = (byte)CtosMessage.JoinGame;
        BinaryPrimitives.WriteInt16LittleEndian(packet.AsSpan(1), version);
        packet[3] = packet[4] = 0xcc;
        Utf16.GetBytes(joinSpec.AsSpan(), packet.AsSpan(HeaderSize));
        return packet;
    }

    public static bool TryReadJoinSpec(ReadOnlySpan<byte> field, out string joinSpec)
    {
        // 兼容短包、未写终止符的定长旧包和 NUL 后的填充或扩展信息。
        joinSpec = string.Empty;
        for (int i = 0; i + 1 < field.Length && i < ExtendedUnits * sizeof(char); i += sizeof(char))
        {
            if (field[i] == 0 && field[i + 1] == 0)
            {
                field = field[..i];
                break;
            }
        }
        if (field.Length > ExtendedUnits * sizeof(char) || field.Length % sizeof(char) != 0)
            return false;
        try
        {
            joinSpec = Utf16.GetString(field);
            return true;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }
}
