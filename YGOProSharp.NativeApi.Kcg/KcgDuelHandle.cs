using Microsoft.Win32.SafeHandles;

namespace YGOProSharp.NativeApi.Kcg;

internal sealed class KcgDuelHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    private nint _cardsDataPtr;

    public KcgDuelHandle()
        : base(ownsHandle: true)
    {
    }

    public KcgDuelHandle(nint existingHandle, nint cardsDataPtr)
        : base(ownsHandle: true)
    {
        _cardsDataPtr = cardsDataPtr;
        SetHandle(existingHandle);
    }

    protected override bool ReleaseHandle()
    {
        if (_cardsDataPtr != 0)
        {
            // 先按真实 C++ vector 类型清空所有卡池条目，再由 duel::~duel() delete 空 map，彻底杜绝 delete void* 与内存泄漏
            KcgOcgImports.KcgClearCardsData(_cardsDataPtr);
            _cardsDataPtr = 0;
        }

        KcgOcgImports.DestroyDuel(handle);
        return true;
    }
}
