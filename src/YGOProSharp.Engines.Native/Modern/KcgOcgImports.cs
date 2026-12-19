using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Engines.Native.Interop;

namespace YGOProSharp.Engines.Native.Modern;

internal sealed class KcgDuelHandle : NativeDuelSafeHandle
{
    private nint _cardsDataPtr;

    public KcgDuelHandle()
    {
    }

    public KcgDuelHandle(nint existingHandle, nint cardsDataPtr)
    {
        _cardsDataPtr = cardsDataPtr;
        SetHandle(existingHandle);
    }

    public override DuelCoreKind CoreKind => DuelCoreKind.Kcg;

    protected override bool ReleaseHandle()
    {
        if (_cardsDataPtr != 0)
        {
            // 先由同 CRT C++ 桥接按真实 std::vector 类型清理内部条目，再交由 duel::~duel() 释放外层 map
            KcgOcgImports.KcgClearCardsData(_cardsDataPtr);
            _cardsDataPtr = 0;
        }

        KcgOcgImports.DestroyDuel(handle);
        return true;
    }
}

internal static unsafe partial class KcgOcgImports
{
    public const string LibraryName = "ocgcore_kcg";

    [LibraryImport(LibraryName, EntryPoint = "OCG_GetVersion")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void GetVersion(int* major, int* minor);

    [LibraryImport(LibraryName, EntryPoint = "OCG_CreateDuel")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int CreateDuel(nint* outDuel, KcgDuelOptionsNative* options);

    [LibraryImport(LibraryName, EntryPoint = "OCG_DestroyDuel")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void DestroyDuel(nint duel);

    [LibraryImport(LibraryName, EntryPoint = "OCG_DuelNewCard")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void DuelNewCard(KcgDuelHandle duel, ModernNewCardInfo* info);

    [LibraryImport(LibraryName, EntryPoint = "OCG_StartDuel")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void StartDuel(KcgDuelHandle duel);

    [LibraryImport(LibraryName, EntryPoint = "OCG_DuelProcess")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int DuelProcess(KcgDuelHandle duel);

    [LibraryImport(LibraryName, EntryPoint = "OCG_DuelGetMessage")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial byte* DuelGetMessage(KcgDuelHandle duel, uint* length);

    [LibraryImport(LibraryName, EntryPoint = "OCG_DuelSetResponse")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void DuelSetResponse(KcgDuelHandle duel, byte* buffer, uint length);

    [LibraryImport(LibraryName, EntryPoint = "OCG_LoadScript")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int LoadScript(nint duel, byte* buffer, uint length, byte* name);

    [LibraryImport(LibraryName, EntryPoint = "OCG_DuelQuery")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial byte* DuelQuery(KcgDuelHandle duel, uint* length, ModernQueryInfo* info);

    [LibraryImport(LibraryName, EntryPoint = "OCG_DuelQueryLocation")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial byte* DuelQueryLocation(KcgDuelHandle duel, uint* length, ModernQueryInfo* info);

    [LibraryImport(LibraryName, EntryPoint = "OCG_DuelQueryField")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial byte* DuelQueryField(KcgDuelHandle duel, uint* length);

    [LibraryImport(LibraryName, EntryPoint = "OCG_KcgCreateCardsData")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint KcgCreateCardsData();

    [LibraryImport(LibraryName, EntryPoint = "OCG_KcgCardsDataAddCard")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void KcgCardsDataAddCard(
        nint cardsData,
        uint code,
        uint type,
        uint attribute,
        uint ot,
        ushort* setcodes,
        uint setcodesLen,
        ulong race);

    [LibraryImport(LibraryName, EntryPoint = "OCG_KcgClearCardsData")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void KcgClearCardsData(nint cardsData);

    [LibraryImport(LibraryName, EntryPoint = "OCG_KcgDestroyCardsData")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void KcgDestroyCardsData(nint cardsData);
}
