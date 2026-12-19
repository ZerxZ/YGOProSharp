using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Engines.Native.Interop;

namespace YGOProSharp.Engines.Native.Modern;

internal sealed class EdoDuelHandle : NativeDuelSafeHandle
{
    public EdoDuelHandle()
    {
    }

    public EdoDuelHandle(nint existingHandle) => SetHandle(existingHandle);

    public override DuelCoreKind CoreKind => DuelCoreKind.Edo;

    protected override bool ReleaseHandle()
    {
        EdoOcgImports.DestroyDuel(handle);
        return true;
    }
}

internal static unsafe partial class EdoOcgImports
{
    public const string LibraryName = "ocgcore_edo";

    [LibraryImport(LibraryName, EntryPoint = "OCG_GetVersion")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void GetVersion(int* major, int* minor);

    [LibraryImport(LibraryName, EntryPoint = "OCG_CreateDuel")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int CreateDuel(nint* outDuel, EdoDuelOptionsNative* options);

    [LibraryImport(LibraryName, EntryPoint = "OCG_DestroyDuel")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void DestroyDuel(nint duel);

    [LibraryImport(LibraryName, EntryPoint = "OCG_DuelNewCard")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void DuelNewCard(EdoDuelHandle duel, ModernNewCardInfo* info);

    [LibraryImport(LibraryName, EntryPoint = "OCG_StartDuel")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void StartDuel(EdoDuelHandle duel);

    [LibraryImport(LibraryName, EntryPoint = "OCG_DuelProcess")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int DuelProcess(EdoDuelHandle duel);

    [LibraryImport(LibraryName, EntryPoint = "OCG_DuelGetMessage")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial byte* DuelGetMessage(EdoDuelHandle duel, uint* length);

    [LibraryImport(LibraryName, EntryPoint = "OCG_DuelSetResponse")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void DuelSetResponse(EdoDuelHandle duel, byte* buffer, uint length);

    [LibraryImport(LibraryName, EntryPoint = "OCG_LoadScript")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int LoadScript(nint duel, byte* buffer, uint length, byte* name);

    [LibraryImport(LibraryName, EntryPoint = "OCG_DuelQuery")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial byte* DuelQuery(EdoDuelHandle duel, uint* length, ModernQueryInfo* info);

    [LibraryImport(LibraryName, EntryPoint = "OCG_DuelQueryLocation")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial byte* DuelQueryLocation(EdoDuelHandle duel, uint* length, ModernQueryInfo* info);

    [LibraryImport(LibraryName, EntryPoint = "OCG_DuelQueryField")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial byte* DuelQueryField(EdoDuelHandle duel, uint* length);
}
