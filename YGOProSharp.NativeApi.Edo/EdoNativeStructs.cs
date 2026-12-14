using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace YGOProSharp.NativeApi.Edo;

/// <summary>
/// 对应 ocgapi_types.h 中的 <c>OCG_Player</c>（12 字节）。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct EdoPlayerOptions
{
    public uint StartingLp;
    public uint StartingDrawCount;
    public uint DrawCountPerTurn;

    /// <summary>
    /// 无参构造采用标准开局参数。<c>default(EdoPlayerOptions)</c> 仍为全零，
    /// 仅需零起手时可使用 <c>new EdoPlayerOptions(startingDrawCount: 0)</c>。
    /// </summary>
    public EdoPlayerOptions() : this(8000, 5, 1)
    {
    }

    public EdoPlayerOptions(uint startingLp = 8000, uint startingDrawCount = 5, uint drawCountPerTurn = 1)
    {
        StartingLp = startingLp;
        StartingDrawCount = startingDrawCount;
        DrawCountPerTurn = drawCountPerTurn;
    }

    public static EdoPlayerOptions Default => new();
}

/// <summary>
/// 对应 ocgapi_types.h 中的 <c>OCG_NewCardInfo</c>（24 字节）。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct EdoNewCardInfo
{
    public byte Team;
    public byte Duelist;
    public uint Code;
    public byte Controller;
    public EdoLocation Location;
    public uint Sequence;
    public EdoPosition Position;
}

/// <summary>
/// 对应 ocgapi_types.h 中的 <c>OCG_QueryInfo</c>（20 字节）。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct EdoQueryInfo
{
    public EdoQueryFlags Flags;
    public byte Controller;
    public EdoLocation Location;
    public uint Sequence;
    public uint OverlaySequence;
}

/// <summary>
/// 对应 ocgapi_types.h 中的 <c>OCG_CardData</c>（64 位平台 64 字节，wasm32 平台 56 字节）。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct EdoCardDataNative
{
    public uint Code;
    public uint Alias;
    public ushort* SetCodes;
    public uint Type;
    public uint Level;
    public uint Attribute;
    public ulong Race;
    public int Attack;
    public int Defense;
    public uint LScale;
    public uint RScale;
    public uint LinkMarker;
}

/// <summary>
/// 对应 ocgapi_types.h 中的 <c>OCG_DuelOptions</c>（64 位平台 136 字节，wasm32 平台 104 字节）。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct EdoDuelOptionsNative
{
    public fixed ulong Seed[4];
    public ulong Flags;
    public EdoPlayerOptions Team1;
    public EdoPlayerOptions Team2;
    public delegate* unmanaged[Cdecl]<nint, uint, EdoCardDataNative*, void> CardReader;
    public nint Payload1;
    public delegate* unmanaged[Cdecl]<nint, nint, byte*, int> ScriptReader;
    public nint Payload2;
    public delegate* unmanaged[Cdecl]<nint, byte*, int, void> LogHandler;
    public nint Payload3;
    public delegate* unmanaged[Cdecl]<nint, EdoCardDataNative*, void> CardReaderDone;
    public nint Payload4;
    public byte EnableUnsafeLibraries;
}

/// <summary>
/// 公开各 native 结构体在当前平台下的字节大小，供 ABI 布局回归测试校验。
/// </summary>
public static class EdoNativeAbiLayout
{
    public static int CardDataSize => Unsafe.SizeOf<EdoCardDataNative>();
    public static int PlayerSize => Unsafe.SizeOf<EdoPlayerOptions>();
    public static int DuelOptionsSize => Unsafe.SizeOf<EdoDuelOptionsNative>();
    public static int NewCardInfoSize => Unsafe.SizeOf<EdoNewCardInfo>();
    public static int QueryInfoSize => Unsafe.SizeOf<EdoQueryInfo>();
}
