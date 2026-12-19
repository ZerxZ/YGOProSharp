# YGOProSharp.Cli

`YGOProSharp.Cli` 是唯一命令行 host，也是应用组合根。

## 职责

- 解析子命令和 `Key=Value` 参数。
- 读取 `Config=...` 配置文件，并与命令行参数合并。
- 配置全局日志 `AppLog`。
- 创建 `NativeOcgRuntime`。
- 将命令行配置转换成 typed options。
- 调用 `YGOProSharp.Server` 或 `YGOProSharp.WindBot` 的库式 API。
- 保证 `YGOProSharp.Native` runtime assets 随输出复制。

## 子命令

启动服务端：

```bash
dotnet run --project YGOProSharp.Cli/YGOProSharp.Cli.csproj -c Release -- server RootPath=. DatabaseFile=cards.cdb ScriptDirectory=script Port=7911
```

启动服务端并默认内置添加一个进程内 WindBot（无需额外开端口或进程）：

```bash
dotnet run --project YGOProSharp.Cli/YGOProSharp.Cli.csproj -c Release -- server RootPath=. DatabaseFile=cards.cdb ScriptDirectory=script Port=7911 AddBot=true BotName=BlueEyesLua BotDeck=ExampleBlueEyes
```

启动 2v2 双打（Tag Duel）服务端（默认 4 席位、16000 LP，进入房间后可输入 `/ai fill ExampleBlueEyes` 一键召唤 3 名 AI 补满席位开局）：

```bash
dotnet run --project YGOProSharp.Cli/YGOProSharp.Cli.csproj -c Release -- server RootPath=. DatabaseFile=cards.cdb ScriptDirectory=script Port=7911 Mode=2v2
```

启动多房间服务端与单端口融合 Web 门户（默认在 `:7912` 同时挂载前台大厅 `/`、后台管理 `/admin` 与外部 AI `/mcp`；若显式传入 `PortalPort=7913` 也可拆分为双端口隔离模式）：

```bash
dotnet run --project YGOProSharp.Cli/YGOProSharp.Cli.csproj -c Release -- server RootPath=. Port=7911 MultiRoom=true EnableWeb=true WebPort=7912 AdminUser=admin AdminPassword=ChangeMe123!
```

启动本地 `stdio` MCP 转发器（将标准输入输出桥接至运行中的 `:7912/mcp` 端点，全程零 `stdout` 日志污染）：

```bash
dotnet run --project YGOProSharp.Cli/YGOProSharp.Cli.csproj -c Release -- mcp Endpoint=http://127.0.0.1:7912/mcp Token=ygp_mcp_xxx
```

启动 WindBot 客户端：

```bash
dotnet run --project YGOProSharp.Cli/YGOProSharp.Cli.csproj -c Release -- windbot DbPath=cards.cdb Host=127.0.0.1 Port=7911 Deck=AI_Yubel
```

启动 WindBot HTTP server mode：

```bash
dotnet run --project YGOProSharp.Cli/YGOProSharp.Cli.csproj -c Release -- windbot ServerMode=true DbPath=cards.cdb ServerPort=2399 BotListPath=bots.json
```

无子命令时 CLI 会输出简短错误并返回非零退出码，不再隐式启动服务端。

## WindBot 外部顾问

默认关闭。在 `server` 模式同时配置 `EnableBotAdvisor=true`、`BotAdvisorTokenId`（令牌记录 GUID）、`BotAdvisorRoom` 和 `BotAdvisorSeat`（0 或 1），并启用 Web 或 Portal。授权只绑定一局。开启后 MCP 客户端需使用请求头传递凭证。[配置示例、权限和外部 Skill](../YGOProSharp.Mcp/README.md#windbot-单局顾问)。

## 常用参数

- `LogLevel=Trace|Debug|Information|Warning|Error|Critical`
- `Config=server.conf`
- 服务端：`RootPath`、`ScriptDirectory`、`DatabaseFile`、`BanlistFile`、`Port`、`ClientVersion`、`StandardStreamProtocol`、`MultiRoom`、`RandomDeck`、`SuddenDeath`、`AddBot`（或指定 `BotDeck`/`BotDeckFile` 自动启用）、`BotName`、`BotDeck`、`BotDeckFile`、`BotDialog`、`BotChat`、`BotDebug`
- 控制面、用户面板与持久化：`EnableWeb`（一键同时开启管理面板与用户面板）、`EnableAdmin`、`AdminHost`（默认 `127.0.0.1`）、`AdminPort`（默认 `7912`，兼容别名 `WebPort`）、`EnablePortal`、`PortalHost`（默认 `127.0.0.1`）、`PortalPort`（默认 `7913`）、`PublicGameHost`、`EnablePersistence`、`DbProvider`（`Sqlite` 或 `Postgres`）、`DbConnectionString`、`RedisUrl`、`ReplayDirectory`、`AdminUser`（可选自定义管理员用户名，不填默认 `admin`，兼容 `BootstrapAdminUser`）、`AdminPassword`（可选自定义管理员密码，最少 6 位字符，不填首次建库自动生成随机密码，兼容 `BootstrapAdminPassword`）
- WindBot：`DbPath`、`DbPaths`、`Databases`、`Host`、`Port`、`Deck`、`DeckFile`、`Dialog`、`ServerMode`、`BotListPath`

## 边界

CLI 不承载房间状态、协议解析、卡组校验、native API 封装或 Bot AI 行为。这些能力分别属于 `Server`、`Protocol`、`Core`、`NativeApi` 和 `WindBot`。
