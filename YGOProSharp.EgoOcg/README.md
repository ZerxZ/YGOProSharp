# YGOProSharp.EgoOcg

EgoOcg 用 C# 和 .NET 10 实现决斗规则，通过 NLua 运行 Lua 5.4 卡片脚本。运行时无需加载原生 ocgcore。项目内的三套原生内核用于行为对照，引用关系只存在于测试项目中。

## 选择宿主接口

[运行时](Engine/EgoOcgRuntime.cs) 负责配置资源和创建对局。[会话](Engine/EgoDuelSession.Host.cs) 负责加卡、启动、步进、响应和释放。宿主接口格式由 `EgoApiProfile` 决定，规则由 `EgoDuelFlags` 和大师规则版本决定。

| 使用场景 | 创建方式 | 消息与响应 |
| --- | --- | --- |
| 现有 Server | `IDuelFactory.Create(seed)` | 继续用 `IDuelSession.SetAnalyzer`、`Start(int)` 和 `Process()` |
| 经典 YGO | `CreateLegacy(uint)` 对应单种子，`Create(ReadOnlySpan<uint>)` 对应 8 个种子字 | 将返回值作为 `EgoDuelSession` 使用。调用 `Start(int)`，从 `ProcessClassic()` 高位取状态，低 28 位取长度，`GetMessageBytes()` 取走本批裸消息 |
| EDO | `CreateEdoStyle(seed)` | 4 个 64 位种子字。调用 `Start()`、`ProcessModern()` 和 `GetMessageFrames()` |
| KCG | `CreateKcgStyle(seed)` | 同样的处理循环，使用 KCG 扩展的消息字段、规则和查询 |
| 自定义读卡器和双方初始参数 | `CreateSession(options)` 或 `CreateDuel(seed, options, out session)` | 后者按现代接口校验读卡器、读脚本器和种子，返回创建状态 |

`Create(uint)` 与仓库的经典 NativeDuelFactory 一样，先生成 8 个种子字。现代会话可在下次处理前重复读取同一批消息。收到 `Continue` 继续推进，收到 `Awaiting` 才用 `SetResponse(int)` 或 `SetResponse(ReadOnlySpan<byte>)` 提交答案。空的 `MSG_SELECT_CHAIN` 也需要回复 `-1`。收到 `End` 时先读取最后一批消息。

Classic 的[普通选卡和逐张选卡](Core/EgoClassicSelection.cs)按回合方、区域和区域内的顺序排列候选。检索牌堆时默认按卡片属性排列，使用从零开始的临时序号。回复按询问中的候选下标取卡。开启 `DUEL_REVEAL_DECK_SEQ` 或 `Duel.RevealSelectDeckSequence(true)` 后，选卡者可以看到自己牌堆的实际序号，对方牌堆仍使用临时序号。

Server 的 `Process()` 可以省略空连锁询问。连锁结束后仍会检查新满足条件的快速效果。攻击宣言、进入伤害步骤、战斗确认、伤害计算前后和步骤结束时，[战斗处理器](Engine/EgoBattleResolver.cs)会检查双方的诱发效果。攻击宣言时，双方排完同时诱发效果后轮流响应。守方发动镜反、攻方连锁保护后，守方仍能发动第二张镜反。发动或放弃后都从对应时点继续原攻击。参见[战斗响应测试](../YGOProSharp.Tests/EgoOcgTurnAndResponseTests.cs)。

通过 `chk=0` 预检的 OCG Lua 效果在卡片放置后先发送 `MSG_CHAINING`，再支付代价、选择对象，最后发送 `MSG_CHAINED`。支付和选卡期间，`Duel.GetCurrentChain()` 包含正在建立的环，`Duel.GetReadyChain()` 只统计已经完成取对象的环。已声明的脚本环执行代价或取对象失败时，保留环号并按发动无效收尾。未拆分预检的托管委托仍在声明前决定是否接受发动。参见[原生魔法卡对照测试](../YGOProSharp.Tests/EgoOcgNativeSpellTests.cs)。

Lua 连锁操作中的 `Duel.Destroy` 和战斗破坏都允许代破效果先询问玩家、再选卡。回答完毕后才继续破坏处理。同步 C# `Destroy` 沿用即时应答。参见[代破交互测试](../YGOProSharp.Tests/EgoOcgLuaChoiceTests.cs)。

Lua 判断回卡组代价时，`Card.IsAbleToDeckAsCost` 只接受能回主卡组的卡，`Card.IsAbleToExtraAsCost` 检查额外卡组怪兽。两种去向都允许的效果可用 `Card.IsAbleToDeckOrExtraAsCost`。禁止作为代价或离场后会被改送别处的卡不能支付这类代价。

下面用固定种子和临时卡片数据演示如何推进到第一个需要玩家决定的提示。实际接入请配置读卡器和读脚本器。

```csharp
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;

using var runtime = new EgoOcgRuntime();
using var session = runtime.CreateSession(new EgoDuelOptions
{
    Profile = EgoApiProfile.Edo,
    Rng = new EgoXoshiro256Rng([1, 2, 3, 4]),
    CardReader = id => EgoCardData.CreateSimpleMonster(id, 1700, 1100)
});
for (int p = 0; p < 2; p++)
    for (int i = 0; i < 12; i++)
        session.AddCard(98500001 + 100 * p + i, p, CardLocation.Deck);

session.Start();
while (true)
{
    var status = session.ProcessModern();
    var frames = session.GetMessageFrames();
    // 宿主在这里处理本批 frames，包括最终的胜负消息。
    if (status == EgoDuelStatus.Continue) continue;
    if (status == EgoDuelStatus.End) break;
    if (session.Duel.CurrentPrompt is not EgoChainPrompt { Candidates.Count: 0 }) break;
    session.SetResponse(-1);
}
```

## C# 宿主钩子

通过 [EgoDuelHooks](Engine/EgoDuelHooks.cs) 注册同步回调。已有对局直接用 `session.Duel.Hooks`。需要为每局安装同一套规则时，在 `EgoOcgRuntime.ConfigureHooks` 里注册。使用 `EgoDuelOptions.ConfigureHooks` 可为单局追加规则。Classic、EDO 和 KCG 共用这些入口。

下面把战斗伤害上限设为 1000，并只统计当前会话结算完成的连锁。

```csharp
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;

using var runtime = new EgoOcgRuntime
{
    ConfigureHooks = hooks => hooks.BeforeDamage((_, hit) =>
        (hit.Reason & EgoReason.Battle) != 0 ? Math.Min(hit.Amount, 1000) : hit.Amount,
        priority: 10)
};
using var session = runtime.CreateSession(new EgoDuelOptions());
int chains = 0;
using var counter = session.Duel.Hooks.On<EgoChainEndedEvent>((_, _) => chains++);
// 照常加卡、启动和推进。提前调用 counter.Dispose() 可停止统计。
```

| 入口 | 触发时机和用途 |
| --- | --- |
| `OnStarting` | 规则已确定，尚未洗牌或抽起手。可设置双方开局参数。 |
| `BeforeDraw`、`BeforeDamage`、`BeforeRecover` | 返回新数值，非正值取消并停止后续修改。抽卡包括起手与规则抽卡。伤害和回复在卡片反转、反射及数值改写后处理，分步结算只在登记时调用一次。支付 LP 和直接设置 LP 保持原有规则。 |
| `BeforeResponse` | 内核消费答案时读取 `Prompt`、`Value`、`IsByteResponse` 和 `Bytes`。返回 `false` 保留原提示并发出 `Retry`。返回 `true` 后继续正常校验。 |
| `OnRule(code, handler)` | 在永续效果结算前接收规则事件。例如 `EventChainSolving` 的 `EventValue` 是连锁序号，可调用 `duel.NegateEffect(e.EventValue)`。传入 `null` 订阅所有时点。 |
| `On<TEvent>` | 消息投影后、旧版 `EventEmitted` 前观察[领域事件](Core/EgoDuelEvents.cs)。可选 `EgoTurnStartedEvent`、`EgoPhaseChangedEvent`、`EgoCardMovedEvent`、`EgoCardSummonedEvent`、`EgoPromptIssuedEvent`、`EgoDuelEndedEvent` 等，或用 `EgoDuelEvent` 接收全部。 |
| `OnDisposing` | 对局释放时调用一次，覆盖提前中止和正常结束。判胜结果用 `EgoDuelEndedEvent` 获取。 |

优先级高的先执行，同级按注册顺序执行。运行时配置先于单局配置注册。每次分发使用当时的订阅快照，增删从下一次分发生效。嵌套操作跳过正在执行的同一订阅。回调异常会写入对局错误日志，其余回调沿用前一个有效值继续处理，已经实施的其他操作不会回滚。

钩子仅供受信任的宿主使用，能访问完整对局信息。不要转发到公开接口或暴露给卡片 Lua。请在决斗线程上注册和注销，避免在回调内重复步进、释放会话或阻塞等待。修改规则的宿主回放时也需安装相同钩子。

## 查询与脚本

- [经典查询](Protocol/EgoQuerySerializer.cs) 支持单卡、整区、场面与增量缓存。[现代查询](Protocol/EgoModernQuerySerializer.cs) 使用 `EgoQueryInfo` 和 TLV，支持超量素材索引。
- 完整消息和默认查询只供内核宿主或完整回放使用。在线分发须按实际控制权选择 `EgoQueryViewer.Owner` 或 `OpponentOrSpectator`，不得把完整查询和原始帧直接广播给对手、观众或非执子队友。
- 经典脚本放在 `script/`。扩展内容使用独立的 `ego/data/`、`ego/decks/`、`ego/skills/`、`ego/cards/` 和 `ego/shared/`。构建时若存在同级 EraScript 仓库，可加载 `.erc` 和 `.ers`。关闭本地 EraScript 后仍可用 NLua 与 JSON。
- KCG 全卡库筛选由宿主提供 `CardCodes` 和 `CardReader`。随机组按同名卡至多三张取样，候选不足时返回可用的卡。读卡后可用 `CardReaderDone` 回收宿主数据。
- `EgoLuaApiGenerator.WriteLuaApiBundle` 生成统一声明和 YGO、EDO、KCG 各自的 LuaLS 声明。可视化制卡、技能和 `ConjureCard` 仍可用。

## 用 Lua 或 EraScript 组合效果

在 EgoOcg 中，`script/c数字.lua` 和 `ego/cards/*.ers` 都可以使用下列声明。卡密由文件名或注册键提供。[完整示例](../examples/scripts/c99004101.ers) 在起动效果和送墓诱发效果中复用了同一个动作组。

```lua
component("drain")
    add_component("damage", 600)
    add_component("recover", 200)
component_end()

card("回响")
    effect("ignition")
        set_range("monster")
        set_once(true)
        set_cost_lp(500)
        add_component("drain")
        add_component("draw", 1)
    effect_end()
card_end()
```

### 内置 OCG 组件

[星轨交换的完整脚本](../examples/scripts/c99004103.ers) 把条件、代价、取对象和结算放进同一组。引用时只需在 `effect` 内写 `add_component("exchange")`。下面是同一个组件的 Lua 写法。EraScript 的对象字段用 `{type: "monster"}`，Lua 表用 `{type="monster"}`。

```lua
component("exchange")
    add_condition("turn_player", {player="self"})
    add_cost("discard_hand", {type="monster"})
    add_target("destroy", {player="opponent", zone="monster", faceup=true})
    add_component("break_effect")
    add_component("search_deck", {type="monster", level=4, max_atk=1800})
component_end()
```

- `add_condition` 要求所有条件同时成立。`add_cost` 先检查是否可支付，确认发动后按声明顺序支付。相同资源的代价请合并数量。
- `add_target` 在发动时取对象，自动设置 `EFFECT_FLAG_CARD_TARGET`。每个效果支持一组对象，可用 `{min=1, count=2}` 选择一至两张。结算时只处理仍有关联的对象，不重新选择。
- `add_component` 可组合内置组件和已声明的组件组。普通选卡在结算时进行，`target=true` 等价于使用 `add_target`。选卡组件在发动前检查候选。结算动作依次执行，前一项没有成功也会执行下一项。需要按结果分支或使用多组独立对象时，请写原生 OCG 回调。
- `component` 可以嵌套引用先前定义的组。单个脚本展开上限为 1024 个组件。跨卡复用时，宿主先调用 `duel.LoadScript("shared/common.ers")` 或 `duel.LoadScript("common.lua")`。共享声明仅用于当前对局，卡片内部的定义不会泄漏给其他卡片。

| 用途 | 组件 | 配置 |
| --- | --- | --- |
| LP 与回合 | `min_lp`、`max_lp`、`lp_deficit`、`min_turn`、`turn_player`、`phase` | `lp_deficit` 按己方初始 LP 8000 计算，可传 `{amount=1000, starting_lp=4000}`。阶段用 `{phase="main1"}` |
| 场面与连锁 | `opp_monsters`、`empty_field`、`free_zone`、`opp_chaining`、`has_card`、`no_card` | 默认检查怪兽区。`has_card` 和 `no_card` 支持卡片筛选与数量门槛 |
| 此卡状态 | `previous_location`、`reason`、`summon_type`、`has_counter` | 分别使用 `zone`、`reason`、`summon_type`、`counter` |
| 支付代价 | `pay_lp`、`discard_hand`、`banish_grave_cost`、`release_cost`、`mill_cost`、`detach`、`remove_counter` | 弃手、除外墓地和解放怪兽可筛选，默认排除此卡。指示物用 `{counter=1, count=2}` |
| 送墓与标记 | `send_grave_cost`、`register_flag`、`has_flag`、`no_flag` | 送墓代价可指定 `zone`。标记默认使用本卡卡号 |
| 此卡作为代价 | `send_self_grave_cost`、`banish_self_cost`、`release_self` | `add_cost("send_self_grave")` 也能把此卡送墓 |
| 玩家操作 | `draw`、`damage`、`recover`、`mill`、`discard`、`shuffle_deck`、`shuffle_hand` | 伤害默认给对方，其余默认自己。前四种支持双方，如 `add_component("damage", 500, "both")` |
| 选卡移动 | `destroy`、`banish`、`to_grave`、`to_hand`、`to_deck`、`release`、`bounce_cards` | 默认选对方怪兽区一张。`to_deck` 洗回卡组，`bounce_cards` 等同于 `to_hand` |
| 全场处理 | `destroy_monsters`、`banish_monsters` | 默认处理对方所有匹配怪兽，指定正数 `count` 可改为选卡 |
| 检索与特召 | `search_deck`、`search_zone`、`spsummon_zone`、`summon_self` | 检索后展示。`search_zone` 和 `spsummon_zone` 默认从己方墓地选择 |
| 控制、无效与表示形式 | `take_control`、`disable`、`change_position` | 暂时取得一只对方怪兽的控制权或无效表侧卡。表示形式用 `position` 指定 `attack`、`defense` 或 `set` |
| 此卡移动 | `send_self_grave`、`banish_self`、`destroy_self` | 结算时对效果持有者执行 |
| 能力与指示物 | `boost_atk`、`boost_def`、`grant_keyword`、`add_counter` | 攻守可传负数。能力和攻守默认持续到回合结束，`permanent=true` 取消回合结束重置 |
| 无效与结算时点 | `negate_chain`、`negate_effect`、`negate_attack`、`break_effect` | 前两者分别无效发动和效果，可传 `{destroy=true}`。中断处理用 `break_effect` |

数量可用数字或配置表的 `count`、`amount` 二选一。选卡时 `count` 为上限，`min` 默认等于上限。`all=true` 对全部匹配卡生效，不能与取对象并用。筛选项包括 `code`、`setcode`、`type`、`race`、`attribute`、`level`、`faceup`、`min_atk`、`max_atk`、`exclude_self`。支持 `TYPE_MONSTER` 等常量或 `"monster"` 这类简写。`player` 使用 `self`、`opponent`，跨双方筛选用 `both`。不能筛选对方手牌、卡组或额外卡组。对方里侧卡不会匹配卡号、等级等卡面信息。

`grant_keyword` 的 `keyword` 可填 `pierce`、`direct_attack`、`indes_battle`、`indes_effect`、`extra_attack`、`cannot_attack`、`cannot_be_battle_target`、`cannot_be_effect_target` 或 `avoid_battle_damage`。完整组件名可从 `EgoV2ApiDeclarations.ComponentNames` 读取。Ego 专用的 `conjure_card` 仍由制卡蓝图提供，纯 OCG 组件不调用该扩展。

### 效果类型与次数

- `effect` 可使用 `activate`、`ignition`、`quick`、`trigger`、`field_trigger`、`continuous` 或 `single_continuous`。诱发和持续效果需设置 `set_event("to_grave")` 或 `set_phase("end")` 等时点。支持 `EVENT_*`、`PHASE_*`、`set_range`、`set_property` 和 `set_description`。诱发和快速效果可用 `set_forced(true)`。
- 预设入口包括 `on_summon`、`on_spsummon`、`on_flip`、`on_to_grave`、`on_destroyed`、`on_battle_destroy`、`ignition_mzone`、`ignition_szone`、`ignition_hand`、`ignition_grave`、`quick_free_chain`、`when_chaining` 和 `counter_activate`。
- `set_min_lp(1000)` 检查发动条件，`set_cost_lp(500)` 支付代价。`set_once(true)` 按同卡名共享每回合次数，`set_once_per_duel(true)` 限制整场一次。多个效果分别计次时用 `set_count_limit(次数, 独立编号)`。

### DataEditorY-Extra 模板对照

[星轨封印](../examples/scripts/c99004104.ers) 演示了文本索引、独立计次、送墓代价、标记、场上无效和可选结算。下表按编辑器的 40 个模板前缀查找对应写法。前缀仅用于查表，无需写入 `.ers` 文件。

| 模板前缀 | EraScript 写法与范围 |
| --- | --- |
| `#ie`、`#ef` | `card()` 与 `effect("activate")` 等自动生成注册代码。`set_category("destroy")` 可以补充分类 |
| `#con`、`#ct`、`#tg`、`#op`、`#fl` | `add_condition`、`add_cost`、`add_target`、`add_component` 与筛选字段。自定义函数体可写带类型的 `initial_effect` |
| `#sid`、`#sht` | `set_string_id(0)` 按本卡第 0 条文本生成描述，支持 0 至 15。`set_hint_timing(0, "chain_end")` 依次指定己方与对方回合的提示时点 |
| `#scl` | `set_count_index(2, 199004104)` 默认限一次。EDO/KCG 使用卡号与子索引，经典 YGO 使用第二个独立编号。非零索引导出到 YGO 时须显式给编号，避免与其他效果串用次数 |
| `#rfe` | `register_flag`、`has_flag`、`no_flag` 对此卡登记、查询标记。默认编号为本卡卡密，可传 `code`，登记时还可传 `label`、`until_end` |
| `#gmg`、`#slma`、`#sltg`、`#tgk` | 分别使用 `all: true`、结算选卡、`add_target` 和自动生成的 `chkc` 检查。选卡前自动发送相应的 `HINTMSG_*` |
| `#rlct`、`#dhct`、`#rmct`、`#sgct` | `release_cost`、`discard_hand`、`banish_grave_cost`、`send_grave_cost`。最后一项默认从手牌和场上选择其他卡。解放代价限己方可解放怪兽，特殊代替解放规则要用目标环境的工具库 |
| `#syn` | `add_component("recover", {amount: 300, ask: 1})` 在结算时用第 1 条文本询问。只用于非取对象操作，拒绝时跳过这一项 |
| `#sth`、`#thtg`、`#thop` | `search_deck` 或 `search_zone` 加入手牌并展示，后者默认从己方墓地选择。只回手用 `to_hand` |
| `#ssp`、`#sptg`、`#spop` | `spsummon_zone`、`summon_self` 检查特召条件和格位，结算时再次检查 |
| `#rctg`、`#rcop`、`#dmtg`、`#dmop` | `recover`、`damage` 生成操作信息与 LP 结算 |
| `#dstg`、`#dsop`、`#tgop`、`#stop` | `add_target("destroy", {zone: "field"})` 指定对方场上对象。`count` 可选择多个，结算保留仍有关联的对象。逐张执行自定义操作可用 `Group.ForEach` 回调 |
| `#ngtg`、`#ngop`、`#neg` | `effect("when_chaining")` 加 `add_component("negate_chain", {destroy: true})`。需要伤害步骤和伤害计算时点时，分别调用 `set_property("damage_step")` 和 `set_property("damage_cal")` |
| `#qef`、`#tro` | `quick`、`trigger` 搭配 `set_event`、`set_range` 或 `set_property("delay")` |
| `#dis` | `add_target("disable")` 使场上表侧卡效果无效至回合结束，`permanent: true` 保留到标准重置时点 |

脚本声明按目标内核生成。经典 YGO 使用合并式次数限制，EDO 与 KCG 使用分离式标志。同名常量可能因内核版本而取值不同。外部工具库中的特殊素材检查、专用卡片回调需要由相应卡脚提供。

## 将 .ers 导出为纯 OCG Lua

在仓库根目录执行以下命令。编译时自动查找同级的 EraScript 仓库，也可以通过 `-p:EraScriptRepoRoot=完整路径` 指定。

```powershell
dotnet run --project YGOProSharp.Cli -c Release -- export-ocg Input=examples/scripts/c99004101.ers Target=ygo Output=artifacts/ygo/c99004101.lua
dotnet run --project YGOProSharp.Cli -c Release -- export-ocg Input=examples/scripts/c99004102.ers Target=edo Output=artifacts/edo/c99004102.lua
dotnet run --project YGOProSharp.Cli -c Release -- export-ocg Input=examples/scripts/c99004103.ers Target=kcg Output=artifacts/kcg/c99004103.lua
```

`Target=ygo` 生成 `function c数字.initial_effect(c)`，默认的 `edo` 和 `kcg` 使用 `local s,id=GetID()`。导出文件只需要目标内核及其标准 Lua 库，无需 EraScript 或 EgoOcg。命令从文件名推断卡密，非数字文件名须传 `Code=数字`。省略 `Output` 时写到输入文件同目录。已有文件默认保留，只有显式传入 `Overwrite=true` 且编译成功后才替换。用 `Components=common.ers` 将共享声明放到卡片之前一同编译。

[传统 OCG 接口示例](../examples/scripts/c99004102.ers) 使用带类型的 `initial_effect(c: Card)`。编译器将实例调用 `e.SetType(...)` 转成 `e:SetType(...)`，静态调用 `Effect.CreateEffect(c)` 保持不变。入口之后如果只声明辅助函数，导出时会把它们排在入口前。请为实例参数标明 `Card`、`Effect` 或 `Group` 类型。

组件声明支持字面量、OCG 常量和静态配置对象。导出会把条件、代价、对象与结算展开为标准回调，相同筛选条件只生成一份函数。简单的 `@Activate` 等钩子及 `setup(card)` 也可以导出，支持 `ctx.self` 或 `ctx.opponent` 的伤害、回复、抽卡和此卡的攻守调整。`setup` 还可使用 `when: (ctx) => ctx.self.lp >= 1000`。依赖 EgoOcg 交互上下文的动态选卡、运行时模块和无法转换的 EraScript 内置函数会返回诊断。复杂效果可直接用传统 OCG API 编写。

C# 宿主使用 `EgoScriptMigrator.ExportPureLua`，或调用默认采用纯导出的 `MigrateEraScriptToLua`。旧调用方可显式设置 `EmbedEgoV2CompatShim = true` 启用兼容模式。用于在 EgoOcg 内部执行的 `CompileToLua` 仍保留模块和宿主语义。

## 迁移与验证

- 宿主传入的牌序默认保留。需要内核主动洗起始牌组时设置 `ShuffleOnStart = true`。
- 主阶段指令 8 与原生一致，用于洗手牌。自定义技能指令改为 9，旧版自定义客户端需要同步修改。
- 已移除肉鸽专属的遗物、印记和运行状态。旧文件不会被自动删除或改写，含这些类型的蓝图需要先移除对应内容。
- [导出检查](../YGOProSharp.Tests/EgoOcgLuaSurfaceTests.cs) 比较本地子模块的函数名称与绑定目录。[经典对照](../YGOProSharp.Tests/EgoOcgNativeClassicOpeningTests.cs)、[现代对照](../YGOProSharp.Tests/EgoOcgNativeSummonTests.cs)、[特召对照](../YGOProSharp.Tests/EgoOcgNativeProcedureTests.cs)、[魔法连锁对照](../YGOProSharp.Tests/EgoOcgNativeSpellTests.cs) 和 [Lua 对照](../YGOProSharp.Tests/EgoOcgNativeLuaTests.cs) 使用相同输入比较实际行为。原生对照依赖当前平台的动态库。
- `GetVersion()` 报告目标宿主 API 版本 11.0。接口名称覆盖和已测场景不能证明所有卡片、脚本或规则组合都与任一原生版本完全一致。

## 快速示例（Ego Native v2）

新版工坊按 EraScript 的函数调用语法导出配置。加载器也能在内存中转换旧版工坊生成的花括号声明，保留原文件。

```erc
// ego/data/flame_burst.erc
card("ego:flame_burst")
    set_name("烈焰爆发")
    set_kind("spell")
    set_script("cards/flame_burst.ers")
```

```ers
// ego/cards/flame_burst.ers（风格 A：声明式 @Hook + 零 await 选卡）
@Activate(once: true, cost_lp: 500)
function on_flame_burst(ctx: EffectContext) {
    const picked = ctx.select_card(ctx.opponent.monsters, "选择要破坏的对手怪兽")
    if (picked is not null) {
        ctx.destroy(picked)
    }
    ctx.opponent.damage(1200)
    ctx.self.draw(1)
}
```

```ers
// ego/cards/oracle_mage.ers（风格 B：组合式 setup + 事件总线诱发 + 多步协程交互）
export function setup(card: EgoCardDef) {
    card.on_trigger("summon_success", {
        once: true,
        when: (ctx) => ctx.self.lp >= 1000,
        resolve: (ctx) => {
            if (ctx.ask_yes_no("是否发动召唤成功效果？")) {
                const choice = ctx.choose_option(["抽 1 张卡", "回复 1000 LP"])
                if (choice == 0) ctx.self.draw(1) else ctx.self.recover(1000)
            }
        }
    })
}
```
