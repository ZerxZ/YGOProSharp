# YGOProSharp.EgoOcg

`YGOProSharp.EgoOcg` 是 C# 14 / .NET 10 决斗内核，使用 NLua（Lua 5.4）运行卡片脚本，无需原生 ocgcore。构建时检测到同级 [EraScript](https://github.com/ZerxZ/EraScript) 仓库后，额外启用 `.erc` 配置加载与 `.ers` 编译。独立构建仍可使用 `.ego.json` 和传统 Lua 脚本。

## 架构分层

1. **目录严格隔离（零污染传统 YGO / EDO Lua 目录）**
   - `ego/`（独立 EraScript 资产目录，由 `EgoContentLayout` 强制保护）：
     - `ego/data/*.erc`：新一代卡片、字段、禁限表、规则集声明（支持 `defaults` / `extends` / `#assert`）
     - `ego/decks/*.erc`：新一代可读卡组声明
     - `ego/cards/*.ers` & `ego/shared/*.ers`：新一代 EgoScript v2 卡片脚本
   - `script/`（传统兼容目录）：仅承载 YGOPro `c*.lua` 与 EDOPro `local s,id=GetID()` 旧卡脚，两者加载路径与注册槽位完全隔离，禁止把 `.ers` 放进 `script/`。

2. **新一代数据格式（告别 `cards.cdb` 魔数位掩码与 `.ydk` 注释语法）**
   - 命名空间字符串卡密 `EgoCardKey`（如 `"ego:flame_burst"`），可选 `legacy_code`；无历史卡密的纯新卡自动映射确定性私有高位代号 `0x70000000..0x7FFFFFFF` 以兼容旧客户端线协议。
   - `.erc`（复用 `EraScript` 的 `RegisterConfigKind("card", "archetype", "deck", "ruleset", "banlist")`）与等构零反射 JSON（`EgoFormatCodec`）无损互转。
   - 边缘适配器 `EgoLegacyFormatAdapter` 负责 `cards.cdb`（`OcgCardData`）与 `.ydk` 的双向无损导入导出。
   - 现代搜索与非对称兼容性分析（`EgoCardSearchIndex`）：突破旧 32 位数字卡密、4 槽 16 位 `setcode` 与 32 位种族上限，支持多语种全文/多字段/自定义种族/数值区间/倒排索引搜索；`AnalyzeCompatibility` 清晰体现 **「Ego 支持 YGO/EDO，但 YGO/EDO 不一定支持 Ego 专属能力」**。

5. **双向迁移工具链（`EgoScriptMigrator`：EraScript ↔ YGOPro / EDOPro / DIY Lua）**
   - **正向迁移**：将 `.ers`（含 EgoScript v2 `@Hook` / `setup(card)` 及传统 API 风格）编译并打包为独立可运行的纯 YGOPro Lua 5.3（`c<id>.lua`）或纯 EDOPro Lua 5.4（`local s,id=GetID()`），自动标注无法无损下沉的 Ego 专属特性。
   - **逆向迁移**：将任意 YGOPro / EDOPro / DIY `.lua` 卡脚自动迁移为现代 `.ers`（并经真实 `EraCompiler` 静态验证，可直接实跑），同时支持 `OcgCardData + .lua` 一键迁移为独立 `ego/` 目录下的 `.erc + .ers`。

3. **新一代 `.ers` 卡脚引擎（EgoScript v2 双风格 + 零 `await` 协程挂起）**
   - 彻底告别 9 参 `(e,tp,eg,ep,ev,re,r,rp,chk)` 与 `chk==0` 双调用，统一单参 `ctx: EffectContext`：
     - **风格 A（声明式 `@Hook`）**：`@Activate` / `@Quick` / `@Ignition` / `@Trigger` / `@Continuous`
     - **风格 B（组合式）**：`export function setup(card: EgoCardDef)` + `card.on_activate` / `card.on_trigger("summon_success", ...)`
   - **原生协程交互挂起（`EgoInteractionGate`）**：在 `.ers`（`ctx.select_card` / `ctx.select_cards` / `ctx.ask_yes_no` / `ctx.choose_option`）及兼容 `.lua`（`Duel.SelectMatchingCard` / `Duel.SelectYesNo` / `Duel.SelectOption`）中途挂起等待玩家响应，既支持异步 `StepAsync()` 也 100% 兼容同步 `YGOProSharp.Server` 的 `IDuelSession.Process()`。

4. **强类型事件流 + Roslyn 四管线增量源生成器（零反射、少硬编码）**
   - 内核发射强类型不可变 `EgoDuelEvent` 领域事件流；边缘 `EgoWireEventProjector` 将其投影至 YGOPro 裸字节流与 EDOPro 分帧流。
   - `YGOProSharp.Generators/EgoOcgBindingGenerator.cs` 四条增量生成管线：
     1. `[GenerateEgoLuaBindings]` + `[EgoLuaMethod]` → 零反射 API 目录与静态 `TryInvoke` 分发器
     2. `[EgoLuaConstantGroup]` + `[EgoLuaExternalEnum]` → 零反射 `EgoLuaConstantCatalog.All` 与位掩码格式化器
     3. `[EgoBuiltInCardScript]` → `EgoBuiltInCardScripts.RegisterAll(...)`
     4. `[EgoWireMessage]` → 零分配 `WriteBody` / `TryReadBody` 线协议编解码器
   - `EgoLuaApiGenerator.WriteLuaApiBundle(...)` 一键输出隔离的 `ego/ego-v2.d.lua` 与旧兼容 `ego-ocg.d.lua` / `ygopro-ocg.d.lua` / `edopro-ocg.d.lua` / `API-COVERAGE.md`。

6. **组合式制卡、专属技能（Skill）与肉鸽（Roguelike）扩展层**
   - **可视化积木蓝图（`EgoComposerDocument` / `EgoCardBlueprint`）**：以多态 `IEgoCardCondition` + `IEgoCardAction` 积木槽组合，一份 JSON 蓝图同源产出纯 C# 执行、`①②③` 标准 OCG 中文文本、隔离 `ego/` 下的 `.ers` + `.erc` 以及兼容 EDOPro / YGOPro `.lua`。
   - **专属技能系统（`EgoSkillDefinition` / `EgoSkillSpeed`）**：支持 `Rule` 规则四速（不入连锁、不可被连锁响应、支持开局自动钩子与主要阶段 `EgoIdleCommand.ActivateSkill`）与 `Chain` 入连锁技能，支持 `ConjureCard` 凭空印卡并向旧客户端自动降级投影 `MSG_HINT (HINT_SKILL)`。
   - **肉鸽圣遗物与单卡实例刻印（`EgoRelicDefinition` / `EgoCardStamp`）**：每张 `EgoCard` 独立克隆 `EgoCardData`，`duel.ApplyStamp(card, stamp)` 仅修改当前实体卡的攻守/星级/词条与附加效果，绝不污染其它同名卡副本；圣遗物不占场格，监听 `EgoEventBus` 按累计次数自动触发。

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
