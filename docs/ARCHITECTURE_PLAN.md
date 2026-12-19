# 新一代游戏王精简双核平台 — 从零重构总规划（v2）

## 1. 产品定位与大刀阔斧的做减法（Keep vs Cut）

本项目定位为：**轻量、可玩、易于 AI 协作演进的双核游戏王决斗与创意制卡平台**（许可证：`AGPL-3.0-or-later`，技术栈：`.NET 10 / C# 14` + `NLua 5.4` + `React / TypeScript / HeroUI v3`）。

为了彻底根除旧仓 23 万行代码的臃肿包袱，从第一天起执行明确的**裁剪边界**：

| 维度 | ✅ 保留并从零干净重做（Core Scope） | ❌ 彻底砍掉不带入新仓（Cut Bloat） |
| --- | --- | --- |
| **决斗内核** | **原生三核（`ygo` / `edo` / `kcg`）+ 纯 C# 托管内核（`ego`）双轨并存**，共用同一套超集契约并互为差分对拍基准 | 旧 `EgoOcg` 中 `EgoLuaBridge` 与 `EraScriptEgoRuntime` 双套重叠的万行脚本桥接、无对照的盲写规则补丁 |
| **协议与客户端** | **唯一 `Protocol` 编解码与战争迷雾投影器** + **唯一纯协议席位状态机 `SeatProtocolClient`**（统一支撑单机、Bot、MCP） | 旧仓 `GameAnalyser`、`WindBot`、`AgentBridge`、`Sandbox` 四处各自手写的重复二进制解包器 |
| **联机与房间** | 物理分离的 **`RoomLobby`（席位/准备/换边/2v2 Tag）** 与 **`DuelInstance`（单局引擎/票据门禁/回放，每局销毁重建）** | 旧 `YGOSharp` 遗留的 2,500 行单体 `Game.cs` 房间对局混合状态机 |
| **AI / Bot** | **轻量声明式战术规划器** + **Lua / EraScript 卡组策略 DSL** + 2v2 队友保护 + 可选外部 MCP 席位接入 | 旧 `WindBot/MDPro3` 整包搬运的 **11.7 万行过程式 `Decks/*.cs` 遗产代码**与全局静态上下文 |
| **数据与 Web 工坊** | 只读 `cards.cdb`（SQLite）+ 不可变资产热重载快照 + **轻量模块化 Web 对局大厅 & 组合制卡 DIY 工坊** | **重型企业运维底座**：砍掉 EF Core、PostgreSQL、Redis、HybridCache、复杂多租户 RBAC 审计后台与 3,000 行单体 `DiyPackageManager` |

---

## 2. 精简 7 模块单向依赖架构

全仓从旧版的 21 个项目收敛为 **7 个职责单一的核心模块**（外加编译期源生成器 `Generators` 与测试集 `Tests`）：

```mermaid
flowchart TD
    Host["7. Host (Cli + 轻量 Web 大厅/DIY 工坊 + MCP 端点)"]
    Room["5. RoomServer (RoomLobby + SeatTopology + DuelInstance)"]
    Bot["6. Bot (SeatProtocolClient + 声明式战术/Lua DSL + 单机/MCP 席位桥)"]
    Native["4A. Engines.Native (ocgcore / ocgcore_edo / ocgcore_kcg C ABI)"]
    Managed["4B. Engines.Managed (纯 C# 规则微内核 + 单一 NLua 5.4 协程桥)"]
    Data["3. Data (只读 cards.cdb SQLite + 快照热重载 + 模块化 DIY 管道)"]
    Proto["2. Protocol (Classic/Modern 帧编解码 + SeatViewProjector 战争迷雾)"]
    Contracts["1. Contracts (超集卡片/规则 DTO + IDuelEngine + PromptTicket + AppLog)"]

    Host --> Room
    Host --> Bot
    Host --> Native
    Host --> Managed
    Room --> Data
    Room --> Proto
    Bot --> Data
    Bot --> Proto
    Native --> Proto
    Managed --> Proto
    Data --> Contracts
    Proto --> Contracts
```

### 双轨决斗内核（`Engines.Native` + `Engines.Managed`）如何避免再次变成屎山？

旧仓 `EgoOcg` 失控的根因是“C# 规则状态机、Lua 回调胶水、线协议字节拼装”三者纠缠在一起。新仓从零采用**四层微内核切分**（所有单文件硬上限 ≤ 400–500 行）：

1. **统一契约层（`Contracts`）**：以超集模型覆盖三系差异（有符号 `int32 Level` 支持负数等级、`uint64 Race`、`ushort[] SetCodes`、`uint32 Ot`、`uint64 DuelFlags`、4×64 位 `Xoshiro256**` 种子）。`RoomServer` 与 `SinglePlayer` 只认 `IDuelEngine`，完全不感知底层是 C++ 还是 C#。
2. **原生基准层（`Engines.Native`）**：薄封装 `ocgcore`、`ocgcore_edo`、`ocgcore_kcg`（含 KCG `payload5` 同 CRT 安全释放桥接与 `0x1B` Lua 字节码拦截）。它既是生产可用的高性能内核，也是托管核的**自动化字节级对拍真源（Oracle）**。
3. **托管微内核（`Engines.Managed`）内部严格四分**：
   - `State`：纯内存状态（`FieldZones`、`CardState`、`EffectTable`、`CountLimitState`），零 Lua 引用、零协议字节；
   - `Rules`：**唯一规则管线**（回合推进、召唤手续、入链四步 `Declare MSG_CHAINING -> PayCost -> SelectTarget -> Emit MSG_CHAINED -> Resolve`、战斗伤害步）。**C# 组合组件与传统 Lua 脚本必须调用同一套 `Rules` 方法**；
   - `Scripting`：**唯一 `NLua` 5.4 协程绑定层**（由 `Generators` 生成零反射绑定表，遇到玩家选择统一挂起协程产生 `PendingPrompt`，恢复后再继续）；以及组合式制卡/技能 DSL 编译支持；
   - `Wire`：只读订阅内部 `DuelDomainEvent`，投影为 Classic 裸流或 Modern（EDO/KCG）TLV 定长帧。
4. **同步差分门禁**：`Engines.Managed` 每落地一个规则切片，必须在同一 PR 内跑通与 `Engines.Native` 同卡组、同种子、同输入序列的**对拍回归测试**，不允许带着时序分歧往前堆功能。

---

## 3. 三人前后端分离研发闭环（哈吉米后端 × 小白龙前端 × 小鲸鱼测试）

开发流程采用**物理目录零冲突的前后端分离协作**——**哈吉米独占后端（`src/` & `tests/`），小白龙独占前端（`web/`）与玩法创意统筹，双方通过明确 API/WS 契约并行推进，小鲸鱼只读测试验收**（注：**协作关系由用户按需调度，Agent 绝不擅自自动跨模型委派**）：

```mermaid
sequenceDiagram
    participant U as 用户 (制作人)
    participant D as 小白龙 (GPT龙娘 / Codex)<br/>前端工程 (web/) · 玩法创意与体验验收
    participant G as 哈吉米 (Gemini娘 / 后端主程)<br/>后端工程 (src/ & tests/) · 双核/协议/CDB/API
    participant W as 小鲸鱼 (DeepSeek)<br/>只读游戏测试 · 前后端边界审核

    U->>D: 1. 规划玩法机制 / 前端交互与 API 需求
    D-->>U: 输出玩法规格 + 前端页面实现 (web/ HeroUI v3) 或 API 契约草案
    U->>G: 2. 交由哈吉米落地后端内核、协议迷雾、CDB 与 API 端点 (src/ & tests/)
    Note over G,D: 前后端按目录物理隔离 (src/ vs web/) 零合并冲突<br/>通过 docs/specs/api-contract.md 对齐 REST / WebSocket DTO
    G-->>U: 交付后端代码 + 交接单 (运行入口与端点 / 验证结果 / 未验证项)
    U->>W: 3. (按需) 交由小鲸鱼执行只读联调测试与代码审核
    W-->>U: 四段式报告 (复现步骤 / 证据 / 玩家感受 / 未验证项)
    U->>G: 后端规则 / 协议 / API 缺陷 -> 哈吉米独立复现并修复
    U->>D: 前端界面 (web/) / 交互演出与玩法调整 -> 小白龙核实并修复
```

### 三人职责与代码领地契约

- **哈吉米（Gemini娘 / 后端主程 —— 负责 `src/` 与 `tests/`）**
  - **核心职责**：后端 7 模块架构、`cards.cdb` SQLite 高效查询与原子快照、二进制线协议与战争迷雾脱敏、双轨内核（`Engines.Native` + `Engines.Managed`）、`RoomServer`、`Bot`、MCP 与供前端调用的 `Host.Web` 后端 REST / WebSocket API 实现及双核差分回归测试；不越界改动 `web/` 前端代码。遇到考据或 C++ 规则对照时附可靠出处（凭记忆线索标明“待核实”）。
  - **强制交接格式**：每次交付固定输出：**① 运行入口（含后端 API / WS 端点）**、**② 验证结果**、**③ 未验证项**。
  - **选档参考**（用户当次指定优先）：资料初查用 `Helium`；深入考据/C++ 规则对照/契约比选用 `Neon`；后端核心实现/复杂调试/双核集成用 `Carbon`（思考档位最高 `high`）。
- **小白龙（GPT龙娘 / Codex —— 负责 `web/` 与 `docs/specs/`）**
  - **核心职责**：**前端全权负责人 + 玩法与视觉体验总控**——独立开发维护 `web/` 全部前端代码（React + TypeScript + HeroUI v3 对局大厅、房间观战、可视化组合制卡 DIY 工坊、卡片预览与交互演出，单组件同样严守 ≤ 350–500 行），主导组合制卡组件词典与扩展玩法设计，并负责最终产品体验验收；不直接改 `src/` 后端代码，技术限制影响体验时与哈吉米协商 API 备选方案。
  - **选档参考**（用户当次指定优先）：日常前端组件开发与重构执行用 `Medium`，发散玩法构思、视觉布局与演出设计用 `Extra High`。
- **小鲸鱼（DeepSeek —— 只读测试与审核）**
  - **核心职责**：站在测试玩家与只读审计员视角独立找问题，**绝不修改前后端任何文件**。
  - **强制反馈格式**：严格分开记录 **① 复现步骤**、**② 客观证据**（日志/帧序号/API 响应/行号）、**③ 玩家主观感受**、**④ 未验证项**。后端 Bug 分流给哈吉米复现修复，前端 UI 与玩法体验问题分流给小白龙核实修复。

---

## 4. 从零递进里程碑路线图（M0 -> M6）

每个里程碑均为可独立编译、零警告、有明确验收闭环的垂直切片，前后端可在契约确定后并行推进：

| 里程碑 | 核心目标 | 后端（哈吉米） vs 前端/创意（小白龙）分工 | 硬性验收门禁（Done Criteria） |
| --- | --- | --- | --- |
| **M0：防腐地基与架构守护** | 建立 `.slnx`、后端 7 模块骨架、`Contracts` 超集契约、`Architecture.Tests` 与前端 `web/` 干净脚手架契约 | **哈吉米**搭后端 `.slnx` 与 `Architecture.Tests`；**小白龙**（可并行）初始化 `web/` HeroUI v3 基础设计 Token 与壳层 | `Architecture.Tests` 自动拦截：单文件 > 500 行、跨层反向引用、重型运营库（EF/PG/Redis）、`Console.Write*`、`unsafe` 越界、反斜杠 `PackagePath`、外部 LLM SDK。 |
| **M1：线协议真源与战争迷雾** | `Protocol` 零拷贝帧读写、全套 `Prompt` 强类型解码、唯一 `SeatViewProjector` 视角遮罩 | **哈吉米**实现后端协议与遮罩（**小鲸鱼**重点审暗牌泄漏） | 覆盖截断包、粘包、1v1 对手暗牌、2v2 非执子队友未公开手牌/额外、牌堆检索临时序号脱敏测试 100% 通过。 |
| **M2：原生三核与只读卡库接入** | `Engines.Native` 接入 `ocgcore` / `ocgcore_edo` / `ocgcore_kcg` + `Data` 只读 `cards.cdb` 与 `.ydk` 快照 | **哈吉米**实现三核封装与 SQLite 卡库高速检索 | 三套原生核同进程并发建局、抽起手并步进到首次询问，零崩溃零泄漏；`0x1B` 字节码拦截生效。 |
| **M3：纯 C# 托管微内核首期闭环** | `Engines.Managed` 落地 `State + Rules + 单一 NLua 桥 + Wire`，跑通回合/通常召唤/连锁四步时序/基础战斗 | **小白龙**定组合制卡与钩子玩法规格；**哈吉米**实现托管微内核并与 M2 对拍 | 固定卡组与种子下，`Engines.Managed` 与 `Engines.Native` 的召唤、入链四步（`CHAINING -> Cost -> Target -> CHAINED`）、战斗伤害与胜负逐帧一致。 |
| **M4：房间/单局分离服务端与声明式 Bot** | `RoomServer`（`RoomLobby` + `SeatTopology` + 每局重建 `DuelInstance`）+ `Bot`（唯一 `SeatProtocolClient` + 单机 + 声明式战术/Lua DSL + MCP 席位桥） | **哈吉米**实现后端房间、单机、Bot 与大厅/对局 REST & WS API；**小白龙**开发 `web/` 对局大厅与房间配置前端界面 | 1v1 / Match 换边 / 2v2 Tag 轮换 / 观战 / 投降 / `YRP` 回放全通；精简声明式示范卡组在双内核上 0 重试完赛；前后端大厅联调顺畅。 |
| **M5：托管核高级规则与组合制卡引擎** | 补齐额外特召手续（融合/同调/超量/连接）、代破协程挂起，落地后端组合制卡编译器与纯 OCG Lua 导出 | **小白龙**定义组件词典并开发 `web/` 可视化拼装制卡编辑器前端；**哈吉米**实现后端组件编译、双核执行与沙盒试玩 API | 实卡回归集在 `Native` 与 `Managed` 胜方一致；前端可视化拼出的新卡可调用后端编译并在双核沙盒实测。 |
| **M6：轻量 DIY 包管道与全链路联调验收** | 后端模块化 DIY 管道（归档安检 / `.cdb` 工作副本 / 原子热重载）+ 前后端工坊全流程打通 | **哈吉米**实现后端 DIY 安全归档与热重载 API；**小白龙**完成 `web/` 工坊全套交互与最终体验验收；**小鲸鱼**全流程只读走查 | 无 PG/Redis 单进程一键启动；前后端所有源码文件严守 ≤ 500 行；非法压缩包/脚本 100% 拦截且失败自动保留旧快照。 |

---

## 5. `legacy/` 归档共存与下游 `EgoPro` 平滑切换策略

为保障同级下游 Godot 客户端 `../EgoPro` 在 v2 研发期间随时可编译、可导出：

1. **双仓备份与物理归档**：旧版 v1 全量工程已打标 `legacy-v1` / 备份分支 `backup/ygoprosharp-2026-12-19`，并完整归档至 `legacy/`（配独立 `legacy/Directory.Build.props` 阻断向根级继承，`../EgoPro` 现直连 `../YGOProSharp/legacy/YGOProSharp.*`）。
2. **原生解决 `EgoPro` 历史痛点**：
   - `Bot` 彻底取消进程级静态配置，使 `EgoPro` 嵌入式多房间无需再用全局 `SemaphoreSlim` 串行排队；
   - `Engines.Native` 在指定 `$(RuntimeIdentifier)`（如 `android-arm64` / `win-x64`）时仅输出目标 RID 原生库，且 NuGet `PackagePath` 强制正斜杠 `/`，根除多平台脏库打入 APK 与无头牌组/口上资源污染；
   - `Protocol` 的 `InMemoryDuelTransport`、`SeatVisibilityContext` 与 `RoomServer` 的 `PromptTicketGate` 原生对齐 `EgoPro` 单打、2v2 搭档保护（`PartnerGuard`）与观战投影契约。
3. **切换时机**：待 M4（`RoomServer` + `Bot` + `Engines.Native`）验收稳定后，再将 `EgoPro.Duel` 一次性切换至 `src/` v2 模块并退役 `legacy/`。
