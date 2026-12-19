# 双核平台 Web 契约草案 v1

M0 确定前后端对接格式。下述端点按 M1–M6 分批实现，不代表 Host 已提供服务。仅讨论本地单进程大厅、对局和工坊。
前端位于 `web/src/api/`，由 `contracts.ts` 声明当前使用的 DTO 与运行时校验，`client.ts` 负责传输。
M0 仅消费状态、列表、建房、加入、房间事件摘要、卡库、词典、蓝图预览与对拍。反向解析、决斗应答与发布是后续契约。

## 约定

- 同源 HTTP 和 WebSocket，默认 Host 端口 7912，Vite 代理 `/api` 和 `/ws`。HTTPS 页面使用 WSS。
- HTTP 请求及成功响应均为 UTF-8 JSON，使用 camelCase。默认 200，资源创建 201，成功删除 204，文件上传单独注明。
- ID 是非空不透明字符串。数值型卡号、Ot 按 uint32，Level 按 int32（可负），SetCodes 为 uint16 数组。
  Race、DuelFlags、种子字均用十进制 uint64 字符串以避免 JavaScript 精度损失。事件序号是安全非负整数。
- Host 校验 Origin 与当前本机会话。写入工坊需本机编辑权限，普通观众不能发布。无租户、运维或角色管理接口。
- 错误使用 `{"code":"room_full","message":"房间已满","field":"roomId","requestId":"r7"}`，后两个字段可省。
  400 格式错误，401 会话失效，403 越权，404 不存在，409 状态或快照冲突，413 超限，422 语义不支持，503 引擎不可用。
  返回可展示的原因，不含脚本栈、路径、票据或私密信息。写请求超时后查询当前状态，不自动重放。
- 首次状态探测失败或 DTO 无效时展示明确标记的本地演示，数据只在内存中存在。刷新页面或点击状态中的重新连接可接入服务。
  已在线时单个接口错误必须可见，禁止把演示写入当作真实成功。切换数据源时销毁旧草稿、订阅与列表。

## M2 · 系统与资产

### GET /api/system/status

```json
{
  "version": "0.1.0",
  "snapshotId": "assets-27",
  "engines": [
    {"id":"ygo","available":true},
    {"id":"edo","available":true},
    {"id":"kcg","available":false,"reason":"当前平台未安装运行库"},
    {"id":"ego","available":true}
  ]
}
```

四个标识各出现一次。ygo、edo、kcg 对应三种原生核，ego 对应纯 C# 托管核。未就绪的引擎保留条目且不可选。
状态是能力发现入口，其他端点仍须校验引擎与快照。未实现完整接口前可先按此格式提供夹具。

### GET /api/cards?q=星轨&limit=30&cursor=…

Data 只读检索固定快照。q 可空，支持卡号精确匹配及名称、类型、效果文本检索，优先精确命中，按相关性、卡号稳定排序。
limit 默认 30、上限 100。使用索引与游标翻页，游标绑定规范化查询及快照。过期返回 409 `snapshot_changed`，从首页重查。
禁止返回整库、SQL 或文件路径。客户端防抖并丢弃过时响应。

```json
{"snapshotId":"assets-27","items":[
  {"code":91001001,"name":"星轨巡礼者","type":"光 · 魔法师族","level":4,"atk":1800,"def":1200,"text":"召唤成功时可以发动。"}
],"nextCursor":null}
```

type 为显示文本，level、atk、def 不适用时均为 null。末页 nextCursor 为 null。检索仅限公开卡库，不提供对局中卡背到卡号的映射。

## M1 / M4 · 大厅与房间

- `GET /api/rooms` 返回 `{"items":[Room]}`。M0 轻量公开列表按创建时间倒序，按名称、房号、模式、引擎本地筛选及分页。
- `POST /api/rooms` 接收 `{"name":"星海练习场","mode":"single","engine":"ygo","allowSpectators":true}`。
  名称去两端空白后 1–32 个 UTF-16 单元。single 为 1v1，match 为两席多局换边，tag 为 2v2 轮换。
  创建者获得玩家席。返回 201 Admission。
- `POST /api/rooms/{roomId}/join` 接收 `{"role":"player"}` 或 `{"role":"spectator"}`，返回 Admission。
  观战不占玩家席，禁止观战返回 403，满员或已经开局不能新占玩家席，返回 409。重连须重新验证房间及原有席位归属。
- Admission 示例如下。room 是列表同构的 Room。players 为当前玩家数，capacity 为 2 或 4，state 为 waiting、playing、siding。
  streamToken 短期、单次有效，绑定会话、房间及投影视角，不写 URL、持久存储或日志。

```json
{
  "room":{"id":"1024","name":"星海练习场","mode":"single","engine":"ygo","allowSpectators":true,
          "players":1,"capacity":2,"state":"waiting"},
  "role":"player","streamToken":"example-only"
}
```

### WS /ws/rooms/{roomId}

连接后客户端第一帧发送 `{"type":"bind","streamToken":"example-only"}`。认证成功前无业务下行。
首次绑定、重连、换局或轮换执子权均重新下发当前视角全量状态，不重放其他视角缓存。
关闭订阅释放观众连接，等待室玩家离开后释放席位。进行中断线按 Host 的重连时限处理，过期或无效绑定以 1008 关闭。

**所有下行载荷在服务器序列化之前必须经过 Protocol 的 SeatViewProjector 脱敏。**
这一约束覆盖所有玩家、观众、非执子队友、临时选项、重连快照、摘要、错误、回放片段和调试输出。
对手及 2v2 非执子队友未公开手牌、里侧额外、暗牌标识、洗牌顺序、随机种子一律不得下发。
隐藏区域只下发计数或无标识卡背，禁止稳定 ID、原始序号、可关联顺序和二进制透传。
检索询问仅向有权选择的当前执子者下发临时选项 ID，服务端维护映射，到期废弃。浏览器不参与遮罩和底层二进制解码。

每条文本消息为 `{type,seq,duelId?,data}`，seq 在本连接中从 1 递增，data.summary 为脱敏的简短显示文本。
RoomLobby 只承载拓扑、准备、换边和比分。每个 DuelInstance 有独立 duelId 与唯一 PromptGate，换局废弃旧票据。
M0 仅显示最近一条摘要，M4 收到序号缺口应停止交互并重绑，旧连接及旧局事件不得覆盖新状态。

| type | 方向 | 有效载荷 |
| --- | --- | --- |
| room | 下行 | data 增加 room、seats（公开席位与准备状态）、score 两侧比分 |
| board | 下行 | 必有 duelId。data 含 turn、phase、activeSeat、sides，发送已投影的完整显示状态 |
| prompt | 下行 | 仅当前应答者收到。data 增加 ticket、kind、expiresAt、min、max、options |
| answer | 上行 | 直接携带 duelId、ticket、最后所见 seq、所选 optionIds，无自报席位 |
| end | 下行 | 本局结束，data 增加 winnerSide（平局为 null）、reason、score，清空所有询问 |
| error | 下行 | data 增加 code，错误摘要遵循同一遮罩规则 |

以下按接收盘面、收到询问、发送回答排列，每行是一条独立消息。

```jsonl
{"type":"board","seq":5,"duelId":"d1","data":{"summary":"主要阶段 1","turn":1,"phase":"main1","activeSeat":0,"sides":[{"lp":8000,"handCount":5,"deckCount":35,"extraCount":15,"field":[]},{"lp":8000,"handCount":5,"deckCount":35,"extraCount":15,"field":[]}]}}
{"type":"prompt","seq":6,"duelId":"d1","data":{"summary":"是否发动效果？","ticket":"p3","kind":"yesNo","expiresAt":"2026-12-19T13:00:30Z","min":1,"max":1,"options":[{"id":"u","label":"是"},{"id":"v","label":"否"}]}}
{"type":"answer","seq":6,"duelId":"d1","ticket":"p3","optionIds":["u"]}
```

field 按公开区域与槽位表示，例 `{"zone":"monster","slot":0,"faceUp":false}`，合法可见时才附 code。
选项按 Protocol 强类型 Prompt 投影，expiresAt 为 UTC 时间。PromptGate 核对执子权、局号、票据、期限、选择数量及合法性。
重复或过期回答拒绝为 `stale_prompt`，不得推进引擎。观众和未执子席绝不收到可用票据，也不能代答。

## M3 / M5 · 词典、编译与双核试玩

### GET /api/diy/components

返回 `{version,items}`。每项由稳定唯一 id、slot、显示 name、description、scope 和可选 amount 参数约束组成。
slot 取 Condition、Cost、Target、Component、Hook。scope 取 standard 或 ego。首版 amount 为整数，step 为正，initial 合法。
详细约束和示例见 [组合制卡规格](./compositional-diy-spec.md)。

```json
{"version":"d1","items":[{"id":"pay","slot":"Cost","name":"支付基本分","scope":"standard",
"description":"支付 {amount} LP。","amount":{"min":100,"max":2000,"step":100,"initial":500}}]}
```

示例只截取一项。完整词典必须提供四个必选阶段的默认项，按展示优先级排序，并保证默认组合兼容。

### POST /api/diy/preview

请求是按 source 区分的联合类型。蓝图正向编译请求如下，所有能力标记以服务端词典为准。

```json
{"source":"blueprint","blueprint":{"dictionaryVersion":"d1","cardCode":91001001,"blocks":[
  {"id":"summon","args":{}},{"id":"pay","args":{"amount":500}},{"id":"ally","args":{}},
  {"id":"boost","args":{"amount":800}}
]}}
```

反向请求使用 `{"source":"ers","cardCode":91001001,"text":"…","dictionaryVersion":"d1"}` 或 source 为 lua。
返回 `{blueprint,ers,lua,description,diagnostics}`，蓝图为规范化结构，ers 与 lua 为脚本文本，description 是效果文案。
diagnostics 为 `[{"severity":"error","block":2,"message":"动作需要对象"}]`，severity 可为 warning 或 error。
block 从零开始，全局问题取 null。逆向仅静态解析受支持子集，不能无损还原时保留原稿并返回 blueprint 为 null 和诊断。
禁止执行输入脚本推断蓝图。ego 扩展或错误时 lua 为 null，不得静默弱化效果。词典版本冲突返回 409。

### POST /api/sandbox/run

```json
{"snapshotId":"assets-27","cardCode":91001001,"native":"edo","seed":["1","2","3","4"]}
```

可附同卡号 blueprint，仅在隔离工作副本覆盖本次效果。native 为 ygo、edo 或 kcg，对照核固定 ego。
两侧共用同一快照、固定测试卡组与场景、四字非全零 Xoshiro256** 种子和输入序列。不允许引用进行中房间。
服务端对齐事件并比较，界面只接收脱敏摘要与比较结果，绝不暴露原始暗牌帧。任意一侧缺帧用 null 并标记 equal 为 false。
返回格式如下。ego 专属能力请求跨核对拍返回 422 `ego_only`。脚本熔断返回 422，包含阶段与安全诊断。

```json
{"frames":[{"seq":1,"native":{"event":"MSG_START","summary":"开局"},"ego":{"event":"MSG_START","summary":"开局"},"equal":true}]}
```

## M6 · Working Copy 发布

1. `POST /api/diy/copies` 接收 `{"baseSnapshotId":"assets-27"}`，201 返回 `{copyId,revision,baseSnapshotId}`。
2. `PUT /api/diy/copies/{id}/cards/{code}` 提交 `{revision,blueprint}`，或 `PUT /api/diy/copies/{id}/archive`
   使用 multipart 的 revision 与 file。校验路径、符号链接、重复条目、ZIP Slip、解压限额及字节码，禁止写入主库。
   成功返回新 revision，旧预检立即失效。revision 是不透明字符串，冲突返回 409。
3. `POST /api/diy/copies/{id}/preflight` 提交 `{revision}`，返回 `{ready,diagnostics,preflightId}`。
   校验 CDB、卡号、组件、沙箱脚本和目标引擎，失败时 ready 为 false 且 preflightId 为 null。
4. `POST /api/diy/copies/{id}/publish` 提交 `{revision,baseSnapshotId,preflightId}`。
   服务端在同一发布临界区复核版本与预检，原子替换成功才返回 `{snapshotId,previousSnapshotId}`。
   冲突返回 409，失败完整保留旧快照和工作副本。进行中小局继续绑定旧快照，新局和新检索读取新快照。
5. `DELETE /api/diy/copies/{id}` 丢弃未发布的副本。预览、试玩、发布彼此独立，均不得隐式触发下一步。
