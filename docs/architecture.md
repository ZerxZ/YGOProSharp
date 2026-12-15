# YGOProSharp 架构说明

YGOProSharp 通过严格的程序集单向依赖拆分核心领域、客户端网络协议、决斗内核、服务端房间状态机、持久化控制面与外部 Bot / AI 代理。

## 模块分层与依赖方向

下图只列出主要运行时依赖。具体引用见各项目文件，生成器作为编译期分析器接入。

```text
Cli -> Web + Mcp + Server + WindBot + Persistence + NativeApi + EgoOcg
Web -> Mcp + AgentBridge + Server + WindBot + Persistence
Mcp -> AgentBridge + Server + WindBot + Persistence
SinglePlayer -> Server + AgentBridge + WindBot + Core + Abstractions
AgentBridge / WindBot -> Core + Protocol + Abstractions
Server -> Core + Protocol + NativeApi
Core / Protocol / Persistence / EgoOcg -> Abstractions
NativeApi.* -> Abstractions + 对应的 Native.* 运行库
```

- **`YGOProSharp.Abstractions`**：跨项目契约（`IDuelFactory` / `IDuelSession` / `ILuaRuntime`）、OCG DTO 与统一日志入口 `AppLog`。
- **`YGOProSharp.Generators`**：Roslyn 增量源生成器（Web 声明式路由映射、WindBot 执行器目录、EgoOcg Lua 绑定/常量目录与线协议编解码）。
- **`YGOProSharp.Core`**：卡片、卡组编解码与静态画像、禁限表、受管 DIY 包与热重载资源提供器。仅在 `SqliteCardDatabaseManager` 内访问只读 `cards.cdb`，不依赖协议或原生层。
- **`YGOProSharp.Protocol`**：CTOS/STOC 帧边界（`PacketFramer` / `PacketReader`）与 TCP / WebSocket / 内存（`InMemoryNetworkTransport`）双端传输。
- **`YGOProSharp.NativeApi` / `YGOProSharp.NativeApi.Edo` / `YGOProSharp.NativeApi.Kcg` / `YGOProSharp.EgoOcg`**：并存的决斗内核运行时封装（YGOPro 原生 `ocgcore`、EDOPro 原生 `ocgcore_edo`、KCG 原生 `ocgcore_kcg`、以及基于 `NLua` Lua 5.4 协程沙箱的纯 C# `EgoOcg`）。
- **`YGOProSharp.Server`**：管理 1v1 / Match / 2v2 Tag 房间生命周期、`Player` CTOS 分发、`GameAnalyser` 消息转译（严格执行双视角暗牌遮罩）、Replay 与 Addon，不反向依赖 `Persistence` / `Web` / `Mcp`。
- **`YGOProSharp.Persistence`**：唯一承载运营数据库（SQLite WAL / PostgreSQL）与多级缓存（`HybridCache` + Redis）的基础设施层，物理隔离于只读 `cards.cdb`。
- **`YGOProSharp.AgentBridge` 与 `YGOProSharp.Mcp`**：决斗操作由 AgentBridge 通过玩家协议完成。MCP 的房间管理、DIY 和运营工具另有宿主依赖。管理权限不能扩大对局视角，工具返回值仍需单独验证。
- **`YGOProSharp.WindBot`**：独立协议客户端库，仅依赖 `Abstractions` / `Core` / `Protocol`；统一由 `YGOProSharp.Cli` 注入 `NLuaRuntime`（Lua 5.4 沙箱）。
- **`YGOProSharp.SinglePlayer`** 负责进程内 1v1。玩家侧使用 AgentBridge 的手动模式，Bot 侧使用独立客户端。宿主提供 `IDuelFactory` 和卡库，手动推进两个席位与嵌入式房间。详见[单机接入](../YGOProSharp.WindBot/README.md#单机对局)。
- **`YGOProSharp.Web` & `YGOProSharp.Cli`**：ASP.NET Core 控制面与唯一命令行组合根，负责配置解析、日志装配与进程生命周期管理。

## 核心调用链摘要

1. **网络收包到决斗步进**：`NetworkServer / WebSocket / InMemoryTransport -> PacketFramer -> BinaryClient -> Player.Parse -> Game -> IDuelSession (NativeApi 或 EgoOcg) -> GameAnalyser -> STOC 广播（按阵营脱敏暗牌）`。
2. **外部 AI / Bot 零特权接入**：`MCP Client -> YGOProSharp.Mcp -> AgentDuelSession (AgentBridge) -> InMemoryNetworkTransport -> Server`（与真实玩家走完全一致的 CTOS/STOC 协议流）。
3. **Lua 统一沙箱运行时**：全仓 Lua 执行（`WindBot` Lua 卡组/对话、`EgoOcg` 卡片 `.lua` / `.ers` 脚本与 `.erc` 配置）统一运行在受指令预算、耗时上限与反射黑名单保护的 **NLua（Lua 5.4）** 沙箱上。

外部参考项目与许可证隔离原则见 [参考项目索引](reference-projects.md)。

## 渐进重构计划

保留现有解决方案、协议字节、公开 API 和卡组资产。每次选一条能独立验证的业务流程，从输入、状态归属和输出重新设计，再把原调用方接上来。稳定后删除该流程的旧实现。项目拆分以实际依赖变化为依据。

### 为什么先处理决斗询问

在基线 `1618f8f` 中，WindBot 的 136,826 行受版本控制的 C# 源码中，116,960 行位于 `Game/AI/Decks/`。逐个迁移卡组的代价很高。相反，一条 Classic 主阶段询问原先由服务端、卡片沙盒、WindBot 和 AgentBridge 各自读取。它们必须对同一份字节给出一致的结果，适合先建立可复用的边界。

**首批已接入的流程**

```text
原生 Classic 或 EgoOcg Classic 输出 MSG_SELECT_IDLECMD
    ├─ Core 读摘要 → GameAnalyser 确定接收方 / CardSandboxRunner 统计可用操作
    └─ 该席位收到协议包 → Core 读完整候选
        ├─ WindBot → MainPhase.FromPrompt → 现有 GameAI → 校验并响应
        └─ AgentBridge → 生成可见选项 → 校验询问编号和选择 → 响应
```

[ClassicIdlePrompt](../YGOProSharp.Core/ClassicIdlePrompt.cs) 只处理 Classic 消息体。它保留命令组、组内索引、控制方、位置、效果描述和 FieldOnly 标记。对局权限、卡名查询和战术选择由各调用方负责。服务端仅跳过卡片明细，不构造候选集合。EgoOcg 仍独立写包，通过[跨模块测试](../YGOProSharp.Tests/ClassicIdlePromptTests.cs)验证兼容性。

AgentBridge 在允许洗手牌时追加 `shuffle_hand`，已有选项顺序保留。洗手牌可用时，原先看起来只有一个动作的询问可能需要显式选择。主阶段询问被截断或没有任何命令时，两个客户端都放弃作答，AgentBridge 还会作废旧询问。主阶段和战斗阶段的发动选项将卡号最高位与卡号分开。EDO 和 KCG 现代帧仍有各自的编码。

[ClassicChainPrompt](../YGOProSharp.Core/ClassicChainPrompt.cs) 和 [ClassicCardPrompt](../YGOProSharp.Core/ClassicCardPrompt.cs) 统一读取连锁、普通选卡、解放和逐步选卡。Server 直接读取候选并遮蔽暗牌，WindBot 和 AgentBridge 在完整解码后再使用候选。两组逐步选卡保留加入与撤回的原始索引。[ClassicSumPrompt](../YGOProSharp.Core/ClassicSumPrompt.cs) 分开解码必选与可选素材，保留双值和带最高位标记的 31 位单值。服务端对两组逐项遮蔽暗牌，客户端响应保留必选占位和可选组原始下标。覆盖截断、相邻消息与玩家视角的测试见 [ClassicSelectionPromptTests](../YGOProSharp.Tests/ClassicSelectionPromptTests.cs)。

[GameClient](../YGOProSharp.WindBot/Game/GameClient.cs) 保留 C# 调用入口。[ClientEndpoint](../YGOProSharp.WindBot/Game/ClientEndpoint.cs) 读取创建时的地址和协议配置，[ClientConnection](../YGOProSharp.WindBot/Game/ClientConnection.cs) 管理一次连接的握手、执行器和收包订阅，[ClientChat](../YGOProSharp.WindBot/Game/ClientChat.cs) 按单调时钟控制聊天冷却。断线或切换通道时清空该连接的队列。[WindBotSession](../YGOProSharp.WindBot/WindBotSession.cs) 在后台推进网络事件，建连期间以及分派断线通知前仍需调用 `Tick`。参见[连接与取消测试](../YGOProSharp.Tests/WindBotClientTests.cs)。

[DeckRegistry](../YGOProSharp.WindBot/Game/AI/DeckRegistry.cs) 为每个运行时维护独立的脚本注册和配置。批量注册先完整读取，再发布新的 [DeckCatalog](../YGOProSharp.WindBot/Game/AI/DeckCatalog.cs)。同名脚本重注册会撤销旧文件别名，共用别名时注销最后一项会恢复上一项。`ClearLuaDecks` 保留运行时，`ResetLua` 同时清除运行时配置。[DeckExecutorFactory](../YGOProSharp.WindBot/Game/AI/DeckExecutorFactory.cs) 根据目录快照选择 C#、Lua 或 EraScript 执行器，在锁外读取脚本、编译并调用初始化钩子。参见[卡组加载测试](../YGOProSharp.Tests/WindBotDeckLoadingTests.cs)。

[DialogRegistry](../YGOProSharp.WindBot/Game/AI/DialogRegistry.cs) 在批量注册完成后发布不可变快照。[DialogLoader](../YGOProSharp.WindBot/Game/AI/DialogLoader.cs) 在整条回退链上复用该快照，按[区域和资源名](../YGOProSharp.WindBot/Game/AI/DialogNames.cs) 选择 JSON 或 Lua。[DialogLines](../YGOProSharp.WindBot/Game/AI/DialogLines.cs) 合并静态台词，[源生成器](../YGOProSharp.Generators/LuaDialogBindingGenerator.cs) 从 `DialogsData` 同时生成 JSON 事件映射和 Lua 绑定。[Dialogs](../YGOProSharp.WindBot/Game/AI/Dialogs.cs) 在合并后初始化主脚本并分派消息。参见[台词加载测试](../YGOProSharp.Tests/WindBotDialogLoadingTests.cs)。

每份卡组、台词或[独立战术](../YGOProSharp.WindBot/Skills/LuaBotSkill.cs)脚本各自创建一个 [LuaScriptHost](../YGOProSharp.WindBot/Game/AI/Lua/LuaScriptHost.cs)，由它管理函数、返回模块和上下文。同一个函数实例只释放一次。脚本在回调中关闭自己时，最外层调用退出后才释放虚拟机。卡组和台词通过 [LuaHookBindings](../YGOProSharp.WindBot/Game/AI/Lua/LuaHookBindings.cs) 统一解析 DSL 声明和调用钩子。独立战术只注册计划接口，评分函数接收标量参数，无法通过卡组的全局对象访问对局。参见[脚本绑定与清理测试](../YGOProSharp.Tests/WindBotLuaBindingTests.cs)。

[GameBehavior](../YGOProSharp.WindBot/Game/GameBehavior.cs) 为每个客户端装配三个处理器。[RoomPackets](../YGOProSharp.WindBot/Game/RoomPackets.cs) 负责座位、交牌与聊天，[DuelEvents](../YGOProSharp.WindBot/Game/Events/DuelEvents.cs) 按消息顺序更新可见局面，[DuelPrompts](../YGOProSharp.WindBot/Game/Prompts/DuelPrompts.cs) 负责询问、策略调用和响应。添加询问时只需在 `DuelPrompts` 中登记一次，避免分类和处理分支不一致。

[ActionCards](../YGOProSharp.WindBot/Game/Prompts/ActionCards.cs) 统一解析阶段指令、连锁与效果确认的候选。牌堆选项使用临时对象，已遮蔽的对方卡片不会从旧引用恢复身份。[MainPhase](../YGOProSharp.WindBot/Game/MainPhase.cs) 按命令组保存原始响应下标。[BattlePhase](../YGOProSharp.WindBot/Game/BattlePhase.cs) 按选项读取直攻许可。同一只怪兽若有多项攻击宣言，战斗规划只计一次伤害，按目标选择对应的原始下标。卡片上的兼容索引随菜单更新，供旧执行器读取。

[ClassicPlacePrompt](../YGOProSharp.Core/ClassicPlacePrompt.cs) 和 [ClassicPositionPrompt](../YGOProSharp.Core/ClassicPositionPrompt.cs) 统一读取选格、禁用区域及表示形式。区域掩码相对询问者，回包使用决斗方编号。共享额外怪兽区的两个坐标只能选一个。[PlacementPolicy](../YGOProSharp.WindBot/Game/AI/PlacementPolicy.cs) 保留执行器偏好和默认选格顺序。AgentBridge 保留用户点击顺序，自动选择时也会避开镜像冲突。参见[后攻席位回放](../YGOProSharp.Tests/WindBotReplayTests.cs)。

[BotEvaluation](../YGOProSharp.WindBot/Decisions/BotEvaluation.cs) 只计算可见资源与战斗数值。[BotSearchPlan](../YGOProSharp.WindBot/Planning/BotSearchPlan.cs) 保留单卡检索入口，和 [BotEffectPlan](../YGOProSharp.WindBot/Planning/BotEffectPlan.cs) 共用发动检查与候选选择。[BotSelectionSize](../YGOProSharp.WindBot/Planning/BotSelectionSize.cs) 匹配固定张数或计算计划范围与当前询问的交集。[BotDiscardRequirements](../YGOProSharp.WindBot/Planning/BotDiscardRequirements.cs) 结合已有墓地与弃牌候选，按优先级同时满足取对象与苏生的数量约束。策略只持有配置，预览只返回建议。示例见 [YubelStrategy](../YGOProSharp.WindBot/Strategies/YubelStrategy.cs)。

[EffectPlanTracker](../YGOProSharp.WindBot/Adapters/EffectPlanTracker.cs) 在每个客户端内跟踪一次主动发动或召唤成功后的诱发效果。Classic 与 EgoOcg 的代价询问可能分别出现在 `MSG_CHAINING` 之后和之前。手牌魔陷放置后，客户端用移动消息校验入链时的格位。确认来源后按连锁编号等待 `MSG_CHAIN_SOLVING`。可选结算还需匹配 `MSG_SELECT_YESNO` 的问题编号，接受后才进入选卡。引擎给出合法候选后再响应，原有卡组预选优先。见[多步计划回放](../YGOProSharp.Tests/WindBotEffectPlanTests.cs)与[双引擎单机测试](../YGOProSharp.Tests/SinglePlayerTests.cs)。

通过 `Then` 或 `ThenSummon` 组合的计划只在检索或苏生后延续。客户端逐张匹配己方移动，在 `MSG_CHAIN_SOLVED` 与 `MSG_CHAIN_END` 后把 [BotContinuation](../YGOProSharp.WindBot/Planning/BotContinuation.cs) 交给下一次主要阶段行动。它只保留预期增量、回合、阶段和候选计划。引擎仍负责提供新的合法动作。若结果缺失或计划中断，常规战术照常评分。参见[连续展开测试](../YGOProSharp.Tests/WindBotContinuationTests.cs)。

[BotSummonPlan](../YGOProSharp.WindBot/Planning/BotSummonPlan.cs) 描述通常召唤或规则特殊召唤及其诱发效果。[SummonTracker](../YGOProSharp.WindBot/Adapters/SummonTracker.cs) 在客户端内跟踪同一张卡从移动、宣言到召唤成功的过程。选发询问由当前候选重新评分，直接入链的必发效果只准备选卡，两条路径都由 `EffectPlanTracker` 校验实际连锁环。[BotInterruptionRisk](../YGOProSharp.WindBot/Planning/BotInterruptionRisk.cs) 只对公开信号扣分，未启用时维持原分数。见[召唤回放](../YGOProSharp.Tests/WindBotSummonTriggerTests.cs)和[评分与视角测试](../YGOProSharp.Tests/WindBotSummonPlanTests.cs)。

[BotMaterialPlan](../YGOProSharp.WindBot/Planning/BotMaterialPlan.cs) 处理融合、同调、超量、连接素材和灵摆召唤候选。规则召唤与融合效果分别由召唤记录和当前连锁环限定作用范围。每次询问重新核对提示、己方候选与已选组，保留原执行器的预选。[MaterialSumSolver](../YGOProSharp.WindBot/Planning/MaterialSumSolver.cs) 按张数偏好和候选顺序求解精确和，最多搜索 131072 个状态，超出预算时放弃本次求解。引擎负责提供合法候选与最终裁定。见[选材回放](../YGOProSharp.Tests/WindBotMaterialPromptTests.cs)。

[BotResourcePlanner](../YGOProSharp.WindBot/Planning/BotResourcePlanner.cs) 在显式启用 `PlanAhead()` 的效果中，按下一步所需的可见资源比较弃牌、检索和苏生组合。预测时只核对数据，实际菜单再运行用户条件。被无效后的备用路线仅在匹配的连锁环收到明确无效消息并等到连锁结束后生效一次。见[资源规划与备用路线测试](../YGOProSharp.Tests/WindBotResourcePlanTests.cs)。

[ClassicBattlePrompt](../YGOProSharp.Core/ClassicBattlePrompt.cs) 分组读取发动和攻击条目，保留各自的回包下标。服务端对暗牌同时遮蔽卡号及描述，移除牌堆序号。WindBot 和 AgentBridge 在完整读取前不更新候选。[BotBattlePlan](../YGOProSharp.WindBot/Planning/BotBattlePlan.cs) 只比较可见数值。[BattleSearch](../YGOProSharp.WindBot/Planning/BattleSearch.cs) 用两个位掩码索引当前询问的搜索结果。小表使用栈空间，大表租用纯数值数组，独立标记本次写入的项，返回时归还。[BattleTracker](../YGOProSharp.WindBot/Adapters/BattleTracker.cs) 在每个客户端中单独跟踪一次攻击，复核直攻、目标与卷回询问。见[战斗回放与菜单测试](../YGOProSharp.Tests/WindBotBattlePlanTests.cs)和[单机实战](../YGOProSharp.Tests/SinglePlayerTests.cs)。

[PromptResponses](../YGOProSharp.WindBot/Game/PromptResponses.cs) 在客户端内记录当前询问的首答和有限备选。选卡按可选组下标集合去重，其他响应按回包内容去重。局面推进后清除备选，迟到的 `MSG_RETRY` 只清空策略计划和顾问建议。见[固定回放与采样方法](../YGOProSharp.WindBot/README.md#回放与性能复测)。

双打由 [DuelEvents](../YGOProSharp.WindBot/Game/Events/DuelEvents.Movement.cs) 根据本地执牌状态和可见移动为卡片实例标记队友来源。该标记用于共享场区和共享墓地的资源选择，不恢复暗牌身份或牌堆顺序。[TagTeamPolicy](../YGOProSharp.WindBot/Game/AI/TagTeamPolicy.cs) 判断已知效果的影响范围，[TagCardSelection](../YGOProSharp.WindBot/Game/AI/TagCardSelection.cs) 在决策后检查目标和素材，选卡重试仍保留原始下标与合法性约束。参见[双打时保护队友的卡](../YGOProSharp.WindBot/README.md#双打时保护队友的卡)。

[EffectIntent](../YGOProSharp.WindBot/Game/AI/EffectIntent.cs) 根据实际发出的发动指令、当前结算环、提示与候选区域区分代价和场上目标。[FieldTargets](../YGOProSharp.WindBot/Game/AI/FieldTargets.cs) 按控制方、卡组偏好和公开威胁排序，重试沿用协议下标。1v1 和双打共用 [ChainInterruptions](../YGOProSharp.WindBot/Game/AI/ChainInterruptions.cs)，按结算顺序、发动方、取对象实体和无效记录排除重复响应，保留强制选项。[PlacementPolicy](../YGOProSharp.WindBot/Game/AI/PlacementPolicy.cs) 向内核给出的可用格位应用双打偏好，最终由 `ClassicPlacePrompt` 校验数量与共享格镜像。

[DeckRuleDispatcher](../YGOProSharp.WindBot/Game/AI/DeckRuleDispatcher.cs) 按执行器注册顺序匹配动作和原始卡号，匹配后才设置当前卡并调用发动前检查。每个客户端独立记录回合限次。主阶段、战斗阶段、连锁与效果确认共用该逻辑，回包仍采用原候选下标。OldSchool、Burn、Graydle 和 Evilswarm 将重复注册提取成[共享规则组](../YGOProSharp.WindBot/Game/AI/DefaultExecutor.RuleGroups.cs)。见[内置卡组回放](../YGOProSharp.Tests/WindBotDeckRuleTests.cs)。

[ExecutorSelections](../YGOProSharp.WindBot/Game/AI/ExecutorSelections.cs) 保存每个执行器的选卡、素材、表示形式和选项等预选。发动前检查或规则未命中、抛出异常、仅为盖放试算时，恢复调用前的预选。回滚范围不包括卡组私有字段、随机数或聊天消息。重试改选动作时清除原动作的预选，同一效果重选一组卡时保留后续预选。[CardSelector](../YGOProSharp.WindBot/Game/AI/CardSelector.cs) 登记时复制卡号或卡片引用列表。指定提示的素材预选只匹配对应步骤，连续选材时可以复用。

[CardSelectionRules](../YGOProSharp.WindBot/Game/AI/CardSelectionRules.cs) 校验执行器的候选和素材组合。[SelectionCandidates](../YGOProSharp.WindBot/Game/Prompts/SelectionCandidates.cs) 保留原包顺序，同址条目各自计数，回调结束后恢复卡片的临时下标和贡献值。[CardSelectionWindow](../YGOProSharp.WindBot/Game/Prompts/CardSelectionWindow.cs) 按原包校验张数与解放值。逐步选卡每次只增减一张，允许结束或取消时才能返回 `-1`。解放重试可替换一张仍满足总值的素材，选和重试可替换一张贡献参数相同的素材，保留必选占位。参见[选材回放](../YGOProSharp.Tests/WindBotMaterialPromptTests.cs)。

[默认执行器](../YGOProSharp.WindBot/Game/AI/DefaultExecutor.cs) 保留注册顺序和卡组覆盖入口。[效果记录](../YGOProSharp.WindBot/Game/AI/DefaultExecutor.EffectHistory.cs) 按连锁快照处理结算和移动，[TurnRestrictions](../YGOProSharp.WindBot/Game/AI/TurnRestrictions.cs) 管理抹杀之指名者、墓穴的指名者等效果的持续时间。战斗目标和取消记录由 [AttackSelection](../YGOProSharp.WindBot/Game/AI/AttackSelection.cs) 按席位维护。

[CardQuery](../YGOProSharp.WindBot/Game/CardQuery.cs) 在每张卡声明的长度内读取经典查询。固定区域的 4 字节空记录清除该格，零掩码保留现状。字段不完整时跳过该块，无法确定下一块边界时停止读取。批量更新先写入各格，再建立装备与取对象关系。[DeckTracker](../YGOProSharp.WindBot/Game/DeckTracker.cs) 只记录本席位的卡号和张数，不记录牌序。非执子席位、未知卡进出牌堆或实际张数不符时，卡组查询和战术快照都不提供剩余张数。见[场面更新回归](../YGOProSharp.Tests/WindBotFieldTests.cs)。

[Duel 的区域操作](../YGOProSharp.WindBot/Game/Duel.Cards.cs) 区分固定格位和连续列表。移动事件兼容单条 `Swap` 及连续两条 `Move` 的换位形式。[超量素材](../YGOProSharp.WindBot/Game/ClientCard.Materials.cs) 以宿主和素材下标区分同名副本，旧卡组仍可读取 `Overlays` 卡号列表。[连锁状态](../YGOProSharp.WindBot/Game/Duel.Chain.cs) 分开记录发动位置和当前对象，结算回调结束后清除当前环，直到下一环开始。见[换位和取除素材回归](../YGOProSharp.Tests/WindBotMovementTests.cs)及[连锁回归](../YGOProSharp.Tests/WindBotSearchTests.cs)。

[AIUtil](../YGOProSharp.WindBot/Game/AI/AIUtil.cs) 保留卡组与脚本入口。[连锁查询](../YGOProSharp.WindBot/Game/AI/ChainQueries.cs) 优先使用发动快照。[等级素材搜索](../YGOProSharp.WindBot/Game/AI/LevelMaterialSearch.cs) 分别按同调和超量的优先级枚举。[连接素材搜索](../YGOProSharp.WindBot/Game/AI/LinkMaterialSearch.cs) 按候选下标组合，允许卡组找到首个合适组合后停止。卡组用[额外召唤格位](../YGOProSharp.WindBot/Game/AI/ExtraDeckZones.cs) 检查素材离场后剩余的空间，再登记预选。见[素材和格位回归](../YGOProSharp.Tests/WindBotSummonRulesTests.cs)。

[LuaStrategyDsl](../YGOProSharp.WindBot/Game/AI/Lua/LuaStrategyDsl.cs) 在脚本加载时将 Lua 和 EraScript 声明转换为同一套 C# 计划。执行器通过 `DeclaredStrategy` 提供默认计划。独立战术使用 `LuaBotSkill.Player`，不注入卡组或对局对象。宿主的 `WindBotInfo.Strategy` 优先于卡组计划。Tag 跳过评分，未命中时回退到原执行器。见[脚本示例与参数](../YGOProSharp.WindBot/README.md#lua-和-ers)和[策略隔离测试](../YGOProSharp.Tests/WindBotScriptPlanTests.cs)。

### 后续工作顺序

WindBot 已先行接入单机所需的服务实例隔离、只读局面、主阶段、战斗阶段、连锁和选卡评分。调用者可显式启用 C#、Lua 或 ERS 战术，默认沿用原卡组策略。以下是剩余工作，先记录旧行为，再替换一个职责。

| 顺序 | 修改范围 | 第一项交付与验收 |
|---|---|---|
| 1. 补齐询问与回放 | Core、Server、WindBot、AgentBridge | 继续统一排序和指示物询问。通过 [WindBotDirectClient](../YGOProSharp.WindBot/WindBotDirectClient.cs) 重放固定的席位收包，比较响应字节、重试和游标。覆盖重复效果、缺卡、强制选择、取消、截断和相邻消息。 |
| 2. 隔离决策副作用 | WindBot | 用现有 `StrategyPreview` 回放连续检索与多段连锁，验证战术未消耗对局随机数或改变台词。已有测试覆盖原执行器调用次数、预选队列、协议响应与 Tag 隔离。 |
| 3. 扩展可复用战术与顾问回放 | WindBot、Cli、Mcp | 继续处理多只同时登场后的诱发顺序，逐步迁移已有卡组策略并扩展 Lua 和 ERS 示例。保持既有开关、建议过期、断线、重复、跨房间和 2v2 隔离测试。详见下节。 |
| 4. 分离房间和对局 | [Game](../YGOProSharp.Server/Core/Game.cs)、GameAnalyser | 先提取座位与阵营映射，再提取等待响应、超时和结算。房间独占座位，对局独占当前询问。用换先后手、换边、Tag 轮换、旁观、断线、投降和 Replay 验证。 |
| 5. 收敛托管引擎规则 | EgoOcg | 以一次召唤为起点，拆分合法性、选择、区域变更和事件投影。Lua 与宿主走同一规则入口。固定卡库、脚本、种子和响应，逐步对照原生内核的候选、区域、LP 与事件。按 Classic、EDO、KCG 分开记录差异。 |
| 6. 拆分资源与控制面 | Core、Web、Mcp、Persistence、Cli、web | 从 [DIY 包管理](../YGOProSharp.Core/DiyPackageManager.cs) 分出归档检查、工作副本编辑与发布。Web 和 MCP 复用一套操作，入口保留独立授权。验证失败发布保留旧资源、并发重载、权限和脱敏，再按功能拆前端编辑界面和 CLI 装配。 |

### WindBot 的两类扩展

- **本地战术**。C#、Lua、ERS 使用受限只读视图提出候选与评分。现有 `WindBotPlayer` 按候选索引返回评分结果，独立使用时可不绑定对局。现有 `component` 和有副作用的 Executor 仍按旧顺序运行，禁止为评分反复试调用。需要后续选卡时，只在选中动作后设置一次。可从 `AI_OldSchool` 开始，使用 `AI_Yubel` 验证连续选择。
- **外部 Agent Skill**。外部 MCP 客户端加载 [SKILL.md](../YGOProSharp.Mcp/skills/windbot-advisor/SKILL.md)。[BotAdvisor](../YGOProSharp.WindBot/Decisions/BotAdvisor.cs) 从席位协议事件复制双方的公开汇总值，以原子替换维护版本和单条限时建议。主要阶段与战斗阶段在调用本地策略前获取建议快照。本地策略未命中时只在有效期内的匹配菜单消费一次建议，仍由 WindBot 校验并发包。整个对局过程无需等待外部客户端。
- **权限与时效**。CLI 默认关闭顾问。开启后由 [WindBotAdvisorGrant](../YGOProSharp.Mcp/WindBotAdvisorGrant.cs) 限定令牌、房间、Bot 大厅席位和首个匹配的对局。`windbot_get_context` 仅返回公开摘要，`windbot_submit_advice` 校验对局标识、版本和战术名称。两种工具均无权读取房间内部状态或控制 AgentBridge 的玩家会话。重试清除建议，断线与换局使授权失效。Tag 不启用。详见[顾问配置与边界](../YGOProSharp.Mcp/README.md#windbot-单局顾问)。

### 切换和回退

1. **先记录基线**。固定输入和资源版本，记录合法响应、重复响应、重试次数、未完成对局、耗时分位数和分配量。测试使用合成或获授权的席位数据，避免记录暗牌。区分通过、失败和因资产缺失而跳过的用例。
2. **先观察再启用**。解析器按消息类型切换。策略按卡组在新对局启用，旁路评估只验证行为和成本。强度另用相同起手、互换先后手的成对对局评估。出现越权、重复发送或异常停滞，暂停扩大范围。
3. **按边界回退**。解析器改动可按消息类型整体回退。新策略在提交前失败时才走旧执行器，提交后等待协议确认或明确的 `MSG_RETRY`。引擎切换只对新对局生效。资源发布失败保留上一版快照。
4. **删除旧路径**。同一功能迁完所有调用方、兼容样例通过且切换可回退后，删除重复解析、临时适配和过时测试。保留协议、隐私、沙箱与真实故障回归。具备独立复制局面和测量耗时的能力后，再评估搜索规划。
