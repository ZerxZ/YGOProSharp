# YGOProSharp.WindBot

`YGOProSharp.WindBot` 是 YGOProSharp 的独立协议 Bot 客户端库。它通过 `YGOProSharp.Protocol` 连接服务端，复用 `YGOProSharp.Core` 的卡片查询能力，不嵌入服务端状态机，也不引用 `YGOProSharp.Server`、`YGOProSharp.NativeApi` 或任何具体 Lua NuGet 包。

## 来源与内置资源

- 原始参考：[IceYGO/windbot](https://github.com/IceYGO/windbot)，当前导入代码整理自 [sherry_chaos/MDPro3](https://code.moenext.com/sherry_chaos/MDPro3)。
- 内置资源：`Decks/`（`.ydk` 与 `Decks/Lua/*.lua` 卡组脚本）、`Decks/Polyglot/*.deck.json`（外部 JSON-RPC 卡组清单）、`Dialogs/`（20 套多语种 JSON 与 `Dialogs/Lua/*.lua` 对话脚本），构建时自动复制到输出目录。LuaLS 类型声明见 [lua-api/](lua-api/README.md)。

## 命令行与库式运行

```powershell
# 单 Bot 直连房间
dotnet run --project YGOProSharp.Cli/YGOProSharp.Cli.csproj -c Release -- windbot DbPath=cards.cdb Host=127.0.0.1 Port=7911 Deck=AI_Yubel Locale=zh-CN

# HTTP ServerMode
dotnet run --project YGOProSharp.Cli/YGOProSharp.Cli.csproj -c Release -- windbot ServerMode=true DbPath=cards.cdb ServerPort=2399 BotListPath=bots.json
```

常用参数：`Host` / `Port`（支持 `ws://` / `wss://`）、`HostInfo`、`Name`、`Deck` / `DeckFile`、`Dialog`、`DbPath` / `DbPaths`、`Locale`（`zh-CN` / `zh-TW` / `ja-JP` / `en-US` / `ko-KR`）、`ChatIntervalMs`（默认 `800`）。

在 C# 内可通过 `new WindBotService(options)` 启动异步 `StartBot(...)`（支持 `InMemoryNetworkTransport` 零端口内联），或调用 `CreateDirectClient(...)` 在无后台线程模式下同步喂入 STOC 包并拉取 CTOS 响应。

## 扩展能力

1. **NLua 泛用 Lua 卡组与对话 DSL（`ILuaRuntime`）**
   - `WindBot` 仅依赖 `YGOProSharp.Abstractions.Scripting.ILuaRuntime` 抽象，由 `YGOProSharp.Cli` 默认注入经过反射黑名单、内存上限与指令步数熔断加固的 `NLuaRuntime`（Lua 5.4）。
   - 支持声明式 `deck("Name", { ... })`（挂载 `card(id, { summon, sp_summon, activate, reposition, monster_set, spell_set })` 钩子与双脑慢思考 `emit_thought` / `ask_external_agent`）及 `dialog("Name", { ... })`（支持 `locale(...)` 多语种分支）。
2. **多语言 JSON-RPC 2.0 外部执行器（`IDeckExecutorProvider`）**
   - 通过 `Decks/Polyglot/*.deck.json` 挂载 HTTP / WebSocket 外部 AI 服务（默认禁用本地子进程 `process` 传输以保障安全），协议方法为 `windbot/initialize`、`windbot/card_rule`、`windbot/hook`，严格只下发当前 Bot 可见场面视角，超时或异常时无缝回退内置 `DefaultExecutor`。
3. **五语种并发本地化（i18n）**
   - 每个 Bot 实例独立持有 `Locale`（`zh-CN` / `zh-TW` / `ja-JP` / `en-US` / `ko-KR`），自动匹配 `Data/locales/<Locale>/cards.cdb` 报卡名、对应语种台词与 `HintMsg` 提示。
