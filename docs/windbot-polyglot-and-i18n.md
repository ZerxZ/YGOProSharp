# WindBot 多编程语言卡组接口与多语种（i18n）指南

`YGOProSharp.WindBot` 同时支持 **多编程语言 AI 执行器扩展（Polyglot Executor）** 与 **多自然语言本地化（i18n）**，且严格遵守仓库工程边界（`WindBot` 仅引用 `Abstractions / Core / Protocol`，零外部大模型 SDK 依赖、严格遵守战争迷雾）。

---

## 一、多编程语言卡组 AI 架构（Polyglot Deck Executor）

### 1. 通用提供者契约 `IDeckExecutorProvider`

`DecksManager` 除了内置的 C# 源生成卡组与泛用 Lua 执行器外，开放了统一的 `IDeckExecutorProvider` 注册表（位于 `WindBot.Game.AI.Polyglot`）：

- **进程内脚本/插件运行时**（如自研 Jint JS 引擎、Wasmtime `.wasm` 沙箱、Python.NET 等）可实现 `IDeckExecutorProvider` 并注册到 `WindBotRuntimeOptions.ExecutorProviders` 或 `DecksManager.RegisterExecutorProvider(...)`。
- **跨语言混合模式 JSON-RPC 2.0 桥接器**（内置 `JsonRpcDeckExecutorProvider` + `JsonRpcDeckExecutor`）开箱支持 **Python / TypeScript (Node/Bun/Deno) / Go / Rust** 等任意外部语言编写单卡策略与关键钩子。

### 2. 为什么采用「混合接管模式（Hybrid DefaultExecutor）」？

直接用外部语言从零实现 YGOPro 协议客户端需要重写数千行二进制状态机与攻防兜底逻辑。`JsonRpcDeckExecutor` 继承自 C# `DefaultExecutor`：

1. **按需订阅，零冗余跨进程开销**：外部语言在 `windbot/initialize` 握手时仅声明自己关心的 `(cardId, ExecutorType)` 规则与 `hooks`；未订阅的卡片、连锁传递、攻防转换直接在 C# 内存里微秒级完成。
2. **直接复用 100+ 内置 C# 规则**：外部脚本可在规则声明或响应里指定 `"defaultRule": "DefaultMonsterSummon"` / `"DefaultTrap"` 等，由 C# 编译期字典零反射执行。
3. **超时熔断与平滑降级**：当外部服务超时（默认 `1500ms`）或返回 `{"handled": false}` 时，自动回退 `DefaultExecutor`，不会卡死房间对局。
4. **严格战争迷雾与本地化快照**：发往外部语言的 `state.enemy` 中未公开暗牌统一脱敏为 `id: 0` 与本地化里侧怪兽称呼；`card.name`、`phaseText`、`hintText` 自动按当前 Bot 的 `Locale` 本地化。

---

## 二、JSON-RPC 2.0 混合执行器协议规范

支持四种内置传输通道（`IJsonRpcBotTransport`）：

| 传输模式 | 配置标识 | 适用场景 |
| --- | --- | --- |
| 进程内内存委托 | `InMemoryJsonRpcBotTransport` | C# 宿主内嵌其他运行时或单元测试 |
| HTTP POST | `"transport": "http"` (`http://127.0.0.1:8765/windbot`) | Python FastAPI/http.server、Node/Bun Hono、Go `net/http` |
| WebSocket | `"transport": "ws"` (`ws://127.0.0.1:8765/ws`) | 单对局长连接有状态跨语言 Bot |
| 受控子进程 `stdio` | `"transport": "stdio"`（默认关闭，需宿主显式开启 `AllowProcessPolyglot=true`） | 本地开发免端口按行收发 JSON-RPC（NDJSON） |

### 1. 清单文件发现（`Decks/Polyglot/*.deck.json`）

在运行目录的 `Decks/Polyglot/` 下放置 `PyBlueEyes.deck.json` 即可被自动发现：

```json
{
  "name": "PyBlueEyes",
  "deck": "Blue-Eyes",
  "language": "python",
  "level": "Normal",
  "transport": "http",
  "endpoint": "http://127.0.0.1:8765/windbot",
  "timeoutMs": 1200,
  "allowOverride": false
}
```

也可在 CLI 直接通过 `RpcDeckEndpoint=http://127.0.0.1:8765/windbot` + `Deck=rpc:PyBlueEyes` 动态连接，无需清单文件。

### 2. 核心 RPC 方法

#### (1) `windbot/initialize`（开局握手）

请求 `params`：

```json
{
  "protocolVersion": "1.0",
  "deckName": "PyBlueEyes",
  "defaultDeckFile": "Blue-Eyes",
  "botName": "海马AI",
  "locale": "zh-CN"
}
```

响应 `result`：

```json
{
  "deckFile": "Blue-Eyes",
  "hooks": ["OnSelectHand", "OnSelectCard", "OnBattle"],
  "rules": [
    { "type": "Activate", "cardId": 48800175, "ruleId": "melody_search" },
    { "type": "SpSummon", "cardId": 38517737, "ruleId": "alt_white_dragon" },
    { "type": "SpellSet", "cardId": -1, "defaultRule": "DefaultSpellSet" }
  ],
  "thought": "Python 青眼混合策略已挂载"
}
```

#### (2) `windbot/card_rule`（单卡发动/召唤判定）

请求 `params` 包含 `ruleId`、`executorType`、`card`、`activateDescription`、`currentTiming` 与完整 `state`（含 `bot` 与脱敏后的 `enemy`）。

响应 `result`：

```json
{
  "execute": true,
  "thought": "手牌有太古的白石，优先发动龙觉醒旋律检索青眼与亚白龙",
  "chat": "粉碎！玉碎！大喝彩！"
}
```

（若想临时交给 C# 内置规则判断，可返回 `{"defaultRule": "DefaultMonsterSummon"}`。）

#### (3) `windbot/hook`（阶段与选择钩子）

支持订阅 `OnRockPaperScissors`（返回 `{"choice": 2}`）、`OnSelectHand`（返回 `{"goFirst": true}`）、`OnSelectYesNo`（返回 `{"yes": true}`）、`OnSelectOption`（返回 `{"index": 0}`）、`OnSelectPosition`（返回 `{"positionName": "FaceUpAttack"}`）、`OnSelectPlace`（返回 `{"zoneMask": 4}`）、`OnSelectCard` / `OnSelectTribute`（返回 `{"selectedIndices": [0]}`）、`OnBattle`（返回 `{"action": "attack", "attackerIndex": 0, "defenderIndex": 0}` 或 `{"action": "to_m2"}`）、`OnPreActivate`（返回 `{"allow": true}`）、`OnNewTurn`、`OnNewPhase`、`OnChaining`、`OnDispose`。

---

## 三、各编程语言最小可运行示例

### 1. Python（零第三方依赖标准库 HTTP 服务）

```python
from http.server import BaseHTTPRequestHandler, HTTPServer
import json

class WindBotRpcHandler(BaseHTTPRequestHandler):
    def do_POST(self):
        body = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        req_id = body.get("id")
        method = body.get("method")
        params = body.get("params", {})

        if method == "windbot/initialize":
            res = {
                "deckFile": "Blue-Eyes",
                "hooks": ["OnSelectHand", "OnSelectCard"],
                "rules": [
                    {"type": "Activate", "cardId": 48800175, "ruleId": "melody"},
                    {"type": "Summon", "cardId": -1, "defaultRule": "DefaultMonsterSummon"},
                ],
            }
        elif method == "windbot/card_rule":
            hand_cnt = params["state"]["bot"]["handCount"]
            res = {"execute": hand_cnt >= 2, "thought": f"当前手牌 {hand_cnt} 张，评估龙觉醒旋律"}
        elif method == "windbot/hook" and params.get("hook") == "OnSelectHand":
            res = {"goFirst": False}
        elif method == "windbot/hook" and params.get("hook") == "OnSelectCard":
            res = {"selectedIndices": list(range(params["min"]))}
        else:
            res = {"handled": False}

        payload = json.dumps({"jsonrpc": "2.0", "id": req_id, "result": res}).encode("utf-8")
        self.send_response(200)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(payload)))
        self.end_headers()
        self.wfile.write(payload)

if __name__ == "__main__":
    HTTPServer(("127.0.0.1", 8765), WindBotRpcHandler).serve_forever()
```

### 2. TypeScript（Bun / Deno / Node 22+）

```ts
Bun.serve({
  hostname: "127.0.0.1",
  port: 8765,
  async fetch(req) {
    const { id, method, params } = await req.json();
    let result: Record<string, unknown> = { handled: false };

    if (method === "windbot/initialize") {
      result = {
        deckFile: "SkyStriker",
        hooks: ["OnSelectHand"],
        rules: [{ type: "Activate", cardId: 63166095, ruleId: "engage" }]
      };
    } else if (method === "windbot/card_rule" && params.ruleId === "engage") {
      const spellInGrave = (params.state.bot.graveyard as any[]).filter(c => (c.type & 0x2) !== 0).length;
      result = {
        execute: true,
        thought: `墓地魔法 ${spellInGrave} 张，发动闪刀起动-交闪${spellInGrave >= 3 ? "并额外抽1" : ""}`
      };
    } else if (method === "windbot/hook" && params.hook === "OnSelectHand") {
      result = { goFirst: false };
    }

    return Response.json({ jsonrpc: "2.0", id, result });
  }
});
```

---

## 四、多自然语言本地化接口（i18n）

1. **内置五语种台词与提示包**：
   - 原生提供 `Dialogs/zh-CN.json`、`Dialogs/zh-TW.json`、`Dialogs/ja-JP.json`、`Dialogs/en-US.json`、`Dialogs/ko-KR.json` 与 `Dialogs/default.json`。
   - `WindBotLocalization.NormalizeLocale` 自动识别常见区域写法（如 `zh_cn`/`chs` -> `zh-CN`、`cht`/`zh-HK` -> `zh-TW`、`jp`/`ja` -> `ja-JP`、`kr`/`ko` -> `ko-KR`、`en` -> `en-US`）。
2. **同进程多语种独立报卡名**：
   - 将各语种 `cards.cdb` 放入 `Data/locales/<Locale>/cards.cdb`（例如 `Data/locales/ja-JP/cards.cdb`、`Data/locales/ko-KR/cards.cdb`），或通过 `WindBotRuntimeOptions.LocalizedCardRepositories` / `CardDatabase.RegisterLocaleRepository(locale, repo)` 注入。
   - 同一房间内的日文 Bot、简体中文 Bot、韩文 Bot 与英文 Bot 在召唤、发动、攻击时会自动按各自的 `Locale` 播报对应语种的卡名与里侧怪兽称呼，互不串语种。
3. **Lua 脚本 `I18n` 全局对象**：
   - 在 Lua 卡组（`LuaDeckExecutor`）与 Lua 对话（`LuaDialogScript`）中均可直接调用 `I18n:CardName(89631139)`、`I18n:Phase(Duel.Phase)`、`I18n:Location(loc)`、`I18n:Hint(hintCode)` 与 `I18n:FacedownName()`。
