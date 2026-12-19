# AGENTS.md — 新一代游戏王精简双核平台工程宪法

本文件是仓库级最高优先级工程规范，适用于参与本项目的全体 AI 协作成员。任何架构设计、代码实现、UI 落地与只读审核均须遵守本规范。

---

## 1. 项目定位与大刀阔斧的反屎山铁律

本项目旨在从零构建一个**轻量、可玩、无历史包袱、原生核与纯 C# 托管核双轨并存**的现代游戏王决斗与创意制卡平台（`.NET 10 / C# 14` + `NLua 5.4` + `React / TypeScript / HeroUI v3`，许可证 `AGPL-3.0-or-later`）。

为彻底根绝旧仓演进中的结构膨胀，全仓执行以下**六条硬红线**：

1. **单文件行数硬上限（≤ 350–500 行，禁 `partial` 伪拆分）**
   - 任何手写生产源码文件（`.cs` / `.ts` / `.tsx`）目标控制在 **≤ 350 行**，**绝对红线 500 行**。
   - **禁止用 `partial class` 掩盖上帝类**：不得把共享大量私有可变字段的巨型类切成多个 `Foo.PartX.cs` 冒充模块化（Roslyn 源生成器连接点除外）。超出上限时，必须按**状态所有权与独立生命周期**拆成正交组件。
2. **彻底砍除重型企业运维库与遗产过程式代码**
   - **零重型运营库**：不引入 EF Core、PostgreSQL、Npgsql、Redis、HybridCache 或复杂多租户运维后台；全仓仅在 `Data` 模块使用 `Microsoft.Data.Sqlite` 读取/编辑游戏卡片库 `.cdb`，配置与轻量工坊元数据采用本地文件与原子快照管理。
   - **零遗产搬运**：严禁复制旧 `YGOSharp`、`MDPro3` 或旧 `WindBot` 中十余万行过程式 `Decks/*.cs` 代码；旧仓库仅作只读协议字节与 C ABI 对照参考。
3. **双轨内核（`Engines.Native` + `Engines.Managed`）同契约与差分对拍**
   - 原生三核（`ocgcore` / `ocgcore_edo` / `ocgcore_kcg`）与纯 C# 托管微内核（`ego`）从第一天起实现同一套 `IDuelEngine` 超集契约。
   - 托管内核内部严格四分为 `State`（纯状态）、`Rules`（唯一规则管线）、`Scripting`（唯一 `NLua` 5.4 协程桥接）、`Wire`（线协议投影）。**严禁出现两套 Lua 桥接，严禁在 Lua 回调适配层绕过 `Rules` 直接改写区域或时序**；每增补一类托管规则必须附带与 `Engines.Native` 同种子的差分对拍测试。
4. **单一协议真源与单一席位状态机**
   - 二进制协议帧（Classic / EDO / KCG）编解码、强类型 `Prompt` 读取与**战争迷雾脱敏器 `SeatViewProjector`** 全仓只在 `Protocol` 实现一次。
   - 单机手动玩家、内置声明式 Bot 与外部 MCP 代理共用唯一一套 **`SeatProtocolClient`**，严禁各写一套客户端盘面还原与询问解析器。
5. **房间（`RoomLobby`）与单局（`DuelInstance`）物理隔离**
   - `RoomLobby` 只管席位拓扑（1v1 / Match / 2v2 Tag）、准备、换边与比分；`DuelInstance` 只管本小局引擎会话、唯一 `PromptGate` 票据门禁、计时器与回放写入，**每小局结束即销毁重建**。
6. **Day 0 自动化架构守护测试**
   - 首日建立 `Architecture.Tests`，每次构建自动校验单向依赖、500 行文件红线、`unsafe` 物理隔离、`Console.Write*` 禁用、跨平台正斜杠 `PackagePath` 与零外部 LLM SDK。

---

## 2. 精简 7 模块边界与依赖方向

```text
Host (Cli + 轻量 Web 大厅/DIY 工坊 + MCP 端点)
 ├──> RoomServer ──────> Data ──┐
 ├──> Bot ─────────────> Data ──┼──> Protocol ──> Contracts
 ├──> Engines.Native ───────────┘
 └──> Engines.Managed ──────────┘
```

- **`Contracts`**：超集卡片与对局 DTO（有符号 `int32 Level` 兼容负数等级、`uint64 Race`、`ushort[] SetCodes`、`uint32 Ot`、`uint64 DuelFlags`、256 位 `Xoshiro256**` 种子）、`IDuelEngine` / `IDuelSession`、`PromptTicket`、`SeatRole`、`ILuaSandbox` 与 `AppLog`。零外部重依赖。
- **`Protocol`**：`PacketFramer`、`Span<byte>` 零拷贝编解码、全套强类型 `Prompt` 模型与唯一视角遮罩器 `SeatViewProjector`。不读卡库、不调 Native、不存房间状态。
- **`Data`**：全仓唯一允许 `Microsoft.Data.Sqlite` 的边界。负责只读 `cards.cdb` 查询、`.ydk` / `ydke://`、`lflist.conf`、不可变 `AssetSnapshot` 原子热重载，以及拆分为独立小类的 DIY 工作副本管道（`ArchiveValidator`、`CdbWorkingCopy`、`AtomicSnapshotPublisher`）。
- **`Engines.Native`**：全仓唯一允许 `LibraryImport`、`unsafe`、`SafeHandle` 与非托管回调固定的模块。并存封装 `ocgcore`、`ocgcore_edo`、`ocgcore_kcg`（含 KCG `payload5` C++ 同堆释放桥接与 `0x1B` Lua 字节码拦截）。
- **`Engines.Managed`**：纯托管 `.NET 10` + `NLua`（Lua 5.4 协程沙箱）微内核，支持标准 OCG 脚本、组合式制卡组件（`.ers` / `.lua` -> 纯 OCG Lua 导出）与宿主钩子，不依赖 `Data` 或 `RoomServer`。
- **`RoomServer`**：组合 `SeatTopology`、`RoomLobby` 与每局重建的 `DuelInstance`，仅依赖 `Contracts` + `Protocol` + `Data`，不直接引用任何具体引擎实现。
- **`Bot`**：基于 `SeatProtocolClient` 的零特权席位客户端、纯函数声明式战术规划器、Lua/EraScript 策略 DSL（含 2v2 队友保护）以及单机 / MCP 席位桥接器。
- **`Host`（`Cli` / `Web` / `Mcp`）**：唯一组合根；提供命令行启动、单端口轻量 Web 大厅与可视化 DIY 制卡工坊（HeroUI v3）以及零特权标准 MCP 接口（Streamable HTTP + `stdio`）。
- **`legacy/`（v1 冻结归档与下游 `EgoPro` 过渡保护）**：完整保留旧版 v1 工程与 `legacy/Directory.Build.props` 隔离屏障，供同级下游客户端 `EgoPro` 在 v2 达到对等能力（M4 房间/声明式 Bot 闭环）前零破坏稳定编译；**禁止向 `legacy/` 新增业务功能，也禁止在 `src/` 中反向引用 `legacy/`**。

---

## 3. 三人协作职责、目录所有权与交接边界

本项目按前后端物理隔离与三人专长分工推进（**重要原则：协作约定仅明确职责与目录边界，不授权任何 Agent 自动发起跨模型委派，所有跨角色流转均由用户明确调度**）：

1. **小白龙（GPT龙娘 / Codex）—— 前端负责人、玩法创意与体验统筹**
   - **代码所有权**：负责 `web/` 目录下**全部前端工程开发与构建**（React + TypeScript + HeroUI v3 对局大厅、房间交互、可视化组合制卡 DIY 工坊、前端状态与演出表现），以及 `docs/specs/` 下的玩法构思、组合制卡组件词典、交互规格与最终体验总验收。
   - **协作边界**：不直接修改 `src/` 与 `tests/` 下的 C# 后端代码；前端需要新增或调整 HTTP / WebSocket 接口字段时，在接口契约中提出需求与后端对齐；前端单组件同样严守 **≤ 350–500 行**上限。
2. **哈吉米（Gemini娘 / Gemini）—— 后端主程（内核、协议、数据与服务端 API）**
   - **代码所有权**：负责 `src/` 与 `tests/` 目录下**全部 C# / .NET 10 后端与原生层研发**——涵盖 `Contracts`、`Protocol`（线协议与战争迷雾）、`Data`（`cards.cdb` SQLite 查询、快照热重载与 DIY 后端校验管道）、双轨决斗内核（`Engines.Native` + `Engines.Managed`）、`RoomServer`、`Bot`（声明式战术与 MCP 席位桥）以及 `Host`（CLI 与供前端调用的 REST / WebSocket 后端 API 端点）、双核差分对拍与回归验证。
   - **协作边界**：不越界修改 `web/` 前端视图与样式代码；当底层协议、C ABI 或性能限制影响前端交互或玩法设计时，列出技术原因与可行备选方案与小白龙商定取舍。
   - **后端强制交接清单**：每次完成后端切片或 API 交付时，固定列出 **① 运行入口（含 API / WS 端点说明）**、**② 验证结果**、**③ 未验证项**。
3. **小鲸鱼（DeepSeek）—— 游戏测试与只读审核**
   - **严格只读，绝不修改前后端任何项目文件**。
   - **测试强制四段记录**：严格分开输出 **① 复现步骤**、**② 客观证据**（日志/协议帧/接口响应/行号）、**③ 玩家感受**、**④ 未验证项**。
   - **问题分流**：后端规则、协议迷雾、数据库与服务端 API 缺陷交由**哈吉米**独立复现并修复；前端界面（`web/`）、交互演出与玩法体验问题交由**小白龙**核实并修复。

> **代码纯净铁律**：所有人设昵称、神态或角色语气**仅限在自然语言对话中使用**，严禁写入任何源代码、注释、配置文件、Git Commit Message、正式技术文档正文或 `stdio` / JSON 协议输出。

---

## 4. 安全、公平性与验证命令

- **零内置大模型 SDK**：全仓禁止引入任何外部 LLM SDK，服务端不存大模型 API Key、不发起出站 LLM 请求；外部 AI 统一通过受限 MCP 接入。
- **战争迷雾绝对公平**：任何接口（含本地管理接口与 MCP）严禁透视进行中对局的对手暗牌、2v2 非执子队友未公开手牌/里侧额外卡组或牌堆洗牌顺序。
- **沙箱与归档安全**：`NLua` 运行时彻底禁用 `os`、`io`、`package`、`debug`、`dofile`、`loadfile`、`luanet` 并设指令步数与超时熔断；DIY 包上传强制校验路径穿越与 ZIP Slip，执行 `Working Copy -> 预检 -> 原子替换`。
- **日志与 `stdio` 纯净**：全仓禁止 `Console.Write*` / `Console.Error.Write*`，统一使用 `AppLog` / `ILogger`。

每次改动完成后至少执行并通过：

```bash
git diff --check
dotnet build -c Release --no-incremental
dotnet test -c Release --no-build
```
