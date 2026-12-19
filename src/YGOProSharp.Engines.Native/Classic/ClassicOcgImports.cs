using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Engines.Native.Interop;

namespace YGOProSharp.Engines.Native.Classic;

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ClassicCardDataNative
{
    public uint Code;
    public uint Alias;
    public fixed ushort SetCode[16];
    public uint Type;
    public uint Level;
    public uint Attribute;
    public uint Race;
    public int Attack;
    public int Defense;
    public uint LScale;
    public uint RScale;
    public uint LinkMarker;
    public uint RuleCode;
}

internal sealed class ClassicDuelHandle : NativeDuelSafeHandle
{
    public ClassicDuelHandle()
    {
    }

    public ClassicDuelHandle(nint existingHandle) => SetHandle(existingHandle);

    public override DuelCoreKind CoreKind => DuelCoreKind.YgoClassic;

    protected override bool ReleaseHandle()
    {
        ClassicOcgImports.EndDuel(handle);
        return true;
    }
}

internal static unsafe partial class ClassicOcgImports
{
    public const string LibraryName = "ocgcore";

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate nint ScriptReader([MarshalAs(UnmanagedType.LPUTF8Str)] string scriptName, int* length);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate uint CardReader(uint code, ClassicCardDataNative* data);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate uint MessageHandler(nint duel, uint messageType);

    [LibraryImport(LibraryName, EntryPoint = "set_script_reader")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void SetScriptReader([MarshalAs(UnmanagedType.FunctionPtr)] ScriptReader callback);

    [LibraryImport(LibraryName, EntryPoint = "set_card_reader")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void SetCardReader([MarshalAs(UnmanagedType.FunctionPtr)] CardReader callback);

    [LibraryImport(LibraryName, EntryPoint = "set_message_handler")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void SetMessageHandler([MarshalAs(UnmanagedType.FunctionPtr)] MessageHandler callback);

    [LibraryImport(LibraryName, EntryPoint = "create_duel_v2")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint CreateDuelV2(uint* seedSequence);

    [LibraryImport(LibraryName, EntryPoint = "start_duel")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void StartDuel(ClassicDuelHandle duel, uint options);

    [LibraryImport(LibraryName, EntryPoint = "end_duel")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void EndDuel(nint duel);

    [LibraryImport(LibraryName, EntryPoint = "set_player_info")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void SetPlayerInfo(ClassicDuelHandle duel, int playerId, int lp, int startCount, int drawCount);

    [LibraryImport(LibraryName, EntryPoint = "get_log_message")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void GetLogMessage(nint duel, byte* buffer);

    [LibraryImport(LibraryName, EntryPoint = "get_message")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int GetMessage(ClassicDuelHandle duel, byte* buffer);

    [LibraryImport(LibraryName, EntryPoint = "process")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial uint Process(ClassicDuelHandle duel);

    [LibraryImport(LibraryName, EntryPoint = "new_card")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void NewCard(ClassicDuelHandle duel, uint code, byte owner, byte playerId, byte location, byte sequence, byte position);

    [LibraryImport(LibraryName, EntryPoint = "new_tag_card")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void NewTagCard(ClassicDuelHandle duel, uint code, byte owner, byte location);

    [LibraryImport(LibraryName, EntryPoint = "query_card")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int QueryCard(ClassicDuelHandle duel, byte playerId, byte location, byte sequence, uint queryFlag, byte* buffer, int useCache);

    [LibraryImport(LibraryName, EntryPoint = "query_field_card")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int QueryFieldCard(ClassicDuelHandle duel, byte playerId, byte location, uint queryFlag, byte* buffer, int useCache);

    [LibraryImport(LibraryName, EntryPoint = "query_field_info")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int QueryFieldInfo(ClassicDuelHandle duel, byte* buffer);

    [LibraryImport(LibraryName, EntryPoint = "set_responseb")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void SetResponseBytes(ClassicDuelHandle duel, byte* buffer);

    [LibraryImport(LibraryName, EntryPoint = "preload_script", StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int PreloadScript(ClassicDuelHandle duel, string scriptName);
}
