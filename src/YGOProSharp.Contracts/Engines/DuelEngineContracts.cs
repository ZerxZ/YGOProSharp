using YGOProSharp.Contracts.Cards;

namespace YGOProSharp.Contracts.Engines;

/// <summary>决斗引擎家族标识。</summary>
public enum DuelCoreKind
{
    YgoClassic = 0,
    Edo = 1,
    Kcg = 2,
    EgoManaged = 3,
}

/// <summary>核心原始消息线格式。</summary>
public enum DuelWireFormat
{
    Classic = 0,
    ModernTlv = 1,
}

/// <summary>单步推进后的引擎状态。</summary>
public enum DuelStepStatus
{
    Continuing = 0,
    AwaitingPrompt = 1,
    Completed = 2,
    Faulted = 3,
}

/// <summary>跨 Native 与 Managed 内核统一的 256 位确定性随机数种子（Xoshiro256**）。</summary>
public readonly record struct Xoshiro256Seed(ulong S0, ulong S1, ulong S2, ulong S3)
{
    public static Xoshiro256Seed FromSingleSeed(ulong seed)
    {
        ulong z = seed;
        return new Xoshiro256Seed(NextSplitMix64(ref z), NextSplitMix64(ref z), NextSplitMix64(ref z), NextSplitMix64(ref z));
    }

    private static ulong NextSplitMix64(ref ulong state)
    {
        ulong z = state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}

/// <summary>单调递增的询问票据，防止断线重连、2v2 搭档切换或超时重试时的旧包误答。</summary>
public readonly record struct PromptTicket(Guid SessionId, int SeatIndex, ulong Sequence, byte PromptType);

/// <summary>创建单局决斗引擎的参数。</summary>
public sealed record DuelEngineOptions
{
    public DuelCoreKind CoreKind { get; init; } = DuelCoreKind.YgoClassic;
    public int MasterRule { get; init; } = 5;
    public ulong DuelFlags { get; init; }
    public Xoshiro256Seed Seed { get; init; } = Xoshiro256Seed.FromSingleSeed(1UL);
    public int StartLpTeamA { get; init; } = 8000;
    public int StartLpTeamB { get; init; } = 8000;
    public int StartHand { get; init; } = 5;
    public int DrawCount { get; init; } = 1;
    public bool IsTagDuel { get; init; }
}

/// <summary>引擎推进一次后的输出帧与挂起询问摘要。</summary>
public readonly record struct DuelStepResult(
    DuelStepStatus Status,
    ReadOnlyMemory<byte> RawMessages,
    int? WaitingPlayer = null,
    byte? PendingPromptType = null,
    string? FaultDiagnostic = null);

public interface IDuelCardProvider
{
    CardDefinition? TryGetCard(uint code);
    IEnumerable<CardDefinition> EnumerateKnownCards() => [];
}

public interface IDuelScriptProvider
{
    ReadOnlyMemory<byte>? TryGetScript(string virtualPath);
}

/// <summary>
/// 统一双轨决斗内核契约。RoomServer、Bot 与嵌入式下游（如 EgoPro）仅面向此接口编程，不感知 C++ 或 C# 实现细节。
/// </summary>
public interface IDuelEngine : IDisposable
{
    DuelCoreKind CoreKind { get; }
    DuelWireFormat WireFormat { get; }

    void AddCard(uint code, byte owner, byte player, byte location, byte sequence, byte position);
    void StartDuel();
    DuelStepResult Process();
    void SetResponse(ReadOnlySpan<byte> response);
    ReadOnlyMemory<byte> QueryField();
    ReadOnlyMemory<byte> QueryCard(byte player, byte location, byte sequence, uint queryFlags);
    ReadOnlyMemory<byte> QueryFieldLocation(byte player, byte location, uint queryFlags);
}

public interface IDuelEngineFactory
{
    DuelCoreKind CoreKind { get; }
    bool IsAvailable { get; }
    IDuelEngine Create(DuelEngineOptions options, IDuelCardProvider cards, IDuelScriptProvider scripts);
}
