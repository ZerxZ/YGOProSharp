using Microsoft.Win32.SafeHandles;

namespace YGOProSharp.NativeApi.Edo;

internal sealed class EdoDuelHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    public EdoDuelHandle()
        : base(ownsHandle: true)
    {
    }

    public EdoDuelHandle(nint existingHandle)
        : base(ownsHandle: true)
    {
        SetHandle(existingHandle);
    }

    protected override bool ReleaseHandle()
    {
        EdoOcgImports.DestroyDuel(handle);
        return true;
    }
}
