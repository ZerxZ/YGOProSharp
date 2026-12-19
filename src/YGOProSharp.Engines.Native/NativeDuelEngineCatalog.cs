using System.Runtime.InteropServices;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Engines.Native.Classic;
using YGOProSharp.Engines.Native.Modern;

namespace YGOProSharp.Engines.Native;

/// <summary>原生内核二进制描述符。</summary>
public sealed record NativeCoreDescriptor(
    DuelCoreKind CoreKind,
    string ApiEngineId,
    DuelWireFormat WireFormat,
    string BaseLibraryName);

/// <summary>
/// 原生三核（ocgcore / ocgcore_edo / ocgcore_kcg）发现、路径解析与工厂注册表。
/// </summary>
public static class NativeDuelEngineCatalog
{
    public static IReadOnlyList<NativeCoreDescriptor> Descriptors { get; } =
    [
        new(DuelCoreKind.YgoClassic, "ygo", DuelWireFormat.Classic, "ocgcore"),
        new(DuelCoreKind.Edo, "edo", DuelWireFormat.ModernTlv, "ocgcore_edo"),
        new(DuelCoreKind.Kcg, "kcg", DuelWireFormat.ModernTlv, "ocgcore_kcg"),
    ];

    public static IReadOnlyList<IDuelEngineFactory> CreateFactories() =>
    [
        new ClassicNativeDuelEngineFactory(),
        new EdoNativeDuelEngineFactory(),
        new KcgNativeDuelEngineFactory(),
    ];

    public static string GetPlatformFileName(string baseLibraryName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseLibraryName);
        if (OperatingSystem.IsWindows())
        {
            return $"{baseLibraryName}.dll";
        }

        if (OperatingSystem.IsMacOS())
        {
            return $"lib{baseLibraryName}.dylib";
        }

        return $"lib{baseLibraryName}.so";
    }

    public static string? TryResolveLibraryPath(DuelCoreKind coreKind, string? searchRoot = null)
    {
        NativeCoreDescriptor? descriptor = null;
        for (int i = 0; i < Descriptors.Count; i++)
        {
            if (Descriptors[i].CoreKind == coreKind)
            {
                descriptor = Descriptors[i];
                break;
            }
        }

        if (descriptor is null)
        {
            return null;
        }

        string baseDir = searchRoot ?? AppContext.BaseDirectory;
        string fileName = GetPlatformFileName(descriptor.BaseLibraryName);
        string directPath = Path.Combine(baseDir, fileName);
        if (File.Exists(directPath))
        {
            return directPath;
        }

        string rid = RuntimeInformation.RuntimeIdentifier;
        string ridPath = Path.Combine(baseDir, "runtimes", rid, "native", fileName);
        return File.Exists(ridPath) ? ridPath : null;
    }
}
