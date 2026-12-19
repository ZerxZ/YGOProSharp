using System.Numerics;
using YGOProSharp.Contracts.Engines;

namespace YGOProSharp.Engines.Managed.State;

/// <summary>
/// 与 EDO / KCG 原生核位级对齐的确定性 Xoshiro256** 伪随机数发生器（纯 State 层，零 Lua/协议引用）。
/// </summary>
public struct Xoshiro256StarStar(Xoshiro256Seed seed)
{
    private ulong _s0 = seed.S0 == 0 && seed.S1 == 0 && seed.S2 == 0 && seed.S3 == 0 ? 1UL : seed.S0;
    private ulong _s1 = seed.S1;
    private ulong _s2 = seed.S2;
    private ulong _s3 = seed.S3;

    public ulong NextUInt64()
    {
        ulong result = BitOperations.RotateLeft(_s1 * 5UL, 7) * 9UL;
        ulong t = _s1 << 17;

        _s2 ^= _s0;
        _s3 ^= _s1;
        _s1 ^= _s2;
        _s0 ^= _s3;

        _s2 ^= t;
        _s3 = BitOperations.RotateLeft(_s3, 45);
        return result;
    }

    /// <summary>与 ocgcore-EDO/KCG duel::get_next_integer 完全一致的无偏区间采样。</summary>
    public int NextInt(int minInclusive, int maxInclusive)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(minInclusive, maxInclusive);
        ulong range = (ulong)((long)maxInclusive - minInclusive + 1L);
        ulong lim = ulong.MaxValue % range;
        ulong n;
        do
        {
            n = NextUInt64();
        }
        while (n <= lim);

        return (int)((n % range) + (ulong)minInclusive);
    }
}

/// <summary>最近触发的规则事件（用于处理召唤成功等诱发窗口）。</summary>
public sealed record ManagedTriggeredEvent(
    uint EventCode,
    IReadOnlyList<ManagedCardInstance> Cards,
    byte EventPlayer,
    uint Reason,
    byte ReasonPlayer);

/// <summary>托管决斗微内核的纯内存状态根（Layer 1: State）。</summary>
public sealed class ManagedDuelState
{
    private int _nextInstanceId = 1;
    private int _nextEffectId = 1;
    private uint _nextFieldId = 1;

    public Xoshiro256StarStar Rng;

    public ManagedDuelState(DuelEngineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        Options = options;
        Rng = new Xoshiro256StarStar(options.Seed);
        Players =
        [
            new ManagedPlayerState(0, options.StartLpTeamA),
            new ManagedPlayerState(1, options.StartLpTeamB),
        ];
    }

    public DuelEngineOptions Options { get; }
    public ManagedPlayerState[] Players { get; }
    public Dictionary<int, ManagedCardInstance> CardsById { get; } = [];
    public Dictionary<int, ManagedEffectInstance> EffectsById { get; } = [];
    public Dictionary<(byte Team, uint CountLimitCode), int> SharedOncePerTurnUsage { get; } = [];
    public List<ManagedChainLink> ChainStack { get; } = [];
    public Queue<ManagedTriggeredEvent> PendingTriggeredEvents { get; } = new();

    public bool IsStarted { get; internal set; }
    public bool IsCompleted { get; internal set; }
    public byte? Winner { get; internal set; }
    public byte WinReason { get; internal set; }
    public int TurnNumber { get; internal set; }
    public byte TurnPlayer { get; internal set; }
    public ushort CurrentPhase { get; internal set; }

    public int TeamALifePoints
    {
        get => Players[0].LifePoints;
        internal set => Players[0].LifePoints = value;
    }

    public int TeamBLifePoints
    {
        get => Players[1].LifePoints;
        internal set => Players[1].LifePoints = value;
    }

    /// <summary>已完整进入连锁（发射 MSG_CHAINED）的连锁段数，供 GetReadyChain / GetCurrentChain(true) 使用。</summary>
    public int ReadyChainCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < ChainStack.Count; i++)
            {
                if (ChainStack[i].IsChainedCommitted)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>含正在支付代价/取对象阶段连锁段的当前深度，供 GetCurrentChain() 使用。</summary>
    public int BuildingChainCount => ChainStack.Count;

    public int AllocateInstanceId() => _nextInstanceId++;
    public int AllocateEffectId() => _nextEffectId++;
    public uint AllocateFieldId() => _nextFieldId++;

    public ManagedCardInstance? TryGetCard(int instanceId) =>
        CardsById.TryGetValue(instanceId, out ManagedCardInstance? card) ? card : null;

    public ManagedEffectInstance? TryGetEffect(int effectId) =>
        EffectsById.TryGetValue(effectId, out ManagedEffectInstance? eff) ? eff : null;

    public void ReindexListSequences(List<ManagedCardInstance> zone)
    {
        for (int i = 0; i < zone.Count; i++)
        {
            zone[i].Sequence = i;
        }
    }
}
