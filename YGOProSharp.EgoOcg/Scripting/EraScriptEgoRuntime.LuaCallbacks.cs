#if EGOCG_HAS_ERASCRIPT
using System.Globalization;
using EraScript.Runtime;
using Lua;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Scripting;

public sealed partial class EraScriptEgoRuntime
{
    /// <summary>
    /// 安装 3 张共享代理元表（Card / Group / Effect）：
    /// - 兼容传统 Lua 冒号语法（<c>c:RegisterEffect(e)</c>）与 EraScript 点号语法（<c>c.RegisterEffect(e)</c>）；
    /// - 对卡片优先回查 <c>c&lt;code&gt;[key]</c>；
    /// - 保留全局 <c>Card</c> / <c>Group</c> / <c>Effect</c> 表的未绑定函数供过滤器引用（如 <c>Card.IsFaceup</c>）。
    /// </summary>
    private void InstallSharedProxyMetatables()
    {
        if (_backend is LuaCSharpBackend luaCSharp)
        {
            LuaState state = luaCSharp.State;

            LuaTable BuildProxyMt(string libraryName, LuaTable? libTable, bool checkCardScriptTable, bool supportLen)
            {
                LuaTable mt = new();
                mt["__index"] = new LuaFunction((ctx, _) =>
                {
                    if (ctx.ArgumentCount < 2)
                        return new(ctx.Return(LuaValue.Nil));

                    LuaValue selfVal = ctx.GetArgument(0);
                    LuaValue keyVal = ctx.GetArgument(1);
                    if (!selfVal.TryRead<LuaTable>(out LuaTable selfTbl) || !_proxyToObject.TryGetValue(selfTbl, out object? hostObj))
                        return new(ctx.Return(LuaValue.Nil));

                    if (checkCardScriptTable && hostObj is EgoCard card &&
                        GetOrCreateCardScriptTable(card.OriginalCode) is LuaTable scriptTbl)
                    {
                        LuaValue scriptField = scriptTbl[keyVal];
                        if (scriptField.Type != LuaValueType.Nil)
                            return new(ctx.Return(scriptField));
                    }

                    if (libTable is null)
                        return new(ctx.Return(LuaValue.Nil));

                    LuaValue libField = libTable[keyVal];
                    if (libField.Type == LuaValueType.Nil)
                        return new(ctx.Return(LuaValue.Nil));

                    if (!libField.TryRead<LuaFunction>(out LuaFunction targetFn))
                        return new(ctx.Return(libField));

                    // 返回自动兼容冒号与点号调用的轻量适配函数（并保留多返回值与协程挂起）
                    LuaFunction bound = new(async (callCtx, ct) =>
                    {
                        int argc = callCtx.ArgumentCount;
                        bool hasSelf = argc > 0 &&
                            callCtx.GetArgument(0).TryRead<LuaTable>(out LuaTable firstTbl) &&
                            ReferenceEquals(firstTbl, selfTbl);

                        LuaValue[] forwarded;
                        if (hasSelf)
                        {
                            forwarded = new LuaValue[argc];
                            for (int i = 0; i < argc; i++)
                                forwarded[i] = callCtx.GetArgument(i);
                        }
                        else
                        {
                            forwarded = new LuaValue[argc + 1];
                            forwarded[0] = selfVal;
                            for (int i = 0; i < argc; i++)
                                forwarded[i + 1] = callCtx.GetArgument(i);
                        }

                        LuaValue[] results = await state.CallAsync(targetFn, forwarded, ct);
                        return ReturnMultiple(callCtx, results);
                    });

                    return new(ctx.Return(bound));
                });

                if (supportLen)
                {
                    LuaFunction metaLen = new((ctx, _) =>
                    {
                        if (ctx.ArgumentCount > 0 &&
                            ctx.GetArgument(0).TryRead<LuaTable>(out LuaTable t) &&
                            _proxyToObject.TryGetValue(t, out object? obj) &&
                            obj is EgoGroup grp)
                        {
                            return new(ctx.Return((double)grp.Count));
                        }
                        return new(ctx.Return(0.0));
                    });

                    LuaFunction metaAdd = new((ctx, _) =>
                    {
                        EgoGroup res = new();
                        for (int i = 0; i < Math.Min(2, ctx.ArgumentCount); i++)
                        {
                            object? item = UnwrapLuaValue(ctx.GetArgument(i));
                            if (item is EgoGroup g) res.Merge(g);
                            else if (item is EgoCard c) res.AddCard(c);
                        }
                        return new(ctx.Return(ToLuaProxy(res)));
                    });

                    LuaFunction metaSub = new((ctx, _) =>
                    {
                        EgoGroup res = new();
                        if (ctx.ArgumentCount > 0)
                        {
                            object? lhs = UnwrapLuaValue(ctx.GetArgument(0));
                            if (lhs is EgoGroup g0) res.Merge(g0);
                            else if (lhs is EgoCard c0) res.AddCard(c0);
                        }
                        if (ctx.ArgumentCount > 1)
                        {
                            object? rhs = UnwrapLuaValue(ctx.GetArgument(1));
                            if (rhs is EgoGroup g1) res.Sub(g1);
                            else if (rhs is EgoCard c1) res.RemoveCard(c1);
                        }
                        return new(ctx.Return(ToLuaProxy(res)));
                    });

                    LuaFunction metaBand = new((ctx, _) =>
                    {
                        EgoGroup left = new();
                        if (ctx.ArgumentCount > 0)
                        {
                            object? lhs = UnwrapLuaValue(ctx.GetArgument(0));
                            if (lhs is EgoGroup g0) left.Merge(g0);
                            else if (lhs is EgoCard c0) left.AddCard(c0);
                        }
                        EgoGroup res = new();
                        if (ctx.ArgumentCount > 1)
                        {
                            object? rhs = UnwrapLuaValue(ctx.GetArgument(1));
                            if (rhs is EgoGroup g1)
                            {
                                foreach (EgoCard c in g1)
                                    if (left.Contains(c)) res.AddCard(c);
                            }
                            else if (rhs is EgoCard c1 && left.Contains(c1))
                            {
                                res.AddCard(c1);
                            }
                        }
                        return new(ctx.Return(ToLuaProxy(res)));
                    });

                    LuaFunction metaBxor = new((ctx, _) =>
                    {
                        EgoGroup res = new();
                        if (ctx.ArgumentCount > 0)
                        {
                            object? lhs = UnwrapLuaValue(ctx.GetArgument(0));
                            if (lhs is EgoGroup g0) res.Merge(g0);
                            else if (lhs is EgoCard c0) res.AddCard(c0);
                        }
                        if (ctx.ArgumentCount > 1)
                        {
                            object? rhs = UnwrapLuaValue(ctx.GetArgument(1));
                            if (rhs is EgoGroup g1)
                            {
                                foreach (EgoCard c in g1)
                                {
                                    if (!res.RemoveCard(c))
                                        res.AddCard(c);
                                }
                            }
                            else if (rhs is EgoCard c1)
                            {
                                if (!res.RemoveCard(c1))
                                    res.AddCard(c1);
                            }
                        }
                        return new(ctx.Return(ToLuaProxy(res)));
                    });

                    mt["__len"] = metaLen;
                    mt["__add"] = metaAdd;
                    mt["__bor"] = metaAdd;
                    mt["__sub"] = metaSub;
                    mt["__band"] = metaBand;
                    mt["__bxor"] = metaBxor;

                    if (libTable is not null)
                    {
                        libTable["__len"] = metaLen;
                        libTable["__add"] = metaAdd;
                        libTable["__bor"] = metaAdd;
                        libTable["__sub"] = metaSub;
                        libTable["__band"] = metaBand;
                        libTable["__bxor"] = metaBxor;
                    }
                }

                return mt;
            }

            _cardProxyMt = BuildProxyMt("Card", _cardLibTable as LuaTable, checkCardScriptTable: true, supportLen: false);
            _groupProxyMt = BuildProxyMt("Group", _groupLibTable as LuaTable, checkCardScriptTable: false, supportLen: true);
            _effectProxyMt = BuildProxyMt("Effect", _effectLibTable as LuaTable, checkCardScriptTable: false, supportLen: false);
            return;
        }

        // 非 LuaCSharpBackend 兜底
        _cardProxyMt = _cardLibTable;
        _groupProxyMt = _groupLibTable;
        _effectProxyMt = _effectLibTable;
    }

    /// <summary>
    /// 在 <c>Duel</c> / <c>Group</c> / <c>Card</c> 上安装需要 Lua 过滤回调、变长参数、多返回值或协程挂起的官方 OCG API。
    /// </summary>
    private void InstallLuaCallbackPrimitives()
    {
        if (_duel is null || _backend is not LuaCSharpBackend luaCSharp)
            return;

        LuaState state = luaCSharp.State;
        LuaTable? duelTbl = state.Environment["Duel"].TryRead<LuaTable>(out LuaTable dt) ? dt : null;
        LuaTable? groupTbl = _groupLibTable as LuaTable;
        LuaTable? cardTbl = _cardLibTable as LuaTable;

        // ===== 通用过滤、排除与辅助转换 =====

        bool IsExcluded(EgoCard candidate, LuaValue exVal)
        {
            if (exVal.Type == LuaValueType.Nil)
                return false;
            object? obj = UnwrapLuaValue(exVal);
            if (obj is EgoCard exCard)
                return ReferenceEquals(candidate, exCard);
            if (obj is EgoGroup exGroup)
                return exGroup.Contains(candidate);
            return false;
        }

        async ValueTask<bool> EvalFilterAsync(LuaValue filterVal, EgoCard candidate, LuaValue[] extraArgs, CancellationToken ct)
        {
            if (filterVal.Type == LuaValueType.Nil)
                return true;
            if (!filterVal.TryRead<LuaFunction>(out LuaFunction fn))
                return true;

            LuaValue[] callArgs = new LuaValue[1 + extraArgs.Length];
            callArgs[0] = ToLuaProxy(candidate);
            for (int i = 0; i < extraArgs.Length; i++)
                callArgs[1 + i] = extraArgs[i];

            try
            {
                LuaValue[] res = await state.CallAsync(fn, callArgs, ct);
                return res.Length > 0 && res[0].ToBoolean();
            }
            catch
            {
                return false;
            }
        }

        async ValueTask<double> EvalNumericSelectorAsync(LuaValue fnVal, EgoCard candidate, LuaValue[] extraArgs, CancellationToken ct)
        {
            if (!fnVal.TryRead<LuaFunction>(out LuaFunction fn))
                return 0.0;

            LuaValue[] callArgs = new LuaValue[1 + extraArgs.Length];
            callArgs[0] = ToLuaProxy(candidate);
            for (int i = 0; i < extraArgs.Length; i++)
                callArgs[1 + i] = extraArgs[i];

            try
            {
                LuaValue[] res = await state.CallAsync(fn, callArgs, ct);
                return res.Length > 0 && res[0].TryRead<double>(out double d) ? d : 0.0;
            }
            catch
            {
                return 0.0;
            }
        }

        async ValueTask<EgoGroup> CollectFilteredAsync(
            int player,
            CardLocation selfLoc,
            CardLocation oppLoc,
            LuaValue filterVal,
            LuaValue exVal,
            LuaValue[] extraArgs,
            bool requireTargetable,
            CancellationToken ct)
        {
            EgoGroup all = _duel.GetMatchingGroup(player, selfLoc, oppLoc);
            EgoGroup matched = new();
            foreach (EgoCard card in all)
            {
                if (IsExcluded(card, exVal))
                    continue;
                if (requireTargetable && card.HasActiveEffect(EgoEffectCode.CannotBeEffectTarget))
                    continue;
                if (await EvalFilterAsync(filterVal, card, extraArgs, ct))
                    matched.AddCard(card);
            }
            return matched;
        }

        // ===== Card 变参重载、融合材质校验与官方多返回值 =====

        if (cardTbl is not null)
        {
            LuaFunction MakeVariadicCodeCheck() => new((ctx, _) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(false));
                for (int i = 1; i < ctx.ArgumentCount; i++)
                {
                    uint code = ReadUInt32Arg(ctx, i);
                    if (card.IsCode(code))
                        return new(ctx.Return(true));
                }
                return new(ctx.Return(false));
            });

            LuaFunction MakeVariadicSetCardCheck() => new((ctx, _) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(false));
                for (int i = 1; i < ctx.ArgumentCount; i++)
                {
                    uint setCode = ReadUInt32Arg(ctx, i);
                    if (card.IsSetCard(setCode))
                        return new(ctx.Return(true));
                }
                return new(ctx.Return(false));
            });

            cardTbl["IsCode"] = MakeVariadicCodeCheck();
            cardTbl["IsFusionCode"] = MakeVariadicCodeCheck();
            cardTbl["IsLinkCode"] = MakeVariadicCodeCheck();
            cardTbl["IsSetCard"] = MakeVariadicSetCardCheck();
            cardTbl["IsFusionSetCard"] = MakeVariadicSetCardCheck();
            cardTbl["IsLinkSetCard"] = MakeVariadicSetCardCheck();

            // 官方语义：Card.IsHasEffect(c, code) 返回所有命中的 Effect（多返回值），未命中返回 nil
            cardTbl["IsHasEffect"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(LuaValue.Nil));
                EgoEffectCode code = (EgoEffectCode)ReadUInt32Arg(ctx, 1);
                List<EgoEffect> hits = card.GetActiveEffects(code);
                if (hits.Count == 0)
                    return new(ctx.Return(LuaValue.Nil));
                LuaValue[] results = new LuaValue[hits.Count];
                for (int i = 0; i < hits.Count; i++)
                    results[i] = ToLuaProxy(hits[i]);
                return new(ReturnMultiple(ctx, results));
            });

            // 官方语义：Card.CheckFusionMaterial(fc, mg, gc, chkf) 调用 fc 的 EFFECT_FUSION_MATERIAL.Condition(e, g, gc, chkf)
            cardTbl["CheckFusionMaterial"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard fc)
                    return ctx.Return(false);

                EgoEffect? matEff = null;
                for (int i = 0; i < fc.Effects.Count; i++)
                {
                    if (fc.Effects[i].IsActive && fc.Effects[i].Code == EgoEffectCode.FusionMaterial)
                    {
                        matEff = fc.Effects[i];
                        break;
                    }
                }
                if (matEff?.RawCondition is not LuaFunction condFn)
                    return ctx.Return(false);

                LuaValue mgArg = ctx.ArgumentCount > 1 ? ctx.GetArgument(1) : LuaValue.Nil;
                LuaValue gcArg = ctx.ArgumentCount > 2 ? ctx.GetArgument(2) : LuaValue.Nil;
                double chkf = ctx.ArgumentCount > 3 ? ReadInt32Arg(ctx, 3, 0xFF) : 0xFF;
                try
                {
                    LuaValue[] res = await state.CallAsync(condFn, [ToLuaProxy(matEff), mgArg, gcArg, chkf], ct);
                    return ctx.Return(res.Length > 0 && res[0].ToBoolean());
                }
                catch
                {
                    return ctx.Return(false);
                }
            });

            // 官方语义：Card.GetSpecialSummonInfo(c, ...) -> 多返回值
            cardTbl["GetSpecialSummonInfo"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return());
                int n = ctx.ArgumentCount - 1;
                LuaValue[] results = new LuaValue[n];
                for (int i = 0; i < n; i++)
                {
                    uint info = ReadUInt32Arg(ctx, 1 + i);
                    results[i] = info switch
                    {
                        0x01 => (double)card.Code,                         // SUMMON_INFO_CODE
                        0x02 => (double)card.OriginalCode,                 // SUMMON_INFO_CODE2
                        0x04 => (double)card.GetTypeFlags(),               // SUMMON_INFO_TYPE
                        0x08 => (double)card.GetLevel(),                   // SUMMON_INFO_LEVEL
                        0x10 => (double)card.GetAttribute(),               // SUMMON_INFO_ATTRIBUTE
                        0x20 => (double)card.GetRace(),                    // SUMMON_INFO_RACE
                        0x40 => (double)card.GetAttack(),                  // SUMMON_INFO_ATTACK
                        0x80 => (double)card.GetDefense(),                 // SUMMON_INFO_DEFENSE
                        0x100 => card.ReasonEffect is not null ? ToLuaProxy(card.ReasonEffect) : LuaValue.Nil, // SUMMON_INFO_REASON_EFFECT
                        0x200 => (double)card.ReasonPlayer,                // SUMMON_INFO_REASON_PLAYER
                        _ => (double)0
                    };
                }
                return new(ReturnMultiple(ctx, results));
            });

            // Card.GetUnionCount(c) -> (totalUnion, oldUnion)
            cardTbl["GetUnionCount"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(0.0, 0.0));
                int total = 0;
                int oldUnion = 0;
                for (int i = 0; i < card.EquipCards.Count; i++)
                {
                    EgoCard eq = card.EquipCards[i];
                    if (eq.HasActiveEffect(EgoEffectCode.OldUnionStatus))
                    {
                        total++;
                        oldUnion++;
                    }
                    else if (eq.HasActiveEffect(EgoEffectCode.UnionStatus))
                    {
                        total++;
                    }
                }
                return new(ctx.Return((double)total, (double)oldUnion));
            });

            // Card.GetPreviousCodeOnField(c) -> (code[, alias])
            cardTbl["GetPreviousCodeOnField"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(0.0));
                uint code = card.PreviousCodeOnField != 0 ? card.PreviousCodeOnField : card.Data.Code;
                if (card.Data.Alias != 0 && card.Data.Alias != code)
                    return new(ctx.Return((double)code, (double)card.Data.Alias));
                return new(ctx.Return((double)code));
            });

            // Card.GetTributeRequirement(c) -> (minTributes, maxTributes)
            cardTbl["GetTributeRequirement"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(0.0, 0.0));
                (int minT, int maxT) = card.GetTributeRequirement();
                return new(ctx.Return((double)minT, (double)maxT));
            });

            // Card.GetAttackableTarget(c) -> (targetGroup, directAttackable)
            cardTbl["GetAttackableTarget"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(ToLuaProxy(new EgoGroup()), false));
                List<EgoCard> targets = _duel.Battle.GetAttackableTargets(card, out bool canDirect);
                return new(ctx.Return(ToLuaProxy(new EgoGroup(targets)), canDirect));
            });

            // Card.GetTunerLimit(c) -> (eff, targetFn, val, min, max)
            cardTbl["GetTunerLimit"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return());
                EgoEffect? eff = card.GetActiveEffects(EgoEffectCode.TunerMaterialLimit).FirstOrDefault();
                if (eff is null)
                    return new(ctx.Return());
                LuaValue targetVal = eff.RawTarget is LuaFunction tf ? tf : LuaValue.Nil;
                LuaValue valArg = eff.IntValue != 0 ? (double)eff.IntValue : LuaValue.Nil;
                int min = eff.IsHasProperty(EgoEffectFlag.SpSumParam) && eff.TargetRangeSelf > 0 ? (int)eff.TargetRangeSelf : 0;
                int max = eff.IsHasProperty(EgoEffectFlag.SpSumParam) && eff.TargetRangeOpp > 0 ? (int)eff.TargetRangeOpp : 99;
                return new(ReturnMultiple(ctx, [ToLuaProxy(eff), targetVal, valArg, (double)min, (double)max]));
            });

            // Card.IsEffectProperty(c, f) / Card.IsOriginalEffectProperty(c, f)
            LuaFunction MakeEffectPropertyCheck(bool initialOnly) => new(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 2 ||
                    UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card ||
                    !ctx.GetArgument(1).TryRead<LuaFunction>(out LuaFunction fn))
                    return ctx.Return(false);
                foreach (EgoEffect eff in card.Effects)
                {
                    if (!eff.IsActive) continue;
                    if (initialOnly && !eff.IsHasProperty(EgoEffectFlag.Initial)) continue;
                    try
                    {
                        LuaValue[] res = await state.CallAsync(fn, [ToLuaProxy(eff)], ct);
                        if (res.Length > 0 && res[0].ToBoolean())
                            return ctx.Return(true);
                    }
                    catch { }
                }
                return ctx.Return(false);
            });
            cardTbl["IsEffectProperty"] = MakeEffectPropertyCheck(initialOnly: false);
            cardTbl["IsOriginalEffectProperty"] = MakeEffectPropertyCheck(initialOnly: true);

            // Card.ResetNegateEffect(c, code1, code2, ...)
            cardTbl["ResetNegateEffect"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return());
                for (int i = 1; i < ctx.ArgumentCount; i++)
                    card.ResetEffects(ReadUInt32Arg(ctx, i), (uint)EgoResetFlags.Card);
                return new(ctx.Return());
            });
        }

        // ===== Duel 带过滤回调、协程挂起与多返回值接口 =====

        if (duelTbl is not null)
        {
            // Duel.GetMatchingGroup(f, player, s, o, ex, ...)
            duelTbl["GetMatchingGroup"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount >= 3 && ctx.GetArgument(0).Type == LuaValueType.Number)
                {
                    // 兼容精简 3 参 Duel.GetMatchingGroup(player, s, o)
                    int p = ReadInt32Arg(ctx, 0);
                    CardLocation s = (CardLocation)ReadInt32Arg(ctx, 1);
                    CardLocation o = (CardLocation)ReadInt32Arg(ctx, 2);
                    return ctx.Return(ToLuaProxy(_duel.GetMatchingGroup(p, s, o)));
                }

                LuaValue f = ctx.ArgumentCount > 0 ? ctx.GetArgument(0) : LuaValue.Nil;
                int player = ReadInt32Arg(ctx, 1);
                CardLocation selfLoc = (CardLocation)ReadInt32Arg(ctx, 2);
                CardLocation oppLoc = (CardLocation)ReadInt32Arg(ctx, 3);
                LuaValue ex = ctx.ArgumentCount > 4 ? ctx.GetArgument(4) : LuaValue.Nil;
                LuaValue[] extra = SliceArgs(ctx, 5);
                EgoGroup res = await CollectFilteredAsync(player, selfLoc, oppLoc, f, ex, extra, requireTargetable: false, ct);
                return ctx.Return(ToLuaProxy(res));
            });

            // Duel.GetMatchingGroupCount(f, player, s, o, ex, ...)
            duelTbl["GetMatchingGroupCount"] = new LuaFunction(async (ctx, ct) =>
            {
                LuaValue f = ctx.ArgumentCount > 0 ? ctx.GetArgument(0) : LuaValue.Nil;
                int player = ReadInt32Arg(ctx, 1);
                CardLocation selfLoc = (CardLocation)ReadInt32Arg(ctx, 2);
                CardLocation oppLoc = (CardLocation)ReadInt32Arg(ctx, 3);
                LuaValue ex = ctx.ArgumentCount > 4 ? ctx.GetArgument(4) : LuaValue.Nil;
                LuaValue[] extra = SliceArgs(ctx, 5);
                EgoGroup res = await CollectFilteredAsync(player, selfLoc, oppLoc, f, ex, extra, requireTargetable: false, ct);
                return ctx.Return((double)res.Count);
            });

            // Duel.GetFirstMatchingCard(f, player, s, o, ex, ...)
            duelTbl["GetFirstMatchingCard"] = new LuaFunction(async (ctx, ct) =>
            {
                LuaValue f = ctx.ArgumentCount > 0 ? ctx.GetArgument(0) : LuaValue.Nil;
                int player = ReadInt32Arg(ctx, 1);
                CardLocation selfLoc = (CardLocation)ReadInt32Arg(ctx, 2);
                CardLocation oppLoc = (CardLocation)ReadInt32Arg(ctx, 3);
                LuaValue ex = ctx.ArgumentCount > 4 ? ctx.GetArgument(4) : LuaValue.Nil;
                LuaValue[] extra = SliceArgs(ctx, 5);
                EgoGroup res = await CollectFilteredAsync(player, selfLoc, oppLoc, f, ex, extra, requireTargetable: false, ct);
                EgoCard? first = res.GetFirst();
                return first is not null ? ctx.Return(ToLuaProxy(first)) : ctx.Return(LuaValue.Nil);
            });

            // Duel.IsExistingMatchingCard(f, player, s, o, count, ex, ...)
            duelTbl["IsExistingMatchingCard"] = new LuaFunction(async (ctx, ct) =>
            {
                LuaValue f = ctx.ArgumentCount > 0 ? ctx.GetArgument(0) : LuaValue.Nil;
                int player = ReadInt32Arg(ctx, 1);
                CardLocation selfLoc = (CardLocation)ReadInt32Arg(ctx, 2);
                CardLocation oppLoc = (CardLocation)ReadInt32Arg(ctx, 3);
                int count = Math.Max(1, ReadInt32Arg(ctx, 4, 1));
                LuaValue ex = ctx.ArgumentCount > 5 ? ctx.GetArgument(5) : LuaValue.Nil;
                LuaValue[] extra = SliceArgs(ctx, 6);
                EgoGroup res = await CollectFilteredAsync(player, selfLoc, oppLoc, f, ex, extra, requireTargetable: false, ct);
                return ctx.Return(res.Count >= count);
            });

            // Duel.IsExistingTarget(f, player, s, o, count, ex, ...)
            duelTbl["IsExistingTarget"] = new LuaFunction(async (ctx, ct) =>
            {
                LuaValue f = ctx.ArgumentCount > 0 ? ctx.GetArgument(0) : LuaValue.Nil;
                int player = ReadInt32Arg(ctx, 1);
                CardLocation selfLoc = (CardLocation)ReadInt32Arg(ctx, 2);
                CardLocation oppLoc = (CardLocation)ReadInt32Arg(ctx, 3);
                int count = Math.Max(1, ReadInt32Arg(ctx, 4, 1));
                LuaValue ex = ctx.ArgumentCount > 5 ? ctx.GetArgument(5) : LuaValue.Nil;
                LuaValue[] extra = SliceArgs(ctx, 6);
                EgoGroup res = await CollectFilteredAsync(player, selfLoc, oppLoc, f, ex, extra, requireTargetable: true, ct);
                return ctx.Return(res.Count >= count);
            });

            // Duel.SelectMatchingCard(sel_player, f, player, s, o, min, max, ex, ...)
            duelTbl["SelectMatchingCard"] = new LuaFunction(async (ctx, ct) =>
            {
                int selPlayer = ReadInt32Arg(ctx, 0);
                LuaValue f = ctx.ArgumentCount > 1 ? ctx.GetArgument(1) : LuaValue.Nil;
                int player = ReadInt32Arg(ctx, 2, selPlayer);
                CardLocation selfLoc = (CardLocation)ReadInt32Arg(ctx, 3);
                CardLocation oppLoc = (CardLocation)ReadInt32Arg(ctx, 4);
                int min = ReadInt32Arg(ctx, 5, 1);
                int max = ReadInt32Arg(ctx, 6, min);
                LuaValue ex = ctx.ArgumentCount > 7 ? ctx.GetArgument(7) : LuaValue.Nil;
                LuaValue[] extra = SliceArgs(ctx, 8);

                EgoGroup candidates = await CollectFilteredAsync(player, selfLoc, oppLoc, f, ex, extra, requireTargetable: false, ct);
                IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(selPlayer, [.. candidates], min, max, cancelable: false, null, ct);
                return ctx.Return(ToLuaProxy(new EgoGroup(chosen)));
            });

            // Duel.SelectTarget(sel_player, f, player, s, o, min, max, ex, ...)
            duelTbl["SelectTarget"] = new LuaFunction(async (ctx, ct) =>
            {
                int selPlayer = ReadInt32Arg(ctx, 0);
                LuaValue f = ctx.ArgumentCount > 1 ? ctx.GetArgument(1) : LuaValue.Nil;
                int player = ReadInt32Arg(ctx, 2, selPlayer);
                CardLocation selfLoc = (CardLocation)ReadInt32Arg(ctx, 3);
                CardLocation oppLoc = (CardLocation)ReadInt32Arg(ctx, 4);
                int min = ReadInt32Arg(ctx, 5, 1);
                int max = ReadInt32Arg(ctx, 6, min);
                LuaValue ex = ctx.ArgumentCount > 7 ? ctx.GetArgument(7) : LuaValue.Nil;
                LuaValue[] extra = SliceArgs(ctx, 8);

                EgoGroup candidates = await CollectFilteredAsync(player, selfLoc, oppLoc, f, ex, extra, requireTargetable: true, ct);
                IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(selPlayer, [.. candidates], min, max, cancelable: false, null, ct);
                EgoGroup result = new(chosen);

                if (_duel.Chains.ActiveContextLink is { } link && chosen.Count > 0)
                {
                    foreach (EgoCard c in chosen)
                        link.Context.Targets.AddCard(c);
                    _duel.EmitEvent(new EgoBecomeTargetEvent(chosen));
                }

                return ctx.Return(ToLuaProxy(result));
            });

            // Duel.SelectEffectYesNo(player, c, desc)
            duelTbl["SelectEffectYesNo"] = new LuaFunction(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                uint desc = ReadUInt32Arg(ctx, 2, 0U);
                bool accepted = await _duel.SelectYesNoAsync(player, $"effect_yn:{desc}", desc, ct);
                return ctx.Return(accepted);
            });

            // Duel.DiscardHand(player, f, min, max, reason, ex, ...)
            duelTbl["DiscardHand"] = new LuaFunction(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                LuaValue f = ctx.ArgumentCount > 1 ? ctx.GetArgument(1) : LuaValue.Nil;
                int min = ReadInt32Arg(ctx, 2, 1);
                int max = ReadInt32Arg(ctx, 3, min);
                EgoReason reason = (EgoReason)ReadUInt32Arg(ctx, 4, (uint)(EgoReason.Discard | EgoReason.Effect));
                LuaValue ex = ctx.ArgumentCount > 5 ? ctx.GetArgument(5) : LuaValue.Nil;
                LuaValue[] extra = SliceArgs(ctx, 6);

                EgoGroup candidates = await CollectFilteredAsync(player, CardLocation.Hand, 0, f, ex, extra, requireTargetable: false, ct);
                IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(player, [.. candidates], min, max, cancelable: false, null, ct);
                int sent = 0;
                foreach (EgoCard c in chosen)
                    sent += _duel.SendToGrave(c, reason | EgoReason.Discard);
                return ctx.Return((double)sent);
            });

            // Duel.GetChainInfo(chainc, ...) -> 多返回值
            duelTbl["GetChainInfo"] = new LuaFunction((ctx, _) =>
            {
                int chainc = ReadInt32Arg(ctx, 0);
                EgoChainLink? link = _duel.Chains.GetChainLink(chainc);
                int queryCount = Math.Max(0, ctx.ArgumentCount - 1);
                if (queryCount == 0)
                    return new(ctx.Return());

                LuaValue[] results = new LuaValue[queryCount];
                for (int i = 0; i < queryCount; i++)
                {
                    EgoChainInfo info = (EgoChainInfo)ReadUInt32Arg(ctx, 1 + i);
                    results[i] = ResolveChainInfoValue(link, info);
                }
                return new(ReturnMultiple(ctx, results));
            });

            // Duel.TossCoin / Duel.TossDice -> 多返回值
            duelTbl["TossCoin"] = new LuaFunction((ctx, _) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                int count = ReadInt32Arg(ctx, 1, 1);
                byte[] res = _duel.TossCoin(player, count);
                LuaValue[] vals = new LuaValue[res.Length];
                for (int i = 0; i < res.Length; i++)
                    vals[i] = (double)res[i];
                return new(ReturnMultiple(ctx, vals));
            });

            duelTbl["TossDice"] = new LuaFunction((ctx, _) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                int count = ReadInt32Arg(ctx, 1, 1);
                byte[] res = _duel.TossDice(player, count);
                LuaValue[] vals = new LuaValue[res.Length];
                for (int i = 0; i < res.Length; i++)
                    vals[i] = (double)res[i];
                return new(ReturnMultiple(ctx, vals));
            });

            // Duel.CheckSynchroMaterial(sc, f1, f2, minc, maxc, smat, mg)
            duelTbl["CheckSynchroMaterial"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard sc)
                    return ctx.Return(false);
                LuaValue f1 = ctx.ArgumentCount > 1 ? ctx.GetArgument(1) : LuaValue.Nil;
                LuaValue f2 = ctx.ArgumentCount > 2 ? ctx.GetArgument(2) : LuaValue.Nil;
                int minc = Math.Max(1, ReadInt32Arg(ctx, 3, 1));
                int maxc = Math.Max(minc, ReadInt32Arg(ctx, 4, 99));
                int tp = sc.Controller;
                uint targetLv = sc.GetLevel();
                if (targetLv == 0)
                    return ctx.Return(false);

                List<EgoCard> pool = ctx.ArgumentCount > 6 && UnwrapLuaValue(ctx.GetArgument(6)) is EgoGroup mg
                    ? [.. mg]
                    : [.. _duel.Players[tp].EnumerateMonsters().Where(static m => m.IsFaceUp && m.GetLevel() > 0)];

                List<EgoCard> tuners = [];
                List<EgoCard> nonTuners = [];
                foreach (EgoCard m in pool)
                {
                    if (m.IsType(CardType.Tuner) && await EvalFilterAsync(f1, m, [], ct))
                        tuners.Add(m);
                    if (await EvalFilterAsync(f2, m, [], ct))
                        nonTuners.Add(m);
                }

                foreach (EgoCard t in tuners)
                {
                    int rem = (int)targetLv - (int)t.GetLevel();
                    if (rem <= 0)
                        continue;
                    List<EgoCard> others = [.. nonTuners.Where(x => !ReferenceEquals(x, t))];
                    if (CanReachLevelSum(others, 0, rem, minc, maxc, 0))
                        return ctx.Return(true);
                }
                return ctx.Return(false);
            });

            // Duel.CheckTunerMaterial(sc, tuner, f1, f2, minc, maxc, mg)
            duelTbl["CheckTunerMaterial"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 2 ||
                    UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard sc ||
                    UnwrapLuaValue(ctx.GetArgument(1)) is not EgoCard tuner)
                    return ctx.Return(false);
                LuaValue f2 = ctx.ArgumentCount > 3 ? ctx.GetArgument(3) : LuaValue.Nil;
                int minc = Math.Max(1, ReadInt32Arg(ctx, 4, 1));
                int maxc = Math.Max(minc, ReadInt32Arg(ctx, 5, 99));
                int rem = (int)sc.GetLevel() - (int)tuner.GetLevel();
                if (rem <= 0)
                    return ctx.Return(false);

                List<EgoCard> pool = ctx.ArgumentCount > 6 && UnwrapLuaValue(ctx.GetArgument(6)) is EgoGroup mg
                    ? [.. mg]
                    : [.. _duel.Players[sc.Controller].EnumerateMonsters().Where(static m => m.IsFaceUp && m.GetLevel() > 0)];
                List<EgoCard> others = [];
                foreach (EgoCard m in pool)
                {
                    if (!ReferenceEquals(m, tuner) && await EvalFilterAsync(f2, m, [], ct))
                        others.Add(m);
                }
                return ctx.Return(CanReachLevelSum(others, 0, rem, minc, maxc, 0));
            });

            // Duel.CheckXyzMaterial(xyzc, f, lv, minc, maxc, og)
            duelTbl["CheckXyzMaterial"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard xyzc)
                    return ctx.Return(false);
                LuaValue f = ctx.ArgumentCount > 1 ? ctx.GetArgument(1) : LuaValue.Nil;
                uint lv = ReadUInt32Arg(ctx, 2, xyzc.GetRank());
                int minc = Math.Max(1, ReadInt32Arg(ctx, 3, 2));
                int tp = xyzc.Controller;

                List<EgoCard> pool = ctx.ArgumentCount > 5 && UnwrapLuaValue(ctx.GetArgument(5)) is EgoGroup og
                    ? [.. og]
                    : [.. _duel.Players[tp].EnumerateMonsters().Where(static m => m.IsFaceUp && !m.IsType(CardType.Token))];

                int matched = 0;
                foreach (EgoCard m in pool)
                {
                    if (m.GetLevel() == lv && await EvalFilterAsync(f, m, [], ct))
                    {
                        if (++matched >= minc)
                            return ctx.Return(true);
                    }
                }
                return ctx.Return(false);
            });

            // Duel.SelectSynchroMaterial / Duel.SelectXyzMaterial
            duelTbl["SelectSynchroMaterial"] = new LuaFunction(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(1)) is not EgoCard sc)
                    return ctx.Return(ToLuaProxy(new EgoGroup()));
                int minc = Math.Max(1, ReadInt32Arg(ctx, 4, 1));
                int maxc = Math.Max(minc, ReadInt32Arg(ctx, 5, minc + 1));
                List<EgoCard> pool = [.. _duel.Players[player].EnumerateMonsters().Where(static m => m.IsFaceUp && m.GetLevel() > 0)];
                IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(player, pool, minc + 1, Math.Min(pool.Count, maxc + 1), cancelable: true, null, ct);
                return ctx.Return(ToLuaProxy(new EgoGroup(chosen)));
            });

            duelTbl["SelectXyzMaterial"] = new LuaFunction(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(1)) is not EgoCard xyzc)
                    return ctx.Return(ToLuaProxy(new EgoGroup()));
                LuaValue f = ctx.ArgumentCount > 2 ? ctx.GetArgument(2) : LuaValue.Nil;
                uint lv = ReadUInt32Arg(ctx, 3, xyzc.GetRank());
                int minc = Math.Max(1, ReadInt32Arg(ctx, 4, 2));
                int maxc = Math.Max(minc, ReadInt32Arg(ctx, 5, minc));
                List<EgoCard> pool = [];
                foreach (EgoCard m in _duel.Players[player].EnumerateMonsters().Where(static m => m.IsFaceUp && !m.IsType(CardType.Token)))
                {
                    if (m.GetLevel() == lv && await EvalFilterAsync(f, m, [], ct))
                        pool.Add(m);
                }
                IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(player, pool, minc, maxc, cancelable: true, null, ct);
                return ctx.Return(ToLuaProxy(new EgoGroup(chosen)));
            });

            // Duel.CheckReleaseGroup / Duel.SelectReleaseGroup / Duel.GetReleaseGroup
            duelTbl["GetReleaseGroup"] = new LuaFunction((ctx, _) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                bool useHand = ctx.ArgumentCount > 1 && ctx.GetArgument(1).ToBoolean();
                CardLocation locs = useHand ? (CardLocation.MonsterZone | CardLocation.Hand) : CardLocation.MonsterZone;
                return new(ctx.Return(ToLuaProxy(_duel.GetMatchingGroup(player, locs, 0, static c => !c.HasActiveEffect(EgoEffectCode.CannotRelease)))));
            });

            duelTbl["CheckReleaseGroup"] = new LuaFunction(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                LuaValue f = ctx.ArgumentCount > 1 ? ctx.GetArgument(1) : LuaValue.Nil;
                int count = Math.Max(1, ReadInt32Arg(ctx, 2, 1));
                LuaValue ex = ctx.ArgumentCount > 3 ? ctx.GetArgument(3) : LuaValue.Nil;
                LuaValue[] extra = SliceArgs(ctx, 4);
                EgoGroup res = await CollectFilteredAsync(player, CardLocation.MonsterZone, 0, f, ex, extra, requireTargetable: false, ct);
                return ctx.Return(res.Count >= count);
            });

            duelTbl["SelectReleaseGroup"] = new LuaFunction(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                LuaValue f = ctx.ArgumentCount > 1 ? ctx.GetArgument(1) : LuaValue.Nil;
                int min = Math.Max(1, ReadInt32Arg(ctx, 2, 1));
                int max = Math.Max(min, ReadInt32Arg(ctx, 3, min));
                LuaValue ex = ctx.ArgumentCount > 4 ? ctx.GetArgument(4) : LuaValue.Nil;
                LuaValue[] extra = SliceArgs(ctx, 5);
                EgoGroup candidates = await CollectFilteredAsync(player, CardLocation.MonsterZone, 0, f, ex, extra, requireTargetable: false, ct);
                IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(player, [.. candidates], min, max, cancelable: false, null, ct);
                return ctx.Return(ToLuaProxy(new EgoGroup(chosen)));
            });

            // Duel.CheckReleaseGroupEx(player, f, count, reason, use_hand, ex, ...) 及旧 5 参兼容
            duelTbl["CheckReleaseGroupEx"] = new LuaFunction(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                LuaValue f = ctx.ArgumentCount > 1 ? ctx.GetArgument(1) : LuaValue.Nil;
                int count = Math.Max(1, ReadInt32Arg(ctx, 2, 1));
                bool modernSig = ctx.ArgumentCount >= 5 && ctx.GetArgument(3).Type == LuaValueType.Number && ctx.GetArgument(4).Type == LuaValueType.Boolean;
                bool useHand = !modernSig || ctx.GetArgument(4).ToBoolean();
                LuaValue ex = modernSig
                    ? (ctx.ArgumentCount > 5 ? ctx.GetArgument(5) : LuaValue.Nil)
                    : (ctx.ArgumentCount > 3 ? ctx.GetArgument(3) : LuaValue.Nil);
                LuaValue[] extra = SliceArgs(ctx, modernSig ? 6 : 4);
                CardLocation locs = useHand ? (CardLocation.MonsterZone | CardLocation.Hand) : CardLocation.MonsterZone;
                EgoGroup res = await CollectFilteredAsync(player, locs, 0, f, ex, extra, requireTargetable: false, ct);
                return ctx.Return(res.Count >= count);
            });

            // Duel.SelectReleaseGroupEx(player, f, min, max, reason, use_hand, ex, ...) 及旧 6 参兼容
            duelTbl["SelectReleaseGroupEx"] = new LuaFunction(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                LuaValue f = ctx.ArgumentCount > 1 ? ctx.GetArgument(1) : LuaValue.Nil;
                int min = Math.Max(1, ReadInt32Arg(ctx, 2, 1));
                int max = Math.Max(min, ReadInt32Arg(ctx, 3, min));
                bool modernSig = ctx.ArgumentCount >= 6 && ctx.GetArgument(4).Type == LuaValueType.Number && ctx.GetArgument(5).Type == LuaValueType.Boolean;
                bool useHand = !modernSig || ctx.GetArgument(5).ToBoolean();
                LuaValue ex = modernSig
                    ? (ctx.ArgumentCount > 6 ? ctx.GetArgument(6) : LuaValue.Nil)
                    : (ctx.ArgumentCount > 4 ? ctx.GetArgument(4) : LuaValue.Nil);
                LuaValue[] extra = SliceArgs(ctx, modernSig ? 7 : 5);
                CardLocation locs = useHand ? (CardLocation.MonsterZone | CardLocation.Hand) : CardLocation.MonsterZone;
                EgoGroup candidates = await CollectFilteredAsync(player, locs, 0, f, ex, extra, requireTargetable: false, ct);
                IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(player, [.. candidates], min, max, cancelable: false, null, ct);
                return ctx.Return(ToLuaProxy(new EgoGroup(chosen)));
            });

            // 官方语义：Duel.IsPlayerAffectedByEffect(player, code) 返回命中的 Effect 对象（非 bool）或 nil
            duelTbl["IsPlayerAffectedByEffect"] = new LuaFunction((ctx, _) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                EgoEffectCode code = (EgoEffectCode)ReadUInt32Arg(ctx, 1);
                EgoEffect? eff = _duel.GetPlayerEffect(player, code);
                return new(eff is not null ? ctx.Return(ToLuaProxy(eff)) : ctx.Return(LuaValue.Nil));
            });

            // 官方语义：Duel.GetFirstTarget() 将当前连锁项全部已取对象以多返回值形式返回（支持 local tc1, tc2 = Duel.GetFirstTarget()）
            duelTbl["GetFirstTarget"] = new LuaFunction((ctx, _) =>
            {
                EgoChainLink? link = _duel.Chains.ActiveContextLink;
                if (link is null || link.Context.Targets.Count == 0)
                    return new(ctx.Return(LuaValue.Nil));
                EgoGroup targets = link.Context.Targets;
                LuaValue[] results = new LuaValue[targets.Count];
                for (int i = 0; i < targets.Count; i++)
                    results[i] = ToLuaProxy(targets[i]);
                return new(ReturnMultiple(ctx, results));
            });

            // 官方语义：Duel.GetOperationInfo(chainc, category) -> (exists, targets, count, targetPlayer, targetParam)
            duelTbl["GetOperationInfo"] = new LuaFunction((ctx, _) =>
            {
                int chainc = ReadInt32Arg(ctx, 0);
                ulong category = (ulong)ReadUInt32Arg(ctx, 1);
                EgoChainLink? link = _duel.Chains.GetChainLink(chainc);
                if (link is not null)
                {
                    for (int i = 0; i < link.OperationInfos.Count; i++)
                    {
                        EgoOperationInfo op = link.OperationInfos[i];
                        if ((op.Category & category) != 0)
                        {
                            LuaValue tgVal = op.Targets is not null ? ToLuaProxy(op.Targets.Clone()) : LuaValue.Nil;
                            return new(ReturnMultiple(ctx, [true, tgVal, (double)op.TargetCount, (double)op.TargetPlayer, (double)op.TargetParam]));
                        }
                    }
                }
                return new(ReturnMultiple(ctx, [false, LuaValue.Nil, 0.0, 0.0, 0.0]));
            });

            // 官方语义：Duel.AddCustomActivityCounter(counter_id, activity_type, filter) / Duel.GetCustomActivityCount
            duelTbl["AddCustomActivityCounter"] = new LuaFunction((ctx, _) =>
            {
                uint counterId = ReadUInt32Arg(ctx, 0);
                int activityType = ReadInt32Arg(ctx, 1);
                LuaValue filterVal = ctx.ArgumentCount > 2 ? ctx.GetArgument(2) : LuaValue.Nil;
                Func<EgoCard, bool>? filterFn = null;
                if (filterVal.TryRead<LuaFunction>(out LuaFunction luaFn))
                {
                    filterFn = card =>
                    {
                        try
                        {
                            LuaValue[] r = state.CallAsync(luaFn, [ToLuaProxy(card)]).AsTask().GetAwaiter().GetResult();
                            return r.Length > 0 && r[0].ToBoolean();
                        }
                        catch
                        {
                            return true;
                        }
                    };
                }
                _duel.RegisterCustomActivityCounter(counterId, activityType, filterFn);
                return new(ctx.Return());
            });

            duelTbl["GetCustomActivityCount"] = new LuaFunction((ctx, _) =>
            {
                uint counterId = ReadUInt32Arg(ctx, 0);
                int player = ReadInt32Arg(ctx, 1);
                int activityType = ReadInt32Arg(ctx, 2);
                return new(ctx.Return((double)_duel.GetCustomActivityCount(counterId, player, activityType)));
            });

            // 官方语义：Duel.SelectFusionMaterial(player, fc, mg, gc, chkf)
            duelTbl["SelectFusionMaterial"] = new LuaFunction(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(1)) is not EgoCard fc)
                    return ctx.Return(ToLuaProxy(new EgoGroup()));

                LuaValue mgVal = ctx.ArgumentCount > 2 ? ctx.GetArgument(2) : LuaValue.Nil;
                LuaValue gcVal = ctx.ArgumentCount > 3 ? ctx.GetArgument(3) : LuaValue.Nil;
                double chkf = ctx.ArgumentCount > 4 ? ReadInt32Arg(ctx, 4, 0xFF) : 0xFF;

                EgoEffect? matEff = null;
                for (int i = 0; i < fc.Effects.Count; i++)
                {
                    if (fc.Effects[i].IsActive && fc.Effects[i].Code == EgoEffectCode.FusionMaterial)
                    {
                        matEff = fc.Effects[i];
                        break;
                    }
                }
                if (matEff?.RawOperation is LuaFunction opFn)
                {
                    try
                    {
                        _duel.LuaBridge.DuelSetFusionMaterial(null);
                        _ = await state.CallAsync(opFn, [ToLuaProxy(matEff), (double)player, mgVal, 0.0, 0.0, LuaValue.Nil, 0.0, 0.0, gcVal, chkf], ct);
                        return ctx.Return(ToLuaProxy(_duel.LuaBridge.GrabFusionMaterials()));
                    }
                    catch
                    {
                        // 回退到基础选卡
                    }
                }

                List<EgoCard> pool = UnwrapLuaValue(mgVal) is EgoGroup mg ? [.. mg] : [.. _duel.LuaBridge.DuelGetFusionMaterial(player)];
                int min = Math.Min(pool.Count, 2);
                IReadOnlyList<EgoCard> chosen = min > 0
                    ? await _duel.SelectCardsAsync(player, pool, min, min, cancelable: false, null, ct)
                    : [];
                return ctx.Return(ToLuaProxy(new EgoGroup(chosen)));
            });

            // 官方语义：Duel.SelectTunerMaterial(player, sc, tuner, f1, f2, minc, maxc, mg)
            duelTbl["SelectTunerMaterial"] = new LuaFunction(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                EgoCard? sc = ctx.ArgumentCount > 1 ? UnwrapLuaValue(ctx.GetArgument(1)) as EgoCard : null;
                EgoCard? tuner = ctx.ArgumentCount > 2 ? UnwrapLuaValue(ctx.GetArgument(2)) as EgoCard : null;
                LuaValue f2 = ctx.ArgumentCount > 4 ? ctx.GetArgument(4) : LuaValue.Nil;
                int minc = Math.Max(1, ReadInt32Arg(ctx, 5, 1));
                int maxc = Math.Max(minc, ReadInt32Arg(ctx, 6, minc));
                List<EgoCard> rawPool = ctx.ArgumentCount > 7 && UnwrapLuaValue(ctx.GetArgument(7)) is EgoGroup mg
                    ? [.. mg]
                    : [.. _duel.LuaBridge.DuelGetSynchroMaterial(player)];
                List<EgoCard> pool = [];
                foreach (EgoCard c in rawPool)
                {
                    if (!ReferenceEquals(c, tuner) && await EvalFilterAsync(f2, c, [], ct))
                        pool.Add(c);
                }
                _ = sc;
                IReadOnlyList<EgoCard> chosen = pool.Count >= minc
                    ? await _duel.SelectCardsAsync(player, pool, minc, Math.Min(pool.Count, maxc), cancelable: true, null, ct)
                    : [];
                EgoGroup res = new(chosen);
                if (tuner is not null)
                    res.AddCard(tuner);
                return ctx.Return(ToLuaProxy(res));
            });

            // 官方语义：Duel.CheckEvent(ev, get_info)
            duelTbl["CheckEvent"] = new LuaFunction((ctx, _) =>
            {
                EgoEffectCode ev = (EgoEffectCode)ReadUInt32Arg(ctx, 0);
                bool getInfo = ctx.ArgumentCount > 1 && ctx.GetArgument(1).ToBoolean();
                EgoChainLink? active = _duel.Chains.ActiveContextLink;
                bool matched = active is not null && active.Effect.Code == ev;
                if (!getInfo)
                    return new(ctx.Return(matched));
                if (!matched || active is null)
                    return new(ReturnMultiple(ctx, [false, LuaValue.Nil, 0.0, 0.0, LuaValue.Nil, 0.0, 0.0]));
                LuaValue egVal = active.Context.EventGroup is not null ? ToLuaProxy(active.Context.EventGroup) : LuaValue.Nil;
                LuaValue reVal = active.Context.ReasonEffect is not null ? ToLuaProxy(active.Context.ReasonEffect) : LuaValue.Nil;
                return new(ReturnMultiple(ctx, [true, egVal, (double)active.Context.EventPlayer, (double)active.Context.EventValue, reVal, (double)(uint)active.Context.Reason, (double)active.Context.ReasonPlayer]));
            });

            // 官方语义：Duel.AnnounceCard(player, ...) -> 返回合法宣告卡密（暂选己方或对方卡库/场上代表卡）
            duelTbl["AnnounceCard"] = new LuaFunction((ctx, _) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                EgoPlayerField pf = _duel.GetPlayerField(1 - player);
                uint code = pf.MainDeck.FirstOrDefault()?.OriginalCode ?? _duel.GetPlayerField(player).MainDeck.FirstOrDefault()?.OriginalCode ?? 0U;
                return new(ctx.Return((double)code));
            });

            // 官方语义：Duel.GetTargetCount(f, player, s, o, ex, ...)
            duelTbl["GetTargetCount"] = new LuaFunction(async (ctx, ct) =>
            {
                LuaValue f = ctx.ArgumentCount > 0 ? ctx.GetArgument(0) : LuaValue.Nil;
                int player = ReadInt32Arg(ctx, 1);
                CardLocation selfLoc = (CardLocation)ReadInt32Arg(ctx, 2);
                CardLocation oppLoc = (CardLocation)ReadInt32Arg(ctx, 3);
                LuaValue ex = ctx.ArgumentCount > 4 ? ctx.GetArgument(4) : LuaValue.Nil;
                LuaValue[] extra = SliceArgs(ctx, 5);
                EgoGroup res = await CollectFilteredAsync(player, selfLoc, oppLoc, f, ex, extra, requireTargetable: true, ct);
                return ctx.Return((double)res.Count);
            });

            // 官方语义：Duel.GetSZoneCount(player, ignored) -> (count, freeZoneMask)
            duelTbl["GetSZoneCount"] = new LuaFunction((ctx, _) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                object? ignored = ctx.ArgumentCount > 1 ? UnwrapLuaValue(ctx.GetArgument(1)) : null;
                (int cnt, uint freeMask) = _duel.GetSZoneCount(player, ignored);
                return new(ctx.Return((double)cnt, (double)freeMask));
            });

            // 官方语义：Duel.GetChainEvent(chainc) -> (eg, ep, ev, re, r, rp)
            duelTbl["GetChainEvent"] = new LuaFunction((ctx, _) =>
            {
                int chainc = ReadInt32Arg(ctx, 0);
                EgoChainLink? link = _duel.Chains.GetChainLink(chainc);
                if (link is null)
                    return new(ctx.Return());
                LuaValue egVal = link.Context.EventGroup is not null ? ToLuaProxy(link.Context.EventGroup) : LuaValue.Nil;
                LuaValue reVal = link.Context.ReasonEffect is not null ? ToLuaProxy(link.Context.ReasonEffect) : LuaValue.Nil;
                return new(ReturnMultiple(ctx, [
                    egVal,
                    (double)link.Context.EventPlayer,
                    (double)link.Context.EventValue,
                    reVal,
                    (double)(uint)link.Context.Reason,
                    (double)link.Context.ReasonPlayer
                ]));
            });

            // 官方语义：Duel.GetBattleMonster(player) -> (selfBattleMon, oppBattleMon)
            duelTbl["GetBattleMonster"] = new LuaFunction((ctx, _) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                EgoCard? attacker = _duel.Battle.CurrentAttacker;
                EgoCard? defender = _duel.Battle.CurrentAttackTarget;
                LuaValue ResolveSide(int p)
                {
                    if (attacker is not null && attacker.Controller == p) return ToLuaProxy(attacker);
                    if (defender is not null && defender.Controller == p) return ToLuaProxy(defender);
                    return LuaValue.Nil;
                }
                return new(ctx.Return(ResolveSide(player), ResolveSide(1 - player)));
            });

            // 官方语义：Duel.SelectTribute(player, target, min, max, mg, toplayer)
            duelTbl["SelectTribute"] = new LuaFunction(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                EgoCard? target = ctx.ArgumentCount > 1 ? UnwrapLuaValue(ctx.GetArgument(1)) as EgoCard : null;
                int min = Math.Max(0, ReadInt32Arg(ctx, 2, 1));
                int max = Math.Max(min, ReadInt32Arg(ctx, 3, min));
                EgoGroup pool = ctx.ArgumentCount > 4 && UnwrapLuaValue(ctx.GetArgument(4)) is EgoGroup mg
                    ? mg
                    : (target is not null ? _duel.GetTributeGroup(target) : new EgoGroup());
                IReadOnlyList<EgoCard> chosen = pool.Count > 0 && max > 0
                    ? await _duel.SelectCardsAsync(player, [.. pool], Math.Min(min, pool.Count), Math.Min(max, pool.Count), cancelable: false, null, ct)
                    : [];
                return ctx.Return(ToLuaProxy(new EgoGroup(chosen)));
            });

            // 官方语义：Duel.RemoveOverlayCard(player, s, o, min, max, reason)
            duelTbl["RemoveOverlayCard"] = new LuaFunction(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                CardLocation s = (CardLocation)ReadInt32Arg(ctx, 1);
                CardLocation o = (CardLocation)ReadInt32Arg(ctx, 2);
                int min = Math.Max(1, ReadInt32Arg(ctx, 3, 1));
                int max = Math.Max(min, ReadInt32Arg(ctx, 4, min));
                EgoReason reason = (EgoReason)ReadUInt32Arg(ctx, 5, (uint)EgoReason.Cost);
                EgoGroup mats = _duel.GetOverlayGroup(player, s, o);
                if (mats.Count < min)
                    return ctx.Return(0.0);
                IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(player, [.. mats], min, Math.Min(max, mats.Count), cancelable: false, null, ct);
                int removed = 0;
                foreach (EgoCard c in chosen)
                    removed += _duel.SendToGrave(c, reason);
                return ctx.Return((double)removed);
            });

            // 官方语义：Duel.SelectPosition(player, card, positions)
            duelTbl["SelectPosition"] = new LuaFunction(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                EgoCard? card = ctx.ArgumentCount > 1 ? UnwrapLuaValue(ctx.GetArgument(1)) as EgoCard : null;
                CardPosition allowed = (CardPosition)ReadUInt32Arg(ctx, 2, (uint)CardPosition.FaceUpAttack);
                if (card is null)
                    return ctx.Return((double)(int)allowed);
                CardPosition chosen = await _duel.SelectPositionAsync(player, card, allowed, ct);
                return ctx.Return((double)(int)chosen);
            });

            // 官方语义：Duel.AnnounceLevel(player, min, max, ex1, ex2, ...) -> (level, index)
            duelTbl["AnnounceLevel"] = new LuaFunction(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                int min = ReadInt32Arg(ctx, 1, 1);
                int max = ReadInt32Arg(ctx, 2, 12);
                if (min > max) (min, max) = (max, min);
                HashSet<int> excluded = [];
                for (int i = 3; i < ctx.ArgumentCount; i++)
                {
                    if (ctx.GetArgument(i).Type == LuaValueType.Number)
                        excluded.Add(ReadInt32Arg(ctx, i));
                }
                List<int> levels = [];
                for (int lv = min; lv <= max; lv++)
                    if (!excluded.Contains(lv)) levels.Add(lv);
                if (levels.Count == 0)
                    return ctx.Return((double)min, 0.0);
                int idx = await _duel.SelectOptionAsync(player, [.. levels.Select(static l => l.ToString(CultureInfo.InvariantCulture))], null, ct);
                idx = Math.Clamp(idx, 0, levels.Count - 1);
                return ctx.Return((double)levels[idx], (double)idx);
            });

            // 官方语义：Duel.AnnounceNumber(player, n1, n2, ...) -> (number, index)
            duelTbl["AnnounceNumber"] = new LuaFunction(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                List<int> nums = [];
                for (int i = 1; i < ctx.ArgumentCount; i++)
                    nums.Add(ReadInt32Arg(ctx, i));
                if (nums.Count == 0)
                    return ctx.Return(0.0, 0.0);
                int idx = await _duel.SelectOptionAsync(player, [.. nums.Select(static n => n.ToString(CultureInfo.InvariantCulture))], null, ct);
                idx = Math.Clamp(idx, 0, nums.Count - 1);
                return ctx.Return((double)nums[idx], (double)idx);
            });

            // 官方语义：Duel.AnnounceType(player) -> 0/1/2 (Monster/Spell/Trap)
            duelTbl["AnnounceType"] = new LuaFunction(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                int idx = await _duel.SelectOptionAsync(player, ["70", "71", "72"], null, ct);
                return ctx.Return((double)Math.Clamp(idx, 0, 2));
            });

            // 官方语义：Duel.AnnounceCoin(player) -> 0/1
            duelTbl["AnnounceCoin"] = new LuaFunction(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                int idx = await _duel.SelectOptionAsync(player, ["60", "61"], null, ct);
                return ctx.Return((double)Math.Clamp(idx, 0, 1));
            });

            // 官方语义：Duel.GetCoinResult() / Duel.GetDiceResult() -> 多返回值
            duelTbl["GetCoinResult"] = new LuaFunction((ctx, _) =>
            {
                ReadOnlySpan<byte> res = _duel.GetLastCoinResults();
                if (res.Length == 0)
                    return new(ctx.Return());
                LuaValue[] vals = new LuaValue[res.Length];
                for (int i = 0; i < res.Length; i++)
                    vals[i] = (double)res[i];
                return new(ReturnMultiple(ctx, vals));
            });

            duelTbl["GetDiceResult"] = new LuaFunction((ctx, _) =>
            {
                ReadOnlySpan<byte> res = _duel.GetLastDiceResults();
                LuaValue[] vals = new LuaValue[5];
                for (int i = 0; i < 5; i++)
                    vals[i] = i < res.Length ? (double)res[i] : 0.0;
                return new(ReturnMultiple(ctx, vals));
            });

            // 官方语义：Duel.SetCoinResult(...) / Duel.SetDiceResult(...) 变参覆盖
            duelTbl["SetCoinResult"] = new LuaFunction((ctx, _) =>
            {
                int[] vals = new int[ctx.ArgumentCount];
                for (int i = 0; i < ctx.ArgumentCount; i++)
                    vals[i] = ReadInt32Arg(ctx, i);
                _duel.SetCoinResults(vals);
                return new(ctx.Return());
            });

            duelTbl["SetDiceResult"] = new LuaFunction((ctx, _) =>
            {
                int[] vals = new int[ctx.ArgumentCount];
                for (int i = 0; i < ctx.ArgumentCount; i++)
                    vals[i] = ReadInt32Arg(ctx, i, 1);
                _duel.SetDiceResults(vals);
                return new(ctx.Return());
            });

            // 官方语义：Duel.ChangeChainOperation(chainc, opFn)
            duelTbl["ChangeChainOperation"] = new LuaFunction((ctx, _) =>
            {
                int chainc = ReadInt32Arg(ctx, 0);
                if (ctx.ArgumentCount >= 2 && ctx.GetArgument(1).TryRead<LuaFunction>(out LuaFunction opFn))
                    _duel.Chains.ChangeChainOperation(chainc, null, BindAsyncOperation(opFn), opFn);
                return new(ctx.Return());
            });
        }

        // ===== Group 带过滤回调、变长参数与协程挂起接口 =====

        if (groupTbl is not null)
        {
            // Group.FromCards(c1, c2, ...)
            groupTbl["FromCards"] = new LuaFunction((ctx, _) =>
            {
                EgoGroup g = new();
                for (int i = 0; i < ctx.ArgumentCount; i++)
                {
                    object? item = UnwrapLuaValue(ctx.GetArgument(i));
                    if (item is EgoCard c)
                        g.AddCard(c);
                    else if (item is EgoGroup sub)
                        g.Merge(sub);
                }
                return new(ctx.Return(ToLuaProxy(g)));
            });

            // Group.Filter(g, f, ex, ...)
            groupTbl["Filter"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(ToLuaProxy(new EgoGroup()));
                LuaValue f = ctx.ArgumentCount > 1 ? ctx.GetArgument(1) : LuaValue.Nil;
                LuaValue ex = ctx.ArgumentCount > 2 ? ctx.GetArgument(2) : LuaValue.Nil;
                LuaValue[] extra = SliceArgs(ctx, 3);
                EgoGroup res = new();
                foreach (EgoCard c in grp)
                {
                    if (!IsExcluded(c, ex) && await EvalFilterAsync(f, c, extra, ct))
                        res.AddCard(c);
                }
                return ctx.Return(ToLuaProxy(res));
            });

            // Group.FilterCount(g, f, ex, ...)
            groupTbl["FilterCount"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(0.0);
                LuaValue f = ctx.ArgumentCount > 1 ? ctx.GetArgument(1) : LuaValue.Nil;
                LuaValue ex = ctx.ArgumentCount > 2 ? ctx.GetArgument(2) : LuaValue.Nil;
                LuaValue[] extra = SliceArgs(ctx, 3);
                int count = 0;
                foreach (EgoCard c in grp)
                {
                    if (!IsExcluded(c, ex) && await EvalFilterAsync(f, c, extra, ct))
                        count++;
                }
                return ctx.Return((double)count);
            });

            // Group.IsExists(g, f, count, ex, ...)
            groupTbl["IsExists"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(false);
                LuaValue f = ctx.ArgumentCount > 1 ? ctx.GetArgument(1) : LuaValue.Nil;
                int minCount = Math.Max(1, ReadInt32Arg(ctx, 2, 1));
                LuaValue ex = ctx.ArgumentCount > 3 ? ctx.GetArgument(3) : LuaValue.Nil;
                LuaValue[] extra = SliceArgs(ctx, 4);
                int found = 0;
                foreach (EgoCard c in grp)
                {
                    if (!IsExcluded(c, ex) && await EvalFilterAsync(f, c, extra, ct))
                    {
                        if (++found >= minCount)
                            return ctx.Return(true);
                    }
                }
                return ctx.Return(false);
            });

            // Group.SearchCard(g, f, ...)
            groupTbl["SearchCard"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(LuaValue.Nil);
                LuaValue f = ctx.ArgumentCount > 1 ? ctx.GetArgument(1) : LuaValue.Nil;
                LuaValue[] extra = SliceArgs(ctx, 2);
                foreach (EgoCard c in grp)
                {
                    if (await EvalFilterAsync(f, c, extra, ct))
                        return ctx.Return(ToLuaProxy(c));
                }
                return ctx.Return(LuaValue.Nil);
            });

            // Group.ForEach(g, f)
            groupTbl["ForEach"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 2 ||
                    UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp ||
                    !ctx.GetArgument(1).TryRead<LuaFunction>(out LuaFunction fn))
                {
                    return ctx.Return();
                }

                foreach (EgoCard c in grp.ToList())
                    _ = await state.CallAsync(fn, [ToLuaProxy(c)], ct);
                return ctx.Return();
            });

            // Group.Select(g, player, min, max, ex)
            groupTbl["Select"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(ToLuaProxy(new EgoGroup()));
                int player = ReadInt32Arg(ctx, 1);
                int min = ReadInt32Arg(ctx, 2, 1);
                int max = ReadInt32Arg(ctx, 3, min);
                LuaValue ex = ctx.ArgumentCount > 4 ? ctx.GetArgument(4) : LuaValue.Nil;

                List<EgoCard> pool = [.. grp.Where(c => !IsExcluded(c, ex))];
                IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(player, pool, min, max, cancelable: false, null, ct);
                return ctx.Return(ToLuaProxy(new EgoGroup(chosen)));
            });

            // Group.FilterSelect(g, player, f, min, max, ex, ...)
            groupTbl["FilterSelect"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(ToLuaProxy(new EgoGroup()));
                int player = ReadInt32Arg(ctx, 1);
                LuaValue f = ctx.ArgumentCount > 2 ? ctx.GetArgument(2) : LuaValue.Nil;
                int min = ReadInt32Arg(ctx, 3, 1);
                int max = ReadInt32Arg(ctx, 4, min);
                LuaValue ex = ctx.ArgumentCount > 5 ? ctx.GetArgument(5) : LuaValue.Nil;
                LuaValue[] extra = SliceArgs(ctx, 6);

                List<EgoCard> pool = [];
                foreach (EgoCard c in grp)
                {
                    if (!IsExcluded(c, ex) && await EvalFilterAsync(f, c, extra, ct))
                        pool.Add(c);
                }

                IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(player, pool, min, max, cancelable: false, null, ct);
                return ctx.Return(ToLuaProxy(new EgoGroup(chosen)));
            });

            // Group.SelectUnselect(g, cg, player, finish, cancelable, min, max)
            groupTbl["SelectUnselect"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(LuaValue.Nil);
                int player = ReadInt32Arg(ctx, 2);
                bool cancelable = ctx.ArgumentCount > 3 && ctx.GetArgument(3).ToBoolean() ||
                                  (ctx.ArgumentCount > 4 && ctx.GetArgument(4).ToBoolean());
                IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(player, [.. grp], 1, 1, cancelable, null, ct);
                return chosen.Count > 0 ? ctx.Return(ToLuaProxy(chosen[0])) : ctx.Return(LuaValue.Nil);
            });

            // Group.GetSum(g, f, ...)
            groupTbl["GetSum"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(0.0);
                LuaValue f = ctx.GetArgument(1);
                LuaValue[] extra = SliceArgs(ctx, 2);
                double sum = 0.0;
                foreach (EgoCard c in grp)
                    sum += await EvalNumericSelectorAsync(f, c, extra, ct);
                return ctx.Return(sum);
            });

            // Group.GetClassCount(g, f, ...)
            groupTbl["GetClassCount"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(0.0);
                LuaValue f = ctx.GetArgument(1);
                LuaValue[] extra = SliceArgs(ctx, 2);
                HashSet<double> distinct = [];
                foreach (EgoCard c in grp)
                    distinct.Add(await EvalNumericSelectorAsync(f, c, extra, ct));
                return ctx.Return((double)distinct.Count);
            });

            // Group.GetMinGroup / Group.GetMaxGroup -> (subGroup, extremeVal)
            groupTbl["GetMinGroup"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp || grp.Count == 0)
                    return ctx.Return(ToLuaProxy(new EgoGroup()), 0.0);
                LuaValue f = ctx.GetArgument(1);
                LuaValue[] extra = SliceArgs(ctx, 2);
                double minVal = double.PositiveInfinity;
                EgoGroup best = new();
                foreach (EgoCard c in grp)
                {
                    double v = await EvalNumericSelectorAsync(f, c, extra, ct);
                    if (v < minVal)
                    {
                        minVal = v;
                        best.Clear();
                        best.AddCard(c);
                    }
                    else if (v == minVal)
                    {
                        best.AddCard(c);
                    }
                }
                return ctx.Return(ToLuaProxy(best), double.IsInfinity(minVal) ? 0.0 : minVal);
            });

            groupTbl["GetMaxGroup"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp || grp.Count == 0)
                    return ctx.Return(ToLuaProxy(new EgoGroup()), 0.0);
                LuaValue f = ctx.GetArgument(1);
                LuaValue[] extra = SliceArgs(ctx, 2);
                double maxVal = double.NegativeInfinity;
                EgoGroup best = new();
                foreach (EgoCard c in grp)
                {
                    double v = await EvalNumericSelectorAsync(f, c, extra, ct);
                    if (v > maxVal)
                    {
                        maxVal = v;
                        best.Clear();
                        best.AddCard(c);
                    }
                    else if (v == maxVal)
                    {
                        best.AddCard(c);
                    }
                }
                return ctx.Return(ToLuaProxy(best), double.IsInfinity(maxVal) ? 0.0 : maxVal);
            });

            // Group.CheckSubGroup(g, f, min, max, ...)
            groupTbl["CheckSubGroup"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(false);
                LuaValue f = ctx.GetArgument(1);
                int min = Math.Max(1, ReadInt32Arg(ctx, 2, 1));
                int max = Math.Max(min, ReadInt32Arg(ctx, 3, min));
                if (grp.Count < min)
                    return ctx.Return(false);
                if (f.Type == LuaValueType.Nil || !f.TryRead<LuaFunction>(out LuaFunction fn))
                    return ctx.Return(true);

                LuaValue[] extra = SliceArgs(ctx, 4);
                EgoCard[] cards = [.. grp];
                bool found = await CheckSubGroupRecursiveAsync(state, fn, cards, 0, min, Math.Min(max, cards.Length), new List<EgoCard>(max), extra, ct);
                return ctx.Return(found);
            });

            // Group.SelectSubGroup(g, player, f, cancelable, min, max, ...)
            groupTbl["SelectSubGroup"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(ToLuaProxy(new EgoGroup()));
                int player = ReadInt32Arg(ctx, 1);
                bool cancelable = ctx.ArgumentCount > 3 && ctx.GetArgument(3).ToBoolean();
                int min = Math.Max(1, ReadInt32Arg(ctx, 4, 1));
                int max = Math.Max(min, ReadInt32Arg(ctx, 5, min));
                IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(player, [.. grp], min, max, cancelable, null, ct);
                return ctx.Return(ToLuaProxy(new EgoGroup(chosen)));
            });

            // Group.Match(g, f, ex, ...) -> 原地过滤并返回 g（EDOPro 链式风格）
            groupTbl["Match"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(ToLuaProxy(new EgoGroup()));
                LuaValue f = ctx.ArgumentCount > 1 ? ctx.GetArgument(1) : LuaValue.Nil;
                LuaValue ex = ctx.ArgumentCount > 2 ? ctx.GetArgument(2) : LuaValue.Nil;
                LuaValue[] extra = SliceArgs(ctx, 3);
                List<EgoCard> kept = [];
                foreach (EgoCard c in grp)
                {
                    if (!IsExcluded(c, ex) && await EvalFilterAsync(f, c, extra, ct))
                        kept.Add(c);
                }
                grp.Clear();
                foreach (EgoCard c in kept)
                    grp.AddCard(c);
                return ctx.Return(ctx.GetArgument(0));
            });

            // Group.Split(g, f, ex, ...) -> (matchingGroup, remainingGroup)
            groupTbl["Split"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(ToLuaProxy(new EgoGroup()), ToLuaProxy(new EgoGroup()));
                LuaValue f = ctx.ArgumentCount > 1 ? ctx.GetArgument(1) : LuaValue.Nil;
                LuaValue ex = ctx.ArgumentCount > 2 ? ctx.GetArgument(2) : LuaValue.Nil;
                LuaValue[] extra = SliceArgs(ctx, 3);
                EgoGroup matching = new();
                EgoGroup remaining = new();
                foreach (EgoCard c in grp)
                {
                    if (!IsExcluded(c, ex) && await EvalFilterAsync(f, c, extra, ct))
                        matching.AddCard(c);
                    else
                        remaining.AddCard(c);
                }
                return ctx.Return(ToLuaProxy(matching), ToLuaProxy(remaining));
            });

            // Group.GetBinClassCount / GetBitwiseOr / GetBitwiseAnd（64 位位掩码操作）
            groupTbl["GetBinClassCount"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(0.0);
                LuaValue f = ctx.GetArgument(1);
                LuaValue[] extra = SliceArgs(ctx, 2);
                ulong mask = 0UL;
                foreach (EgoCard c in grp)
                    mask |= unchecked((ulong)(long)await EvalNumericSelectorAsync(f, c, extra, ct));
                return ctx.Return((double)System.Numerics.BitOperations.PopCount(mask));
            });

            groupTbl["GetBitwiseOr"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(0.0);
                LuaValue f = ctx.GetArgument(1);
                LuaValue[] extra = SliceArgs(ctx, 2);
                ulong mask = 0UL;
                foreach (EgoCard c in grp)
                    mask |= unchecked((ulong)(long)await EvalNumericSelectorAsync(f, c, extra, ct));
                return ctx.Return((double)mask);
            });

            groupTbl["GetBitwiseAnd"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp || grp.Count == 0)
                    return ctx.Return(0.0);
                LuaValue f = ctx.GetArgument(1);
                LuaValue[] extra = SliceArgs(ctx, 2);
                ulong mask = unchecked((ulong)(long)await EvalNumericSelectorAsync(f, grp[0], extra, ct));
                for (int i = 1; i < grp.Count; i++)
                    mask &= unchecked((ulong)(long)await EvalNumericSelectorAsync(f, grp[i], extra, ct));
                return ctx.Return((double)mask);
            });

            // Group.CheckWithSumEqual(g, f, acc, min, max, ...) -> (found, shouldContinue)（对齐 EDOPro 双返回值剪枝语义）
            groupTbl["CheckWithSumEqual"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 3 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(false, false);
                LuaValue f = ctx.GetArgument(1);
                int targetSum = ReadInt32Arg(ctx, 2);
                int min = ReadInt32Arg(ctx, 3, 1);
                int max = ReadInt32Arg(ctx, 4, 99);
                LuaValue[] extra = SliceArgs(ctx, 5);
                Dictionary<EgoCard, (int, int)> vals = new(ReferenceEqualityComparer.Instance);
                foreach (EgoCard c in grp)
                {
                    int v1 = (int)await EvalNumericSelectorAsync(f, c, extra, ct);
                    vals[c] = (v1 & 0xFFFF, (v1 >> 16) & 0xFFFF);
                }
                (bool found, bool shouldContinue) = grp.CheckWithSumEqual(c => vals[c], targetSum, min, max);
                return ctx.Return(found, shouldContinue);
            });

            // Group.CheckWithSumGreater(g, f, acc, ...) -> (found, shouldContinue)
            groupTbl["CheckWithSumGreater"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 3 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(false, false);
                LuaValue f = ctx.GetArgument(1);
                int targetSum = ReadInt32Arg(ctx, 2);
                LuaValue[] extra = SliceArgs(ctx, 3);
                Dictionary<EgoCard, (int, int)> vals = new(ReferenceEqualityComparer.Instance);
                foreach (EgoCard c in grp)
                {
                    int v1 = (int)await EvalNumericSelectorAsync(f, c, extra, ct);
                    vals[c] = (v1 & 0xFFFF, (v1 >> 16) & 0xFFFF);
                }
                (bool found, bool shouldContinue) = grp.CheckWithSumGreater(c => vals[c], targetSum);
                return ctx.Return(found, shouldContinue);
            });

            // Group.CancelableSelect(g, player, min, max, ex)
            groupTbl["CancelableSelect"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(LuaValue.Nil);
                int player = ReadInt32Arg(ctx, 1);
                int min = ReadInt32Arg(ctx, 2, 1);
                int max = ReadInt32Arg(ctx, 3, min);
                LuaValue ex = ctx.ArgumentCount > 4 ? ctx.GetArgument(4) : LuaValue.Nil;
                List<EgoCard> pool = [.. grp.Where(c => !IsExcluded(c, ex))];
                IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(player, pool, min, max, cancelable: true, null, ct);
                return chosen.Count == 0 ? ctx.Return(LuaValue.Nil) : ctx.Return(ToLuaProxy(new EgoGroup(chosen)));
            });

            // Group.CheckSubGroupEach(g, checks, goal, ...)
            groupTbl["CheckSubGroupEach"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 2 ||
                    UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp ||
                    !ctx.GetArgument(1).TryRead<LuaTable>(out LuaTable checksTbl))
                {
                    return ctx.Return(false);
                }
                List<LuaFunction> checks = [];
                for (int idx = 1; ; idx++)
                {
                    LuaValue fnVal = checksTbl[idx];
                    if (fnVal.Type == LuaValueType.Nil)
                        break;
                    if (fnVal.TryRead<LuaFunction>(out LuaFunction fn))
                        checks.Add(fn);
                }
                if (checks.Count == 0 || grp.Count < checks.Count)
                    return ctx.Return(false);
                LuaValue goalVal = ctx.ArgumentCount > 2 ? ctx.GetArgument(2) : LuaValue.Nil;
                LuaValue[] extra = SliceArgs(ctx, 3);
                EgoCard[] cards = [.. grp];
                List<EgoCard> picked = new(checks.Count);
                HashSet<EgoCard> used = new(ReferenceEqualityComparer.Instance);
                bool ok = await CheckSubGroupEachRecursiveAsync(state, checks, 0, cards, used, picked, goalVal, extra, ct);
                return ctx.Return(ok);
            });

            // Group.SelectSubGroupEach(g, player, checks, cancelable, goal, ...)
            groupTbl["SelectSubGroupEach"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 3 ||
                    UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp ||
                    !ctx.GetArgument(2).TryRead<LuaTable>(out LuaTable checksTbl))
                {
                    return ctx.Return(LuaValue.Nil);
                }
                int player = ReadInt32Arg(ctx, 1);
                List<LuaFunction> checks = [];
                for (int idx = 1; ; idx++)
                {
                    LuaValue fnVal = checksTbl[idx];
                    if (fnVal.Type == LuaValueType.Nil)
                        break;
                    if (fnVal.TryRead<LuaFunction>(out LuaFunction fn))
                        checks.Add(fn);
                }
                if (checks.Count == 0 || grp.Count < checks.Count)
                    return ctx.Return(LuaValue.Nil);
                bool cancelable = ctx.ArgumentCount > 3 && ctx.GetArgument(3).ToBoolean();
                LuaValue goalVal = ctx.ArgumentCount > 4 ? ctx.GetArgument(4) : LuaValue.Nil;
                LuaValue[] extra = SliceArgs(ctx, 5);
                EgoCard[] cards = [.. grp];
                List<EgoCard> picked = new(checks.Count);
                HashSet<EgoCard> used = new(ReferenceEqualityComparer.Instance);
                if (!await CheckSubGroupEachRecursiveAsync(state, checks, 0, cards, used, picked, goalVal, extra, ct))
                    return ctx.Return(LuaValue.Nil);
                IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(player, [.. grp], checks.Count, checks.Count, cancelable, null, ct);
                return chosen.Count == 0 ? ctx.Return(LuaValue.Nil) : ctx.Return(ToLuaProxy(new EgoGroup(chosen)));
            });

            // Group.Remove(g, f, ex, ...) -> 原地剔除符合条件的卡片
            groupTbl["Remove"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return();
                LuaValue f = ctx.GetArgument(1);
                LuaValue ex = ctx.ArgumentCount > 2 ? ctx.GetArgument(2) : LuaValue.Nil;
                LuaValue[] extra = SliceArgs(ctx, 3);
                List<EgoCard> toRemove = [];
                foreach (EgoCard c in grp)
                {
                    if (!IsExcluded(c, ex) && await EvalFilterAsync(f, c, extra, ct))
                        toRemove.Add(c);
                }
                for (int i = 0; i < toRemove.Count; i++)
                    grp.RemoveCard(toRemove[i]);
                return ctx.Return();
            });

            // Group.SelectWithSumEqual(g, player, f, acc, min, max, ...)
            groupTbl["SelectWithSumEqual"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 4 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(ToLuaProxy(new EgoGroup()));
                int player = ReadInt32Arg(ctx, 1);
                LuaValue f = ctx.GetArgument(2);
                int targetSum = ReadInt32Arg(ctx, 3);
                int min = Math.Max(1, ReadInt32Arg(ctx, 4, 1));
                int max = Math.Max(min, ReadInt32Arg(ctx, 5, 99));
                LuaValue[] extra = SliceArgs(ctx, 6);

                EgoCard[] cards = [.. grp];
                (int V1, int V2)[] vals = new (int, int)[cards.Length];
                for (int i = 0; i < cards.Length; i++)
                {
                    int raw = (int)await EvalNumericSelectorAsync(f, cards[i], extra, ct);
                    vals[i] = (raw & 0xFFFF, (raw >> 16) & 0xFFFF);
                }

                List<EgoCard> solution = [];
                if (TryFindSumEqualSubset(cards, vals, 0, targetSum, min, Math.Min(max, cards.Length), solution))
                    return ctx.Return(ToLuaProxy(new EgoGroup(solution)));

                IReadOnlyList<EgoCard> fallback = await _duel.SelectCardsAsync(player, cards, Math.Min(min, cards.Length), Math.Min(max, cards.Length), cancelable: false, null, ct);
                return ctx.Return(ToLuaProxy(new EgoGroup(fallback)));
            });

            // Group.SelectWithSumGreater(g, player, f, acc, ...)
            groupTbl["SelectWithSumGreater"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 4 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(ToLuaProxy(new EgoGroup()));
                int player = ReadInt32Arg(ctx, 1);
                LuaValue f = ctx.GetArgument(2);
                int targetSum = ReadInt32Arg(ctx, 3);
                LuaValue[] extra = SliceArgs(ctx, 4);

                EgoCard[] cards = [.. grp];
                int[] vals = new int[cards.Length];
                for (int i = 0; i < cards.Length; i++)
                {
                    int raw = (int)await EvalNumericSelectorAsync(f, cards[i], extra, ct);
                    vals[i] = Math.Max(raw & 0xFFFF, (raw >> 16) & 0xFFFF);
                }

                List<EgoCard> picked = [];
                int acc = 0;
                for (int i = 0; i < cards.Length; i++)
                {
                    if (vals[i] <= 0) continue;
                    picked.Add(cards[i]);
                    acc += vals[i];
                    if (acc >= targetSum)
                        return ctx.Return(ToLuaProxy(new EgoGroup(picked)));
                }
                IReadOnlyList<EgoCard> fallback = await _duel.SelectCardsAsync(player, cards, Math.Min(1, cards.Length), cards.Length, cancelable: false, null, ct);
                return ctx.Return(ToLuaProxy(new EgoGroup(fallback)));
            });
        }

        // ===== Effect EDOPro 扩展表参数支持（SetCountLimit / 变参 SetLabel / 多返回 GetLabel）=====
        if (_effectLibTable is LuaTable effectTbl)
        {
            effectTbl["SetLabel"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoEffect eff)
                    return new(ctx.Return());
                int count = Math.Max(0, ctx.ArgumentCount - 1);
                long[] labels = new long[count];
                for (int i = 0; i < count; i++)
                {
                    LuaValue v = ctx.GetArgument(1 + i);
                    labels[i] = v.Type == LuaValueType.Number && v.TryRead<double>(out double d) && double.IsFinite(d)
                        ? (long)d
                        : 0L;
                }
                eff.SetLabels(labels);
                return new(ctx.Return());
            });

            effectTbl["GetLabel"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoEffect eff)
                    return new(ctx.Return(0.0));
                if (eff.Labels.Count == 0)
                    return new(ctx.Return((double)eff.Label));
                LuaValue[] vals = new LuaValue[eff.Labels.Count];
                for (int i = 0; i < eff.Labels.Count; i++)
                    vals[i] = (double)eff.Labels[i];
                return new(ReturnMultiple(ctx, vals));
            });

            effectTbl["SetCountLimit"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoEffect eff)
                    return new(ctx.Return());
                int count = ReadInt32Arg(ctx, 1, 1);
                uint code = 0;
                byte hoptIndex = 0;
                if (ctx.ArgumentCount > 2)
                {
                    LuaValue codeArg = ctx.GetArgument(2);
                    if (codeArg.Type == LuaValueType.Table && codeArg.TryRead<LuaTable>(out LuaTable tbl))
                    {
                        if (tbl[1].TryRead<double>(out double cVal))
                            code = unchecked((uint)(long)cVal);
                        if (tbl[2].TryRead<double>(out double idxVal))
                            hoptIndex = unchecked((byte)(long)idxVal);
                    }
                    else
                    {
                        code = ReadUInt32Arg(ctx, 2);
                    }
                }
                uint flag = ReadUInt32Arg(ctx, 3);
                eff.SetCountLimit(count, code, flag, hoptIndex);
                return new(ctx.Return());
            });
        }
    }

    private static bool TryFindSumEqualSubset(
        EgoCard[] cards,
        (int V1, int V2)[] vals,
        int startIndex,
        int remaining,
        int min,
        int max,
        List<EgoCard> chosen)
    {
        if (remaining == 0 && chosen.Count >= min)
            return true;
        if (remaining < 0 || chosen.Count >= max || startIndex >= cards.Length)
            return false;

        int limit = Math.Min(cards.Length, startIndex + 24);
        for (int i = startIndex; i < limit; i++)
        {
            (int v1, int v2) = vals[i];
            if (v1 > 0 && v1 <= remaining)
            {
                chosen.Add(cards[i]);
                if (TryFindSumEqualSubset(cards, vals, i + 1, remaining - v1, min, max, chosen))
                    return true;
                chosen.RemoveAt(chosen.Count - 1);
            }
            if (v2 > 0 && v2 != v1 && v2 <= remaining)
            {
                chosen.Add(cards[i]);
                if (TryFindSumEqualSubset(cards, vals, i + 1, remaining - v2, min, max, chosen))
                    return true;
                chosen.RemoveAt(chosen.Count - 1);
            }
        }
        return false;
    }

    private static bool CanReachLevelSum(List<EgoCard> cards, int startIndex, int remainingLevel, int minCount, int maxCount, int picked)
    {
        if (remainingLevel == 0 && picked >= minCount)
            return true;
        if (remainingLevel <= 0 || picked >= maxCount || startIndex >= cards.Count)
            return false;

        for (int i = startIndex; i < cards.Count; i++)
        {
            int lv = (int)cards[i].GetLevel();
            if (lv <= 0 || lv > remainingLevel)
                continue;
            if (CanReachLevelSum(cards, i + 1, remainingLevel - lv, minCount, maxCount, picked + 1))
                return true;
        }
        return false;
    }

    private async ValueTask<bool> CheckSubGroupRecursiveAsync(
        LuaState state,
        LuaFunction predicate,
        EgoCard[] cards,
        int startIndex,
        int min,
        int max,
        List<EgoCard> current,
        LuaValue[] extraArgs,
        CancellationToken ct)
    {
        if (current.Count >= min)
        {
            LuaValue[] callArgs = new LuaValue[1 + extraArgs.Length];
            callArgs[0] = ToLuaProxy(new EgoGroup(current));
            for (int i = 0; i < extraArgs.Length; i++)
                callArgs[1 + i] = extraArgs[i];
            try
            {
                LuaValue[] res = await state.CallAsync(predicate, callArgs, ct);
                if (res.Length > 0 && res[0].ToBoolean())
                    return true;
            }
            catch
            {
                return false;
            }
        }

        if (current.Count >= max)
            return false;

        int maxBranch = Math.Min(cards.Length, startIndex + 24);
        for (int i = startIndex; i < maxBranch; i++)
        {
            current.Add(cards[i]);
            if (await CheckSubGroupRecursiveAsync(state, predicate, cards, i + 1, min, max, current, extraArgs, ct))
                return true;
            current.RemoveAt(current.Count - 1);
        }
        return false;
    }

    private async ValueTask<bool> CheckSubGroupEachRecursiveAsync(
        LuaState state,
        List<LuaFunction> checks,
        int checkIndex,
        EgoCard[] cards,
        HashSet<EgoCard> used,
        List<EgoCard> picked,
        LuaValue goalVal,
        LuaValue[] extraArgs,
        CancellationToken ct)
    {
        if (checkIndex >= checks.Count)
        {
            if (goalVal.Type == LuaValueType.Nil || !goalVal.TryRead<LuaFunction>(out LuaFunction goalFn))
                return true;
            LuaValue[] callArgs = new LuaValue[1 + extraArgs.Length];
            callArgs[0] = ToLuaProxy(new EgoGroup(picked));
            for (int i = 0; i < extraArgs.Length; i++)
                callArgs[1 + i] = extraArgs[i];
            try
            {
                LuaValue[] res = await state.CallAsync(goalFn, callArgs, ct);
                return res.Length > 0 && res[0].ToBoolean();
            }
            catch
            {
                return false;
            }
        }

        LuaFunction checkFn = checks[checkIndex];
        int limit = Math.Min(cards.Length, 24);
        for (int i = 0; i < limit; i++)
        {
            EgoCard c = cards[i];
            if (used.Contains(c))
                continue;
            bool match;
            try
            {
                LuaValue[] res = await state.CallAsync(checkFn, [ToLuaProxy(c)], ct);
                match = res.Length > 0 && res[0].ToBoolean();
            }
            catch
            {
                match = false;
            }
            if (!match)
                continue;

            used.Add(c);
            picked.Add(c);
            if (await CheckSubGroupEachRecursiveAsync(state, checks, checkIndex + 1, cards, used, picked, goalVal, extraArgs, ct))
                return true;
            picked.RemoveAt(picked.Count - 1);
            used.Remove(c);
        }
        return false;
    }

    private LuaValue ResolveChainInfoValue(EgoChainLink? link, EgoChainInfo info)
    {
        if (link is null)
            return LuaValue.Nil;

        return info switch
        {
            EgoChainInfo.ChainCount => (double)link.ChainNumber,
            EgoChainInfo.ChainId => (double)link.ChainId,
            EgoChainInfo.TriggeringEffect => ToLuaProxy(link.Effect),
            EgoChainInfo.TriggeringPlayer => (double)link.TriggerPlayer,
            EgoChainInfo.TriggeringController => (double)link.TriggerController,
            EgoChainInfo.TriggeringLocation => (double)(int)link.TriggerLocation,
            EgoChainInfo.TriggeringSequence => (double)link.TriggerSequence,
            EgoChainInfo.TriggeringPosition => (double)(int)link.TriggerPosition,
            EgoChainInfo.TriggeringCode => (double)link.TriggerCode,
            EgoChainInfo.TriggeringLevel => (double)link.Handler.GetLevel(),
            EgoChainInfo.TriggeringRank => (double)link.Handler.GetRank(),
            EgoChainInfo.TriggeringAttribute => (double)link.Handler.GetAttribute(),
            EgoChainInfo.TriggeringRace => (double)link.Handler.GetRace(),
            EgoChainInfo.TriggeringAttack => (double)link.Handler.GetAttack(),
            EgoChainInfo.TriggeringDefense => (double)link.Handler.GetDefense(),
            EgoChainInfo.TargetCards => ToLuaProxy(link.Context.Targets.Clone()),
            EgoChainInfo.TargetPlayer => (double)link.Context.TargetPlayer,
            EgoChainInfo.TargetParam => (double)link.Context.TargetParam,
            EgoChainInfo.DisableReason => link.DisableReason is not null ? ToLuaProxy(link.DisableReason) : LuaValue.Nil,
            EgoChainInfo.DisablePlayer => (double)link.DisablePlayer,
            EgoChainInfo.Type => (double)(link.Handler.GetTypeFlags() & 0x7U),
            EgoChainInfo.ExtType => (double)link.Handler.GetTypeFlags(),
            _ => LuaValue.Nil
        };
    }

    private LuaValue ToLuaProxy(object? hostObject)
    {
        object? wrapped = WrapValue(hostObject);
        return wrapped switch
        {
            null => LuaValue.Nil,
            LuaTable tbl => tbl,
            LuaFunction fn => fn,
            bool b => b,
            double d => d,
            string s => s,
            _ => LuaValue.Nil
        };
    }

    private object? UnwrapLuaValue(LuaValue val)
    {
        if (val.Type == LuaValueType.Table && val.TryRead<LuaTable>(out LuaTable tbl))
            return _proxyToObject.TryGetValue(tbl, out object? host) ? host : tbl;
        return val.Type switch
        {
            LuaValueType.Nil => null,
            LuaValueType.Boolean => val.Read<bool>(),
            LuaValueType.Number => val.Read<double>(),
            LuaValueType.String => val.Read<string>(),
            LuaValueType.Function => val.Read<LuaFunction>(),
            _ => null
        };
    }

    private static int ReadInt32Arg(LuaFunctionExecutionContext ctx, int index, int defaultValue = 0)
    {
        if (ctx.ArgumentCount <= index)
            return defaultValue;
        LuaValue v = ctx.GetArgument(index);
        if (v.Type == LuaValueType.Number && v.TryRead<double>(out double d) && double.IsFinite(d))
            return unchecked((int)(long)d);
        return defaultValue;
    }

    private static uint ReadUInt32Arg(LuaFunctionExecutionContext ctx, int index, uint defaultValue = 0U)
    {
        if (ctx.ArgumentCount <= index)
            return defaultValue;
        LuaValue v = ctx.GetArgument(index);
        if (v.Type == LuaValueType.Number && v.TryRead<double>(out double d) && double.IsFinite(d))
            return unchecked((uint)(long)d);
        return defaultValue;
    }

    private static LuaValue[] SliceArgs(LuaFunctionExecutionContext ctx, int startIndex)
    {
        if (ctx.ArgumentCount <= startIndex)
            return [];
        LuaValue[] res = new LuaValue[ctx.ArgumentCount - startIndex];
        for (int i = 0; i < res.Length; i++)
            res[i] = ctx.GetArgument(startIndex + i);
        return res;
    }

    private static int ReturnMultiple(LuaFunctionExecutionContext ctx, LuaValue[] values)
    {
        return values.Length switch
        {
            0 => ctx.Return(),
            1 => ctx.Return(values[0]),
            2 => ctx.Return(values[0], values[1]),
            3 => ctx.Return(values[0], values[1], values[2]),
            _ => ctx.Return(values.AsSpan())
        };
    }
}
#endif
