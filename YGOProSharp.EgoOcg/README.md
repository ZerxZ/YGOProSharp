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

## 查询与脚本

- [经典查询](Protocol/EgoQuerySerializer.cs) 支持单卡、整区、场面与增量缓存。[现代查询](Protocol/EgoModernQuerySerializer.cs) 使用 `EgoQueryInfo` 和 TLV，支持超量素材索引。
- 完整消息和默认查询只供内核宿主或完整回放使用。在线分发须按实际控制权选择 `EgoQueryViewer.Owner` 或 `OpponentOrSpectator`，不得把完整查询和原始帧直接广播给对手、观众或非执子队友。
- 经典脚本放在 `script/`。扩展内容使用独立的 `ego/data/`、`ego/decks/`、`ego/skills/`、`ego/cards/` 和 `ego/shared/`。构建时若存在同级 EraScript 仓库，可加载 `.erc` 和 `.ers`。关闭本地 EraScript 后仍可用 NLua 与 JSON。
- KCG 全卡库筛选由宿主提供 `CardCodes` 和 `CardReader`。随机组按同名卡至多三张取样，候选不足时返回可用的卡。读卡后可用 `CardReaderDone` 回收宿主数据。
- `EgoLuaApiGenerator.WriteLuaApiBundle` 生成统一声明和 YGO、EDO、KCG 各自的 LuaLS 声明。可视化制卡、技能和 `ConjureCard` 仍可用。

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
