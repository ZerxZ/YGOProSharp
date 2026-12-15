using WindBot;
using YGOProSharp.Persistence;
using YGOProSharp.Persistence.Security;

namespace YGOProSharp.Mcp;

/// <summary>由宿主指定令牌标识、房间和大厅席位。首次匹配的内置 Bot 只绑定一局。</summary>
public sealed class WindBotAdvisorGrant
{
    private readonly Guid _tokenId;
    private readonly string _room;
    private readonly BotAdvisor _advisor;

    public WindBotAdvisorGrant(Guid tokenId, string room, int seat, TimeProvider? clock = null)
    {
        if (tokenId == Guid.Empty)
            throw new ArgumentException("必须指定非空的 MCP Token ID。", nameof(tokenId));
        ArgumentException.ThrowIfNullOrWhiteSpace(room);
        if (room.Contains('#') || room.Any(char.IsControl) || room.Trim() != room)
            throw new ArgumentException("顾问只接受完整房间名，不能包含规则前缀或控制字符。", nameof(room));
        _tokenId = tokenId;
        _room = room;
        _advisor = new BotAdvisor(seat, clock);
    }

    /// <summary>仅由组合根给目标房间的内置 Bot 装配，实际席位在协议握手后验证。</summary>
    public BotAdvisor? ForRoom(string? room) =>
        string.Equals(room, _room, StringComparison.OrdinalIgnoreCase) ? _advisor : null;

    internal bool Allows(ValidatedMcpToken caller) =>
        caller.TokenId == _tokenId && !caller.RequireApproval
        && caller.McpRole is McpRoleCodes.Player or McpRoleCodes.Admin
        && (caller.AllowedRooms.Count == 0 || caller.AllowedRooms.Contains(_room, StringComparer.OrdinalIgnoreCase));

    internal BotAdvisor? Resolve(ValidatedMcpToken caller, string room, int seat) =>
        Allows(caller) && _advisor.Seat == seat ? ForRoom(room) : null;
}
