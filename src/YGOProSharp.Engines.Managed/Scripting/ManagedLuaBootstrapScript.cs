namespace YGOProSharp.Engines.Managed.Scripting;

/// <summary>
/// 托管微内核纯 Lua 5.4 运行时引导脚本（仅加载一次，并在剥离 debug/coroutine 前捕获闭包上值）。
/// 所有 __ego_b_* 宿主桥接函数均捕获为闭包局部变量并立即从 _G 清除；
/// pcall / xpcall 均经过熔断标志包装，彻底杜绝通过捕获错误绕过指令步数与超时熔断。
/// </summary>
internal static class ManagedLuaBootstrapScript
{
    public const string BudgetExceededSentinel = "Ego Lua sandbox budget exceeded (instruction or timeout limit)";

    public static string Source => ManagedLuaConstantsScript.Source + "\n" + RuntimeSource;

    private const string RuntimeSource = """
        do
            local _G = _G
            local _rawget = rawget
            local _rawset = rawset
            local _sethook = debug and debug.sethook or nil
            local _is_timed_out = __ego_is_timed_out
            local _load = load
            local _coroutine_create = coroutine.create
            local _coroutine_resume = coroutine.resume
            local _coroutine_yield = coroutine.yield
            local _coroutine_status = coroutine.status
            local _error = error
            local _type = type
            local _tonumber = tonumber
            local _tostring = tostring
            local _setmetatable = setmetatable
            local _raw_pcall = pcall
            local _raw_xpcall = xpcall
            local _table_insert = table.insert
            local _table_remove = table.remove
            local _table_concat = table.concat
            local _table_pack = table.pack
            local _table_unpack = table.unpack

            local function _claim_bridge(name)
                local fn = _rawget(_G, name)
                _rawset(_G, name, nil)
                return fn
            end

            local _b_card_int = _claim_bridge("__ego_b_card_int")
            local _b_card_check = _claim_bridge("__ego_b_card_check")
            local _b_card_register_effect = _claim_bridge("__ego_b_card_register_effect")
            local _b_eff_create = _claim_bridge("__ego_b_eff_create")
            local _b_eff_set_num = _claim_bridge("__ego_b_eff_set_num")
            local _b_eff_set_count_limit = _claim_bridge("__ego_b_eff_set_count_limit")
            local _b_eff_set_reset = _claim_bridge("__ego_b_eff_set_reset")
            local _b_eff_set_cb = _claim_bridge("__ego_b_eff_set_cb")
            local _b_eff_set_hook = _claim_bridge("__ego_b_eff_set_hook")
            local _b_eff_get_card = _claim_bridge("__ego_b_eff_get_card")
            local _b_eff_get_num = _claim_bridge("__ego_b_eff_get_num")
            local _b_duel_check_lp = _claim_bridge("__ego_b_duel_check_lp")
            local _b_duel_pay_lp = _claim_bridge("__ego_b_duel_pay_lp")
            local _b_duel_damage = _claim_bridge("__ego_b_duel_damage")
            local _b_duel_recover = _claim_bridge("__ego_b_duel_recover")
            local _b_duel_draw = _claim_bridge("__ego_b_duel_draw")
            local _b_duel_shuffle_deck = _claim_bridge("__ego_b_duel_shuffle_deck")
            local _b_duel_destroy = _claim_bridge("__ego_b_duel_destroy")
            local _b_duel_send_to_grave = _claim_bridge("__ego_b_duel_send_to_grave")
            local _b_duel_special_summon = _claim_bridge("__ego_b_duel_special_summon")
            local _b_duel_location_count = _claim_bridge("__ego_b_duel_location_count")
            local _b_duel_int = _claim_bridge("__ego_b_duel_int")
            local _b_duel_negate_chain = _claim_bridge("__ego_b_duel_negate_chain")
            local _b_duel_overlay = _claim_bridge("__ego_b_duel_overlay")
            local _b_duel_field_group = _claim_bridge("__ego_b_duel_field_group")
            local _b_begin_select_cards = _claim_bridge("__ego_b_begin_select_cards")
            local _b_take_selected_cards = _claim_bridge("__ego_b_take_selected_cards")
            local _b_begin_select_yesno = _claim_bridge("__ego_b_begin_select_yesno")
            local _b_begin_select_option = _claim_bridge("__ego_b_begin_select_option")
            local _b_duel_first_target = _claim_bridge("__ego_b_duel_first_target")
            local _b_duel_target_cards = _claim_bridge("__ego_b_duel_target_cards")
            local _b_skill_energy = _claim_bridge("__ego_b_skill_energy")

            local _budget_sentinel = "Ego Lua sandbox budget exceeded (instruction or timeout limit)"
            local _steps = 0
            local _max_steps = 200000
            local _budget_tripped = false

            local function _budget_hook()
                _steps = _steps + 1000
                if _budget_tripped or _steps > _max_steps or _is_timed_out() then
                    _budget_tripped = true
                    _error(_budget_sentinel, 0)
                end
            end

            local function _reset_budget(maxSteps)
                _steps = 0
                _max_steps = maxSteps or 200000
                _budget_tripped = false
                if _sethook then
                    _sethook(_budget_hook, "", 1000)
                end
            end

            -- 包装全局 pcall / xpcall，防止恶意卡脚捕获并吞掉指令步数/超时熔断错误
            _rawset(_G, "pcall", function(fn, ...)
                if _budget_tripped then _error(_budget_sentinel, 0) end
                local res = _table_pack(_raw_pcall(fn, ...))
                if _budget_tripped then _error(_budget_sentinel, 0) end
                return _table_unpack(res, 1, res.n)
            end)

            _rawset(_G, "xpcall", function(fn, msgh, ...)
                if _budget_tripped then _error(_budget_sentinel, 0) end
                local safe_msgh = function(err)
                    if _budget_tripped then return _budget_sentinel end
                    if _type(msgh) == "function" then return msgh(err) end
                    return err
                end
                local res = _table_pack(_raw_xpcall(fn, safe_msgh, ...))
                if _budget_tripped then _error(_budget_sentinel, 0) end
                return _table_unpack(res, 1, res.n)
            end)

            local _callbacks = {}
            local _next_cb_id = 1
            local function _register_cb(fn)
                if _type(fn) ~= "function" then return 0 end
                local id = _next_cb_id
                _next_cb_id = id + 1
                _callbacks[id] = fn
                return id
            end

            local _active_load_table = nil
            local _active_load_code = 0
            function GetID()
                return _active_load_table, _active_load_code, 0
            end

            local CardMT = { __metatable = "locked" }
            local EffectMT = { __metatable = "locked" }
            local GroupMT = { __metatable = "locked" }

            Card = {}
            Effect = {}
            Group = {}
            Duel = {}
            EgoSkill = {}

            CardMT.__index = Card
            CardMT.__eq = function(a, b) return _type(a) == "table" and _type(b) == "table" and a.__kind == "card" and b.__kind == "card" and a.__id == b.__id end
            EffectMT.__index = Effect
            EffectMT.__eq = function(a, b) return _type(a) == "table" and _type(b) == "table" and a.__kind == "effect" and b.__kind == "effect" and a.__id == b.__id end
            GroupMT.__index = Group

            local function _wrap_card(id)
                if not id or id <= 0 then return nil end
                return _setmetatable({ __kind = "card", __id = id }, CardMT)
            end

            local function _wrap_effect(id)
                if not id or id <= 0 then return nil end
                return _setmetatable({ __kind = "effect", __id = id }, EffectMT)
            end

            local function _wrap_group_from_csv(csv)
                local items = {}
                if _type(csv) == "string" and #csv > 0 then
                    for num in csv:gmatch("%d+") do
                        _table_insert(items, _wrap_card(_tonumber(num)))
                    end
                end
                return _setmetatable({ __kind = "group", __items = items, __iter = 0 }, GroupMT)
            end

            local function _group_to_csv(target)
                if not target then return "" end
                if target.__kind == "card" then return _tostring(target.__id) end
                if target.__kind == "group" then
                    local parts = {}
                    for i = 1, #target.__items do parts[i] = _tostring(target.__items[i].__id) end
                    return _table_concat(parts, ",")
                end
                return ""
            end

            -- Card API
            function Card:GetCode() return _b_card_int(self.__id, 1) end
            function Card:GetOriginalCode() return _b_card_int(self.__id, 2) end
            function Card:GetControler() return _b_card_int(self.__id, 3) end
            function Card:GetOwner() return _b_card_int(self.__id, 4) end
            function Card:GetLocation() return _b_card_int(self.__id, 5) end
            function Card:GetSequence() return _b_card_int(self.__id, 6) end
            function Card:GetPosition() return _b_card_int(self.__id, 7) end
            function Card:GetLevel() return _b_card_int(self.__id, 8) end
            function Card:GetAttack() return _b_card_int(self.__id, 9) end
            function Card:GetBaseAttack() return _b_card_int(self.__id, 10) end
            function Card:GetDefense() return _b_card_int(self.__id, 11) end
            function Card:GetBaseDefense() return _b_card_int(self.__id, 12) end
            function Card:GetType() return _b_card_int(self.__id, 13) end
            function Card:GetAttribute() return _b_card_int(self.__id, 14) end
            function Card:GetRace() return _b_card_int(self.__id, 15) end
            function Card:IsFaceup() return (self:GetPosition() & POS_FACEUP) ~= 0 end
            function Card:IsFacedown() return (self:GetPosition() & POS_FACEDOWN) ~= 0 end
            function Card:IsControler(tp) return self:GetControler() == tp end
            function Card:IsType(t) return (self:GetType() & (t or 0)) ~= 0 end
            function Card:IsLocation(loc) return (self:GetLocation() & (loc or 0)) ~= 0 end
            function Card:IsSetCard(setcode) return _b_card_check(self.__id, 1, setcode or 0) end
            function Card:IsRelateToEffect(e) return _b_card_check(self.__id, 2, e and e.__id or 0) end
            function Card:IsCanBeEffectTarget(e) return self:IsFaceup() and self:IsLocation(LOCATION_ONFIELD) end
            function Card:IsCanBeSpecialSummoned(e, sumtype, tp, nocheck, nolimit) return self:IsType(TYPE_MONSTER) end
            function Card:IsDestructable() return self:IsLocation(LOCATION_ONFIELD | LOCATION_HAND) end
            function Card:IsAbleToGrave() return not self:IsLocation(LOCATION_GRAVE) end
            function Card:IsAbleToHand() return not self:IsLocation(LOCATION_HAND) end
            function Card:RegisterEffect(e, forced) return _b_card_register_effect(self.__id, e.__id, forced == true) end

            -- Effect API
            function Effect.CreateEffect(c) return _wrap_effect(_b_eff_create(c.__id)) end
            function Effect:SetType(v) _b_eff_set_num(self.__id, 1, v or 0) end
            function Effect:SetCode(v) _b_eff_set_num(self.__id, 2, v or 0) end
            function Effect:SetRange(v) _b_eff_set_num(self.__id, 3, v or 0) end
            function Effect:SetDescription(v) _b_eff_set_num(self.__id, 4, v or 0) end
            function Effect:SetCategory(v) _b_eff_set_num(self.__id, 5, v or 0) end
            function Effect:SetProperty(v) _b_eff_set_num(self.__id, 6, v or 0) end
            function Effect:SetValue(v) _b_eff_set_num(self.__id, 7, _tonumber(v) or 0) end
            function Effect:SetCountLimit(cnt, code) _b_eff_set_count_limit(self.__id, cnt or 1, code or 0) end
            function Effect:SetReset(flags, count) _b_eff_set_reset(self.__id, flags or 0, count or 1) end
            function Effect:SetCondition(fn) _b_eff_set_cb(self.__id, 1, _register_cb(fn)) end
            function Effect:SetCost(fn) _b_eff_set_cb(self.__id, 2, _register_cb(fn)) end
            function Effect:SetTarget(fn) _b_eff_set_cb(self.__id, 3, _register_cb(fn)) end
            function Effect:SetOperation(fn) _b_eff_set_cb(self.__id, 4, _register_cb(fn)) end
            function Effect:SetEgoHook(hookId) _b_eff_set_hook(self.__id, _tostring(hookId or "")) end
            function Effect:GetHandler() return _wrap_card(_b_eff_get_card(self.__id, 1)) end
            function Effect:GetOwner() return _wrap_card(_b_eff_get_card(self.__id, 2)) end
            function Effect:GetHandlerPlayer() return self:GetHandler():GetControler() end
            function Effect:GetCode() return _b_eff_get_num(self.__id, 1) end
            function Effect:GetValue() return _b_eff_get_num(self.__id, 2) end

            -- Group API
            function Group.CreateGroup() return _setmetatable({ __kind = "group", __items = {}, __iter = 0 }, GroupMT) end
            function Group.FromCards(...)
                local g = Group.CreateGroup()
                local args = { ... }
                for i = 1, #args do
                    if args[i] and args[i].__kind == "card" then _table_insert(g.__items, args[i]) end
                end
                return g
            end
            GroupMT.__len = function(g) return #g.__items end
            function Group:GetCount() return #self.__items end
            function Group:GetFirst() self.__iter = 1; return self.__items[1] end
            function Group:GetNext() self.__iter = (self.__iter or 0) + 1; return self.__items[self.__iter] end
            function Group:AddCard(c) if c and c.__kind == "card" and not self:IsContains(c) then _table_insert(self.__items, c) end end
            function Group:RemoveCard(c)
                if not c then return end
                for i = #self.__items, 1, -1 do
                    if self.__items[i].__id == c.__id then _table_remove(self.__items, i) end
                end
            end
            function Group:IsContains(c)
                if not c then return false end
                for i = 1, #self.__items do
                    if self.__items[i].__id == c.__id then return true end
                end
                return false
            end
            function Group:Filter(f, ex, ...)
                local out = Group.CreateGroup()
                local exId = (ex and ex.__kind == "card") and ex.__id or 0
                for i = 1, #self.__items do
                    local c = self.__items[i]
                    if c.__id ~= exId and (not f or f(c, ...)) then _table_insert(out.__items, c) end
                end
                return out
            end
            function Group:FilterCount(f, ex, ...) return self:Filter(f, ex, ...):GetCount() end
            function Group:Select(player, minc, maxc, ex)
                local filtered = ex and self:Filter(nil, ex) or self
                if #filtered.__items < minc then return Group.CreateGroup() end
                local reqId = _b_begin_select_cards(player, _group_to_csv(filtered), minc, maxc, false, false)
                _coroutine_yield(reqId)
                return _wrap_group_from_csv(_b_take_selected_cards())
            end

            -- Duel API (mutators delegate strictly to C# Rules)
            function Duel.CheckLPCost(tp, amount) return _b_duel_check_lp(tp, amount) end
            function Duel.PayLPCost(tp, amount) _b_duel_pay_lp(tp, amount) end
            function Duel.Damage(tp, amount, reason) return _b_duel_damage(tp, amount, reason or REASON_EFFECT) end
            function Duel.Recover(tp, amount, reason) return _b_duel_recover(tp, amount, reason or REASON_EFFECT) end
            function Duel.Draw(tp, count, reason) return _b_duel_draw(tp, count, reason or REASON_EFFECT) end
            function Duel.ShuffleDeck(tp) _b_duel_shuffle_deck(tp) end
            function Duel.Destroy(targets, reason) return _b_duel_destroy(_group_to_csv(targets), reason or REASON_EFFECT) end
            function Duel.SendtoGrave(targets, reason) return _b_duel_send_to_grave(_group_to_csv(targets), reason or REASON_EFFECT) end
            function Duel.SpecialSummon(targets, sumtype, sumplayer, targetplayer, nocheck, nolimit, pos)
                return _b_duel_special_summon(_group_to_csv(targets), targetplayer or sumplayer or 0, pos or POS_FACEUP_ATTACK)
            end
            function Duel.GetLocationCount(tp, loc) return _b_duel_location_count(tp or 0, loc or 0) end
            function Duel.GetLP(tp) return _b_duel_int(1, tp or 0) end
            function Duel.GetTurnCount() return _b_duel_int(2, 0) end
            function Duel.GetTurnPlayer() return _b_duel_int(3, 0) end
            function Duel.GetCurrentPhase() return _b_duel_int(4, 0) end
            function Duel.GetCurrentChain(real) return _b_duel_int(real and 6 or 5, 0) end
            function Duel.GetReadyChain() return _b_duel_int(6, 0) end
            function Duel.NegateActivation(chainIdx) return _b_duel_negate_chain(chainIdx or 0) end
            function Duel.NegateEffect(chainIdx) return _b_duel_negate_chain(chainIdx or 0) end
            function Duel.Overlay(host, mat) _b_duel_overlay(host.__id, _group_to_csv(mat)) end
            function Duel.SetOperationInfo(...) end
            function Duel.Hint(...) end

            function Duel.GetFieldGroup(tp, s, o) return _wrap_group_from_csv(_b_duel_field_group(tp or 0, s or 0, o or 0)) end
            function Duel.GetFieldGroupCount(tp, s, o) return Duel.GetFieldGroup(tp, s, o):GetCount() end
            function Duel.GetMatchingGroup(f, tp, s, o, ex, ...) return Duel.GetFieldGroup(tp, s, o):Filter(f, ex, ...) end
            function Duel.GetMatchingGroupCount(f, tp, s, o, ex, ...) return Duel.GetMatchingGroup(f, tp, s, o, ex, ...):GetCount() end
            function Duel.IsExistingMatchingCard(f, tp, s, o, count, ex, ...) return Duel.GetMatchingGroupCount(f, tp, s, o, ex, ...) >= (count or 1) end
            function Duel.IsExistingTarget(f, tp, s, o, count, ex, ...) return Duel.GetMatchingGroupCount(f, tp, s, o, ex, ...) >= (count or 1) end
            function Duel.SelectMatchingCard(player, f, tp, s, o, minc, maxc, ex, ...)
                local g = Duel.GetMatchingGroup(f, tp, s, o, ex, ...)
                if #g.__items < minc then return Group.CreateGroup() end
                local reqId = _b_begin_select_cards(player, _group_to_csv(g), minc, maxc, false, false)
                _coroutine_yield(reqId)
                return _wrap_group_from_csv(_b_take_selected_cards())
            end
            function Duel.SelectTarget(player, f, tp, s, o, minc, maxc, ex, ...)
                local g = Duel.GetMatchingGroup(f, tp, s, o, ex, ...)
                if #g.__items < minc then return Group.CreateGroup() end
                local reqId = _b_begin_select_cards(player, _group_to_csv(g), minc, maxc, false, true)
                _coroutine_yield(reqId)
                return _wrap_group_from_csv(_b_take_selected_cards())
            end
            function Duel.SelectYesNo(player, desc)
                local reqId = _b_begin_select_yesno(player, desc or 0)
                return _coroutine_yield(reqId) == true
            end
            function Duel.SelectOption(player, ...)
                local opts = { ... }
                local parts = {}
                for i = 1, #opts do parts[i] = _tostring(opts[i]) end
                local reqId = _b_begin_select_option(player, _table_concat(parts, ","))
                return _coroutine_yield(reqId)
            end
            function Duel.GetFirstTarget() return _wrap_card(_b_duel_first_target()) end
            function Duel.GetTargetCards(e) return _wrap_group_from_csv(_b_duel_target_cards(e and e.__id or 0, true)) end
            function Duel.GetChainInfo(chainIdx, infoFlag)
                if infoFlag == CHAININFO_TARGET_CARDS then return _wrap_group_from_csv(_b_duel_target_cards(0, false)) end
                return 0
            end

            -- Ego-only read-only skill facade (energy credit happens strictly inside C# Rules post-resolve hooks)
            function EgoSkill.GetEnergy(tp) return _b_skill_energy(tp or 0) end

            -- Internal runtime hooks invoked by ManagedLuaScriptRuntime
            local _active_coro = nil
            __ego_rt = {}

            function __ego_rt.exec_text(src, chunkName, cardCode, cardId)
                _reset_budget()
                local tbl = nil
                if cardCode and cardCode > 0 then
                    local key = "c" .. _tostring(cardCode)
                    tbl = _rawget(_G, key)
                    if _type(tbl) ~= "table" then tbl = {}; _rawset(_G, key, tbl) end
                    _active_load_table = tbl
                    _active_load_code = cardCode
                end

                local fn, err = _load(src, chunkName, "t", _G)
                if not fn then
                    _active_load_table = nil; _active_load_code = 0
                    return false, _tostring(err)
                end

                local ok, runErr = _raw_pcall(fn)
                if ok and not _budget_tripped and tbl and _type(tbl.initial_effect) == "function" and cardId and cardId > 0 then
                    ok, runErr = _raw_pcall(tbl.initial_effect, _wrap_card(cardId))
                end
                _active_load_table = nil; _active_load_code = 0
                if _budget_tripped then return false, _budget_sentinel end
                if not ok then return false, _tostring(runErr) end
                return true, ""
            end

            function __ego_rt.eval_bool(cbId, effId, tp, evCsv, ep, ev, reId, r, rp, chk)
                local fn = _callbacks[cbId]
                if not fn then return true, "" end
                _reset_budget()
                local ok, res = _raw_pcall(fn, _wrap_effect(effId), tp, _wrap_group_from_csv(evCsv), ep, ev, _wrap_effect(reId), r, rp, chk)
                if _budget_tripped then return false, _budget_sentinel end
                if not ok then return false, _tostring(res) end
                return res ~= false and res ~= nil, ""
            end

            function __ego_rt.start_coro(cbId, effId, tp, evCsv, ep, ev, reId, r, rp, chk)
                local fn = _callbacks[cbId]
                if not fn then return 0, 0, "" end
                _reset_budget()
                local co = _coroutine_create(function()
                    fn(_wrap_effect(effId), tp, _wrap_group_from_csv(evCsv), ep, ev, _wrap_effect(reId), r, rp, chk)
                end)
                if _sethook then _sethook(co, _budget_hook, "", 1000) end
                _active_coro = co
                local ok, yielded = _coroutine_resume(co)
                if _budget_tripped then _active_coro = nil; return -1, 0, _budget_sentinel end
                if not ok then _active_coro = nil; return -1, 0, _tostring(yielded) end
                if _coroutine_status(co) == "suspended" then return 1, _tonumber(yielded) or 0, "" end
                _active_coro = nil
                return 0, 0, ""
            end

            function __ego_rt.resume_coro(answer)
                local co = _active_coro
                if not co then return 0, 0, "" end
                _reset_budget()
                local ok, yielded = _coroutine_resume(co, answer)
                if _budget_tripped then _active_coro = nil; return -1, 0, _budget_sentinel end
                if not ok then _active_coro = nil; return -1, 0, _tostring(yielded) end
                if _coroutine_status(co) == "suspended" then return 1, _tonumber(yielded) or 0, "" end
                _active_coro = nil
                return 0, 0, ""
            end

            function __ego_rt.abort_coro() _active_coro = nil end
        end
        """;
}
