using YGOProSharp.Abstractions.Ocg;

namespace YGOProSharp.NativeApi;

public sealed unsafe class NativeDuelFactory : IDuelFactory
{
    private readonly NativeOcgRuntime _runtime;

    internal NativeDuelFactory(NativeOcgRuntime runtime)
    {
        _runtime = runtime;
    }

    public IDuelSession Create(uint seed)
    {
        uint[] seedSequence = CreateSeedSequence(seed);
        return Create(seedSequence);
    }

    public IDuelSession Create(ReadOnlySpan<uint> seedSequence)
    {
        if (seedSequence.Length != OcgCoreConstants.SeedCount)
            throw new ArgumentException($"Seed sequence must contain {OcgCoreConstants.SeedCount} values.", nameof(seedSequence));

        _runtime.EnsureInitialized();

        uint[] copy = seedSequence.ToArray();
        lock (NativeOcgRuntime.NativeCallGate)
        {
            _runtime.EnsureInitialized();
            Queue<string> diagnostics = new();
            using (_runtime.EnterCallScope(diagnostics))
            fixed (uint* seedPtr = copy)
            {
                IntPtr nativeHandle;
                try
                {
                    nativeHandle = OcgCoreImports.CreateDuelV2(seedPtr);
                }
                catch (Exception exception) when (NativeOcgErrors.IsNativeRuntimeFailure(exception))
                {
                    throw NativeOcgErrors.CreateRuntimeFailure(exception);
                }

                return CreateSession(nativeHandle, diagnostics);
            }
        }
    }

    public IDuelSession CreateLegacy(uint seed)
    {
        MtRandom random = new();
        random.Reset(seed);
        lock (NativeOcgRuntime.NativeCallGate)
        {
            _runtime.EnsureInitialized();
            Queue<string> diagnostics = new();
            using (_runtime.EnterCallScope(diagnostics))
            {
                try
                {
                    return CreateSession(OcgCoreImports.CreateDuel(random.Rand()), diagnostics);
                }
                catch (Exception exception) when (NativeOcgErrors.IsNativeRuntimeFailure(exception))
                {
                    throw NativeOcgErrors.CreateRuntimeFailure(exception);
                }
            }
        }
    }

    private NativeDuelSession CreateSession(IntPtr nativeHandle, Queue<string> diagnostics)
    {
        if (nativeHandle == IntPtr.Zero)
            throw new InvalidOperationException("Could not create native duel. Ensure YGOProSharp.Native runtime assets are available.");

        DuelHandle handle = new(nativeHandle);
        NativeDuelSession session = new(_runtime, handle, diagnostics);
        try
        {
            _runtime.Register(session);
            // 在任何卡牌脚本与外部 PreloadScript 加载前，每局仅执行一次极低开销的 Lua 硬化引导
            _runtime.ApplyDuelHardening(handle);
            return session;
        }
        catch
        {
            session.Dispose();
            throw;
        }
    }

    private static uint[] CreateSeedSequence(uint seed)
    {
        MtRandom random = new();
        random.Reset(seed);

        uint[] seedSequence = new uint[OcgCoreConstants.SeedCount];
        for (int i = 0; i < seedSequence.Length; i++)
            seedSequence[i] = random.Rand();

        return seedSequence;
    }
}
