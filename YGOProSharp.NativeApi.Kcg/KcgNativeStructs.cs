using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace YGOProSharp.NativeApi.Kcg;

/// <summary>
/// 对应 knight00/ocgcore-KCG ocgapi_types.h 中的 <c>OCG_Player</c>（12 字节）。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct KcgPlayerOptions
{
    public uint StartingLp;
    public uint StartingDrawCount;
    public uint DrawCountPerTurn;

    /// <summary>
    /// 无参构造采用标准开局参数。<c>default(KcgPlayerOptions)</c> 仍为全零，
    /// 仅需零起手时可使用 <c>new KcgPlayerOptions(startingDrawCount: 0)</c>。
    /// </summary>
    public KcgPlayerOptions() : this(8000, 5, 1)
    {
    }

    public KcgPlayerOptions(uint startingLp = 8000, uint startingDrawCount = 5, uint drawCountPerTurn = 1)
    {
        StartingLp = startingLp;
        StartingDrawCount = startingDrawCount;
        DrawCountPerTurn = drawCountPerTurn;
    }

    public static KcgPlayerOptions Default => new();
}

/// <summary>
/// 对应 ocgapi_types.h 中的 <c>OCG_NewCardInfo</c>（24 字节）。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct KcgNewCardInfo
{
    public byte Team;
    public byte Duelist;
    public uint Code;
    public byte Controller;
    public KcgLocation Location;
    public uint Sequence;
    public KcgPosition Position;
}

/// <summary>
/// 对应 ocgapi_types.h 中的 <c>OCG_QueryInfo</c>（20 字节）。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct KcgQueryInfo
{
    public KcgQueryFlags Flags;
    public byte Controller;
    public KcgLocation Location;
    public uint Sequence;
    public uint OverlaySequence;
}

/// <summary>
/// 对应 knight00/ocgcore-KCG ocgapi_types.h 中的 <c>OCG_CardData</c>（64 位平台 64 字节，wasm32 平台 56 字节；含 <c>int32_t level</c> 与 <c>uint32_t ot</c>）。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct KcgCardDataNative
{
    public uint Code;
    public uint Alias;
    public ushort* SetCodes;
    public uint Type;
    public int Level;
    public uint Attribute;
    public ulong Race;
    public int Attack;
    public int Defense;
    public uint LScale;
    public uint RScale;
    public uint LinkMarker;
    public uint Ot;
}

/// <summary>
/// 对应 knight00/ocgcore-KCG ocgapi_types.h 中的 <c>OCG_DuelOptions</c>（64 位平台 144 字节，wasm32 平台 104 字节；含 <c>void* payload5</c>）。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct KcgDuelOptionsNative
{
    public fixed ulong Seed[4];
    public ulong Flags;
    public KcgPlayerOptions Team1;
    public KcgPlayerOptions Team2;
    public delegate* unmanaged[Cdecl]<nint, uint, KcgCardDataNative*, void> CardReader;
    public nint Payload1;
    public delegate* unmanaged[Cdecl]<nint, nint, byte*, int> ScriptReader;
    public nint Payload2;
    public delegate* unmanaged[Cdecl]<nint, byte*, int, void> LogHandler;
    public nint Payload3;
    public delegate* unmanaged[Cdecl]<nint, KcgCardDataNative*, void> CardReaderDone;
    public nint Payload4;
    public nint Payload5;
    public byte EnableUnsafeLibraries;
}

/// <summary>
/// 公开 KCG 各 native 结构体在当前平台下的字节大小，供 ABI 布局回归测试校验。
/// </summary>
public static class KcgNativeAbiLayout
{
    public static int CardDataSize => Unsafe.SizeOf<KcgCardDataNative>();
    public static int PlayerSize => Unsafe.SizeOf<KcgPlayerOptions>();
    public static int DuelOptionsSize => Unsafe.SizeOf<KcgDuelOptionsNative>();
    public static int NewCardInfoSize => Unsafe.SizeOf<KcgNewCardInfo>();
    public static int QueryInfoSize => Unsafe.SizeOf<KcgQueryInfo>();
}
