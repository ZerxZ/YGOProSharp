namespace YGOProSharp.Abstractions.Ocg;

public static class OcgCoreConstants
{
    public const int SeedCount = 8;
    public const int LenFail = 0;
    public const int LenEmpty = 4;
    public const int LenHeader = 8;

    public const int SetCodeCount = 16;
    public const int MaxNativeMessageLength = 65536;
    public const int MaxQueryResultLength = 65536;
    public const int FieldInfoLength = 4096;
    public const int MaxResponseLength = 64;

    public const uint ProcessorBufferLenMask = 0x0FFFFFFFu;
    public const uint ProcessorWaitingFlag = 0x10000000u;
    public const uint ProcessorEndFlag = 0x20000000u;
}
