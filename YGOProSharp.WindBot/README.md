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
   - 卡组支持 `deck("Name") ... deck_end()`、返回模块、全局函数三种写法。可注册 `on_summon`、`on_activate` 等规则，也可通过 `emit_thought` / `ask_external_agent` 接入思考和决策。
2. **多语言 JSON-RPC 2.0 外部执行器（`IDeckExecutorProvider`）**
   - 通过 `Decks/Polyglot/*.deck.json` 挂载 HTTP / WebSocket 外部 AI 服务（默认禁用本地子进程 `process` 传输以保障安全），协议方法为 `windbot/initialize`、`windbot/card_rule`、`windbot/hook`，严格只下发当前 Bot 可见场面视角，超时或异常时无缝回退内置 `DefaultExecutor`。
3. **五语种并发本地化（i18n）**
   - 每个 Bot 实例独立持有 `Locale`（`zh-CN` / `zh-TW` / `ja-JP` / `en-US` / `ko-KR`），自动匹配 `Data/locales/<Locale>/cards.cdb` 报卡名、对应语种台词与 `HintMsg` 提示。

## 用 Lua 或 EraScript 组合卡组规则

把脚本放入 `Decks/Lua/` 或通过 `LuaDeckDir` 指定目录。命令行的 `Deck` 应和脚本文件名、`deck(...)` 名称相同。省略后缀时，同一目录先查 `.lua` 再查 `.ers`。指定后缀时只加载该文件。用 `set_deckfile` 指定实际的 `.ydk`。

```lua
component("attacker", function(id)
    on_summon(id)
    on_repos(id)
end)

deck("MyAttackers")
    set_deckfile("AI_OldSchool")
    add_component("attacker", 43096270)
    add_component("attacker", 69247929)
    on_goto_battle()
    on_goto_end()
deck_end()
```

`component(name, apply)` 在当前执行器内登记规则组。每次 `add_component(name, options)` 都会在当前位置展开，保留规则优先顺序。`options` 可传卡号或配置表。写在顶层的组件可用于同一文件的多个卡组，未选中的卡组不会展开组件。

[EraScript 示例](Decks/Lua/ExampleComponents.ers) 用带类型的函数声明同一组规则。构建 CLI 时需有同级 `EraScript` 源码仓库，也可用 `-p:EraScriptRepoRoot=完整路径` 指定。CLI 在独立的 NLua 沙箱中运行编译结果。自定义宿主可实现 `IEraDeckCompiler`。关闭本地编译器后仍可使用 Lua 卡组，显式请求 `.ers` 会提示缺少编译器。

```powershell
dotnet run --project YGOProSharp.Cli -c Release -- windbot DbPath=cards.cdb Host=127.0.0.1 Port=7911 Deck=ExampleComponents
```
