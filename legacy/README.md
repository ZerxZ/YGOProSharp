# YGOProSharp

YGOProSharp 是一个实验性的 C# / .NET 工程整理项目，目标是把 YGOPro / OCGCore 生态里的决斗引擎、核心领域、客户端协议、服务端状态机和 Bot 客户端拆分为清晰、可编译、可测试的工程边界。

本仓库主要用于 **AI code vibing / AI 编程体验**，不保证稳定联机或完整游玩，不建议直接作为正式生产服使用。

## 来源与参考

- [Fluorohydride/ygopro-core](https://github.com/Fluorohydride/ygopro-core) / [edo9300/ygopro-core](https://github.com/edo9300/ygopro-core) / [knight00/ocgcore-KCG](https://github.com/knight00/ocgcore-KCG)：`ocgcore`、`ocgcore_edo` 与 `ocgcore_kcg` 原生决斗核心。
- [IceYGO/ygosharp](https://github.com/IceYGO/ygosharp)：C# 服务端结构、协议与实现思路参考。
- [IceYGO/windbot](https://github.com/IceYGO/windbot) / [sherry_chaos/MDPro3](https://code.moenext.com/sherry_chaos/MDPro3)：WindBot 客户端逻辑参考。

完整外部参考索引与许可证边界见 [docs/reference-projects.md](docs/reference-projects.md)。

## 项目结构

```text
YGOProSharp/
├── YGOProSharp.Abstractions/  # 跨项目契约、OCG DTO、脚本接口、AppLog
├── YGOProSharp.Generators/    # 编译期增量源生成器（Web 路由、EgoOcg Lua 绑定与线协议）
├── YGOProSharp.Native/        # YGOPro ocgcore 原生二进制与 LuaLS 声明
├── YGOProSharp.Native.Edo/    # EDOPro ocgcore_edo 原生二进制与构建
├── YGOProSharp.Native.Kcg/    # KCG ocgcore_kcg 原生二进制与构建（knight00/ocgcore-KCG）
├── YGOProSharp.NativeApi/     # YGOPro ocgapi.h 托管封装
├── YGOProSharp.NativeApi.Edo/ # EDOPro ocgapi 托管封装
├── YGOProSharp.NativeApi.Kcg/ # KCG ocgapi 托管封装（支持负数等级、ot、Hades 属性与随机卡池）
├── YGOProSharp.EgoOcg/        # 纯 C# OCG 决斗内核（基于 NLua Lua 5.4 协程沙箱 + 隔离 ego/ 扩展）
├── YGOProSharp.Core/          # 卡片、卡组、禁限表、DIY 包管理、热重载资源 provider
├── YGOProSharp.Protocol/      # CTOS/STOC、packet framing、TCP/WebSocket/内存传输
├── YGOProSharp.Server/        # 1v1 / Match / 2v2 房间状态机、随机卡组、ED 猝死、Replay、沙盒
├── YGOProSharp.Persistence/   # 运营数据库（SQLite WAL / PostgreSQL）与多级缓存（HybridCache + Redis）
├── YGOProSharp.AgentBridge/   # 受限视角协议决斗代理（1v1 / 2v2 战争迷雾与会话隔离）
├── YGOProSharp.Mcp/           # 标准 MCP Server（Streamable HTTP + stdio）
├── YGOProSharp.Web/           # 单端口融合 Web 门户 (:7912，`/` 玩家大厅，`/admin` 管理端，`/mcp` AI 端点)
├── YGOProSharp.Cli/           # 唯一命令行入口与组合根（server / windbot / mcp / reset-admin）
├── YGOProSharp.WindBot/       # 独立协议 Bot 客户端库（内置 C#，脚本支持 Lua 和 EraScript）
├── YGOProSharp.SinglePlayer/ # 本地 1v1 对局，手动 Tick、玩家视角与 WindBot 对手
├── YGOProSharp.Tests/         # 架构边界、安全审计、协议与决斗回归测试
└── web/                       # React + TypeScript + HeroUI v3 前端源码
```

## 快速开始

本地使用 .NET 10 和 Node.js 22。准备实卡对局时，把 `cards.cdb` 和 `script/` 放到服务端配置的 `RootPath` 下。目录脚本会在启动或资源重载时读入，修改文件后需要重载。卡库、脚本、禁限表或预设卡组任一加载失败，宿主会继续使用上一版资源。

```bash
# 先生成大厅和管理面板的静态文件
npm --prefix web ci
npm --prefix web run build

# 编译全仓
dotnet build YGOProSharp.slnx -c Release

# 运行测试
dotnet run --project YGOProSharp.Tests/YGOProSharp.Tests.csproj -c Release

# 从仓库根目录启动服务端，明确使用当前目录中的卡库和脚本
dotnet run --project YGOProSharp.Cli/YGOProSharp.Cli.csproj -c Release -- server RootPath="$PWD" OcgEngine=ygo MultiRoom=true EnableWeb=true Port=7911 WebPort=7912

# 启动 WindBot 客户端
dotnet run --project YGOProSharp.Cli/YGOProSharp.Cli.csproj -c Release -- windbot DbPath="$PWD/cards.cdb" Host=127.0.0.1 Port=7911 Deck=AI_Yubel
```

启动后打开 [大厅](http://127.0.0.1:7912/) 或 [管理后台](http://127.0.0.1:7912/admin)，MCP 入口为 `/mcp`。前端构建会生成 `YGOProSharp.Web/wwwroot/index.html`，随后 .NET 构建将静态文件复制到输出目录。也可用 `WebStaticRoot` 指定包含 `index.html` 的绝对目录。缺少前端时 API 仍可用，启动警告会提示入口路径。

服务端默认使用 `OcgEngine=ygo`（Classic 原生内核），也支持 `OcgEngine=ego`（托管内核）。两者均使用 YGOPro Classic 协议。EDO 和 KCG 目前提供独立 API 包，填写 `edo`、`kcg` 或其他未知引擎名会以退出码 2 停止启动。

WindBot 通过网络加入房间时，`HostInfo` 默认最多 19 个 UTF-16 单元，包含房间规则前缀。连接支持扩展房名的服务端（含本项目）时可加 `ExtendedJoinGame=true`，上限为 29 个单元。内置机器人会自动使用扩展格式，短房名仍发旧版包。

Docker Compose 部署（复制 `.env.example` 为 `.env`）：

```bash
docker compose up -d                   # 单机 SQLite WAL + 内存缓存
docker compose --profile prod up -d    # PostgreSQL 17 + Redis 7
```

## 原生库与回归验证

每套 NuGet 产物包含同版本的 `YGOProSharp.Abstractions`、托管 API 和原生运行库。把三个包放在同一个包源，应用直接引用后两个包，契约包随 API 自动还原。以 EDO 为例，Classic 去掉两个包名的 `.Edo`，KCG 将两个后缀都改为 `.Kcg`。

```xml
<ItemGroup>
  <PackageReference Include="YGOProSharp.NativeApi.Edo" Version="0.1.0" />
  <PackageReference Include="YGOProSharp.Native.Edo" Version="0.1.0" />
</ItemGroup>
```

- 执行 `node .github/scripts/check-native-packages.mjs` 可分别打包三套产物，用独立的空缓存还原、发布并创建一次对局。
- EDO 和 KCG 旧版运行库无法直接查询单张超量素材时，托管层可从宿主恢复卡密与素材序号。其他字段会抛出 `NotSupportedException`，需要用本仓库修正后的 xmake 配置重编运行库。
- 本地缺少参考源码、EraScript 编译器或实卡资产时，相关测试会说明跳过原因。可用 `YGO_TEST_ASSETS` 指向含 `cards.cdb`、`script/`、`Decks/AI_BlueEyes.ydk` 和 `Decks/AI_Burn.ydk` 的目录。[CI 原生对照任务](.github/workflows/verify.yml) 使用固定源码版本，对所选用例禁止跳过。

## 文档索引

- [架构与边界说明](docs/architecture.md)
- [参考项目索引](docs/reference-projects.md)
- [开发代理规范](AGENTS.md)
- [EgoOcg 纯 C# 决斗内核说明](YGOProSharp.EgoOcg/README.md)
- [单机 C# 接入与本地战术评分](YGOProSharp.WindBot/README.md#单机对局)
- [WindBot 客户端、Lua 与 EraScript 卡组脚本](YGOProSharp.WindBot/README.md)
- [NativeApi 封装说明](YGOProSharp.NativeApi/README.md)
- [Native 构建与 Lua API 说明](YGOProSharp.Native/README.md)

## License

本仓库采用与 EDOPro (`edo9300/ygopro-core`) 一致的 **GNU Affero General Public License v3.0 or later (`AGPL-3.0-or-later`)** 发布。许可证全文见 [COPYING](COPYING)，版权与第三方来源声明见 [LICENSE](LICENSE)。
