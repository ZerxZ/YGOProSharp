# YGOProSharp.Mcp

`YGOProSharp.Mcp` 是零内置大模型 SDK 的标准 **Model Context Protocol (MCP)** 服务端实现，提供 **Streamable HTTP（`/mcp`）** 与 **本地 `stdio` 转发（`McpStdioRelay`）** 两种传输模式。

## 角色与权限分级

- **`spectator`**：只读查询房间列表、公开观战局面、卡库与禁限卡表。
- **`player`**：在 `spectator` 基础上开放自建房间与召唤陪练（`room_create`、`room_spawn_windbot`，受 `AllowedRooms` 白名单约束）、禁限自适应选卡组（`duel_list_preset_decks`、`duel_set_deck`、`duel_get_deck_list`）、实时结算对局操作（`duel_join_room`、`duel_set_ready`、`duel_wait_for_turn`、`duel_get_observation`、`duel_submit_action`）、批量连招与自动跳过连锁（`duel_submit_batch`、`duel_auto_play`、`duel_configure_policy`）以及战术记忆与 2v2 搭档协同（`duel_update_plan`、`duel_sync_partner_tactic`）。支持 `detail = "none" | "minimal" | "standard" | "full"` 多级紧凑快照。
- **`diy_creator`**：在后台控制端口开放 DIY 单卡沙盒测试、DIY 提案/写入、卡组效文巡检、WindBot Lua 沙箱脚本保存与进程内闪电自博弈模拟（`windbot_simulate_match`）。
- **`admin`**：在后台控制端口开放服务状态查询、强制关房与踢人裁判操作（同样严禁透视进行中对局暗牌）。

## 双端口挂载隔离

- 前台玩家门户端口（默认 `:7913/mcp`）：严格限制仅允许 `player` 与 `spectator` 角色令牌访问。
- 后台管理控制端口（默认 `:7912/mcp`）：支持全角色令牌访问。
- 请使用 `Authorization: Bearer <token>` 请求头或 `YGOProSharp.Cli mcp` 本地 `stdio` 转发。启用顾问后，这两个端口的所有 MCP 请求都要求请求头认证。请勿把凭证放进 URL。

## WindBot 单局顾问

顾问默认关闭。它只对指定的内置 Bot 生效，支持单挑和 Match 中首次匹配的一局。Tag、旁观、未确认席位和 `StrategyPreview` 预览不启用。服务端不调用模型，外部 MCP 客户端按需加载 [windbot-advisor](skills/windbot-advisor/SKILL.md)。构建 CLI 后，该文件也位于输出目录的 `skills/windbot-advisor/`。

1. 先通过面板签发 `player` 令牌，建议只允许目标陪练房间。使用现有令牌记录的 GUID 配置 `BotAdvisorTokenId`。凭证原文只保存在外部 MCP 客户端。需要审批的令牌不能使用顾问。
2. 选择完整房间名和大厅席位。席位 `0`、`1` 按入座位置计，不随先后手改变。以下示例为默认房间 0 号位的内置 Bot 开启顾问，`$advisorId` 是上一步的令牌记录 GUID。
3. 在相同运营数据库配置下启动服务端。指定其他房间时可省略 `AddBot` 和 `BotDeck`，然后在目标房间召唤内置 Bot。召唤者不会自动获得顾问权限。

```powershell
dotnet run --project YGOProSharp.Cli -c Release -- server RootPath=. EnableWeb=true MultiRoom=true AddBot=true BotDeck=OldSchool EnableBotAdvisor=true BotAdvisorTokenId=$advisorId BotAdvisorRoom=default BotAdvisorSeat=0
```

每个 CLI 进程的这份授权只绑定首个匹配的 Bot 实例与一局对局。`player` 或 `admin` 角色还须匹配配置的令牌 ID 和令牌的房间白名单。即使是管理员也不能通过其他令牌读取或提交。未授权时两个工具均从列表隐藏，直接调用也会被拒绝。

| MCP 工具 | 参数与返回 |
|---|---|
| `windbot_get_context` | 提供 `room`、`seat`。返回 `context`、`tactics`、`lifetimeSeconds`。局面只有双方 LP、手牌张数、场上数量、盖卡数量、表侧攻击与守备表示怪兽的最高相应数值、回合和阶段。没有卡号、玩家名、牌堆顺序或合法候选列表。 |
| `windbot_submit_advice` | 提供 `room`、`seat`、`duelId`、`version` 和 `tactic`。使用最新 `context` 中的标识与版本。战术为 `summon_strongest`、`summon_over_opponent`、`direct_attack` 或 `battle_plan`。 |

公开摘要改变、提交、消费、过期或重试都会更新版本。一次只保留一条建议，重复提交、未知战术、额外参数或旧版本都会被拒绝。建议从登记起最多有效 15 秒，本地策略优先。未匹配时仍按原规则行动。重试会清除待用建议，结束、换座、切换对局、重载局面和断线会关闭授权。外部客户端离线时 Bot 照常运行，已登记的建议仍按原时限处理。下一局需重新授权，C# 宿主可新建 [WindBotAdvisorGrant](WindBotAdvisorGrant.cs)。

参见 [HTTP 权限与调用测试](../YGOProSharp.Tests/WindBotAdvisorMcpTests.cs)和[并发、时效与协议回放测试](../YGOProSharp.Tests/WindBotAdvisorTests.cs)。
