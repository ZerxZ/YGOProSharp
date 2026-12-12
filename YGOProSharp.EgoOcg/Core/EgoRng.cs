namespace YGOProSharp.EgoOcg.Core;

/// <summary>
/// 确定性随机数接口：同时支持经典 YGOPro 的 MT19937 与 EDOPro 的 Xoshiro256**。
/// </summary>
public interface IEgoRng
{
    string AlgorithmName { get; }
    uint NextUInt32();
    ulong NextUInt64();
    int NextRange(int minInclusive, int maxInclusive);
    void Shuffle<T>(IList<T> items);
}

/// <summary>
/// 标准 MT19937 确定性生成器（兼容 Fluorohydride/ygopro-core 的 create_duel / create_duel_v2 种子）。
/// </summary>
public sealed class EgoMt19937Rng : IEgoRng
{
    private const int N = 624;
    private const int M = 397;
    private const uint MatrixA = 0x9908B0DFU;
    private const uint UpperMask = 0x80000000U;
    private const uint LowerMask = 0x7FFFFFFFU;

    private readonly uint[] _mt = new uint[N];
    private int _index = N + 1;

    public string AlgorithmName => "MT19937";

    public EgoMt19937Rng(uint seed)
    {
        Seed(seed);
    }

    private readonly bool _version2;

    public EgoMt19937Rng(ReadOnlySpan<uint> seedSequence)
    {
        _version2 = true;
        // create_duel_v2 用 std::seed_seq 展开到 MT 的 624 个状态字。
        // 此处 n 固定为 624，按标准算法得 t = 11、p = 306、q = 317。
        const int p = 306, q = 317;
        Array.Fill(_mt, 0x8b8b8b8bU);
        int rounds = Math.Max(N, seedSequence.Length + 1);
        unchecked
        {
            for (int k = 0; k < rounds + N; k++)
            {
                int i = k % N;
                int left = (i + p) % N, right = (i + q) % N;
                uint prev = _mt[(i + N - 1) % N];
                if (k < rounds)
                {
                    uint x = prev ^ _mt[i] ^ _mt[left];
                    uint a = 1664525U * (x ^ (x >> 27));
                    uint extra = k == 0 ? (uint)seedSequence.Length :
                        k <= seedSequence.Length ? seedSequence[k - 1] : 0U;
                    uint b = a + (uint)i + extra;
                    _mt[left] += a;
                    _mt[right] += b;
                    _mt[i] = b;
                }
                else
                {
                    uint x = prev + _mt[i] + _mt[left];
                    uint a = 1566083941U * (x ^ (x >> 27));
                    uint b = a - (uint)i;
                    _mt[left] ^= a;
                    _mt[right] ^= b;
                    _mt[i] = b;
                }
            }
        }
        if ((_mt[0] & UpperMask) == 0 && !_mt.AsSpan(1).ContainsAnyExcept(0U))
            _mt[0] = UpperMask;
        _index = N;
    }

    private void Seed(uint seed)
    {
        _mt[0] = seed;
        for (_index = 1; _index < N; _index++)
        {
            _mt[_index] = 1812433253U * (_mt[_index - 1] ^ (_mt[_index - 1] >> 30)) + (uint)_index;
        }
    }

    public uint NextUInt32()
    {
        if (_index >= N)
        {
            Twist();
        }

        uint y = _mt[_index++];
        y ^= y >> 11;
        y ^= (y << 7) & 0x9D2C5680U;
        y ^= (y << 15) & 0xEFC60000U;
        y ^= y >> 18;
        return y;
    }

    public ulong NextUInt64()
    {
        ulong hi = NextUInt32();
        ulong lo = NextUInt32();
        return (hi << 32) | lo;
    }

    public int NextRange(int minInclusive, int maxInclusive)
    {
        if (minInclusive > maxInclusive)
            throw new ArgumentOutOfRangeException(nameof(maxInclusive));
        uint width = unchecked((uint)((long)maxInclusive - minInclusive + 1));
        uint value = NextUInt32();
        if (width == 0)
            return unchecked((int)value);
        if (_version2)
        {
            uint rejectBelow = unchecked(0U - width) % width;
            while (value < rejectBelow)
                value = NextUInt32();
        }
        else
        {
            uint rejectFrom = uint.MaxValue - uint.MaxValue % width;
            while (value >= rejectFrom)
                value = NextUInt32();
        }
        return unchecked(minInclusive + (int)(value % width));
    }

    public void Shuffle<T>(IList<T> items)
    {
        for (int i = 0; i < items.Count - 1; i++)
        {
            int j = NextRange(i, items.Count - 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    private void Twist()
    {
        for (int i = 0; i < N; i++)
        {
            uint x = (_mt[i] & UpperMask) + (_mt[(i + 1) % N] & LowerMask);
            uint xA = x >> 1;
            if ((x & 1U) != 0)
                xA ^= MatrixA;
            _mt[i] = _mt[(i + M) % N] ^ xA;
        }
        _index = 0;
    }
}

/// <summary>
/// Xoshiro256** 确定性生成器（兼容 edo9300/ygopro-core 的 4×uint64 种子）。
/// </summary>
public sealed class EgoXoshiro256Rng : IEgoRng
{
    private ulong _s0;
    private ulong _s1;
    private ulong _s2;
    private ulong _s3;

    public string AlgorithmName => "Xoshiro256**";

    public EgoXoshiro256Rng(ReadOnlySpan<ulong> seed)
    {
        if (seed.Length != 4)
            throw new ArgumentException("Xoshiro256 requires exactly 4 uint64 seeds.", nameof(seed));
        if (seed[0] == 0 && seed[1] == 0 && seed[2] == 0 && seed[3] == 0)
            throw new ArgumentException("Xoshiro256 seed cannot be all zeros.", nameof(seed));

        _s0 = seed[0];
        _s1 = seed[1];
        _s2 = seed[2];
        _s3 = seed[3];
    }

    public ulong NextUInt64()
    {
        ulong result = RotateLeft(_s1 * 5UL, 7) * 9UL;
        ulong t = _s1 << 17;

        _s2 ^= _s0;
        _s3 ^= _s1;
        _s1 ^= _s2;
        _s0 ^= _s3;
        _s2 ^= t;
        _s3 = RotateLeft(_s3, 45);

        return result;
    }

    public uint NextUInt32() => (uint)(NextUInt64() >> 32);

    public int NextRange(int minInclusive, int maxInclusive)
    {
        if (minInclusive > maxInclusive)
            throw new ArgumentOutOfRangeException(nameof(maxInclusive));
        ulong width = (ulong)((long)maxInclusive - minInclusive + 1);
        ulong limit = ulong.MaxValue % width;
        ulong value;
        do { value = NextUInt64(); } while (value <= limit);
        return unchecked(minInclusive + (int)(value % width));
    }

    public void Shuffle<T>(IList<T> items)
    {
        for (int i = 0; i < items.Count - 1; i++)
        {
            int j = NextRange(i, items.Count - 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    private static ulong RotateLeft(ulong x, int k) => (x << k) | (x >> (64 - k));
}
