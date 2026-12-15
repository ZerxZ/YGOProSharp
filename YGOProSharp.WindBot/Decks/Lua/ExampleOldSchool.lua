-- =============================================================================
-- ExampleOldSchool.lua
-- YGOProSharp.WindBot 泛用 Lua 卡组执行器示例（xmake 风格声明式 DSL + Lua 5.4）
--
-- 运行示例（通过 CLI 自动使用 NLua 5.4 运行时）：
--   dotnet run --project YGOProSharp.Cli/YGOProSharp.Cli.csproj -c Release -- \
--       windbot DbPath=cards.cdb Host=127.0.0.1 Port=7911 Deck=ExampleOldSchool
-- =============================================================================

local CardId = {
    SwordsOfRevealingLight = 72302403,
}

deck("ExampleOldSchool")
    -- 关联默认 .ydk 卡组名（可被命令行 DeckFile=... 覆盖）
    set_deckfile("AI_OldSchool")
    set_level("Easy")
    set_description("xmake 风格 Lua 卡组执行器完整示例（基于经典 OldSchool 卡组）")
    set_author("YGOProSharp")

    -- 规则组与具名回调按书写顺序注册，优先级与 C# OldSchool 一致。
    add_rule_group("OldSchoolOpening")
    on_activate(CardId.SwordsOfRevealingLight, "should_activate_swords")
    add_rule_group("OldSchoolSummonPlan")
    add_rule_group("OldSchoolMonsters")
    add_rule_group("BattleTraps")

    -- 只有脚本接管的钩子才需要声明。
    on_init(function(ctx)
        ctx:LogInfo("ExampleOldSchool Lua deck initialized.")
    end)

    on_new_turn(function(ctx)
        ctx:LogDebug("ExampleOldSchool new turn: " .. tostring(ctx.Duel.Turn))
    end)

    on_select_yesno(function(ctx, desc)
        -- 返回 nil 表示不接管，自动回退 DefaultExecutor 默认实现
        return nil
    end)

    on_select_card(function(ctx, cards, min, max, hint, cancelable)
        -- 示例：仅在必选单卡且候选非空时示范返回 Lua 数组（其余场景返回 nil 交由默认逻辑）
        return nil
    end)

    on_dispose(function(ctx)
        ctx:LogDebug("ExampleOldSchool Lua deck disposed.")
    end)
deck_end()

-- =============================================================================
-- 具名规则实现（在 deck_end() 后定义，DSL 会按书写顺序延迟绑定）
-- =============================================================================

function should_activate_swords(ctx)
    local enemyMonsters = ctx.EnemyField:GetMonsters()
    for i = 0, enemyMonsters.Count - 1 do
        local monster = enemyMonsters[i]
        if monster:IsFacedown() then
            return true
        end
    end
    return ctx.Util:IsOneEnemyBetter(true)
end
