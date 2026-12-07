# YGOProSharp 架构说明

YGOProSharp 通过严格的程序集单向依赖拆分核心领域、客户端网络协议、决斗内核、服务端房间状态机、持久化控制面与外部 Bot / AI 代理。

## 模块分层与依赖方向

```text
Cli -> Web -> Mcp -> AgentBridge -> Core + Protocol + Abstractions
                  -> Persistence -> Abstractions
                  -> Server -> Core + Protocol + NativeApi / EgoOcg -> Abstractions
Cli -> WindBot -> Core + Protocol + Abstractions
```

- **`YGOProSharp.Abstractions`**：跨项目契约（`IDuelFactory` / `IDuelSession` / `ILuaRuntime`）、OCG DTO 与统一日志入口 `AppLog`。
- **`YGOProSharp.Generators`**：Roslyn 增量源生成器（Web 声明式路由映射、WindBot 执行器目录、EgoOcg Lua 绑定/常量目录与线协议编解码）。
- **`YGOProSharp.Core`**：卡片、卡组编解码与静态画像、禁限表、受管 DIY 包与热重载资源提供器。仅在 `SqliteCardDatabaseManager` 内访问只读 `cards.cdb`，不依赖协议或原生层。
- **`YGOProSharp.Protocol`**：CTOS/STOC 帧边界（`PacketFramer` / `PacketReader`）与 TCP / WebSocket / 内存（`InMemoryNetworkTransport`）双端传输。
- **`YGOProSharp.NativeApi` / `YGOProSharp.NativeApi.Edo` / `YGOProSharp.NativeApi.Kcg` / `YGOProSharp.EgoOcg`**：并存的决斗内核运行时封装（YGOPro 原生 `ocgcore`、EDOPro 原生 `ocgcore_edo`、KCG 原生 `ocgcore_kcg`、以及基于 `NLua` Lua 5.4 协程沙箱的纯 C# `EgoOcg`）。
- **`YGOProSharp.Server`**：管理 1v1 / Match / 2v2 Tag 房间生命周期、`Player` CTOS 分发、`GameAnalyser` 消息转译（严格执行双视角暗牌遮罩）、Replay 与 Addon，不反向依赖 `Persistence` / `Web` / `Mcp`。
- **`YGOProSharp.Persistence`**：唯一承载运营数据库（SQLite WAL / PostgreSQL）与多级缓存（`HybridCache` + Redis）的基础设施层，物理隔离于只读 `cards.cdb`。
- **`YGOProSharp.AgentBridge` & `YGOProSharp.Mcp`**：纯粹通过 `Protocol` 内存或网络流接入服务端房间，严禁直接读取 `Server` 内部状态，天然保障 1v1 / 2v2 战争迷雾与公平性。
- **`YGOProSharp.WindBot`**：独立协议客户端库，仅依赖 `Abstractions` / `Core` / `Protocol`；统一由 `YGOProSharp.Cli` 注入 `NLuaRuntime`（Lua 5.4 沙箱）。
- **`YGOProSharp.Web` & `YGOProSharp.Cli`**：ASP.NET Core 控制面与唯一命令行组合根，负责配置解析、日志装配与进程生命周期管理。

## 核心调用链摘要

1. **网络收包到决斗步进**：`NetworkServer / WebSocket / InMemoryTransport -> PacketFramer -> BinaryClient -> Player.Parse -> Game -> IDuelSession (NativeApi 或 EgoOcg) -> GameAnalyser -> STOC 广播（按阵营脱敏暗牌）`。
2. **外部 AI / Bot 零特权接入**：`MCP Client -> YGOProSharp.Mcp -> AgentDuelSession (AgentBridge) -> InMemoryNetworkTransport -> Server`（与真实玩家走完全一致的 CTOS/STOC 协议流）。
3. **Lua 统一沙箱运行时**：全仓 Lua 执行（`WindBot` Lua 卡组/对话、`EgoOcg` 卡片 `.lua` / `.ers` 脚本与 `.erc` 配置）统一运行在受指令预算、耗时上限与反射黑名单保护的 **NLua（Lua 5.4）** 沙箱上。

外部参考项目与许可证隔离原则见 [参考项目索引](reference-projects.md)。
