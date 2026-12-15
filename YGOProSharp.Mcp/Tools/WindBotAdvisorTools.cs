using System.ComponentModel;
using ModelContextProtocol.Server;
using WindBot;
using YGOProSharp.Persistence;
using YGOProSharp.Persistence.Security;

namespace YGOProSharp.Mcp.Tools;

/// <summary>只处理公开摘要和战术名称，不读取房间对象，不持有发包能力。</summary>
public sealed class WindBotAdvisorTools(WindBotAdvisorGrant grant) : IScopedMcpTools
{
    bool IScopedMcpTools.Allows(ValidatedMcpToken caller) => grant.Allows(caller);

    [McpServerTool(Name = "windbot_get_context")]
    [McpRoles(McpRoleCodes.Player, McpRoleCodes.Admin)]
    [Description("获取已授权 WindBot 的单局公开场面、版本和可用战术。仅限指定房间和大厅席位。")]
    public ToolOutcome GetContext(
        [Description("已授权的完整房间名")] string room,
        [Description("大厅席位 0 或 1，与先后手无关")] int seat)
    {
        var context = grant.Resolve(McpCallerScope.Current.Caller, room, seat)?.GetContext();
        return context == null ? Unavailable() : ToolOutcome.Ok(new
        {
            context, tactics = BotAdvisor.Tactics, lifetimeSeconds = BotAdvisor.LifetimeSeconds
        });
    }

    [McpServerTool(Name = "windbot_submit_advice")]
    [McpRoles(McpRoleCodes.Player, McpRoleCodes.Admin)]
    [Description("登记一次后续战术。使用最新公开摘要的对局标识和版本，不会替 WindBot 提交操作。")]
    public ToolOutcome SubmitAdvice(string room, int seat, string duelId, long version,
        [Description("必须是 windbot_get_context 返回的战术名称")] string tactic)
    {
        var advisor = grant.Resolve(McpCallerScope.Current.Caller, room, seat);
        if (advisor?.GetContext() is not { } context)
            return Unavailable();
        if (!Guid.TryParseExact(duelId, "D", out var id) || context.DuelId != id
            || !advisor.TrySubmit(id, version, tactic))
            return ToolOutcome.Fail(new { error = "advice_rejected", message = "建议无效、已有待用建议或版本已改变，请重新获取公开摘要。" });

        return ToolOutcome.Ok(new { accepted = true, lifetimeSeconds = BotAdvisor.LifetimeSeconds });
    }

    private static ToolOutcome Unavailable() =>
        ToolOutcome.Fail(new { error = "advisor_unavailable", message = "当前没有可用的授权对局。" });
}
