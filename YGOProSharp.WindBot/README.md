# YGOProSharp.WindBot

`YGOProSharp.WindBot` 是 YGOProSharp 的独立协议 Bot 客户端库。它通过 `YGOProSharp.Protocol` 连接服务端，复用 `YGOProSharp.Core` 的卡片查询能力，不嵌入服务端状态机，也不引用 `YGOProSharp.Server`、`YGOProSharp.NativeApi` 或任何具体 Lua NuGet 包。

## 来源与内置资源

- 原始参考：[IceYGO/windbot](https://github.com/IceYGO/windbot)，当前导入代码整理自 [sherry_chaos/MDPro3](https://code.moenext.com/sherry_chaos/MDPro3)。
- 内置资源：`Decks/`（`.ydk` 与 `Decks/Lua/*.lua` 卡组脚本）、`Decks/Polyglot/*.deck.json`（外部 JSON-RPC 卡组清单）、`Dialogs/`（20 套多语种 JSON 与 `Dialogs/Lua/*.lua` 对话脚本），构建时自动复制到输出目录。LuaLS 类型声明见 [lua-api/](lua-api/README.md)。

## 单机对局

宿主已有 Classic 决斗工厂和卡库时，引用 [YGOProSharp.SinglePlayer](../YGOProSharp.SinglePlayer/YGOProSharp.SinglePlayer.csproj)。它在同一进程内创建一局玩家对 WindBot 的 1v1。无需启动 CLI、Web 或 MCP，没有对外监听端口。卡组用 `YdkSerializer.LoadFile` 读取，也可直接从内存传入 `YdkDeckData`。

```csharp
using WindBot;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;
using YGOProSharp.SinglePlayer;

static LocalDuel StartMatch(IDuelFactory factory, ICardRepository cards,
    INamedCardRepository names, YdkDeckData playerDeck, YdkDeckData botDeck)
{
    var match = LocalDuel.Create(new LocalDuelResources(factory, cards, names));
    match.Start(playerDeck, new WindBotInfo
    {
        Deck = "AI_Yubel",
        DeckData = botDeck,
        Name = "Yubel"
    });
    return match;
}
```

- `factory` 来自已初始化的 `EgoOcgRuntime` 或 `NativeOcgRuntime`。卡片数据、脚本和显示文本应对应同一份资源。宿主保有它们的所有权，对局结束后先释放 `LocalDuel`。
- `Deck` 选择执行器。`DeckData` 覆盖卡组文件，省略时使用执行器配置的文件。单机模式找不到指定执行器会报错，需要随机对手时显式传 `random`。
- 在同一线程每帧调用一次 `var view = match.Tick()`。读取 `view.SelfSide`、`view.OpponentSide` 和 `view.PendingPrompt`。无新消息时复用快照，展示事件时按 `LastEventSeq` 去重。新询问使用自己的 `PromptId`。
- 玩家点击选项后，单选调用 `match.SubmitAction(prompt.PromptId, choice.ActionIndex)`，多选调用 `match.SubmitCards(prompt.PromptId, indices)`。检查返回的 `Success` 和 `Message`。过期或无效选择不会消耗当前询问。提交后继续 Tick 接收结算。
- `Pause()` 暂停推进与提交，`Resume()` 恢复，`Surrender()` 投降。单机关闭房间倒计时。等到 `match.IsEnded` 后读取 `match.View.DuelResult`，断线时结果可能为空。每次重开创建新实例。
- 默认策略沿用现有执行器。需要自定义 Lua 卡组或对话时，使用接收 `WindBotRuntimeOptions` 的 `LocalDuelResources` 构造函数。同步 Tick 包含实际决策成本，避免在自定义回调里阻塞或访问网络。

完整的双引擎对战样例见 [SinglePlayerTests](../YGOProSharp.Tests/SinglePlayerTests.cs)。

## 直接调用 C# 战术

已有自己的决斗流程时，只需引用 WindBot。将当前席位可见的只读局面和引擎提供的合法动作传给 `WindBotPlayer.Decide`。宿主负责出牌。纯评分入口不读取卡库，也不维护对局历史。

```csharp
using WindBot;
using YGOProSharp.Abstractions.Ocg.Enums;

var player = new WindBotPlayer(BotSkills.SummonStrongest, BotSkills.DirectAttack);
var board = new BotObservation(1, DuelPhase.Main1, 8000, 8000, [1001], 5, [], []);
BotAction[] actions = [new(BotActionKind.EndPhase), new(BotActionKind.Summon, 1001, 1800)];
var decision = player.Decide(board, actions); // ActionIndex 为 1
```

把同一个 `player` 传给 `WindBotInfo.Strategy` 即可在 1v1 主阶段和战斗阶段启用评分。每个 `BotSkill` 对一个候选返回整数或 `null`。采用最高分，平分保留候选顺序。所有战术都放弃或抛出异常时，接入层调用原卡组执行器。独立调用时，无建议返回 `null`，战术异常直接交给宿主处理。Tag、连锁、选卡和后续代价仍由旧执行器处理。复杂展开需要预选目标时，建议让相关战术返回 `null`。

Lua 和 ERS 战术通过 `LuaBotSkill` 使用宿主注入的沙箱。每个实例拥有独立脚本上下文。只传基础值，脚本可以返回带 `score` 的表或定义同名全局函数。以 `.ers` 结尾的文件由支持 `IEraDeckCompiler` 的运行时先编译。示例中的 `runtime` 是宿主提供的 `ILuaRuntime`。

```csharp
using var skill = new LuaBotSkill(runtime, """
    function score(kind, code, attack, direct, description, lp, opponentLp, turn, phase, enemyCount)
        if kind == "Summon" and attack then return attack end
        return nil
    end
    """);
var strategy = new WindBotPlayer(skill.Score, BotSkills.DirectAttack);
```

每个 `WindBotService` 独立持有卡库、语言、卡组与对话注册表。用 `service.GetAvailableDeckNames()` 查询实例目录。旧静态入口保留默认配置，旧卡组的静态查询只在当前客户端的同步调用期间切换上下文。新扩展应显式接收需要的数据。不要在后台任务中依赖这项兼容行为。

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
