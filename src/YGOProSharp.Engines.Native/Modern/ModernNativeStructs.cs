using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace YGOProSharp.Engines.Native.Modern;

[StructLayout(LayoutKind.Sequential)]
public struct ModernPlayerOptions
{
    public uint StartingLp;
    public uint StartingDrawCount;
    public uint DrawCountPerTurn;
}

[StructLayout(LayoutKind.Sequential)]
public struct ModernNewCardInfo
{
    public byte Team;
    public byte Duelist;
    public uint Code;
    public byte Controller;
    public uint Location;
    public uint Sequence;
    public uint Position;
}

[StructLayout(LayoutKind.Sequential)]
public struct ModernQueryInfo
{
    public uint Flags;
    public byte Controller;
    public uint Location;
    public uint Sequence;
    public uint OverlaySequence;
}

/// <summary>EDOPro OCG_CardData（64 位 64 字节，level 为无符号 uint32）。</summary>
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

/// <summary>EDOPro OCG_DuelOptions（64 位 136 字节，wasm32 104 字节）。</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct EdoDuelOptionsNative
{
    public fixed ulong Seed[4];
    public ulong Flags;
    public ModernPlayerOptions Team1;
    public ModernPlayerOptions Team2;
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

/// <summary>KCG OCG_CardData（64 位 64 字节，level 为有符号 int32，末尾含 uint32 Ot）。</summary>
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

/// <summary>KCG OCG_DuelOptions（64 位 144 字节，wasm32 104 字节，含 void* Payload5）。</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct KcgDuelOptionsNative
{
    public fixed ulong Seed[4];
    public ulong Flags;
    public ModernPlayerOptions Team1;
    public ModernPlayerOptions Team2;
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

public static class ModernNativeAbiLayout
{
    public static int PlayerOptionsSize => Unsafe.SizeOf<ModernPlayerOptions>();
    public static int NewCardInfoSize => Unsafe.SizeOf<ModernNewCardInfo>();
    public static int QueryInfoSize => Unsafe.SizeOf<ModernQueryInfo>();
    public static int EdoCardDataSize => Unsafe.SizeOf<EdoCardDataNative>();
    public static int EdoDuelOptionsSize => Unsafe.SizeOf<EdoDuelOptionsNative>();
    public static int KcgCardDataSize => Unsafe.SizeOf<KcgCardDataNative>();
    public static int KcgDuelOptionsSize => Unsafe.SizeOf<KcgDuelOptionsNative>();
}
