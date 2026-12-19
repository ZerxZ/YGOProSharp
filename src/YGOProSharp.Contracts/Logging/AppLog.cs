using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace YGOProSharp.Contracts.Logging;

/// <summary>
/// 全局结构化日志网关。业务层严禁直接向标准输出或标准错误流打印文本，保障 MCP stdio 与嵌入式宿主纯净性。
/// </summary>
public static class AppLog
{
    private static ILoggerFactory _factory = NullLoggerFactory.Instance;

    public static ILoggerFactory Factory => Volatile.Read(ref _factory);

    public static void Configure(ILoggerFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        Volatile.Write(ref _factory, factory);
    }

    public static ILogger CreateLogger(string categoryName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(categoryName);
        return Factory.CreateLogger(categoryName);
    }

    public static ILogger<T> CreateLogger<T>() => Factory.CreateLogger<T>();
}
