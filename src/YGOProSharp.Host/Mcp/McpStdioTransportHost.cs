using System.Text;

namespace YGOProSharp.Host.Mcp;

/// <summary>
/// 纯净 MCP stdio 传输循环（--mcp-stdio）。
/// 严格通过底层流读写 UTF-8 JSON-RPC 2.0 换行帧，禁用 Console.Write* 并隔离日志输出，避免污染协议帧。
/// </summary>
public static class McpStdioTransportHost
{
    public static async Task RunAsync(
        McpServerDispatcher dispatcher,
        Stream inputStream,
        Stream outputStream,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dispatcher);
        ArgumentNullException.ThrowIfNull(inputStream);
        ArgumentNullException.ThrowIfNull(outputStream);

        using var reader = new StreamReader(inputStream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        await using var writer = new StreamWriter(outputStream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), leaveOpen: true)
        {
            AutoFlush = true,
            NewLine = "\n",
        };

        while (!cancellationToken.IsCancellationRequested)
        {
            string? line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (line is null)
            {
                break;
            }

            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            string response = dispatcher.HandleJsonRpcLine(line);
            if (!string.IsNullOrEmpty(response))
            {
                await writer.WriteLineAsync(response.AsMemory(), cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
