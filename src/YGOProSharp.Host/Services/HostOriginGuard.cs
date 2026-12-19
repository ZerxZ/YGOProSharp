namespace YGOProSharp.Host.Services;

/// <summary>
/// 本机 Origin 校验中间件（对齐 docs/specs/api-contract.md：Host 校验 Origin，阻断跨站 CSWSH 与跨站 API/MCP 试探）。
/// 无 Origin 头的本机非浏览器客户端（CLI / TestServer / curl / MCP 客户端）放行；
/// 携带 Origin 头的浏览器请求仅允许回环地址（localhost / 127.0.0.1 / ::1）或与当前请求 Host 同源。
/// </summary>
public static class HostOriginGuard
{
    public static bool IsAllowedOrigin(string? originHeader, string? requestHost)
    {
        if (string.IsNullOrWhiteSpace(originHeader))
        {
            return true;
        }

        if (!Uri.TryCreate(originHeader.Trim(), UriKind.Absolute, out Uri? originUri))
        {
            return false;
        }

        if (originUri.Scheme is not ("http" or "https"))
        {
            return false;
        }

        if (originUri.IsLoopback ||
            string.Equals(originUri.Host, "localhost", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(originUri.Host, "127.0.0.1", StringComparison.Ordinal) ||
            string.Equals(originUri.Host, "::1", StringComparison.Ordinal))
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(requestHost))
        {
            string hostOnly = requestHost.Split(':')[0];
            if (string.Equals(originUri.Host, hostOnly, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
