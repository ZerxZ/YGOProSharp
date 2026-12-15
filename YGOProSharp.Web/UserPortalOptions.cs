using YGOProSharp.Core.Cards;
using YGOProSharp.Server;
using YGOProSharp.Mcp;

namespace YGOProSharp.Web;

/// <summary>
/// 面向普通玩家与社区访客的前台用户面板配置项（与管理后台独立端口监听、独立路由表物理隔离）。
/// </summary>
public sealed record UserPortalOptions
{
    /// <summary>可选的单局 WindBot 战术建议授权，默认关闭。</summary>
    public WindBotAdvisorGrant? WindBotAdvisor { get; init; }

    /// <summary>
    /// 前台用户面板监听地址（默认 <c>127.0.0.1</c>，公网开放给玩家时可设为 <c>0.0.0.0</c>）。
    /// </summary>
    public string Host { get; init; } = "127.0.0.1";

    /// <summary>
    /// 前台用户面板独立端口（默认 <c>7913</c>，与游戏服 <c>7911</c>、管理后台 <c>7912</c> 互不共用；测试中可设为 <c>0</c>）。
    /// </summary>
    public int Port { get; init; } = 7913;

    /// <summary>
    /// 可选：在玩家面板展示的联机服务器地址提示（为空时前端自动取当前访问域名）。
    /// </summary>
    public string? PublicGameHost { get; init; }

    /// <summary>
    /// 玩家面板专属会话 Cookie 名称（与管理后台 <c>ygp_sid</c> 独立，避免同域名双开互相覆盖）。
    /// </summary>
    public string SessionCookieName { get; init; } = "ygp_portal_sid";

    public bool RequireHttpsCookie { get; init; }

    /// <summary>
    /// 可选：管理面/MCP 端口提示，用于玩家面板生成外部 AI MCP 接入示例 URL。
    /// </summary>
    public int? McpPortHint { get; init; }

    /// <summary>
    /// 前端静态构建产物目录（为空时自动探测 <c>wwwroot</c>）。
    /// </summary>
    public string? StaticFilesRoot { get; init; }

    /// <summary>
    /// 可选：提供带名称与效果文本的卡片查询仓库（用于玩家卡查与 DIY 图鉴展示）。
    /// </summary>
    public Func<INamedCardRepository>? NamedCardRepositoryProvider { get; init; }

    /// <summary>
    /// 可选：由宿主注入的内置 WindBot 召唤回调（供 player 角色通过 MCP 自助召唤 AI 陪练或补齐 2v2 空位）。
    /// </summary>
    public Func<Game, string?, string?, int, IReadOnlyList<string>>? WindBotSpawner { get; init; }

    /// <summary>
    /// 可选：获取当前内置 WindBot 支持的卡组列表。
    /// </summary>
    public Func<IReadOnlyList<string>>? AvailableBotDecksProvider { get; init; }
}
