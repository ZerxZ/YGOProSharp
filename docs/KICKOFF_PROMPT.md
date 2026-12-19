# 三人前后端分离从零开仓与推进提示词手册（Kickoff Prompts）

本手册配套同目录下的 `ARCHITECTURE_PLAN.md`、`AGENTS.md` 与 `GEMINI.md` 使用，严格按 **「哈吉米负责后端 (`src/` & `tests/`) × 小白龙负责前端 (`web/`) 与玩法统筹 × 小鲸鱼负责只读测试」** 物理隔离协作（两人改不同目录，零代码合并冲突；跨角色流转由你按需调度，不自动越权委派）。

---

## 开新仓 1 分钟准备

1. 新建干净项目目录（例如 `C:\RiderProject\YgoNext`）并执行 `git init`。
2. 将 `AGENTS.md`、`GEMINI.md`、旧仓根目录 `COPYING` 复制到新仓根目录，将 `ARCHITECTURE_PLAN.md` 放到新仓 `docs/ARCHITECTURE_PLAN.md`。
3. 如需在前端继续使用 HeroUI v3 技能，可顺手将 `.agents/skills/heroui-react` 与 `.agents/skills/heroui-theming` 复制到新仓 `.agents/skills/`。

---

## Prompt 1：发给后端主程【哈吉米 / Gemini Carbon】—— M0 后端骨架与 Day 0 架构守护开仓

```markdown
我们正式从零开启新一代游戏王精简双核平台（.NET 10 + C# 14，许可证 `AGPL-3.0-or-later`）。
请先完整阅读根目录 `AGENTS.md`、`GEMINI.md` 与 `docs/ARCHITECTURE_PLAN.md`。
你担任**后端主程**，专职负责 `src/` 与 `tests/` 下的全部后端研发（前端 `web/` 由小白龙独立负责，请勿创建或修改前端页面代码）。

【只读外部参考】
本机 `C:/RiderProject/YGOProSharp` 仅作为旧版实验仓与三套原生核 C ABI / 构建脚本（`YGOProSharp.Native*`）的只读对照参考，**严禁直接复制其 `Server`、`EgoOcg`、`WindBot`、`DiyPackageManager` 等历史业务代码**。

【本轮任务：仅落地后端 M0（7 模块干净骨架 + 超集核心契约 + Day 0 架构守护测试），严禁跨阶段抢跑】

1. **后端解决方案与统一构建配置（`.slnx` + `Directory.Build.props`）**
   - 统一配置 `net10.0`、`LangVersion=14.0`、`Nullable=enable`、`ImplicitUsings=enable`、`TreatWarningsAsErrors=true`、`AGPL-3.0-or-later` 元数据与正斜杠 `PackagePath`。
   - 建立 `src/` 下的精简 7 模块骨架（不放未到期的空壳桩类）：
     - `Contracts`：超集 `CardData`（含 `int Level` 负数等级、`ulong Race`、`ushort[] SetCodes`、`uint Ot`）、`DuelOptions`（含 4×64 位 `Xoshiro256**` 种子与 `ulong DuelFlags`）、`PromptTicket`、`SeatRole`、`IDuelEngine` / `IDuelSession`、`ILuaSandbox`、`AppLog`。
     - `Protocol`、`Data`、`Engines.Native`、`Engines.Managed`、`RoomServer`、`Bot`、`Host.Cli`（最小命令行入口，含结构化日志装配与 `doctor` 环境自检命令）。
   - 建立 `tests/Architecture.Tests`（xUnit v3）。

2. **落地 Day 0 自动化架构守护测试（`tests/Architecture.Tests`）**
   自动扫描全仓 `.csproj`、`.cs`（以及若存在 `web/src/` 时的 `.ts`/`.tsx` 行数）并强制断言：
   - **单向依赖与零重型运营库校验**：严格符合 7 模块依赖方向；全仓禁止出现 `EntityFrameworkCore`、`Npgsql`、`StackExchange.Redis` 或任何外部大模型 SDK；`Microsoft.Data.Sqlite` 仅允许出现在 `Data`；`LibraryImport` / `DllImport` / `SafeHandle` / `AllowUnsafeBlocks` 仅允许出现在 `Engines.Native`。
   - **反上帝类文件行数门禁**：`src/` 与 `web/src/`（若存在）下任何手写生产源码文件超过 **500 行** 直接测试失败（超过 380 行输出提示）。
   - **纯净 `stdio` 与跨平台路径门禁**：后端禁止出现 `Console.Write*` / `Console.Error.Write*`；禁止任何 `.csproj` 的 `PackagePath` 含反斜杠 `\`。

完成后执行 `git diff --check`、`dotnet build -c Release --no-incremental`、`dotnet test -c Release --no-build`，并按后端主程规范输出：**① 运行入口、② 验证结果、③ 未验证项**。
```

---

## Prompt 2：发给前端与统筹【小白龙 / Codex（创意设计用 Extra High，前端编码用 Medium）】—— 前端脚手架 / 玩法规格 / `web/` 界面开发

> **优势**：因为 `web/` 与后端 `src/` 物理分离，小白龙随时可以并行推进前端架构、Mock 契约设计与 HeroUI v3 界面实现，完全不用干等后端全写完！

### 2A. 前端初始化与前后端接口契约定义（可与 M0/M1 并行启动）

```markdown
请先阅读根目录 `AGENTS.md` 与 `docs/ARCHITECTURE_PLAN.md`。
你全权负责本项目的 **`web/` 前端工程（React + TypeScript + Vite + Tailwind CSS v4 + HeroUI v3）**，同时主导**玩法创意、组合制卡体验与最终体验总验收**（后端 `src/` 与 `tests/` 由哈吉米独立负责，请勿修改 C# 后端源码）。

请完成前端首轮基建与接口契约定义：
1. 在 `docs/specs/api-contract.md`（≤ 250 行）中定义轻量对局大厅、房间状态流（WebSocket）、卡库检索与组合制卡 DIY 工坊的前后端 REST / WebSocket JSON 契约草案（注意：不设重型多租户运维后台，对手暗牌必须由后端脱敏后再下发）。
2. 初始化干净模块化的 `web/` 前端工程骨架（HeroUI v3 + TypeScript 严格模式），规划清晰的目录与路由壳层（对局大厅、可视化组合制卡工坊、单卡沙盒试玩），**每个 `.ts` / `.tsx` 文件严格控制在 ≤ 350–500 行以内**，彻底杜绝上千行大杂烩单页组件。
3. 验证 `npm --prefix web run build`（含 `tsc` 类型检查）0 错误通过，并说明前端预览入口与待哈吉米后端对接的 API 列表。
```

### 2B. 前端功能迭代与玩法/视觉演出推进模板（M3–M6 通用）

```markdown
请阅读 `AGENTS.md`、`docs/ARCHITECTURE_PLAN.md` 与 `docs/specs/api-contract.md`。
现在推进前端与玩法模块：**【填写任务，例如：可视化组合制卡拼装器与实时脚本预览 / 对局大厅与 1v1·2v2 房间观战面板】**。

执行要求：
1. 仅在 `web/` 与 `docs/specs/` 范围内修改，不触碰 `src/` C# 后端代码；若需新增或调整后端 API 字段，同步更新 `docs/specs/api-contract.md` 并列出待哈吉米实现的接口变更点。
2. 善用 HeroUI v3 组件体系与克制优雅的视觉层级，严守单文件 **≤ 350–500 行**红线，按“纯数据转换逻辑（`.ts`）/ 状态 Hook / 独立小视图组件（`.tsx`）”清晰拆文件。
3. 完成后确保 `git diff --check` 与 `npm --prefix web run build` 0 错误通过，汇报新增页面交互流与验收要点。
```

---

## Prompt 3：发给后端主程【哈吉米 / Gemini Carbon】—— M1~M6 后端垂直切片、双核对拍与 API 联调模板

```markdown
现在推进 `docs/ARCHITECTURE_PLAN.md` 中的后端任务：**【填写里程碑或子切片，如：M1 线协议与战争迷雾 / M2 原生三核与 CDB 查询 / M3 托管微内核召唤与连锁四步时序 / M4 房间服务与大厅后端 API】**。
（涉及前后端对接或组合制卡规格时，一并对齐 `docs/specs/` 下小白龙定义的契约文档。）

后端主程执行要求：
1. 仅在 `src/` 与 `tests/`（及原生构建目录）工作，不修改 `web/` 前端代码；若 `docs/specs/api-contract.md` 中的某项设计与底层 OCG 线协议、战争迷雾安全边界或 C ABI 存在冲突，先说明技术原因并给出 2 个可行接口替代方案供与小白龙商定。
2. 写代码前先列出本次文件清单、职责与预估行数（单文件严守 ≤ 350–500 行，禁止 `partial class` 伪拆上帝类，禁止留 `TODO` 桩代码）。
3. 凡涉及 `Engines.Managed` 规则与组件落地，必须同步补齐与 `Engines.Native` 同卡组、同种子的**差分对拍回归测试**。
4. 完成后执行 `git diff --check`、`dotnet build -c Release --no-incremental`、`dotnet test -c Release --no-build`，确保 `Architecture.Tests` 全绿，并输出：**① 运行入口（含已就绪的后端 API / WS 端点）、② 验证结果、③ 未验证项**。
```

---

## Prompt 4：发给测试【小鲸鱼 / DeepSeek】—— 前后端只读测试与四段式审核

```markdown
请先阅读根目录 `AGENTS.md`、`docs/ARCHITECTURE_PLAN.md`（以及 `docs/specs/api-contract.md`）。你担任本项目的**游戏测试与只读审核员**：
- **严禁修改、创建或回滚仓库中的任何前后端文件**（仅允许读取源码、运行只读构建/测试命令与检查接口行为）。

当前已完成阶段：**【填写阶段名称】**，交接信息如下：
> 【粘贴哈吉米的后端交接单 / 小白龙的前端交付说明】

请围绕 **1v1 / 2v2 战争迷雾暗牌泄漏、原生核与托管核行为一致性、前后端 API 契约匹配度、异常/截断输入边界、玩家实际体验与 500 行架构红线** 进行独立只读核查，严格按以下四段分开输出报告（并在每条问题前标明建议分流给 `[后端-哈吉米]` 还是 `[前端/设计-小白龙]`）：
1. **复现步骤**（精确到命令、接口请求、种子、卡组或页面操作路径）
2. **客观证据**（实际日志、协议帧差异、接口返回载荷或具体源码文件行号）
3. **玩家感受**（界面直观度、交互顺畅度、提示可读性与玩法乐趣层面的体验反馈）
4. **未验证项**（本次受环境、卡库资产或联调进度限制尚未覆盖的边界）
```
