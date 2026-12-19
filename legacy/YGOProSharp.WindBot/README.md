# YGOProSharp.WindBot

`YGOProSharp.WindBot` 是 YGOProSharp 的独立协议 Bot 客户端库。它通过 `YGOProSharp.Protocol` 连接服务端，复用 `YGOProSharp.Core` 的卡片查询能力，不嵌入服务端状态机，也不引用 `YGOProSharp.Server`、`YGOProSharp.NativeApi` 或任何具体 Lua NuGet 包。

## 来源与内置资源

- 原始参考：[IceYGO/windbot](https://github.com/IceYGO/windbot)，当前导入代码整理自 [sherry_chaos/MDPro3](https://code.moenext.com/sherry_chaos/MDPro3)。
- `Decks/` 提供 `.ydk` 卡组，`Decks/Lua/` 提供 `.lua` 与 `.ers` 卡组脚本。`Dialogs/` 包含多语种 JSON 台词与 Lua 对话脚本。构建时自动复制这些资源。LuaLS 类型声明见 [lua-api/](lua-api/README.md)。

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

把 `player` 传给 `WindBotInfo.Strategy` 即可在 1v1 启用评分。每个 `BotSkill` 对一个候选返回整数或 `null`。采用最高分，平分保留候选顺序。没有完整建议或发生异常时，接入层调用原卡组执行器。独立调用时，无建议返回 `null`，异常交给宿主处理。

### 连锁、选卡和预览

先用 `StrategyPreview` 观察建议。保留回调时，实际响应始终交给原卡组执行器。要让战术接管它能回答的询问，将回调设为 `null` 再创建客户端。

```csharp
using WindBot;
using WindBot.Game.AI;

var suggestions = new List<BotSuggestion>();
var opponent = new WindBotInfo
{
    Deck = "AI_Yubel",
    Strategy = new WindBotPlayer(
        BotSkills.ChainEffect(1001, description: 456),
        BotSkills.PreferCard(1002, HintMsg.AddToHand)),
    StrategyPreview = suggestions.Add
};
```

示例卡号和效果描述是测试值。预览回调在对局线程上同步执行，请保持简短。战术和回调应只读取入参，避免操作客户端、修改共享状态或消耗对局随机数。

- **连锁**使用 `BotActionKind.Chain` 和 `PassChain`。从 `board.Chain` 读取时点、连锁长度与放弃权限，`action.IsForced` 标记必发项。有必发项时不提供放弃。唯一必发项直接确认。
- **选卡**使用 `WindBotPlayer.DecideCards`。设置 `board.Selection`，仅传入 `SelectCard` 候选。返回原列表索引，`null` 表示放弃建议，空数组表示主动取消或结束。默认选满足下限的最少张数，下限为零且有建议时选一张。评分不足时不擅自补齐。只有允许取消或结束时才会询问 `CancelSelection` 或 `FinishSelection`。停止分数高于最佳卡片或可选张数不足且明确给出了停止分数时停止。
- **逐步选卡**每次只选一张，`Selection.SelectedCount` 表示已选张数。战术不主动撤回。牌堆检索只提供当前询问明示的卡片，按卡号排序，不传牌堆位置。
- **原执行器**已预选的卡片和素材优先，保留攻击目标与解放权重等专用规则。没有匹配素材计划的灵摆和选和询问也由原执行器处理。双打不启用 1v1 评分，使用[双打选卡规则](#双打时保护队友的卡)。测试样例见 [WindBotPromptSkillTests](../YGOProSharp.Tests/WindBotPromptSkillTests.cs)。

### 局面评估与连续检索

`BotEvaluation.From(board)` 统计双方已知手牌和场上卡片的数量差、表侧攻击表示的攻击力合计，以及对方怪兽当前表示形式对应的最高战斗数值。对方有里侧怪兽或未知数值时，`StrongestOpponent` 为 `null`，`BotSkills.SummonOverOpponent` 会放弃建议。攻击力合计不计攻击次数、效果与伤害修正。

```csharp
using WindBot;

var opponent = new WindBotInfo
{
    Deck = "AI_Yubel",
    Strategy = YubelStrategy.Create(BotSkills.SummonOverOpponent, BotSkills.DirectAttack)
};
```

`YubelStrategy.Create()` 显式启用两条检索计划。`Terraforming` 寻找 `Nightmare Throne`，`SpiritGates` 优先寻找 `Dark Beckoning Beast`，其次是 `Chaos Summoning Beast`。可分别把它们传给 `WithSearchPlans`。其他卡组可以用同一个接口定义自己的检索顺序。下例使用测试卡号，`Description` 用于区分同卡效果。

```csharp
var search = new BotSearchPlan(1001, 1500, 1002, 1003)
{
    Description = 123,
    CanStart = board => !board.SpellsAndTraps.Contains(1001)
};
var strategy = new WindBotPlayer(BotSkills.DirectAttack).WithSearchPlans(search);
```

- **发动**只考虑己方主要阶段从手牌发动的候选。跳过手中、己方公开怪兽区或魔陷区已有的目标。剩余卡组只提供己方无序计数，追踪不可靠时不启动计划。计划与普通战术按分数竞争，平分保留靠前的候选，同一候选平分优先普通战术。
- **结算**只有实际发动的玩家、卡号和效果描述匹配才绑定连锁环。该环首次普通选卡必须是从己方牌堆加入手牌一张（提示 506、最少和最多均为 1）。目标消失时按优先级尝试下一张，全部失效时交给普通战术和原执行器。已有预选优先。重试、效果被无效、结算结束、切换阶段或换回合都不会继续使用旧计划。
- **独立调用**从 `BotDecision.Search` 读取意图。宿主确认对应效果正在结算后，调用 `search.Pick(board, candidates)` 获得原候选下标或 `null`。客户端接入时由 [EffectPlanTracker](Adapters/EffectPlanTracker.cs) 自动管理，预览只在 `BotSuggestion.Search` 中给出意图。共享策略时，每个客户端独立保存进度。自定义委托和脚本实例的状态仍归宿主管理。

### 先付代价，再选目标

`WithEffectPlans` 会返回新的策略。以下测试效果先弃掉 1004，在墓地取它为对象，结算时从卡组检索 1002 或 1003。卡号和效果描述需要和实际脚本一致。

```csharp
using WindBot;
using YGOProSharp.Abstractions.Ocg.Enums;

var plan = new BotEffectPlan(98501012, CardLocation.Hand, description: 123, score: 1500,
    BotEffectStep.Discard(1004),
    BotEffectStep.TargetInGrave(1004),
    BotEffectStep.Search(1002, 1003));
var strategy = new WindBotPlayer(BotSkills.DirectAttack).WithEffectPlans(plan);
```

[BotEffectPlan](Planning/BotEffectPlan.cs) 支持己方主要阶段从手牌、魔陷区或表侧怪兽区主动发动。场上发动需要指定效果描述。以下三步可按需省略，至少保留一步。普通选卡默认选一张，提示和区域必须匹配。融合结算还可交给[素材计划](#召唤素材与灵摆选卡)处理。

| 顺序 | 步骤 | 选卡提示 |
|---|---|---|
| 支付代价 | `Discard` 从手牌丢弃 | 501 |
| 指定对象 | `TargetInGrave` 选择墓地的卡 | 551 |
| 效果结算 | `Search` 从卡组加入手牌，或 `Revive` 从墓地特殊召唤 | 506 或 509 |
| 效果结算 | `Fusion` 可先选额外卡组的融合怪兽，再选融合素材 | 509 后接 511，或直接 511 |

### 同时选多张与可选结算

下面的测试效果会弃两张卡，用墓地中两个不同卡号的对象发动。结算时，只有引擎发来编号 456 的是否询问，Bot 才会决定要不要检索两张卡。

```csharp
var pair = new BotEffectPlan(98501012, CardLocation.Hand, 123, 1500,
    BotEffectStep.Discard(1004, 1005, 1006).Take(2),
    BotEffectStep.TargetInGrave(1005, 1006).Take(2, distinctCodes: true),
    BotEffectStep.Search(1002, 1003).Take(2).Optional(456));
var player = new WindBotPlayer().WithEffectPlans(pair);
```

- **固定张数**用 `Take(n)` 指定 1 到 63 张，要求询问的上下限均为 `n`。允许同卡号的不同副本。`distinctCodes: true` 按卡号去重。
- **可变张数**用 `TakeBetween(1, 3, preferred: 2)` 指定范围和偏好。Bot 在计划与询问的交集中选取最接近偏好的可用张数。省略 `preferred` 时默认尽量少弃牌，取对象、检索和苏生则尽量多选。若弃牌不足以满足后续墓地步骤的最低需求，Bot 会在允许的范围内增加弃牌。没有可行组合、逐张加入或撤回时，交给普通战术和原执行器。计划不主动选择零张。
- **弃牌**从手牌发动时会留出发动用的那张卡。若墓地为空且手中各有一张 1004、1005、1006，上例会弃 1005 和 1006，确保两个对象都有机会入墓。到实际询问时按合法候选再算一次。预判假设弃牌进入墓地，代价被替换或目标消失时不会撤销已支付的代价。
- **是否继续**用 `Optional(description)` 为检索或苏生绑定普通是否询问。只在对应连锁环结算时回答。先检查剩余目标是否足够，不够时直接拒绝。否则按 `AcceptEffect` 与 `DeclineEffect` 的评分决定，平分或都无评分时同意。预选优先。问题编号不符、询问缺失、脚本异常、连锁无效或重试时终止计划。战斗回卷和直接攻击的编号 30、31 留给战斗逻辑。
- **独立 C# 调用**从 `BotDecision.Effect.Steps` 按序读取 [BotEffectStep](Planning/BotEffectStep.cs)。宿主负责核对发动来源、连锁环及 `Timing`。可选步骤先调用 `player.DecideOptional(board, intent, description)`，只有返回 `true` 才等待选卡。`step.PickMany(board, candidates)` 返回原候选下标集合，单张时也可用 `Pick`。返回 `null` 时交回原执行器并放弃剩余计划。每局独立记录进度。预览通过 `BotSuggestion.Effect` 读取，不会自动支付代价。
- **尤贝尔**通过 `YubelStrategy.Create().WithEffectPlans(YubelStrategy.SpiritGatesRevival(description))` 单独启用「解门」的弃牌苏生。请传入本地脚本该效果的描述值，避免和场上回收魔法的效果混淆。默认的 `Create()` 保持两条手牌检索计划。

### 检索或苏生后继续展开

`Then` 让后续效果只参与下一次主要阶段的行动选择。下例使用[双引擎测试](../YGOProSharp.Tests/SinglePlayerTests.cs)中的卡号。第一张魔法检索第二张，第二张生效后尽量拿到三张 1002。若只剩两张，Bot 选两张。

```csharp
var follow = new BotEffectPlan(98501014, CardLocation.Hand, 123, 80,
    BotEffectStep.Search(1002).TakeBetween(1, 3));
var opener = new BotSearchPlan(98501013, 100, 98501014).Then(follow);
var strategy = new WindBotPlayer().WithEffectPlans(opener);
```

- **分支**用 `opener.Then(a, b)` 追加并列选择，用 `first.Then(second.Then(third))` 串联多个效果。每次都返回新计划。后续效果和常规策略按当前合法动作一起评分，仍会检查 `CanStart`、目标和代价。只希望在特定展开中出现的效果无需另行注册。
- **确认结果**协议客户端要求所有选中的卡在本环从卡组进入手牌，或从墓地进入怪兽区，并收到本环结算完成和连锁结束。下一次行动还会检查手牌或表侧怪兽的实际数量增量。抽到同卡号的卡不会代替检索。重试、效果无效、结果不足、换阶段或换回合时，后续分支失效，Bot 重新评估常规策略。
- **独立 C# 调用**在结算选卡时调用 `intent.PickResolution(board, candidates, out var next)` 获取原候选下标集合和[后续计划](Planning/BotContinuation.cs)。宿主确认该次移动成功、对应连锁正常结束后，在下一次行动调用 `strategy.Decide(currentBoard, legalActions, next)`，随后丢弃 `next`。接口会核对局面增量，移动消息和单次使用由独立宿主管理。预览不推进客户端进度。

参见[单卡检索](../YGOProSharp.Tests/WindBotSearchTests.cs)、[连续选卡](../YGOProSharp.Tests/WindBotEffectPlanTests.cs)、[多选组合](../YGOProSharp.Tests/WindBotMultiSelectionTests.cs)、[可选效果](../YGOProSharp.Tests/WindBotOptionalEffectTests.cs)、[跨效果展开](../YGOProSharp.Tests/WindBotContinuationTests.cs)和[双引擎单机测试](../YGOProSharp.Tests/SinglePlayerTests.cs)。

### 为下一步留牌和应对无效

在 `Then` 或 `ThenSummon` 之后调用 `PlanAhead()`，让 Bot 在本次弃牌、检索或苏生时，为下一次行动保留资源。例如 98501013 可以直接检索 1002，也能先拿到 98501014，由第二张魔法检索多张 1002。以下示例另外指定了第一张魔法被无效时的备用召唤。

```csharp
var follow = new BotEffectPlan(98501014, CardLocation.Hand, 123, 80,
    BotEffectStep.Search(1002).TakeBetween(1, 3));
var route = new BotSearchPlan(98501013, 100, 1002, 98501014)
    .Then(follow)
    .PlanAhead()
    .SummonOnInterrupted(new BotSummonPlan(1001, 60));
var player = new WindBotPlayer().WithEffectPlans(route);
```

- **资源规划**。[BotResourcePlanner](Planning/BotResourcePlanner.cs) 先满足当前效果的数量、去重与墓地需求，再比较相同张数的可行组合。它根据剩余手牌、墓地、卡组计数和表侧怪兽，估算能否支付下一步的代价或保留召唤来源。后续分数包含 `Risk` 扣分，同分保留原优先级。每次询问最多检查 512 个组合，包含弃牌后预估的结算选卡。没有合适的后续路线时维持当前计划的选卡顺序。
- **预测范围**。每次向前看一次自由行动，后续效果也可单独开启 `PlanAhead()`。只估算手牌或墓地的召唤来源，发动条件、额外卡组出场条件及真实合法性由下一次菜单确认。预测期间不执行 `CanStart`、Lua 或 ERS 回调。
- **备用路线**。`OnInterrupted(backupEffect)` 注册备用效果，`SummonOnInterrupted(backupSummon)` 注册备用召唤。协议客户端只有收到本环的 `MSG_CHAIN_NEGATED` 或 `MSG_CHAIN_DISABLED`，并等到 `MSG_CHAIN_END` 后才启用一次。其他环被无效、目标消失或检索失败都不能代替这个信号。备用路线与常规策略竞争，仍要通过当时的条件和资源检查。换阶段、换回合和重试会清除记录。
- **独立 C# 调用**。照常使用 `step.PickMany` 和 `intent.PickResolution`。确认本环被无效且连锁已经结束时，改用 `player.Decide(board, actions, intent.Interrupted)`，随后丢弃该记录。宿主负责核对连锁编号。

参见[资源和干扰测试](../YGOProSharp.Tests/WindBotResourcePlanTests.cs)和[双内核连续检索测试](../YGOProSharp.Tests/SinglePlayerTests.cs)。

### 召唤和诱发效果

[BotSummonPlan](Planning/BotSummonPlan.cs) 只从本次主要阶段菜单选择合法动作。用 `WithSummonPlans` 注册常规召唤，或用 `ThenSummon` 限定为检索或苏生成功后的下一次行动。下例使用[双内核单机测试](../YGOProSharp.Tests/SinglePlayerTests.cs)的卡号与效果描述。

```csharp
var trigger = new BotEffectPlan(98501016, CardLocation.MonsterZone, 456, 70,
    BotEffectStep.Search(1002));
var summon = new BotSummonPlan(98501016, 80, trigger)
{
    AcceptGenericPrompt = true,
    Risk = new BotInterruptionRisk(handPenalty: 5, setPenalty: 10)
};
var opener = new BotSearchPlan(98501015, 100, 98501016).ThenSummon(summon);
var player = new WindBotPlayer().WithEffectPlans(opener);
```

- **召唤方式**默认为从手牌通常召唤。规则特殊召唤指定 `kind: BotActionKind.SpecialSummon` 和 `from`，支持手牌、墓地和额外卡组。用 `materials` 指定选材计划。解放和格位仍使用原有逻辑，登场诱发只跟踪一只怪兽。
- **确认诱发**客户端核对选中的副本、移动、召唤宣言与成功消息。选发效果与普通连锁战术一起评分，允许放弃时可用更高分的 `PassChain` 拒绝。必发效果直接入链时自动核对来源并准备选卡。其他必发效果可以先入链。重试、召唤失败、怪兽离场或进入连锁结算都会清空尚未使用的召唤记录。
- **通用询问**原生 Classic 可能只发 `MSG_SELECT_EFFECTYN` 的通用提示 221。默认交给原卡组执行器。确认该卡在召唤时只有预期的可选效果后，才设置 `AcceptGenericPrompt = true`。此时确认发动早于真实编号可见的时点，入链时再核对卡号、格位和效果编号。若不匹配，停止后续选卡，已发送的确认无法撤销。
- **独立 C# 调用**召唤候选填写 `Location` 和 `IsOpponent = false`。宿主保留 `decision.Summon` 并确认该副本成功上场后，调用 `player.DecideTrigger(board, actions, decision.Summon, slot)`。设置 `board.Chain`，己方怪兽区的 `Chain` 候选填写 `MonsterSlot`。单个是否发动询问设置 `IsEffectQuestion = true`，只有可放弃时提供 `PassChain`。宿主核对入链来源后按 `decision.Effect` 处理选卡。详见[独立调用](../YGOProSharp.Tests/WindBotSummonPlanTests.cs)和[协议回放](../YGOProSharp.Tests/WindBotSummonTriggerTests.cs)。
- **尤贝尔**用 `YubelStrategy.Create().WithSummonPlans(YubelStrategy.DarkBeckoningBeast(description))` 单独启用「暗黑之招来神」。传入本地脚本的效果描述，召唤成功后优先寻找解门，其次寻找混沌之召唤神。原有默认策略保持不变。

### 召唤素材与灵摆选卡

[BotMaterialPlan](Planning/BotMaterialPlan.cs) 按卡号顺序从引擎给出的己方已知候选中挑选。下例优先用 1002、1003 做连接素材，也为测试用的融合魔法指定了额外卡组目标和素材。卡号与效果描述需对应本地脚本。

```csharp
var link = new BotMaterialPlan(BotMaterialKind.Link, 1002, 1003)
    { PreferredCount = 2, DistinctCodes = true };
var summon = new BotSummonPlan(1004, 100, kind: BotActionKind.SpecialSummon,
    from: CardLocation.Extra, materials: link);

var fusion = new BotMaterialPlan(BotMaterialKind.Fusion, 1002, 1003);
var spell = new BotEffectPlan(98501017, CardLocation.Hand, 123, 80,
    BotEffectStep.Fusion(fusion, 98501018));
var player = new WindBotPlayer().WithSummonPlans(summon).WithEffectPlans(spell);
```

| 计划 | 选卡提示 | 支持的候选区域 |
|---|---|---|
| `Fusion` | 511 | 手牌、怪兽区、墓地、卡组、除外区 |
| `Synchro`、`Xyz`、`Link` | 512、513、533 | 怪兽区、手牌 |
| `Pendulum` | 509 | 手牌、额外卡组 |

- **绑定时机**。规则特殊召唤用 `BotSummonPlan` 绑定，包括接触融合。融合魔法只在自己的连锁环结算时选材。脚本直接询问素材时使用 `BotEffectStep.Fusion(fusion)`，省略目标卡号。融合步骤暂不支持 `Then` 或 `ThenSummon`。
- **灵摆召唤**。用刻度卡号、`kind: BotActionKind.SpecialSummon` 和 `from: CardLocation.SpellZone` 发起。计划列出希望登场的怪兽，不给刻度绑定登场诱发。多只怪兽同时登场后的诱发仍交给原有逻辑。
- **数量和退让**。`PreferredCount` 是偏好张数。灵摆默认尽量多选，其他普通选材默认尽量少选。逐张询问只会新增或在引擎允许时结束。`DistinctCodes` 在本次候选和引擎回传的已选组内去重。独立的多轮普通选卡不会自动累积已选组。未收到匹配提示或没有可用组合时，交还原有决策流程，卡号列表只约束本计划。
- **独立 C# 调用**。从召唤计划或融合步骤的 `Materials` 取得 `materials`。`materials.Pick(prompt, cards, selected)` 返回候选原下标，逐张询问返回空集合表示结束。同调和连接的精确选和调用 `materials.PickSum(target, min, max, mandatory, cards)`，每张用 `BotSumMaterial` 提供一个或两个贡献值。张数和返回的下标只计算可选组，空集合表示必选组已满足条件。两个方法返回 `null` 都表示本计划不作答。

参见[独立选材测试](../YGOProSharp.Tests/WindBotMaterialPlanTests.cs)、[协议回放](../YGOProSharp.Tests/WindBotMaterialPromptTests.cs)和[双内核融合用例](../YGOProSharp.Tests/SinglePlayerTests.cs)。

### 根据公开信息调整优先级

检索、效果和召唤计划可单独设置 [Risk](Planning/BotInterruptionRisk.cs)，默认不扣分。比如 `new BotInterruptionRisk(5, 10, 30, 1002, 1003)` 在对方有手牌时扣 5 分，有盖放魔陷时扣 10 分，有表侧且未被标为无效的 1002 或 1003 时再扣 30 分。每类最多扣一次，扣分后照常与其他合法动作比较。分数由策略作者指定，不代表对方能干扰的概率。里侧怪兽和盖卡的卡号不会用于匹配。

### 规划战斗顺序

[BotBattlePlan](Planning/BotBattlePlan.cs) 使用当前战斗菜单和表侧怪兽数值，对比攻击顺序。策略每次只执行第一步。后面的菜单如果发生变化，Bot 会重新计算。

```csharp
var player = new WindBotPlayer(BotSkills.SummonStrongest)
    .WithBattlePlan(new BotBattlePlan(score: 100) { EnterBattleScore = 30 });
var opponent = new WindBotInfo { Deck = "AI_Yubel", Strategy = player };
```

- **进入战斗**。`EnterBattleScore` 默认留空。设置后，仅在己方主要阶段 1 有表侧攻击表示且攻击力为正的怪兽，并且菜单允许时，才建议进入战斗。战斗阶段的攻击或退出建议使用 `score` 与其他战术竞争。
- **选择顺序**。优先本次攻击取胜，然后依次比较本轮预计能否取胜、能击破多少只怪兽和总伤害。例如用 1600 攻击力击破 1500 守备力的怪兽，能为 3000 攻击力的怪兽留下直攻机会。实际直攻仍需引擎允许。没有有利攻击时优先转主要阶段 2，其次结束回合。都不可选时交还其他策略或原执行器。
- **直攻、目标和卷回**。[BattleTracker](Adapters/BattleTracker.cs) 核对当前攻击者，处理直攻询问 31、目标提示 549 和卷回询问 30。会根据实际目标组和最新数值复核。原目标不可选时优先换成有利目标，可取消且没有合适对象时取消，避免反复选择同一攻击者。
- **估算边界**。每只怪兽按一次攻击估算。只考虑明确可直攻的动作、能单方面击破的表侧目标，以及清场后可能出现的直攻机会。里侧或未知数值不当作零。没有模拟穿防、伤害修正、战斗破坏抗性、额外攻击和对手连锁。
- **独立 C# 调用**。`player.Decide(board, actions)` 的 `ActionIndex` 属于本次菜单。`decision.Attack` 和 `BotSuggestion.Attack` 中的 `TargetIndex` 属于 `board.OpponentMonsters` 快照，直攻时为空。填入表侧怪兽的 `Slot` 可区分同名副本。收到实际攻击对象列表后用 `intent.PickTarget(attack, opponentLifePoints, candidates)` 取得新列表下标，返回 `null` 时按引擎提供的取消或强制选择规则处理。

参见[战斗策略与回放](../YGOProSharp.Tests/WindBotBattlePlanTests.cs)、[双内核实战](../YGOProSharp.Tests/SinglePlayerTests.cs)和[卷回测试](../YGOProSharp.Tests/EgoOcgTurnAndResponseTests.cs)。

### Lua 和 ERS

卡组脚本和独立战术都能在加载时声明计划。`.ers` 文件由实现 `IEraDeckCompiler` 的宿主编译到 Lua。示例中的 `runtime` 是宿主提供的 `ILuaRuntime`。

```csharp
using var skill = new LuaBotSkill(runtime, """
    plan_search(80312545, 3500, 81034083)
        then_summon(81034083, 3400)
        interrupted_summon(27439792, 2500)
    plan_battle(100, 30)
    """, "opening.lua");
var bot = new WindBotInfo { Deck = "AI_Yubel", Strategy = skill.Player };
```

这个策略从手牌发动「七精的解门」，检索「暗黑之招来神」。如果检索成功且下一次菜单允许，尝试通常召唤它。只有收到本次效果被无效的消息，才会在连锁结束后考虑手牌中的「混沌之召唤神」。所有计划都要与当前合法动作匹配。

| 声明 | 作用 |
|---|---|
| `plan_search(source, score, targets[, max])` | 从手牌发动检索。目标可以是一个卡号或按优先级排列的数组。默认选一张，指定上限后尽量多选。 |
| `then_search(source, score, targets[, max])`、`then_summon(code, score)` | 成功后下一次自由行动的备选项，自动启用资源规划。 |
| `interrupted_search(source, score, targets[, max])`、`interrupted_summon(code, score)` | 对应连锁环被无效后的备选项，仅考虑一次。 |
| `plan_summon(code, score)`、`plan_summon_search(code, score, description, targets)` | 通常召唤。后者还绑定登场时与指定描述相符的检索。 |
| `plan_special(code, score, from)` | 规则特殊召唤，来源可用 `"Hand"`、`"Grave"` 或 `"Extra"`。 |
| `plan_material_summon(code, score, kind, priorities)` | 规则特殊召唤并指定素材卡号优先级。`Fusion`、`Synchro`、`Xyz`、`Link` 从额外卡组开始，`Pendulum` 从魔陷区的刻度开始。 |
| `plan_battle(score[, enterScore])` | 规划攻击。可选第二个分数用于在主要阶段 1 进入战斗。 |
| `plan_chain(code, score[, description])`、`plan_card(code, hint, score)` | 按效果描述给连锁评分，或按提示给选卡评分。 |

同一组 `then_*` 和 `interrupted_*` 都属于最近的 `plan_search`，并列为备选动作。新的 `plan_*` 或卡组作用域边界会结束这一组。每个策略最多 256 项声明，每组目标或素材优先级最多 128 个卡号。分数为 32 位整数。回调执行时不能再追加计划。

**独立战术**使用 `LuaBotSkill`，每个实例有独立的沙箱，脚本只接收基础值。可以只写计划，也可以通过全局函数或模块表提供以下任一评分函数，返回整数或 `nil`。`skill.Player` 保留计划和评分回调，`skill.Score` 只调用评分函数。需要叠加 C# 评分时用 `WithSkills`，并在对局期间保持 `skill` 存活。

```csharp
using var skill = new LuaBotSkill(runtime, """
    function score(kind, code, attack, direct, description, lp, opponentLp, turn, phase, enemyCount, opponentHandCount, opponentSetSpellCount)
        if kind == "Summon" and attack then return attack end
        return nil
    end
    function score_chain(kind, code, description, forced, timing, canPass, length, lastByOpponent, location, opponent)
        if kind == "Chain" and code == 1001 and description == 456 then return 90 end
    end
    function score_card(kind, code, hint, min, max, canCancel, stepwise, canFinish, selectedCount, location, opponent, attack)
        if kind == "SelectCard" and hint == 506 and code == 1002 then return 100 end
    end
    function score_yesno(kind, code, description, lp, opponentLp, handCount, graveCount)
        if kind == "DeclineEffect" and description == 456 and handCount >= 6 then return 100 end
    end
    """);
var strategy = skill.Player.WithSkills(BotSkills.DirectAttack).WithEffectPlans(pair);
```

通用 `score` 在末尾追加对方手牌张数和盖放魔陷张数，已有脚本可以忽略。连锁、选卡和计划中的是否询问优先调用各自的专用函数。`score_yesno` 接收发动卡号和当前问题编号，手牌和墓地只传己方张数。缺少专用函数时使用 `score`。专用函数返回 `nil` 即放弃，保证每个候选只调用一次脚本。隐藏的卡号、攻击力和效果描述均为 `nil`。

每个 `WindBotService` 独立持有卡库、语言、卡组与对话注册表。用 `service.GetAvailableDeckNames()` 查询实例目录。旧静态入口保留默认配置，旧卡组的静态查询只在当前客户端的同步调用期间切换上下文。新扩展应显式接收需要的数据。不要在后台任务中依赖这项兼容行为。

### 可选的单局顾问

给 `WindBotInfo.Advisor` 指定一个 [BotAdvisor](Decisions/BotAdvisor.cs) 即可让外部宿主读取公开摘要并提交一次后续战术。以下代码由宿主在成功入座、开始对局后调用。配置时将 `advisor` 传给目标 Bot，留空即可关闭。

```csharp
var advisor = new BotAdvisor(seat: 0);
var info = new WindBotInfo { Deck = "OldSchool", Advisor = advisor };
// 使用 info 启动协议客户端，收到本席位的开始消息后再读取。
if (advisor.GetContext() is { PendingTactic: null } view)
    advisor.TrySubmit(view.DuelId, view.Version, "summon_strongest");
```

只有确认大厅席位的 1v1 对局可用。先尝试宿主或卡组的本地策略，再尝试已登记的建议，最后回退到原执行器。顾问只能在接下来的主要阶段或战斗菜单提出一次合法选择，不能发包、打断当前评分或替换素材与连锁选卡。每局使用新通道。需要从外部 MCP 客户端调用时，见[授权配置与 Skill](../YGOProSharp.Mcp/README.md#windbot-单局顾问)。

## 默认弃牌、选材和战斗

卡组或本地战术没有给出选择时，[资源选择](Game/AI/ResourceSelection.cs)只处理用途明确的询问。

- **弃牌**时，如果候选全是己方已知手牌，先弃多出的同名副本，再考虑普通单卡，尽量保留最后一张灰流丽、效果遮蒙者等常用手坑。只要求送墓时不套用弃牌偏好。
- **解放或选素材**时，如果候选都在怪兽区，优先使用可选的对方怪兽，再考虑己方衍生物和低攻击力怪兽，尽量保留仍生效的封锁怪兽和队友的卡。解放值、等级和与必选素材仍由原有求解器校验。参见[选材回放](../YGOProSharp.Tests/WindBotMaterialPromptTests.cs)。

[默认战斗](Game/AI/AttackSelection.cs)保留卡组指定的首攻和攻击目标。能按当前公开数值一击取胜时优先尝试，直攻仍需内核许可。对方只剩一只表侧守备怪兽时，先让能击破它的低攻怪兽出战，给高攻怪兽留下直攻机会。等攻交换排在单方面击破和直攻之后，双打默认不主动拿队友的怪兽交换。已知零攻且没有有效怪兽效果时会跳过可选直攻。

收到攻击目标询问时，如果原目标不可选，或默认判断能单方面击破的目标已失去这一优势，Bot 会在本次候选里重新选择。只考虑公开数值足以击破的表侧怪兽，按预计伤害从高到低逐个检查卡组的战斗规则。没有合适的替代目标时，能取消就取消，强制选择仍按合法候选回答。取消仅影响当前攻击者，其他怪兽仍可攻击。参见[战斗回放](../YGOProSharp.Tests/WindBotBattlePlanTests.cs)。

## 破坏目标的优先级

在 1v1 和双打中，收到破坏提示时，Bot 会先选对方控制的怪兽、魔法和陷阱，再选自己的卡，最后才选队友的卡。候选来自当前询问。对方盖卡不需要公开卡号。

卡组、Lua、ERS 或本地战术明确选好的合法对方目标优先保留。需要补选或重试时，先处理公开且未被无效的封锁卡，再考虑需要抢先处理的怪兽、持续生效的永续魔陷和场地。同级怪兽优先选当前攻击力高的，其余按询问顺序选择。盖卡不按卡号评估威胁。

[效果用途判断](Game/AI/EffectIntent.cs)会结合发动卡、提示和候选区域。例如，双龙卷先按卡组预选弃牌，再选对方的魔陷。宇宙旋风的除外、强制脱出装置的回手和梦幻崩影·独角兽的回卡组也会优先选对方的场上卡。用途不明确时，不会仅凭回手或除外提示认定为解场。

例如，对方只有一张合法目标，最多可破坏两张时只选这一张。必须选两张时，能取消就取消。不能取消且卡组没有指定补选目标时，优先消耗自己的衍生物和低攻击力怪兽，尽量保留生效中的封锁卡。首次选择与重试共用[目标排序](Game/AI/FieldTargets.cs)，强制补选时先保留已选的对方目标，再替换己方卡。回包始终使用原始候选下标。参见[目标选择测试](../YGOProSharp.Tests/WindBotTargetTests.cs)。

[发动前的解场判断](Game/AI/RemovalPolicy.cs)使用当前公开的场面，无法预知后续连锁会怎样改变攻守或目标。

- **槌击**只比较表侧攻击表示的怪兽。对方并列最高时可以发动，结算时优先选对方。己方独占最高或己方攻击力尚未同步时，默认规则会跳过。双打也会在执行卡组回调之前检查。
- **旋风、宇宙旋风**的默认规则优先处理生效中的封锁卡，自己回合其次考虑盖卡，再考虑表侧生效的场地、永续或装备卡。银河旋风从墓地发动时只考虑表侧卡。
- **1v1 卡组规则**遇到黑洞或大风暴会误伤时，优先尝试雷击或羽毛扫。对方只剩一只怪兽时，也会先尝试地割、地碎或能安全使用的槌击。对方只剩一张魔陷时，也会先尝试旋风或宇宙旋风。

## 连锁响应和手坑

1v1 和双打共用[连锁判断](Game/AI/ChainInterruptions.cs)。效果遮蒙者和无限泡影等优先处理正在发动效果的对方怪兽，保留卡组指定的其他有效目标。已被本方无效效果选中的怪兽会让位给其他目标，即使两只怪兽同名也能区分。若本方的无效效果被无效，或这只怪兽在更高的连锁环再次发动，Bot 会重新考虑它。

灰流丽等直接响应上一环的卡会避开己方效果。幽鬼兔的破坏不算无效。锁鸟成功结算后，本回合会保留增殖的 G 等抽卡手坑。墓穴的指名者除外手坑后，Bot 会等同名限制到期再使用。上述判断只影响可选响应，内核要求的强制响应仍会执行。

## 双打时保护队友的卡

双打共用场区。Bot 换上场后，仍会区分自己和队友留下的卡。C# 与 Lua 执行器可以读取 `AI.IsTag` 和 `card.IsTeammateCard`。后者是依据执牌座位、移动与公开场面更新推断的来源，`Owner` 和 `Controller` 仍表示阵营。卡名相同、换格或再次换人都不会改变已知来源。盖卡洗切后无法确认对应关系时，包含队友卡的那组己方盖卡都会受到保护。

- **发动前**，会避开会破坏己方场面的黑洞、激流葬和大风暴等可选效果，并保留有效的己方场地魔法。强制响应仍按内核要求执行。
- **选素材时**，先寻找不用队友卡也能满足解放值或等级和的组合。除外、洗回卡组或取融合素材时，也会尽量保留队友留在共享墓地的卡。装备、苏生等支援操作沿用卡组选择。
- **取消召唤后**，Bot 会[记住这张卡](Game/AI/TagSummonSelection.cs)，避免回到菜单后反复发起同一次召唤。通常召唤和盖放共用记录，特殊召唤与同名的其他卡各自判断。怪兽进出场或改变表示形式、己方手牌或额外卡组洗切、连锁结束、切换阶段或换人后会重新评估。没有安全动作且无法离开阶段时，仍会按内核要求选材。
- **响应连锁时**，队友已经发动的无效效果也计入[连锁判断](#连锁响应和手坑)。
- **选格时**，默认给队友的连接箭头和另一端灵摆刻度留空间。卡组明确指定唯一格位或只剩一格可选时，仍使用该格。明确的禁区提示优先封锁对方独立的怪兽区和魔陷区，再考虑共享格和己方区域。

这套判断依赖可见的消息和已识别的效果。自定义卡若只发送通用的取对象提示，脚本应结合实际用途检查候选。示例与回归场景见[双打测试](../YGOProSharp.Tests/WindBotTagTests.cs)和[连锁与选格测试](../YGOProSharp.Tests/WindBotCoordinationTests.cs)。

## 卡组规则查询

C# 卡组和 Lua、ERS 脚本都可以通过 [AIUtil](Game/AI/AIUtil.cs) 读取当前席位的局面。脚本签名见 [LuaLS 声明](lua-api/windbot-deck.lua)。

- `ChainContainsCard(id, player)` 按发动时的卡号和发动方查询，`0` 为我方，`1` 为对手。省略发动方时检查双方。`GetLastChainCard()` 返回实际卡片，卡片移动后其位置或控制者可能已变化。
- 预估融合、同调、超量的出场格位用 `GetBotAvailZonesFromExtraDeck(materials)`。连接召唤和从额外卡组灵摆召唤用 `GetBotAvailZonesForLink(materials)`。传入计划使用的场上卡片后，计算时会扣除这些卡及其箭头，场面保持不变。
- 返回值的第 0～4 位是主怪兽区，第 5～6 位是额外怪兽区。估算只考虑普通占用和连接标记，不判断额外连接、卡片效果或特殊召唤限制。最终选择以引擎发来的格位询问为准。

## 回放与性能复测

选格时，[位置策略](Game/AI/PlacementPolicy.cs) 先询问卡组执行器，再考虑预选与默认顺序。禁用多个区域时优先对方，双方共用的额外怪兽区只计一次。询问截断、必选格数不足或没有合法表示形式时，Bot 会清除本次备选并记录错误。实际回包示例见[席位回放](../YGOProSharp.Tests/WindBotReplayTests.cs)。

收到 `MSG_RETRY` 时，客户端先清空当前计划，再按[本次询问的备选顺序](Game/PromptResponses.cs)尝试未用过的响应。每次询问最多重试三次，提示或等待消息不会重置计数。没有可用备选或超过次数时终止连接。卡片移动、阶段变化或新询问等会清除旧备选，迟到的重试不会重发旧动作。

[固定回放](../YGOProSharp.Tests/WindBotReplayTests.cs)默认只核对决策与回包。完成 Release 构建后，在仓库根目录用 PowerShell 开启重复采样。建议在同一台机器、相同运行时和负载下对比。

```powershell
$oldBench = $env:YGOPROSHARP_BENCH
$oldTiering = $env:DOTNET_TieredCompilation
try {
    $env:YGOPROSHARP_BENCH = "1"
    $env:DOTNET_TieredCompilation = "0"
    dotnet run --project YGOProSharp.Tests/YGOProSharp.Tests.csproj -c Release --no-build -- -class YGOProSharp.Tests.WindBotReplayTests -showLiveOutput
} finally {
    $env:YGOPROSHARP_BENCH = $oldBench
    $env:DOTNET_TieredCompilation = $oldTiering
}
```

`idle` 从主阶段收包测到取出 CTOS 回包，包含两个召唤选项与八个重复效果。`select-1` 和 `select-3` 测量从 48 张候选中选卡，`battle-3` 和 `battle-7` 测量同等数量的双方表侧怪兽。后四项直接调用 C# 决策接口。每批核对所有结果，输出预热后每批单次平均耗时的中位数与 P95（微秒），以及当前线程每次调用的平均托管分配（`B/op`）。这些数据不包含启动、引擎结算或网络延迟，也不反映胜率。完整单机流程见[双内核实战测试](../YGOProSharp.Tests/SinglePlayerTests.cs)。

### 真实卡组对战

[实卡测试](../YGOProSharp.Tests/WindBotRealDeckTests.cs)默认从 `YGOProSharp.Cli/bin/Release/net10.0` 读取 `cards.cdb` 和 `script/`，也可以用 `YGO_TEST_ASSETS` 指向本地资源目录。需要与卡库配套的 Classic 脚本，包括 `constant.lua`、`utility.lua`、`procedure.lua` 和卡片脚本。缺少资源时实卡用例会报告跳过。准备好资源和本地 EraScript 编译器后，可用以下命令严格复测。

```powershell
dotnet run --project YGOProSharp.Tests/YGOProSharp.Tests.csproj -c Release --no-build -- -class YGOProSharp.Tests.WindBotRealDeckTests -failSkips -showLiveOutput
```

三个单机局面检查二重召唤接六星上级召唤、保留两只直攻怪兽、低 LP 时避开自身伤害。第一组在 C#、Lua 示例与最小 ERS 规则组上分别验证。

[对战工具](../YGOProSharp.Tests/TestSupport/RealDeckDuel.cs)用同一套内置卡组分别在原生 Classic 和 EgoOcg 上运行 8000 LP 单打和双打。固定起手和随机种子，关闭初始洗牌与禁限表检查。每局核对所有席位的重试次数和运行错误，逐项比较回合、换人、召唤、连锁、LP 变动、胜者和结束原因。下表列出其中六组单打起手。[另十组实卡开局](../YGOProSharp.Tests/WindBotRealDeckTests.Openings.cs)覆盖入魔、灰篮、守墓、黑羽、肃声、影灵衣和电子龙，包括俄菲翁分别应对镜反和次元幽闭。这些场景不能用于估计随机起手的胜率。

[解场实战](../YGOProSharp.Tests/WindBotRealDeckTests.cs)还包括一组 OldSchool 内战和三组四 Bot 双打。单打检查对方只有一只怪兽时，Bot 会优先用地割并保留两次攻击。双打要求四席实际收到行动询问。前两组交换 OldSchool 的座位，分别检查战斗中的反射伤害与自毁、换人后用地割并取消需要解放队友怪兽的召唤。第三组让双方各有一只紫翠玉龙，检查 Bot 用槌击破坏对方的同名怪兽，随后打出两次 2000 点伤害。

| 挑战者 | 先攻对手 | 重点 |
| --- | --- | --- |
| [OldSchool](Decks/AI_OldSchool.ydk) | [Burn](Decks/AI_Burn.ydk) | 魔法筒、噩梦之拷问室与跨回合攻击 |
| [青眼](Decks/AI_BlueEyes.ydk) | Burn | 青眼亚白龙改名后的卡号和直接攻击 |
| [电子龙](Decks/AI_CyberDragon.ydk) | Burn | 手牌融合与电子双生龙连续攻击 |
| [尤贝尔](Decks/AI_Yubel.ydk) | Burn | 以星球改造配合增殖的 G 或以解门起手。验证检索、接触融合与熔岩魔神解放后的应对 |

### 随机起手复测

[随机对战](../YGOProSharp.Tests/WindBotRealDeckTests.Shuffle.cs)默认跑 12 组牌序，共 24 局。入魔保留种子 1、4、7，覆盖侵蚀感染的代价和两张镜反先后响应。影灵衣保留种子 2、5、6，覆盖放弃攻击响应和仪式检索。其余每套保留一个种子。

设置 `YGOPROSHARP_SHUFFLE_SEEDS` 可覆盖默认牌序。每个种子让七套卡组分别与 OldSchool 单打，再用四席 OldSchool 双打，共 16 局。测试先逐席打乱主卡组，再把相同牌序交给两个内核。复现单个种子时将下面的值换成日志中的数字。

```powershell
$previous = $env:YGOPROSHARP_SHUFFLE_SEEDS
try {
    $env:YGOPROSHARP_SHUFFLE_SEEDS = (1..10) -join ','
    dotnet run --project YGOProSharp.Tests/YGOProSharp.Tests.csproj -c Release --no-build -- -method YGOProSharp.Tests.WindBotRealDeckTests.ShuffledDecksFinishWithoutRetries -failSkips -showLiveOutput
} finally {
    $env:YGOPROSHARP_SHUFFLE_SEEDS = $previous
}
```

每局必须在 1500 步内结束，且无运行错误和重试。两个内核的胜方必须一致，测试结束时会列出胜方不同的卡组和种子。随机单打记录首个不同的公开事件，固定起手和双打逐项比较公开事件。双打还按结算中的连锁环检查黑洞、大风暴、槌击、雷击、地割和镜反是否破坏己方场上的卡。范围不含战斗、代价、自毁或其他卡的效果。

## 命令行与库式运行

```powershell
# 单 Bot 直连房间
dotnet run --project YGOProSharp.Cli/YGOProSharp.Cli.csproj -c Release -- windbot DbPath=cards.cdb Host=127.0.0.1 Port=7911 Deck=AI_Yubel Locale=zh-CN

# HTTP ServerMode
dotnet run --project YGOProSharp.Cli/YGOProSharp.Cli.csproj -c Release -- windbot ServerMode=true DbPath=cards.cdb ServerPort=2399 BotListPath=bots.json
```

常用参数：`Host` / `Port`（支持 `ws://` / `wss://`）、`HostInfo`、`Name`、`Deck` / `DeckFile`、`Dialog`、`DbPath` / `DbPaths`、`Locale`（`zh-CN` / `zh-TW` / `ja-JP` / `en-US` / `ko-KR`）、`ChatIntervalMs`（默认 `800`）。

在 C# 内可通过 `new WindBotService(options)` 启动异步 `StartBot(...)`（支持 `InMemoryNetworkTransport` 零端口内联），或调用 `CreateDirectClient(...)` 在无后台线程模式下同步喂入 STOC 包并拉取 CTOS 响应。

同一个 `GameClient` 重复调用 `Start()` 会沿用活动连接。通过 `Start(transport)` 传入新通道时，客户端会接管该通道并释放旧连接。外部通道断开后，请提供新通道再启动。手动驱动时请在同一线程调用 `Tick()`，同步回调中追加的收包由外层 `Tick()` 继续处理。

`WindBotDirectClient.Close()` 和 `Dispose()` 都会结束这个实例的生命周期。关闭后重新连接需创建新的直调客户端。后台会话通过 `StopAsync()` 等待资源释放，通过 `LastError` 查看启动或断线错误。

## 扩展能力

- **卡组脚本**支持 Lua 和 EraScript。两者共用 `LuaDeckExecutor`，由 CLI 提供 NLua 沙箱。`.ers` 先编译成 Lua。内置 C# 卡组与本地战术接口保持可用。
- **规则与钩子**支持 `deck("Name") ... deck_end()`、返回模块、全局函数三种写法。可注册 `on_summon`、`on_activate` 等规则，也可通过 `emit_thought` 和 `ask_external_agent` 调用宿主提供的回调。
- **本地化**按每个 Bot 的 `Locale` 匹配卡库、台词和提示，支持 `zh-CN`、`zh-TW`、`ja-JP`、`en-US` 和 `ko-KR`。

## 卡组和台词如何选择钩子

同一事件优先使用当前作用域里的 DSL 回调，其次查脚本返回的模块，最后查全局函数。以卡组的 `OnNewTurn` 为例，`on_new_turn("prepare")` 会先在模块里查找 `prepare`，找不到再查全局函数。两处都缺失时，脚本加载失败。

- 用 `on_new_turn()` 或 `on_new_turn(nil)` 撤销 DSL 覆盖，恢复查找 `OnNewTurn`。这个用法适用于生命周期和决策钩子。`on_summon()` 等动作简写仍然是添加规则。
- 钩子执行出错时默认记录错误并回退。宿主可设置 `WindBotRuntimeOptions.ThrowOnLuaScriptError`，脚本可用 `set_throw_on_error(true)` 让调用方收到异常。

## 选择台词与语言

可用 `Dialog=ExampleBlueEyes Locale=zh-TW` 试用[繁体中文台词](Dialogs/Lua/ExampleBlueEyes.zh-TW.lua)。默认先找同名 JSON，设置 `PreferLuaDialogs=true` 或为单个 `LuaDialogDescriptor` 设置 `allowOverride: true` 可让脚本优先。`.json` 指定具体 JSON 文件，`.lua` 限定使用 Lua。没有对应资源时普通角色保持静默，显式注册的脚本缺失会报错。

- 语言依次取客户端、服务、脚本描述符的配置。都未指定时，可从文件名识别内置区域后缀。以 `zh-TW` 为例，先查 `角色.zh-TW`，再查 `角色.zh`，最后查 `角色`。Lua 还支持 `角色/zh-TW.lua`。脚本里的 `locale("zh")` 同时匹配简体和繁体。
- 角色 JSON 缺少的事件继承同语言的通用台词。Lua 用 `set_fallback("auto")` 继承通用 JSON，也可以指定其他角色。`clear_lines("welcome")` 或 JSON 空数组会清除继承的欢迎语。
- 脚本声明了 `dialog(...)` 时必须匹配目标角色。只有主脚本运行初始化、事件和清理钩子，回退脚本只提供静态定义。重复引用会终止回退，超过 32 层时报错。

## 用 Lua 或 EraScript 组合卡组规则

把脚本放入 `Decks/Lua/` 或通过 `LuaDeckDir` 指定目录。命令行传 `Deck=MyAttackers` 时，同一目录先查 `MyAttackers.lua` 再查 `MyAttackers.ers`。显式指定后缀时只加载对应文件，找不到就报错。脚本使用 `deck(...)` 时必须声明目标卡组，如下例的 `MyAttackers`。仅返回模块或定义全局钩子的脚本仍可省略作用域。

C# 宿主可通过 `WindBotRuntimeOptions.LuaDecks` 注册 `new LuaDeckDescriptor("MyAttackers", "AttackList", "bundle.ers")`。用注册名或文件别名启动时，脚本都选中 `deck("MyAttackers")`。默认文件在 `OnInit` 前可读，`set_deckfile` 可以覆盖它。与内置 C# 执行器重名时默认使用 C#，单项 `allowOverride: true` 或全局 `PreferLuaDecks = true` 可让脚本优先。

- `random` 按注册名去重并优先抽取 `Normal`。没有 EraScript 编译器时跳过显式注册的 `.ers`。
- `EnableLuaDecks` 控制 Lua 和 EraScript 卡组，`EnableLuaDialogs` 控制 Lua 台词。CLI 省略台词开关时沿用卡组开关。只想使用脚本台词时可传 `EnableLuaDecks=false EnableLuaDialogs=true`。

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

同一条规则适用多张卡时，可以写 `add_executors("Summon", {43096270, 69247929}, "can_summon")`。两个卡号共用一次绑定的回调，`can_summon` 可以在脚本末尾定义。请使用从 1 开始的连续数组，CLI 的 NLua 适配器最多读取 1,024 项。每个卡号都必须能表示为 32 位整数。读取到无效卡号时，整条声明报错，前面的卡号也不会注册。

**内置规则组**按书写位置展开。C# 的 `AddRuleGroup(DeckRuleGroup.SolemnTraps)` 与脚本里的 `add_rule_group("SolemnTraps")` 使用同一批回调。带状态的卡组规则可以穿插在规则组之间，见 [OldSchool 的 C# 实现](Game/AI/Decks/OldSchoolExecutor.cs)和 [Lua 实现](Decks/Lua/ExampleOldSchool.lua)。

| 规则组 | 内容 |
|---|---|
| `StandardRemoval`、`SolemnTraps` | 黑洞与宇宙旋风，或神之宣告、警告和通告 |
| `OldSchoolSummonPlan` | 优先用已有攻击者或一只下级直攻取胜，检查二重召唤的后续选择。放在 `OldSchoolMonsters` 之前，回合记录由每个执行器独立维护 |
| `OldSchoolOpening`、`OldSchoolMonsters`、`BattleTraps` | 经典卡组的清场与盖放、怪兽召唤与转表示、战斗陷阱 |
| `BurnSpells`、`BurnTraps` | Burn 卡组的直接伤害魔法与陷阱。火炎地狱会预留自身受到的伤害和已公开的魔力之枷费用 |

**卡组计划**可与 `on_*` 规则共存。1v1 中优先使用宿主指定的 `WindBotInfo.Strategy`，未指定时采用卡组的 `DeclaredStrategy`。策略没有建议就使用原执行器。Tag 对局沿用原规则。参见示范起手检索的 [Lua 卡组](Decks/Lua/ExampleYubelPlans.lua)和 [EraScript 卡组](Decks/Lua/ExampleYubelPlans.ers)。选用 `Deck=ExampleYubelPlans.ers` 时使用示例声明的规则。若要保留完整 C# 尤贝尔执行器，可按上面的独立战术示例使用 `Deck = "AI_Yubel"`。

`component(name, apply)` 在当前执行器内登记规则组。每次 `add_component(name, options)` 都会在当前位置展开，保留规则优先顺序。`options` 可传卡号或配置表。写在顶层的组件可用于同一文件的多个卡组，未选中的卡组不会展开组件。

[EraScript 示例](Decks/Lua/ExampleComponents.ers) 用带类型的函数声明同一组规则。构建 CLI 时需有同级 `EraScript` 源码仓库，也可用 `-p:EraScriptRepoRoot=完整路径` 指定。CLI 在独立的 NLua 沙箱中运行编译结果。自定义宿主可实现 `IEraDeckCompiler`。关闭本地编译器后仍可使用 Lua 卡组，显式请求 `.ers` 会提示缺少编译器。

```powershell
dotnet run --project YGOProSharp.Cli -c Release -- windbot DbPath=cards.cdb Host=127.0.0.1 Port=7911 Deck=ExampleComponents
```
