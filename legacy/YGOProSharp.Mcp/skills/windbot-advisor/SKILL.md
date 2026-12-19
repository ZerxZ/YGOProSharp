---
name: windbot-advisor
description: 为已获单局授权的 YGOProSharp WindBot 读取公开场面并建议一次后续战术。用于用户明确指定 Bot 房间和大厅席位的陪练或局面分析，不代替玩家操作自己的对局。
---

# WindBot 单局顾问

使用宿主已连接的 MCP 服务。房间名和大厅席位取自用户指定的目标或已配置的授权范围，席位为 0 或 1，和先后手无关。缺少范围时先确认目标，不要猜测或枚举其他房间。无需在消息中索取凭证。

## 读取局面

调用 `windbot_get_context(room, seat)`。若工具不可用或返回 `advisor_unavailable`，说明当前没有可用授权或对局，停止本次操作。保留返回的 `context.duelId` 和 `context.version`。只用摘要中可见的数值，缺失的攻守值表示未知。`self` 指被授权的 Bot。

用户只想分析时，说明建议和依据即可。用户明确要求给 Bot 提交建议，且当前没有 `pendingTactic` 时，才从返回的 `tactics` 中选择一项。

- `summon_strongest` 在主要阶段优先通常召唤已知攻击力最高的合法候选。
- `summon_over_opponent` 仅在对方场上有怪兽，且已知能越过其最高战斗数值时建议通常召唤。里侧怪兽会让比较失去依据。
- `direct_attack` 只在对方没有怪兽且引擎允许直攻时优先直攻。
- `battle_plan` 在战斗阶段由本地策略比较可见数值、选择攻击或退出战斗。

## 提交与停止

调用 `windbot_submit_advice(room, seat, duelId, version, tactic)`，沿用本次摘要的原始标识和版本。只提交战术名，不附加卡号、下标、脚本或自由文本。`accepted` 表示已登记。Bot 的本地策略优先，只有之后匹配的合法菜单才会消耗这条建议。不要把登记成功报告为动作已经执行。

建议最多保留 `lifetimeSeconds` 秒，匹配一次即失效。若返回 `advice_rejected` 或请求超时，可重新读取一次摘要确认状态，避免重复提交。对局标识变化、权限失效或已有待用建议时停止。不要改用玩家操作工具控制 Bot。
