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

                if (checkCardScriptTable)
                {
                    mt["__newindex"] = new LuaFunction((ctx, _) =>
                    {
                        if (ctx.ArgumentCount >= 3 &&
                            ctx.GetArgument(0).TryRead<LuaTable>(out LuaTable selfTbl) &&
                            _proxyToObject.TryGetValue(selfTbl, out object? hostObj) &&
                            hostObj is EgoCard card &&
                            GetOrCreateCardScriptTable(card.OriginalCode) is LuaTable scriptTbl)
                        {
                            scriptTbl[ctx.GetArgument(1)] = ctx.GetArgument(2);
                        }
                        return new(ctx.Return());
                    });
                }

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

                    LuaFunction metaEq = new((ctx, _) =>
                    {
                        if (ctx.ArgumentCount >= 2 &&
                            UnwrapLuaValue(ctx.GetArgument(0)) is EgoGroup g0 &&
                            UnwrapLuaValue(ctx.GetArgument(1)) is EgoGroup g1)
                        {
                            return new(ctx.Return(g0.Count == g1.Count));
                        }
                        return new(ctx.Return(false));
                    });

                    LuaFunction metaLt = new((ctx, _) =>
                    {
                        if (ctx.ArgumentCount >= 2 &&
                            UnwrapLuaValue(ctx.GetArgument(0)) is EgoGroup g0 &&
                            UnwrapLuaValue(ctx.GetArgument(1)) is EgoGroup g1)
                        {
                            return new(ctx.Return(g0.Count < g1.Count));
                        }
                        return new(ctx.Return(false));
                    });

                    LuaFunction metaLe = new((ctx, _) =>
                    {
                        if (ctx.ArgumentCount >= 2 &&
                            UnwrapLuaValue(ctx.GetArgument(0)) is EgoGroup g0 &&
                            UnwrapLuaValue(ctx.GetArgument(1)) is EgoGroup g1)
                        {
                            return new(ctx.Return(g0.Count <= g1.Count));
                        }
                        return new(ctx.Return(false));
                    });

                    LuaFunction metaGc = new((ctx, _) => new(ctx.Return()));

                    mt["__len"] = metaLen;
                    mt["__add"] = metaAdd;
                    mt["__bor"] = metaAdd;
                    mt["__sub"] = metaSub;
                    mt["__band"] = metaBand;
                    mt["__bxor"] = metaBxor;
                    mt["__eq"] = metaEq;
                    mt["__lt"] = metaLt;
                    mt["__le"] = metaLe;
                    mt["__gc"] = metaGc;

                    if (libTable is not null)
                    {
                        libTable["__len"] = metaLen;
                        libTable["__add"] = metaAdd;
                        libTable["__bor"] = metaAdd;
                        libTable["__sub"] = metaSub;
                        libTable["__band"] = metaBand;
                        libTable["__bxor"] = metaBxor;
                        libTable["__eq"] = metaEq;
                        libTable["__lt"] = metaLt;
                        libTable["__le"] = metaLe;
                        libTable["__gc"] = metaGc;
                    }
                }

                return mt;
            }

            _cardProxyMt = BuildProxyMt("Card", _cardLibTable as LuaTable, checkCardScriptTable: true, supportLen: false);
            _groupProxyMt = BuildProxyMt("Group", _groupLibTable as LuaTable, checkCardScriptTable: false, supportLen: true);
            _effectProxyMt = BuildProxyMt("Effect", _effectLibTable as LuaTable, checkCardScriptTable: false, supportLen: false);
            return;
        }

        // 非 LuaCSharpBackend 兜底：同样优先回查单卡脚本表 c<code>，确保 c.material 等字段可读
        object fallbackCardMt = _backend.CreateTable();
        _backend.SetTableField(fallbackCardMt, "__index", WrapSync(args =>
        {
            if (args.Length >= 2 && args[0] is not null && _proxyToObject.TryGetValue(args[0]!, out object? hostObj) && hostObj is EgoCard card)
            {
                object scriptTbl = GetOrCreateCardScriptTable(card.OriginalCode);
                if (args[1] is not null)
                {
                    object? field = _backend.GetTableField(scriptTbl, args[1]!);
                    if (field is not null)
                        return field;
                }
            }
            return _cardLibTable is not null && args.Length >= 2 && args[1] is not null
                ? _backend.GetTableField(_cardLibTable, args[1]!)
                : null;
        }));
        _cardProxyMt = fallbackCardMt;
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

        static bool MatchAnyNumberInArgsOrTable(LuaFunctionExecutionContext ctx, int startIdx, int endIdxInclusive, Func<long, bool> predicate)
        {
            if (ctx.ArgumentCount <= startIdx)
                return false;
            if ((startIdx == endIdxInclusive || ctx.ArgumentCount == startIdx + 1) &&
                ctx.GetArgument(startIdx).Type == LuaValueType.Table &&
                ctx.GetArgument(startIdx).TryRead<LuaTable>(out LuaTable tbl))
            {
                for (int k = 1; ; k++)
                {
                    LuaValue elem = tbl[k];
                    if (elem.Type == LuaValueType.Nil) break;
                    if (elem.TryRead<double>(out double td) && double.IsFinite(td) && predicate(unchecked((long)td)))
                        return true;
                }
                return false;
            }

            int maxIdx = Math.Min(endIdxInclusive, ctx.ArgumentCount - 1);
            for (int i = startIdx; i <= maxIdx; i++)
            {
                LuaValue arg = ctx.GetArgument(i);
                if (arg.Type == LuaValueType.Number && arg.TryRead<double>(out double d) && double.IsFinite(d) && predicate(unchecked((long)d)))
                    return true;
            }
            return false;
        }

        static void ForEachNumberInArgsOrTable(LuaFunctionExecutionContext ctx, int startIdx, int endIdxInclusive, Action<long> action)
        {
            if (ctx.ArgumentCount <= startIdx)
                return;
            if ((startIdx == endIdxInclusive || ctx.ArgumentCount == startIdx + 1) &&
                ctx.GetArgument(startIdx).Type == LuaValueType.Table &&
                ctx.GetArgument(startIdx).TryRead<LuaTable>(out LuaTable tbl))
            {
                for (int k = 1; ; k++)
                {
                    LuaValue elem = tbl[k];
                    if (elem.Type == LuaValueType.Nil) break;
                    if (elem.TryRead<double>(out double td) && double.IsFinite(td))
                        action(unchecked((long)td));
                }
                return;
            }
            int maxIdx = Math.Min(endIdxInclusive, ctx.ArgumentCount - 1);
            for (int i = startIdx; i <= maxIdx; i++)
            {
                LuaValue arg = ctx.GetArgument(i);
                if (arg.Type == LuaValueType.Number && arg.TryRead<double>(out double d) && double.IsFinite(d))
                    action(unchecked((long)d));
            }
        }

        // ===== Card 变参重载、融合材质校验与官方多返回值 =====

        if (cardTbl is not null)
        {

            cardTbl["GetCode"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return());
                if (ctx.ArgumentCount > 1)
                {
                    ulong sumType = ctx.ArgumentCount > 2 && ctx.GetArgument(2).TryRead<double>(out double sd) ? unchecked((ulong)(long)sd) : 0UL;
                    SortedSet<uint> codes = [card.GetCode()];
                    uint ot = card.GetAnotherCode();
                    if (ot != 0) codes.Add(ot);
                    if ((sumType & (ulong)EgoSummonType.Fusion) == (ulong)EgoSummonType.Fusion)
                    {
                        foreach (EgoEffect eff in card.GetActiveEffects(EgoEffectCode.AddFusionCode))
                            codes.Add(unchecked((uint)eff.EvaluateIntValue(card)));
                    }
                    if ((sumType & (ulong)EgoSummonType.Link) == (ulong)EgoSummonType.Link)
                    {
                        foreach (EgoEffect eff in card.GetActiveEffects(EgoEffectCode.AddLinkCode))
                            codes.Add(unchecked((uint)eff.EvaluateIntValue(card)));
                    }
                    if (codes.Count == 0)
                        return new(ctx.Return(LuaValue.Nil));
                    LuaValue[] vals = [.. codes.Select(static c => (LuaValue)(double)c)];
                    return new(ReturnMultiple(ctx, vals));
                }
                uint c1 = card.GetCode();
                uint c2 = card.GetAnotherCode();
                return c2 != 0
                    ? new(ctx.Return((double)c1, (double)c2))
                    : new(ctx.Return((double)c1));
            });

            cardTbl["GetOriginalCodeRule"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return());
                (uint c1, uint c2) = card.GetOriginalCodeRule();
                return c2 != 0
                    ? new(ctx.Return((double)c1, (double)c2))
                    : new(ctx.Return((double)c1));
            });

            cardTbl["GetFusionCode"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return());
                List<LuaValue> vals = [(double)card.GetCode()];
                uint c2 = card.GetAnotherCode();
                if (c2 != 0) vals.Add((double)c2);
                foreach (EgoEffect eff in card.GetActiveEffects(EgoEffectCode.AddFusionCode))
                    vals.Add((double)unchecked((uint)eff.EvaluateIntValue(card)));
                return new(ReturnMultiple(ctx, [.. vals]));
            });

            cardTbl["GetLinkCode"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return());
                List<LuaValue> vals = [(double)card.GetCode()];
                uint c2 = card.GetAnotherCode();
                if (c2 != 0) vals.Add((double)c2);
                foreach (EgoEffect eff in card.GetActiveEffects(EgoEffectCode.AddLinkCode))
                    vals.Add((double)unchecked((uint)eff.EvaluateIntValue(card)));
                return new(ReturnMultiple(ctx, [.. vals]));
            });

            cardTbl["GetSetCard"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(LuaValue.Nil));
                ushort[] setCodes = card.GetEffectiveSetCodes();
                if (setCodes.Length == 0)
                    return new(ctx.Return(LuaValue.Nil));
                LuaValue[] vals = new LuaValue[setCodes.Length];
                for (int i = 0; i < setCodes.Length; i++)
                    vals[i] = (double)setCodes[i];
                return new(ReturnMultiple(ctx, vals));
            });

            cardTbl["GetOriginalSetCard"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return());
                ushort[] setCodes = card.GetOriginalSetCodes();
                if (setCodes.Length == 0)
                    return new(ctx.Return());
                LuaValue[] vals = new LuaValue[setCodes.Length];
                for (int i = 0; i < setCodes.Length; i++)
                    vals[i] = (double)setCodes[i];
                return new(ReturnMultiple(ctx, vals));
            });

            cardTbl["GetPreviousSetCard"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(LuaValue.Nil));
                ushort[] setCodes = card.GetPreviousSetCodes();
                if (setCodes.Length == 0)
                    return new(ctx.Return(LuaValue.Nil));
                LuaValue[] vals = new LuaValue[setCodes.Length];
                for (int i = 0; i < setCodes.Length; i++)
                    vals[i] = (double)setCodes[i];
                return new(ReturnMultiple(ctx, vals));
            });

            cardTbl["IsCode"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(false));
                bool ok = MatchAnyNumberInArgsOrTable(ctx, 1, ctx.ArgumentCount - 1, v => card.IsCode(unchecked((uint)v)));
                return new(ctx.Return(ok));
            });

            cardTbl["IsOriginalCode"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(false));
                uint orig = card.OriginalCode;
                bool ok = MatchAnyNumberInArgsOrTable(ctx, 1, ctx.ArgumentCount - 1, v => orig == unchecked((uint)v));
                return new(ctx.Return(ok));
            });

            cardTbl["IsOriginalCodeRule"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(false));
                (uint c1, uint c2) = card.GetOriginalCodeRule();
                bool ok = MatchAnyNumberInArgsOrTable(ctx, 1, ctx.ArgumentCount - 1, v =>
                {
                    uint t = unchecked((uint)v);
                    return c1 == t || (c2 != 0 && c2 == t);
                });
                return new(ctx.Return(ok));
            });

            cardTbl["IsSummonCode"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 5 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(false));
                EgoCard? scard = UnwrapLuaValue(ctx.GetArgument(1)) as EgoCard;
                ulong sumType = ctx.GetArgument(2).TryRead<double>(out double sd) ? unchecked((ulong)(long)sd) : 0UL;
                int player = ReadInt32Arg(ctx, 3, -1);
                bool ok = MatchAnyNumberInArgsOrTable(ctx, 4, ctx.ArgumentCount - 1, v =>
                    _bridge?.CardIsSummonCode(card, scard, sumType, player, unchecked((uint)v)) ?? card.IsCode(unchecked((uint)v)));
                return new(ctx.Return(ok));
            });

            cardTbl["IsFusionCode"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(false));
                List<EgoEffect> extra = card.GetActiveEffects(EgoEffectCode.AddFusionCode);
                bool ok = MatchAnyNumberInArgsOrTable(ctx, 1, ctx.ArgumentCount - 1, v =>
                {
                    uint t = unchecked((uint)v);
                    return card.IsCode(t) || extra.Any(e => unchecked((uint)e.EvaluateIntValue(card)) == t);
                });
                return new(ctx.Return(ok));
            });

            cardTbl["IsLinkCode"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(false));
                List<EgoEffect> extra = card.GetActiveEffects(EgoEffectCode.AddLinkCode);
                bool ok = MatchAnyNumberInArgsOrTable(ctx, 1, ctx.ArgumentCount - 1, v =>
                {
                    uint t = unchecked((uint)v);
                    return card.IsCode(t) || extra.Any(e => unchecked((uint)e.EvaluateIntValue(card)) == t);
                });
                return new(ctx.Return(ok));
            });

            cardTbl["IsSetCard"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(false));
                // 兼容 YGOPro 变参 Card.IsSetCard(c, s1, s2, ...) 与 EDOPro 表/召唤上下文 Card.IsSetCard(c, {s1,s2}[, scard, sumtype, player])
                bool hasSummonCtx = ctx.ArgumentCount > 2 &&
                    (ctx.GetArgument(2).Type is LuaValueType.Nil || UnwrapLuaValue(ctx.GetArgument(2)) is EgoCard);
                int endIdx = hasSummonCtx ? 1 : ctx.ArgumentCount - 1;
                bool ok = MatchAnyNumberInArgsOrTable(ctx, 1, endIdx, v => card.IsSetCard(unchecked((uint)v)));
                return new(ctx.Return(ok));
            });

            cardTbl["IsOriginalSetCard"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(false));
                bool ok = MatchAnyNumberInArgsOrTable(ctx, 1, ctx.ArgumentCount - 1, v => card.IsOriginalSetCard(unchecked((uint)v)));
                return new(ctx.Return(ok));
            });

            cardTbl["IsPreviousSetCard"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(false));
                bool ok = MatchAnyNumberInArgsOrTable(ctx, 1, ctx.ArgumentCount - 1, v => card.IsPreviousSetCard(unchecked((uint)v)));
                return new(ctx.Return(ok));
            });

            cardTbl["IsFusionSetCard"] = cardTbl["IsSetCard"];
            cardTbl["IsLinkSetCard"] = cardTbl["IsSetCard"];

            cardTbl["IsLevel"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(false));
                uint lv = card.GetLevel();
                return new(ctx.Return(MatchAnyNumberInArgsOrTable(ctx, 1, ctx.ArgumentCount - 1, v => lv == unchecked((uint)v))));
            });

            cardTbl["IsRank"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(false));
                uint rk = card.GetRank();
                return new(ctx.Return(MatchAnyNumberInArgsOrTable(ctx, 1, ctx.ArgumentCount - 1, v => rk == unchecked((uint)v))));
            });

            cardTbl["IsLink"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(false));
                uint lk = card.GetLink();
                return new(ctx.Return(MatchAnyNumberInArgsOrTable(ctx, 1, ctx.ArgumentCount - 1, v => lk == unchecked((uint)v))));
            });

            cardTbl["IsAttack"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(false));
                if (!card.IsMonster && !card.HasActiveEffect(EgoEffectCode.PreMonster))
                    return new(ctx.Return(false));
                int atk = card.GetAttack();
                return new(ctx.Return(MatchAnyNumberInArgsOrTable(ctx, 1, ctx.ArgumentCount - 1, v => atk == unchecked((int)v))));
            });

            cardTbl["IsDefense"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(false));
                if (card.IsType(CardType.Link) || (!card.IsMonster && !card.HasActiveEffect(EgoEffectCode.PreMonster)))
                    return new(ctx.Return(false));
                int def = card.GetDefense();
                return new(ctx.Return(MatchAnyNumberInArgsOrTable(ctx, 1, ctx.ArgumentCount - 1, v => def == unchecked((int)v))));
            });

            cardTbl["IsSummonType"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(false));
                uint info = (uint)card.SummonType & 0xFF00FFFFU;
                bool ok = MatchAnyNumberInArgsOrTable(ctx, 1, ctx.ArgumentCount - 1, v =>
                {
                    uint t = unchecked((uint)v);
                    return (info & t) == t;
                });
                return new(ctx.Return(ok));
            });

            // 官方语义：Card.IsHasEffect(c, code[, check_player]) 返回所有命中的 Effect（多返回值），未命中返回 nil
            cardTbl["IsHasEffect"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(LuaValue.Nil));
                EgoEffectCode code = (EgoEffectCode)ReadUInt32Arg(ctx, 1);
                int checkPlayer = ReadInt32Arg(ctx, 2, -1);
                List<EgoEffect> hits = card.GetActiveEffects(code);
                List<LuaValue> results = new(hits.Count);
                for (int i = 0; i < hits.Count; i++)
                {
                    if ((uint)checkPlayer > 1U || _duel.Chains.CanUseEffectCountLimit(checkPlayer, hits[i]))
                        results.Add(ToLuaProxy(hits[i]));
                }
                if (results.Count == 0)
                    return new(ctx.Return(LuaValue.Nil));
                return new(ReturnMultiple(ctx, [.. results]));
            });

            // EDOPro Card.GetCardEffect(c[, code]) -> 所有命中 Effect 或 nil
            cardTbl["GetCardEffect"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(LuaValue.Nil));
                EgoEffectCode code = (EgoEffectCode)ReadUInt32Arg(ctx, 1);
                List<EgoEffect> hits = code == EgoEffectCode.None
                    ? [.. card.EnumerateAppliedEffects()]
                    : card.GetActiveEffects(code);
                if (hits.Count == 0)
                    return new(ctx.Return(LuaValue.Nil));
                LuaValue[] vals = new LuaValue[hits.Count];
                for (int i = 0; i < hits.Count; i++)
                    vals[i] = ToLuaProxy(hits[i]);
                return new(ReturnMultiple(ctx, vals));
            });

            // EDOPro Card.GetOwnEffects(c) -> 所有注册在自身上的 Effect（无则返回 0 个值）
            cardTbl["GetOwnEffects"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return());
                List<LuaValue> vals = [];
                for (int i = 0; i < card.Effects.Count; i++)
                {
                    if (card.Effects[i].IsActive)
                        vals.Add(ToLuaProxy(card.Effects[i]));
                }
                return vals.Count == 0 ? new(ctx.Return()) : new(ReturnMultiple(ctx, [.. vals]));
            });

            // 官方语义：Card.GetActivateEffect(c) -> 返回全部 EFFECT_TYPE_ACTIVATE 效果（无则返回 0 个值）
            cardTbl["GetActivateEffect"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return());
                List<LuaValue> vals = [];
                for (int i = 0; i < card.Effects.Count; i++)
                {
                    if (card.Effects[i].IsActive && (card.Effects[i].Type & EgoEffectType.Activate) != 0)
                        vals.Add(ToLuaProxy(card.Effects[i]));
                }
                return vals.Count == 0 ? new(ctx.Return()) : new(ReturnMultiple(ctx, [.. vals]));
            });

            // 官方语义：Card.CheckActivateEffect(c, neglect_con, neglect_cost, copy_info) -> 0 / 1 (te) / 7 (te, eg, ep, ev, re, r, rp)
            cardTbl["CheckActivateEffect"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return());
                bool neglectCon = ctx.ArgumentCount > 1 && ctx.GetArgument(1).ToBoolean();
                bool neglectCost = ctx.ArgumentCount > 2 && ctx.GetArgument(2).ToBoolean();
                bool copyInfo = ctx.ArgumentCount > 3 && ctx.GetArgument(3).ToBoolean();

                for (int i = 0; i < card.Effects.Count; i++)
                {
                    EgoEffect eff = card.Effects[i];
                    if (!eff.IsActive || (eff.Type & EgoEffectType.Activate) == 0)
                        continue;

                    EgoChainLink? active = _duel.Chains.ActiveContextLink;
                    EgoEffectContext evalCtx = new()
                    {
                        Duel = _duel,
                        Effect = eff,
                        Handler = card,
                        TriggerPlayer = card.Controller,
                        EventGroup = active?.Context.EventGroup,
                        EventPlayer = active?.Context.EventPlayer ?? card.Controller,
                        EventValue = active?.Context.EventValue ?? 0,
                        ReasonEffect = active?.Context.ReasonEffect,
                        Reason = active?.Context.Reason ?? EgoReason.Effect,
                        ReasonPlayer = active?.Context.ReasonPlayer ?? card.Controller
                    };

                    if (!neglectCon && eff.Condition is not null && !eff.Condition(evalCtx))
                        continue;
                    if (!neglectCost && eff.CostCheck is not null && !eff.CostCheck(evalCtx))
                        continue;

                    if (!copyInfo || eff.Code == EgoEffectCode.FreeChain)
                        return new(ctx.Return(ToLuaProxy(eff)));

                    return new(ReturnMultiple(ctx, [
                        ToLuaProxy(eff),
                        evalCtx.EventGroup is not null ? ToLuaProxy(evalCtx.EventGroup) : LuaValue.Nil,
                        (double)evalCtx.EventPlayer,
                        (double)evalCtx.EventValue,
                        evalCtx.ReasonEffect is not null ? ToLuaProxy(evalCtx.ReasonEffect) : LuaValue.Nil,
                        (double)(uint)evalCtx.Reason,
                        (double)evalCtx.ReasonPlayer
                    ]));
                }
                return new(ctx.Return());
            });

            // 官方语义：Card.GetHandSynchro(c) -> (eff, targetFn, min, max) 或 0 个值（nil）
            cardTbl["GetHandSynchro"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return());
                EgoEffect? eff = _bridge?.CardGetHandSynchro(card);
                if (eff is null)
                    return new(ctx.Return());
                LuaValue targetVal = eff.RawTarget is LuaFunction tf ? tf : LuaValue.Nil;
                int min = 0;
                int max = 99;
                if (eff.IsHasProperty(EgoEffectFlag.SpSumParam))
                {
                    if (eff.TargetRangeSelf > min) min = (int)eff.TargetRangeSelf;
                    if (eff.TargetRangeOpp > 0 && eff.TargetRangeOpp < max) max = (int)eff.TargetRangeOpp;
                }
                return new(ReturnMultiple(ctx, [ToLuaProxy(eff), targetVal, (double)min, (double)max]));
            });

            // 官方语义：Card.GetFlagEffectLabel(c, code) -> 无匹配返回 nil；多个同 code 标记时多返回全部 label
            cardTbl["GetFlagEffectLabel"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(LuaValue.Nil));
                uint code = ReadUInt32Arg(ctx, 1);
                List<long> labels = card.GetFlagEffectLabels(code);
                if (labels.Count == 0)
                    return new(ctx.Return(LuaValue.Nil));
                LuaValue[] vals = new LuaValue[labels.Count];
                for (int i = 0; i < labels.Count; i++)
                    vals[i] = (double)labels[i];
                return new(ReturnMultiple(ctx, vals));
            });

            // EDOPro Card.GetAllCounters(c) -> {[counterType] = count}
            cardTbl["GetAllCounters"] = new LuaFunction((ctx, _) =>
            {
                LuaTable tbl = new();
                if (ctx.ArgumentCount >= 1 && UnwrapLuaValue(ctx.GetArgument(0)) is EgoCard card)
                {
                    foreach (KeyValuePair<ushort, ushort> kv in card.Counters)
                        tbl[(double)kv.Key] = (double)kv.Value;
                }
                return new(ctx.Return(tbl));
            });

            // EDOPro CARD_INFO_FUNC & Cover & Setcode（1 参返回属性，2 参覆写并返回 0 个值）
            void BindCardDataProperty(string luaName, Func<EgoCard, double> getter, Action<EgoCard, long> setter)
            {
                cardTbl[luaName] = new LuaFunction((ctx, _) =>
                {
                    if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                        return new(ctx.Return());
                    if (ctx.ArgumentCount > 1)
                    {
                        long val = ctx.GetArgument(1).TryRead<double>(out double d) && double.IsFinite(d) ? unchecked((long)d) : 0L;
                        setter(card, val);
                        return new(ctx.Return());
                    }
                    return new(ctx.Return(getter(card)));
                });
            }

            BindCardDataProperty("Code", static c => c.Data.Code, static (c, v) => c.Data.Code = unchecked((uint)v));
            BindCardDataProperty("Alias", static c => c.Data.Alias, static (c, v) => c.Data.Alias = unchecked((uint)v));
            BindCardDataProperty("Type", static c => c.Data.Type, static (c, v) => c.Data.Type = unchecked((uint)v));
            BindCardDataProperty("Level", static c => c.Data.Level, static (c, v) => c.Data.Level = unchecked((uint)v));
            BindCardDataProperty("Attribute", static c => c.Data.Attribute, static (c, v) => c.Data.Attribute = unchecked((uint)v));
            BindCardDataProperty("Race", static c => (ulong)c.Data.Race, static (c, v) => c.Data.Race = (EgoRace)unchecked((ulong)v));
            BindCardDataProperty("Attack", static c => c.Data.Attack, static (c, v) => c.Data.Attack = unchecked((int)v));
            BindCardDataProperty("Defense", static c => c.Data.Defense, static (c, v) => c.Data.Defense = unchecked((int)v));
            BindCardDataProperty("Rscale", static c => c.Data.RScale, static (c, v) => c.Data.RScale = unchecked((uint)v));
            BindCardDataProperty("Lscale", static c => c.Data.LScale, static (c, v) => c.Data.LScale = unchecked((uint)v));
            BindCardDataProperty("LinkMarker", static c => c.Data.LinkMarker, static (c, v) => c.Data.LinkMarker = unchecked((uint)v));
            BindCardDataProperty("Cover", static c => c.Cover, static (c, v) => c.Cover = unchecked((uint)v));

            cardTbl["Setcode"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return());
                if (ctx.ArgumentCount > 1)
                {
                    SortedSet<ushort> setCodes = [];
                    ForEachNumberInArgsOrTable(ctx, 1, ctx.ArgumentCount - 1, v =>
                    {
                        ushort sc = unchecked((ushort)v);
                        if (sc != 0) setCodes.Add(sc);
                    });
                    card.Data.SetCodes = [.. setCodes];
                    return new(ctx.Return());
                }
                if (card.Data.SetCodes.Length == 0)
                    return new(ctx.Return());
                LuaValue[] vals = new LuaValue[card.Data.SetCodes.Length];
                for (int i = 0; i < card.Data.SetCodes.Length; i++)
                    vals[i] = (double)card.Data.SetCodes[i];
                return new(ReturnMultiple(ctx, vals));
            });

            cardTbl["Recreate"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return());
                uint code = ReadUInt32Arg(ctx, 1);
                if (!card.Recreate(code))
                    return new(ctx.Return());
                if (ctx.ArgumentCount > 2 && ctx.GetArgument(2).Type != LuaValueType.Nil)
                    card.Data.Alias = ReadUInt32Arg(ctx, 2, card.Data.Alias);
                if (ctx.ArgumentCount > 3 && ctx.GetArgument(3).Type != LuaValueType.Nil)
                {
                    SortedSet<ushort> setCodes = [.. card.Data.SetCodes];
                    ForEachNumberInArgsOrTable(ctx, 3, 3, v =>
                    {
                        ushort sc = unchecked((ushort)v);
                        if (sc != 0) setCodes.Add(sc);
                    });
                    card.Data.SetCodes = [.. setCodes];
                }
                if (ctx.ArgumentCount > 4 && ctx.GetArgument(4).Type != LuaValueType.Nil)
                    card.Data.Type = ReadUInt32Arg(ctx, 4, card.Data.Type);
                if (ctx.ArgumentCount > 5 && ctx.GetArgument(5).Type != LuaValueType.Nil)
                    card.Data.Level = ReadUInt32Arg(ctx, 5, card.Data.Level);
                if (ctx.ArgumentCount > 6 && ctx.GetArgument(6).Type != LuaValueType.Nil)
                    card.Data.Attribute = ReadUInt32Arg(ctx, 6, card.Data.Attribute);
                if (ctx.ArgumentCount > 7 && ctx.GetArgument(7).Type != LuaValueType.Nil && ctx.GetArgument(7).TryRead<double>(out double rd))
                    card.Data.Race = (EgoRace)unchecked((ulong)(long)rd);
                if (ctx.ArgumentCount > 8 && ctx.GetArgument(8).Type != LuaValueType.Nil)
                    card.Data.Attack = ReadInt32Arg(ctx, 8, card.Data.Attack);
                if (ctx.ArgumentCount > 9 && ctx.GetArgument(9).Type != LuaValueType.Nil)
                    card.Data.Defense = ReadInt32Arg(ctx, 9, card.Data.Defense);
                if (ctx.ArgumentCount > 10 && ctx.GetArgument(10).Type != LuaValueType.Nil)
                    card.Data.LScale = ReadUInt32Arg(ctx, 10, card.Data.LScale);
                if (ctx.ArgumentCount > 11 && ctx.GetArgument(11).Type != LuaValueType.Nil)
                    card.Data.RScale = ReadUInt32Arg(ctx, 11, card.Data.RScale);
                if (ctx.ArgumentCount > 12 && ctx.GetArgument(12).Type != LuaValueType.Nil)
                    card.Data.LinkMarker = ReadUInt32Arg(ctx, 12, card.Data.LinkMarker);
                if (ctx.ArgumentCount > 13 && ctx.GetArgument(13).ToBoolean())
                    _duel.CopyCardEffects(card, code, EgoResetFlags.None, 1, replaceExisting: true);
                return new(ctx.Return());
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

            // Card.GetPreviousCodeOnField(c) -> (code1[, code2])（严格对齐 C++ previous.code / previous.code2）
            cardTbl["GetPreviousCodeOnField"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return(0.0));
                uint code1 = card.PreviousCodeOnField != 0 ? card.PreviousCodeOnField : card.GetCode();
                uint code2 = card.PreviousCode2OnField;
                if (code2 != 0 && code2 != code1)
                    return new(ctx.Return((double)code1, (double)code2));
                return new(ctx.Return((double)code1));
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

            // Card.ResetNegateEffect(c, code1, code2, ...)（兼容表或变参）
            cardTbl["ResetNegateEffect"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return new(ctx.Return());
                ForEachNumberInArgsOrTable(ctx, 1, ctx.ArgumentCount - 1, v =>
                    card.ResetEffects(unchecked((uint)v), (uint)EgoResetFlags.Card));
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

            // Duel.GetChainInfo(chainc, ...) -> 多返回值（无效 chainc 返回 0 个值；兼容变参、表参数以及 EDOPro 顺序枚举值）
            duelTbl["GetChainInfo"] = new LuaFunction((ctx, _) =>
            {
                int chainc = ReadInt32Arg(ctx, 0);
                EgoChainLink? link = _duel.Chains.GetChainLink(chainc);
                if (link is null || ctx.ArgumentCount < 2)
                    return new(ctx.Return());

                bool edoSequentialMode = state.Environment["CHAININFO_TRIGGERING_CONTROLER"].TryRead<double>(out double ctrlConst) &&
                                         Math.Abs(ctrlConst - 3.0) < 0.001;

                List<LuaValue> results = [];
                ForEachNumberInArgsOrTable(ctx, 1, ctx.ArgumentCount - 1, rawVal =>
                {
                    EgoChainInfo info = edoSequentialMode
                        ? MapEdoSequentialChainInfo((int)rawVal)
                        : (EgoChainInfo)unchecked((ulong)rawVal);
                    results.Add(ResolveChainInfoValue(link, info));
                });
                return results.Count == 0 ? new(ctx.Return()) : new(ReturnMultiple(ctx, [.. results]));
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

            // 官方语义：Duel.IsPlayerAffectedByEffect(player, code) 返回全部满足次数限制的 Effect（多返回值），未命中返回 nil
            duelTbl["IsPlayerAffectedByEffect"] = new LuaFunction((ctx, _) =>
            {
                int player = ReadInt32Arg(ctx, 0, -1);
                if ((uint)player > 1U)
                    return new(ctx.Return(LuaValue.Nil));
                EgoEffectCode code = (EgoEffectCode)ReadUInt32Arg(ctx, 1);
                List<LuaValue> hits = [];
                foreach (EgoEffect eff in _duel.EnumeratePlayerEffects(player, code))
                {
                    if (_duel.Chains.CanUseEffectCountLimit(player, eff))
                        hits.Add(ToLuaProxy(eff));
                }
                if (hits.Count == 0)
                    return new(ctx.Return(LuaValue.Nil));
                return new(ReturnMultiple(ctx, [.. hits]));
            });

            // EDOPro Duel.GetPlayerEffect(player[, code]) -> 返回全部命中 Effect 或 nil
            duelTbl["GetPlayerEffect"] = new LuaFunction((ctx, _) =>
            {
                int player = ReadInt32Arg(ctx, 0, -1);
                if ((uint)player > 1U)
                    return new(ctx.Return(LuaValue.Nil));
                uint rawCode = ReadUInt32Arg(ctx, 1);
                EgoEffectCode? code = rawCode == 0U ? null : (EgoEffectCode)rawCode;
                List<LuaValue> hits = [.. _duel.EnumeratePlayerEffects(player, code).Select(ToLuaProxy)];
                if (hits.Count == 0)
                    return new(ctx.Return(LuaValue.Nil));
                return new(ReturnMultiple(ctx, [.. hits]));
            });

            // 官方语义：Duel.GetFlagEffectLabel(player, code) -> 无匹配返回 nil；多个标记时多返回全部 label
            duelTbl["GetFlagEffectLabel"] = new LuaFunction((ctx, _) =>
            {
                int player = ReadInt32Arg(ctx, 0, -1);
                if ((uint)player > 1U)
                    return new(ctx.Return());
                uint code = ReadUInt32Arg(ctx, 1);
                List<long> labels = _duel.GetPlayerFlagEffectLabels(code: code, player: player);
                if (labels.Count == 0)
                    return new(ctx.Return(LuaValue.Nil));
                LuaValue[] vals = new LuaValue[labels.Count];
                for (int i = 0; i < labels.Count; i++)
                    vals[i] = (double)labels[i];
                return new(ReturnMultiple(ctx, vals));
            });

            // 官方语义：Duel.GetActivityCount(player, act1, act2, ...)（兼容变参或表参数多返回）
            duelTbl["GetActivityCount"] = new LuaFunction((ctx, _) =>
            {
                int player = ReadInt32Arg(ctx, 0, -1);
                if ((uint)player > 1U || ctx.ArgumentCount < 2)
                    return new(ctx.Return());
                List<LuaValue> counts = [];
                ForEachNumberInArgsOrTable(ctx, 1, ctx.ArgumentCount - 1, v =>
                    counts.Add((double)_duel.GetActivityCount(player, unchecked((int)v))));
                return counts.Count == 0 ? new(ctx.Return()) : new(ReturnMultiple(ctx, [.. counts]));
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

            // 官方语义：Duel.GetOperationInfo / GetPossibleOperationInfo -> 无效 chainc 返回 0 值，未命中返回单值 false，命中返回 5 值
            LuaFunction MakeOperationInfoQuery(bool possible) => new((ctx, _) =>
            {
                int chainc = ReadInt32Arg(ctx, 0);
                ulong category = ctx.ArgumentCount > 1 && ctx.GetArgument(1).TryRead<double>(out double cd) && double.IsFinite(cd)
                    ? unchecked((ulong)(long)cd)
                    : 0UL;
                EgoChainLink? link = _duel.Chains.GetChainLink(chainc);
                if (link is null)
                    return new(ctx.Return());
                List<EgoOperationInfo> list = possible ? link.PossibleOperationInfos : link.OperationInfos;
                for (int i = 0; i < list.Count; i++)
                {
                    EgoOperationInfo op = list[i];
                    if (op.Category == category || (op.Category & category) != 0)
                    {
                        LuaValue tgVal = op.Targets is not null ? ToLuaProxy(op.Targets.Clone()) : LuaValue.Nil;
                        return new(ReturnMultiple(ctx, [true, tgVal, (double)op.TargetCount, (double)op.TargetPlayer, (double)op.TargetParam]));
                    }
                }
                return new(ctx.Return(false));
            });
            duelTbl["GetOperationInfo"] = MakeOperationInfoQuery(possible: false);
            duelTbl["GetPossibleOperationInfo"] = MakeOperationInfoQuery(possible: true);

            // 官方语义：Duel.AddCustomActivityCounter(counter_id, activity_type, filter) / Duel.GetCustomActivityCount
            // 注意：ACTIVITY_CHAIN 的过滤器签名为 (re: Effect, tp: integer, cid: integer)，其余均为 (c: Card)（对齐 field.cpp:2268）
            duelTbl["AddCustomActivityCounter"] = new LuaFunction((ctx, _) =>
            {
                uint counterId = ReadUInt32Arg(ctx, 0);
                int activityType = ReadInt32Arg(ctx, 1);
                LuaValue filterVal = ctx.ArgumentCount > 2 ? ctx.GetArgument(2) : LuaValue.Nil;
                if ((EgoActivityType)activityType == EgoActivityType.Chain)
                {
                    Func<EgoEffect, int, int, bool>? chainFilterFn = null;
                    if (filterVal.TryRead<LuaFunction>(out LuaFunction luaChainFn))
                    {
                        chainFilterFn = (eff, tp, cid) =>
                        {
                            try
                            {
                                LuaValue[] r = state.CallAsync(luaChainFn, [ToLuaProxy(eff), (double)tp, (double)cid]).AsTask().GetAwaiter().GetResult();
                                return r.Length > 0 && r[0].ToBoolean();
                            }
                            catch
                            {
                                return true;
                            }
                        };
                    }
                    _duel.RegisterCustomChainActivityCounter(counterId, chainFilterFn);
                    return new(ctx.Return());
                }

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

            // 官方语义：Duel.CheckEvent(ev, get_info) -> get_info 未命中时返回单值 false，命中返回 7 值
            duelTbl["CheckEvent"] = new LuaFunction((ctx, _) =>
            {
                EgoEffectCode ev = (EgoEffectCode)ReadUInt32Arg(ctx, 0);
                bool getInfo = ctx.ArgumentCount > 1 && ctx.GetArgument(1).ToBoolean();
                EgoChainLink? active = _duel.Chains.ActiveContextLink;
                bool matched = active is not null && active.Effect.Code == ev;
                if (!getInfo)
                    return new(ctx.Return(matched));
                if (!matched || active is null)
                    return new(ctx.Return(false));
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

            // 官方语义：Duel.GetLocationCount / GetMZoneCount / GetLocationCountFromEx / GetSZoneCount -> (count, unusableZoneMask)
            duelTbl["GetLocationCount"] = new LuaFunction((ctx, _) =>
            {
                int player = ReadInt32Arg(ctx, 0, -1);
                if ((uint)player > 1U)
                    return new(ctx.Return());
                CardLocation loc = (CardLocation)ReadInt32Arg(ctx, 1);
                int uplayer = ctx.ArgumentCount > 2 && ctx.GetArgument(2).Type != LuaValueType.Nil ? ReadInt32Arg(ctx, 2, -1) : -1;
                uint reason = ReadUInt32Arg(ctx, 3, 1U);
                uint zone = ReadUInt32Arg(ctx, 4, 0xFFU);
                (int cnt, uint unusableMask) = _duel.GetLocationCountWithMask(player, loc, uplayer, reason, zone);
                return new(ctx.Return((double)cnt, (double)unusableMask));
            });

            duelTbl["GetMZoneCount"] = new LuaFunction((ctx, _) =>
            {
                int player = ReadInt32Arg(ctx, 0, -1);
                if ((uint)player > 1U)
                    return new(ctx.Return());
                object? ignored = ctx.ArgumentCount > 1 ? UnwrapLuaValue(ctx.GetArgument(1)) : null;
                int uplayer = ctx.ArgumentCount > 2 && ctx.GetArgument(2).Type != LuaValueType.Nil ? ReadInt32Arg(ctx, 2, -1) : -1;
                uint reason = ReadUInt32Arg(ctx, 3, 1U);
                uint zone = ReadUInt32Arg(ctx, 4, 0xFFU);
                (int cnt, uint unusableMask) = _duel.GetMZoneCountWithMask(player, ignored, uplayer, reason, zone);
                return new(ctx.Return((double)cnt, (double)unusableMask));
            });

            duelTbl["GetLocationCountFromEx"] = new LuaFunction((ctx, _) =>
            {
                int player = ReadInt32Arg(ctx, 0, -1);
                if ((uint)player > 1U)
                    return new(ctx.Return());
                int uplayer = ctx.ArgumentCount > 1 && ctx.GetArgument(1).Type != LuaValueType.Nil ? ReadInt32Arg(ctx, 1, -1) : -1;
                object? ignored = ctx.ArgumentCount > 2 ? UnwrapLuaValue(ctx.GetArgument(2)) : null;
                object? scOrType = null;
                if (ctx.ArgumentCount > 3 && ctx.GetArgument(3).Type != LuaValueType.Nil)
                {
                    object? raw4 = UnwrapLuaValue(ctx.GetArgument(3));
                    scOrType = raw4 is EgoCard sc ? sc : ReadUInt32Arg(ctx, 3);
                }
                uint zone = ReadUInt32Arg(ctx, 4, 0xFFU);
                (int cnt, uint unusableMask) = _duel.GetLocationCountFromExWithMask(player, uplayer, ignored, scOrType, zone);
                return new(ctx.Return((double)cnt, (double)unusableMask));
            });

            duelTbl["GetSZoneCount"] = new LuaFunction((ctx, _) =>
            {
                int player = ReadInt32Arg(ctx, 0, -1);
                if ((uint)player > 1U)
                    return new(ctx.Return());
                object? ignored = ctx.ArgumentCount > 1 ? UnwrapLuaValue(ctx.GetArgument(1)) : null;
                int uplayer = ctx.ArgumentCount > 2 && ctx.GetArgument(2).Type != LuaValueType.Nil ? ReadInt32Arg(ctx, 2, -1) : -1;
                uint reason = ReadUInt32Arg(ctx, 3, 1U);
                uint zone = ReadUInt32Arg(ctx, 4, 0xFFU);
                (int cnt, uint unusableMask) = _duel.GetSZoneCount(player, ignored, uplayer, reason, zone);
                return new(ctx.Return((double)cnt, (double)unusableMask));
            });

            // 官方语义：Duel.GetFusionMaterial(player[, location]) -> (allGroup, baseGroup)（兼容 YGO 双返回与 EDO 单返回接收）
            duelTbl["GetFusionMaterial"] = new LuaFunction((ctx, _) =>
            {
                int player = ReadInt32Arg(ctx, 0, -1);
                if ((uint)player > 1U)
                    return new(ctx.Return());
                CardLocation loc = (CardLocation)ReadUInt32Arg(ctx, 1, (uint)(CardLocation.Hand | CardLocation.MonsterZone));
                EgoGroup baseGroup = _duel.GetMatchingGroup(player, loc, 0,
                    static c => c.IsMonster && !c.HasActiveEffect(EgoEffectCode.CannotBeMaterial));
                return new(ctx.Return(ToLuaProxy(baseGroup.Clone()), ToLuaProxy(baseGroup)));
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

            // 异步格位与表示形式挂起原语：Duel.SpecialSummon / SpecialSummonStep / MoveToField / SelectField / SelectDisableField / SelectFieldZone
            duelTbl["SpecialSummon"] = new LuaFunction(async (ctx, ct) =>
            {
                object? target = ctx.ArgumentCount > 0 ? UnwrapLuaValue(ctx.GetArgument(0)) : null;
                if (target is null)
                    return ctx.Return(0.0);

                EgoSummonType sumType;
                int sumPlayer;
                int destPlayer;
                CardPosition allowedPos;
                uint zone = 0xFFU;

                if (ctx.ArgumentCount >= 4 && ctx.GetArgument(3).Type != LuaValueType.Nil)
                {
                    uint st = ReadUInt32Arg(ctx, 1, 0U);
                    sumType = st == 0 ? EgoSummonType.Special : ((EgoSummonType)st | EgoSummonType.Special);
                    sumPlayer = ReadInt32Arg(ctx, 2, 0);
                    destPlayer = ReadInt32Arg(ctx, 3, sumPlayer);
                    uint rawPos = ReadUInt32Arg(ctx, 6, (uint)CardPosition.FaceUp);
                    allowedPos = rawPos == 0 ? CardPosition.FaceUp : (CardPosition)rawPos;
                    zone = ReadUInt32Arg(ctx, 7, 0xFFU);
                }
                else
                {
                    sumType = EgoSummonType.Special;
                    sumPlayer = ReadInt32Arg(ctx, 1, 0);
                    destPlayer = sumPlayer;
                    uint rawPos = ReadUInt32Arg(ctx, 2, (uint)CardPosition.FaceUpAttack);
                    allowedPos = rawPos == 0 ? CardPosition.FaceUpAttack : (CardPosition)rawPos;
                }

                if (target is EgoCard single)
                {
                    bool ok = await _duel.SpecialSummonAsync(single, destPlayer, allowedPos, sumType, sumPlayer, zone, ct);
                    return ctx.Return(ok ? 1.0 : 0.0);
                }

                if (target is EgoGroup grp)
                {
                    List<EgoCard> summoned = [];
                    foreach (EgoCard c in grp.ToList())
                    {
                        if (await _duel.SpecialSummonAsync(c, destPlayer, allowedPos, sumType, sumPlayer, zone, ct))
                            summoned.Add(c);
                    }
                    _duel.LastOperatedGroup = new EgoGroup(summoned);
                    return ctx.Return((double)summoned.Count);
                }

                return ctx.Return(0.0);
            });

            duelTbl["SpecialSummonStep"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return ctx.Return(false);
                uint st = ReadUInt32Arg(ctx, 1, 0U);
                EgoSummonType sumType = st == 0 ? EgoSummonType.Special : ((EgoSummonType)st | EgoSummonType.Special);
                int sumPlayer = ReadInt32Arg(ctx, 2, 0);
                int destPlayer = ReadInt32Arg(ctx, 3, sumPlayer);
                uint rawPos = ReadUInt32Arg(ctx, 6, (uint)CardPosition.FaceUp);
                CardPosition allowedPos = rawPos == 0 ? CardPosition.FaceUp : (CardPosition)rawPos;
                uint zone = ReadUInt32Arg(ctx, 7, 0xFFU);
                bool ok = await _duel.SpecialSummonAsync(card, destPlayer, allowedPos, sumType, sumPlayer, zone, ct);
                return ctx.Return(ok);
            });

            duelTbl["MoveToField"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 5 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoCard card)
                    return ctx.Return(false);
                int movePlayer = ReadInt32Arg(ctx, 1, 0);
                int targetPlayer = ReadInt32Arg(ctx, 2, movePlayer);
                CardLocation dest = (CardLocation)ReadUInt32Arg(ctx, 3, (uint)CardLocation.MonsterZone);
                CardPosition pos = (CardPosition)ReadUInt32Arg(ctx, 4, (uint)CardPosition.FaceUp);
                bool enabled = ctx.ArgumentCount <= 5 || ctx.GetArgument(5).ToBoolean();
                uint zone = ReadUInt32Arg(ctx, 6, 0xFFU);
                bool ok = await _duel.MoveToFieldAsync(card, movePlayer, targetPlayer, dest, pos, enabled, zone, ct);
                return ctx.Return(ok);
            });

            duelTbl["SelectField"] = new LuaFunction(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0, 0);
                int count = ReadInt32Arg(ctx, 1, 1);
                CardLocation selfLoc = (CardLocation)ReadUInt32Arg(ctx, 2, 0U);
                CardLocation oppLoc = (CardLocation)ReadUInt32Arg(ctx, 3, 0U);
                uint filter = ReadUInt32Arg(ctx, 4, 0U);
                uint hintCode = ReadUInt32Arg(ctx, 5, 0U);
                uint mask = await _duel.SelectFieldZoneMaskAsync(player, count, selfLoc, oppLoc, filter, requireEmpty: false, isDisableField: false, hintCode, ct);
                return ctx.Return((double)mask);
            });

            duelTbl["SelectDisableField"] = new LuaFunction(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0, 0);
                int count = ReadInt32Arg(ctx, 1, 1);
                CardLocation selfLoc = (CardLocation)ReadUInt32Arg(ctx, 2, 0U);
                CardLocation oppLoc = (CardLocation)ReadUInt32Arg(ctx, 3, 0U);
                uint filter = ReadUInt32Arg(ctx, 4, 0U);
                uint mask = await _duel.SelectFieldZoneMaskAsync(player, count, selfLoc, oppLoc, filter, requireEmpty: true, isDisableField: true, 0U, ct);
                return ctx.Return((double)mask);
            });

            duelTbl["SelectFieldZone"] = new LuaFunction(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0, 0);
                int count = ReadInt32Arg(ctx, 1, 1);
                CardLocation selfLoc = (CardLocation)ReadUInt32Arg(ctx, 2, 0U);
                CardLocation oppLoc = (CardLocation)ReadUInt32Arg(ctx, 3, 0U);
                uint filter = ReadUInt32Arg(ctx, 4, 0U);
                uint mask = await _duel.SelectFieldZoneMaskAsync(player, count, selfLoc, oppLoc, filter, requireEmpty: false, isDisableField: false, 0U, ct);
                return ctx.Return((double)mask);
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

            // 官方语义：Duel.AnnounceLevel / Duel.AnnounceNumberRange(player, min, max, ex...) -> (number, index)
            LuaFunction fnAnnounceRange = new(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                int min = ReadInt32Arg(ctx, 1, 1);
                int max = ReadInt32Arg(ctx, 2, 12);
                if (min > max) (min, max) = (max, min);
                HashSet<int> excluded = [];
                if (ctx.ArgumentCount > 3)
                    ForEachNumberInArgsOrTable(ctx, 3, ctx.ArgumentCount - 1, v => excluded.Add(unchecked((int)v)));
                List<int> options = [];
                for (int val = min; val <= max; val++)
                {
                    if (!excluded.Contains(val))
                        options.Add(val);
                }
                if (options.Count == 0)
                    return ctx.Return();
                int idx = await _duel.SelectOptionAsync(player, [.. options.Select(static l => l.ToString(CultureInfo.InvariantCulture))], null, ct);
                idx = Math.Clamp(idx, 0, options.Count - 1);
                return ctx.Return((double)options[idx], (double)idx);
            });
            duelTbl["AnnounceLevel"] = fnAnnounceRange;
            duelTbl["AnnounceNumberRange"] = fnAnnounceRange;

            // 官方语义：Duel.AnnounceNumber(player, n1, n2, ... 或 table) -> (number, index)
            duelTbl["AnnounceNumber"] = new LuaFunction(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0);
                List<int> nums = [];
                if (ctx.ArgumentCount > 1)
                    ForEachNumberInArgsOrTable(ctx, 1, ctx.ArgumentCount - 1, v => nums.Add(unchecked((int)v)));
                if (nums.Count == 0)
                    return ctx.Return(0.0, 0.0);
                int idx = await _duel.SelectOptionAsync(player, [.. nums.Select(static n => n.ToString(CultureInfo.InvariantCulture))], null, ct);
                idx = Math.Clamp(idx, 0, nums.Count - 1);
                return ctx.Return((double)nums[idx], (double)idx);
            });

            // EDOPro Duel.GetEnvironment() -> (code, player)
            duelTbl["GetEnvironment"] = new LuaFunction((ctx, _) =>
            {
                (uint code, int p) = _duel.GetEnvironment();
                return new(ctx.Return((double)code, (double)p));
            });

            // EDOPro Duel.GetCardSetcodeFromCode(code) -> 多返回全部字段号（无则返回 0 个值）
            duelTbl["GetCardSetcodeFromCode"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1)
                    return new(ctx.Return());
                uint code = ReadUInt32Arg(ctx, 0);
                EgoCardData? data = _duel.TryReadCardData(code);
                if (data is null || data.Code == 0 || data.SetCodes.Length == 0)
                    return new(ctx.Return());
                LuaValue[] vals = new LuaValue[data.SetCodes.Length];
                for (int i = 0; i < data.SetCodes.Length; i++)
                    vals[i] = (double)data.SetCodes[i];
                return new(ReturnMultiple(ctx, vals));
            });

            // EDOPro Duel.GetRandomNumber(max) 或 Duel.GetRandomNumber(min, max)
            duelTbl["GetRandomNumber"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1)
                    return new(ctx.Return(0.0));
                int min = 0;
                int max = 1;
                if (ctx.ArgumentCount > 1)
                {
                    min = ReadInt32Arg(ctx, 0);
                    max = ReadInt32Arg(ctx, 1);
                }
                else
                {
                    max = ReadInt32Arg(ctx, 0);
                }
                if (min > max) (min, max) = (max, min);
                return new(ctx.Return((double)_duel.Rng.NextRange(min, max)));
            });

            // EDOPro Duel.SelectCardsFromCodes(player, min, max, cancelable, retIndex, ...codesOrTable)
            duelTbl["SelectCardsFromCodes"] = new LuaFunction(async (ctx, ct) =>
            {
                int player = ReadInt32Arg(ctx, 0, -1);
                if ((uint)player > 1U || ctx.ArgumentCount < 6)
                    return ctx.Return();
                int min = Math.Max(0, ReadInt32Arg(ctx, 1, 1));
                int max = Math.Max(min, ReadInt32Arg(ctx, 2, min));
                bool cancelable = ctx.GetArgument(3).ToBoolean();
                bool retIndex = ctx.GetArgument(4).ToBoolean();
                List<(uint Code, int OneBasedIndex)> candidates = [];
                ForEachNumberInArgsOrTable(ctx, 5, ctx.ArgumentCount - 1, v =>
                    candidates.Add((unchecked((uint)v), candidates.Count + 1)));
                if (candidates.Count == 0 || max == 0)
                    return cancelable ? ctx.Return(LuaValue.Nil) : ctx.Return();

                int takeCount = Math.Clamp(min > 0 ? min : 1, 1, Math.Min(max, candidates.Count));
                List<(uint Code, int OneBasedIndex)> picked = new(takeCount);
                if (takeCount == 1 && candidates.Count > 1)
                {
                    int optIdx = await _duel.SelectOptionAsync(player, [.. candidates.Select(static c => c.Code.ToString(CultureInfo.InvariantCulture))], null, ct);
                    if (cancelable && optIdx < 0)
                        return ctx.Return(LuaValue.Nil);
                    picked.Add(candidates[Math.Clamp(optIdx, 0, candidates.Count - 1)]);
                }
                else
                {
                    for (int i = 0; i < takeCount; i++)
                        picked.Add(candidates[i]);
                }

                LuaValue[] rets = new LuaValue[picked.Count];
                for (int i = 0; i < picked.Count; i++)
                {
                    if (retIndex)
                    {
                        LuaTable pair = new();
                        pair[1] = (double)picked[i].Code;
                        pair[2] = (double)picked[i].OneBasedIndex;
                        rets[i] = pair;
                    }
                    else
                    {
                        rets[i] = (double)picked[i].Code;
                    }
                }
                return ReturnMultiple(ctx, rets);
            });

            // EDOPro Duel.LoadScript(name[, checkCache])（当 checkCache == false 时返回 ok, edopro_exports 双值）
            duelTbl["LoadScript"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || !ctx.GetArgument(0).TryRead<string>(out string scriptName) || string.IsNullOrEmpty(scriptName))
                    return new(ctx.Return(false));
                bool checkCache = ctx.ArgumentCount < 2 || ctx.GetArgument(1).Type == LuaValueType.Nil || ctx.GetArgument(1).ToBoolean();
                bool ok = _duel.LoadScript(scriptName);
                if (checkCache)
                    return new(ctx.Return(ok));
                LuaValue exports = state.Environment["edopro_exports"];
                state.Environment["edopro_exports"] = LuaValue.Nil;
                return new(ctx.Return(ok, exports));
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
            async ValueTask<(int V1, int V2)> EvalSumPairAsync(LuaValue fVal, EgoCard candidate, LuaValue[] extraArgs, CancellationToken ct)
            {
                if (fVal.Type != LuaValueType.Function || !fVal.TryRead<LuaFunction>(out LuaFunction fn))
                    return ((int)candidate.GetLevel(), 0);
                LuaValue[] callArgs = new LuaValue[1 + extraArgs.Length];
                callArgs[0] = ToLuaProxy(candidate);
                for (int i = 0; i < extraArgs.Length; i++)
                    callArgs[1 + i] = extraArgs[i];
                LuaValue[] res = await state.CallAsync(fn, callArgs, ct);
                if (res.Length >= 2 && res[0].TryRead<double>(out double d1) && res[1].TryRead<double>(out double d2))
                    return ((int)d1, (int)d2);
                int raw = res.Length >= 1 && res[0].TryRead<double>(out double d0) && double.IsFinite(d0) ? unchecked((int)(long)d0) : 0;
                return (raw & 0xFFFF, (raw >> 16) & 0xFFFF);
            }

            void PopulateGroupFromArgs(EgoGroup g, LuaFunctionExecutionContext ctx)
            {
                if (ctx.ArgumentCount == 1 &&
                    ctx.GetArgument(0).Type == LuaValueType.Table &&
                    ctx.GetArgument(0).TryRead<LuaTable>(out LuaTable argTbl) &&
                    !_proxyToObject.TryGetValue(argTbl, out _))
                {
                    for (int idx = 1; ; idx++)
                    {
                        LuaValue elem = argTbl[idx];
                        if (elem.Type == LuaValueType.Nil)
                            break;
                        object? unwrapped = UnwrapLuaValue(elem);
                        if (unwrapped is EgoCard tc) g.AddCard(tc);
                        else if (unwrapped is EgoGroup tg) g.Merge(tg);
                    }
                    return;
                }

                for (int i = 0; i < ctx.ArgumentCount; i++)
                {
                    object? item = UnwrapLuaValue(ctx.GetArgument(i));
                    if (item is EgoCard c)
                        g.AddCard(c);
                    else if (item is EgoGroup sub)
                        g.Merge(sub);
                }
            }

            // Group.CreateGroup(...) / Group.FromCards(...) 支持空参、变参或表参数（对齐 EDOPro & YGOPro）
            LuaFunction fnCreateOrFromCards = new((ctx, _) =>
            {
                EgoGroup g = new();
                PopulateGroupFromArgs(g, ctx);
                return new(ctx.Return(ToLuaProxy(g)));
            });
            groupTbl["CreateGroup"] = fnCreateOrFromCards;
            groupTbl["FromCards"] = fnCreateOrFromCards;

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

            // Group.Select(g, player, min, max[, cancelable], ex)（兼容 EDOPro 可选布尔 cancelable）
            groupTbl["Select"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(ToLuaProxy(new EgoGroup()));
                int player = ReadInt32Arg(ctx, 1);
                if ((uint)player > 1U)
                    return ctx.Return();
                int min = ReadInt32Arg(ctx, 2, 1);
                int max = ReadInt32Arg(ctx, 3, min);
                bool cancelable = false;
                int exIdx = 4;
                if (ctx.ArgumentCount > 4 && ctx.GetArgument(4).Type == LuaValueType.Boolean)
                {
                    cancelable = ctx.GetArgument(4).Read<bool>();
                    exIdx = 5;
                }
                LuaValue ex = ctx.ArgumentCount > exIdx ? ctx.GetArgument(exIdx) : LuaValue.Nil;

                List<EgoCard> pool = [.. grp.Where(c => !IsExcluded(c, ex))];
                IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(player, pool, min, max, cancelable, null, ct);
                if (cancelable && chosen.Count == 0)
                    return ctx.Return(LuaValue.Nil);
                return ctx.Return(ToLuaProxy(new EgoGroup(chosen)));
            });

            // Group.FilterSelect(g, player, f, min, max[, cancelable], ex, ...)（兼容 EDOPro 可选布尔 cancelable）
            groupTbl["FilterSelect"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(ToLuaProxy(new EgoGroup()));
                int player = ReadInt32Arg(ctx, 1);
                if ((uint)player > 1U)
                    return ctx.Return();
                LuaValue f = ctx.ArgumentCount > 2 ? ctx.GetArgument(2) : LuaValue.Nil;
                int min = ReadInt32Arg(ctx, 3, 1);
                int max = ReadInt32Arg(ctx, 4, min);
                bool cancelable = false;
                int exIdx = 5;
                if (ctx.ArgumentCount > 5 && ctx.GetArgument(5).Type == LuaValueType.Boolean)
                {
                    cancelable = ctx.GetArgument(5).Read<bool>();
                    exIdx = 6;
                }
                LuaValue ex = ctx.ArgumentCount > exIdx ? ctx.GetArgument(exIdx) : LuaValue.Nil;
                LuaValue[] extra = SliceArgs(ctx, exIdx + 1);

                List<EgoCard> pool = [];
                foreach (EgoCard c in grp)
                {
                    if (!IsExcluded(c, ex) && await EvalFilterAsync(f, c, extra, ct))
                        pool.Add(c);
                }

                IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(player, pool, min, max, cancelable, null, ct);
                if (cancelable && chosen.Count == 0)
                    return ctx.Return(LuaValue.Nil);
                return ctx.Return(ToLuaProxy(new EgoGroup(chosen)));
            });

            // Group.SelectUnselect(g, cg, player, finish, cancelable, min, max)
            groupTbl["SelectUnselect"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(LuaValue.Nil);
                EgoGroup? cg = ctx.ArgumentCount > 1 ? UnwrapLuaValue(ctx.GetArgument(1)) as EgoGroup : null;
                int player = ReadInt32Arg(ctx, 2);
                if ((uint)player > 1U)
                    return ctx.Return();
                if (cg is not null)
                {
                    foreach (EgoCard c in grp)
                    {
                        if (cg.Contains(c))
                            return ctx.Return();
                    }
                }
                bool finishable = ctx.ArgumentCount > 3 && ctx.GetArgument(3).ToBoolean();
                bool cancelable = ctx.ArgumentCount > 4 && ctx.GetArgument(4).ToBoolean();
                int min = ReadInt32Arg(ctx, 5, 1);
                int max = ReadInt32Arg(ctx, 6, 1);
                if (min > max)
                    return ctx.Return();

                List<EgoCard> selectCards = [.. grp];
                List<EgoCard> unselectCards = cg is not null ? [.. cg] : [];
                EgoCard? chosen = await _duel.SelectUnselectCardAsync(player, selectCards, unselectCards, finishable, cancelable, min, max, ct);
                return chosen is not null ? ctx.Return(ToLuaProxy(chosen)) : ctx.Return(LuaValue.Nil);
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

            // EDOPro Group.GetClass(g, f, ...) -> 1 基升序去重 LuaTable
            groupTbl["GetClass"] = new LuaFunction(async (ctx, ct) =>
            {
                LuaTable resTbl = new();
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(resTbl);
                LuaValue f = ctx.GetArgument(1);
                LuaValue[] extra = SliceArgs(ctx, 2);
                SortedSet<long> distinct = [];
                foreach (EgoCard c in grp)
                    distinct.Add((long)await EvalNumericSelectorAsync(f, c, extra, ct));
                int idx = 1;
                foreach (long val in distinct)
                    resTbl[idx++] = (double)val;
                return ctx.Return(resTbl);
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

            // Group.GetMinGroup / Group.GetMaxGroup -> (subGroup, extremeVal)，空集合返回 0 个值（nil）严格对齐 C++
            groupTbl["GetMinGroup"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp || grp.Count == 0)
                    return ctx.Return();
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
                    return ctx.Return();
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
                return cancelable && chosen.Count == 0 ? ctx.Return(LuaValue.Nil) : ctx.Return(ToLuaProxy(new EgoGroup(chosen)));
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
                return ctx.Return((double)unchecked((long)mask));
            });

            groupTbl["GetBitwiseAnd"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 2 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(-1.0);
                LuaValue f = ctx.GetArgument(1);
                LuaValue[] extra = SliceArgs(ctx, 2);
                ulong mask = ulong.MaxValue;
                for (int i = 0; i < grp.Count; i++)
                    mask &= unchecked((ulong)(long)await EvalNumericSelectorAsync(f, grp[i], extra, ct));
                return ctx.Return((double)unchecked((long)mask));
            });

            // Group.CheckWithSumEqual(g, f, acc, min, max, ...) -> (found, shouldContinue)（消费 Duel.SetSelectedCard，兼容双返回值与 16 位高低字）
            groupTbl["CheckWithSumEqual"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 3 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(false, false);
                LuaValue f = ctx.GetArgument(1);
                int targetSum = ReadInt32Arg(ctx, 2);
                int min = ReadInt32Arg(ctx, 3, 1);
                int max = ReadInt32Arg(ctx, 4, 99);
                LuaValue[] extra = SliceArgs(ctx, 5);
                EgoGroup must = _bridge?.DuelGrabSelectedCard() ?? new EgoGroup();
                Dictionary<EgoCard, (int, int)> vals = new(ReferenceEqualityComparer.Instance);
                foreach (EgoCard m in must)
                    vals[m] = await EvalSumPairAsync(f, m, extra, ct);
                foreach (EgoCard c in grp)
                {
                    if (!vals.ContainsKey(c))
                        vals[c] = await EvalSumPairAsync(f, c, extra, ct);
                }
                (bool found, bool shouldContinue) = grp.CheckWithSumEqual(c => vals[c], targetSum, min, max, must.Count > 0 ? must : null);
                return ctx.Return(found, shouldContinue);
            });

            // Group.CheckWithSumGreater(g, f, acc, ...) -> (found, shouldContinue)（消费 Duel.SetSelectedCard）
            groupTbl["CheckWithSumGreater"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 3 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(false, false);
                LuaValue f = ctx.GetArgument(1);
                int targetSum = ReadInt32Arg(ctx, 2);
                LuaValue[] extra = SliceArgs(ctx, 3);
                EgoGroup must = _bridge?.DuelGrabSelectedCard() ?? new EgoGroup();
                Dictionary<EgoCard, (int, int)> vals = new(ReferenceEqualityComparer.Instance);
                foreach (EgoCard m in must)
                    vals[m] = await EvalSumPairAsync(f, m, extra, ct);
                foreach (EgoCard c in grp)
                {
                    if (!vals.ContainsKey(c))
                        vals[c] = await EvalSumPairAsync(f, c, extra, ct);
                }
                (bool found, bool shouldContinue) = grp.CheckWithSumGreater(c => vals[c], targetSum, must.Count > 0 ? must : null);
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

            // Group.Remove(g, f, ex, ...) -> 原地剔除符合条件的卡片并返回自身（EDOPro 链式风格）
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
                return ctx.Return(ctx.GetArgument(0));
            });

            // Group.SelectWithSumEqual(g, player, f, acc, min, max, ...)（消费 Duel.SetSelectedCard）
            groupTbl["SelectWithSumEqual"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 4 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(ToLuaProxy(new EgoGroup()));
                int player = ReadInt32Arg(ctx, 1);
                if ((uint)player > 1U)
                    return ctx.Return();
                LuaValue f = ctx.GetArgument(2);
                int targetSum = ReadInt32Arg(ctx, 3);
                int min = Math.Max(0, ReadInt32Arg(ctx, 4, 1));
                int max = Math.Max(min, ReadInt32Arg(ctx, 5, 99));
                LuaValue[] extra = SliceArgs(ctx, 6);

                EgoGroup must = _bridge?.DuelGrabSelectedCard() ?? new EgoGroup();
                List<EgoCard> forced = [.. must];
                int forcedSum = 0;
                foreach (EgoCard m in forced)
                {
                    (int mv1, int mv2) = await EvalSumPairAsync(f, m, extra, ct);
                    forcedSum += mv1 > 0 ? mv1 : mv2;
                }

                EgoCard[] optional = [.. grp.Where(c => !forced.Contains(c))];
                (int V1, int V2)[] vals = new (int, int)[optional.Length];
                for (int i = 0; i < optional.Length; i++)
                    vals[i] = await EvalSumPairAsync(f, optional[i], extra, ct);

                List<EgoCard> solution = [.. forced];
                int remMin = Math.Max(0, min - forced.Count);
                int remMax = Math.Max(0, max - forced.Count);
                if (TryFindSumEqualSubset(optional, vals, 0, targetSum - forcedSum, Math.Min(min, solution.Count + remMin), Math.Min(max, forced.Count + optional.Length), solution))
                    return ctx.Return(ToLuaProxy(new EgoGroup(solution)));

                return ctx.Return(ToLuaProxy(new EgoGroup()));
            });

            // Group.SelectWithSumGreater(g, player, f, acc, ...)（消费 Duel.SetSelectedCard）
            groupTbl["SelectWithSumGreater"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount < 4 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoGroup grp)
                    return ctx.Return(ToLuaProxy(new EgoGroup()));
                int player = ReadInt32Arg(ctx, 1);
                if ((uint)player > 1U)
                    return ctx.Return();
                LuaValue f = ctx.GetArgument(2);
                int targetSum = ReadInt32Arg(ctx, 3);
                LuaValue[] extra = SliceArgs(ctx, 4);

                EgoGroup must = _bridge?.DuelGrabSelectedCard() ?? new EgoGroup();
                List<EgoCard> picked = [];
                int acc = 0;
                foreach (EgoCard m in must)
                {
                    (int mv1, int mv2) = await EvalSumPairAsync(f, m, extra, ct);
                    int mv = Math.Max(mv1, mv2);
                    if (mv > 0)
                    {
                        picked.Add(m);
                        acc += mv;
                    }
                }
                if (acc >= targetSum)
                    return ctx.Return(ToLuaProxy(new EgoGroup(picked)));

                EgoCard[] cards = [.. grp.Where(c => !picked.Contains(c))];
                int[] vals = new int[cards.Length];
                for (int i = 0; i < cards.Length; i++)
                {
                    (int v1, int v2) = await EvalSumPairAsync(f, cards[i], extra, ct);
                    vals[i] = Math.Max(v1, v2);
                }

                for (int i = 0; i < cards.Length; i++)
                {
                    if (vals[i] <= 0) continue;
                    picked.Add(cards[i]);
                    acc += vals[i];
                    if (acc >= targetSum)
                        return ctx.Return(ToLuaProxy(new EgoGroup(picked)));
                }
                return ctx.Return(ToLuaProxy(new EgoGroup()));
            });
        }

        // ===== Effect 官方多返回值与 EDOPro 扩展表参数支持 =====
        if (_effectLibTable is LuaTable effectTbl)
        {
            effectTbl["SetLabel"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoEffect eff)
                    return new(ctx.Return());

                List<long> labels = [];
                if (ctx.ArgumentCount == 2 && ctx.GetArgument(1).Type == LuaValueType.Table && ctx.GetArgument(1).TryRead<LuaTable>(out LuaTable lblTbl))
                {
                    for (int idx = 1; ; idx++)
                    {
                        LuaValue item = lblTbl[idx];
                        if (item.Type == LuaValueType.Nil)
                            break;
                        labels.Add(item.Type == LuaValueType.Number && item.TryRead<double>(out double td) && double.IsFinite(td) ? (long)td : 0L);
                    }
                }
                else
                {
                    for (int i = 1; i < ctx.ArgumentCount; i++)
                    {
                        LuaValue v = ctx.GetArgument(i);
                        labels.Add(v.Type == LuaValueType.Number && v.TryRead<double>(out double d) && double.IsFinite(d) ? (long)d : 0L);
                    }
                }
                eff.SetLabels(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(labels));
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

            // 官方语义：Effect.GetProperty(e) -> (flag1, flag2) 双整数返回
            effectTbl["GetProperty"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoEffect eff)
                    return new(ctx.Return());
                return new(ctx.Return((double)(ulong)eff.Property, (double)(ulong)eff.Property2));
            });

            // EDOPro 语义：Effect.GetReset(e) -> (reset_flag, reset_count)
            effectTbl["GetReset"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoEffect eff)
                    return new(ctx.Return(0.0, 0.0));
                return new(ctx.Return((double)(uint)eff.Reset, (double)eff.ResetCount));
            });

            // EDOPro 语义：Effect.GetTargetRange(e) -> (s_range, o_range)
            effectTbl["GetTargetRange"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoEffect eff)
                    return new(ctx.Return(0.0, 0.0));
                return new(ctx.Return((double)eff.TargetRangeSelf, (double)eff.TargetRangeOpp));
            });

            // EDOPro 语义：Effect.GetHintTiming(e) -> (self_timing, opp_timing)
            effectTbl["GetHintTiming"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoEffect eff)
                    return new(ctx.Return(0.0, 0.0));
                return new(ctx.Return((double)eff.HintTimingSelf, (double)eff.HintTimingOpp));
            });

            // EDOPro 语义：Effect.GetCountLimit(e) -> (remaining, max, count_code, count_flag, count_hopt_index)
            effectTbl["GetCountLimit"] = new LuaFunction((ctx, _) =>
            {
                if (ctx.ArgumentCount < 1 || UnwrapLuaValue(ctx.GetArgument(0)) is not EgoEffect eff)
                    return new(ReturnMultiple(ctx, [0.0, 0.0, 0.0, 0.0, 0.0]));
                int handlerPlayer = eff.IsFieldGlobal ? eff.FieldPlayer : eff.Handler.Controller;
                int remaining = _duel.Chains.GetRemainingCountLimit(handlerPlayer, eff);
                return new(ReturnMultiple(ctx, [
                    (double)remaining,
                    (double)eff.CountLimit,
                    (double)eff.CountLimitCode,
                    (double)eff.ShiftedCountFlag,
                    (double)eff.CountLimitHoptIndex
                ]));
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

        // ===== Debug 变参日志与 CardToStringWrapper 支持 =====
        if (state.Environment["Debug"].TryRead<LuaTable>(out LuaTable debugTbl))
        {
            debugTbl["Message"] = new LuaFunction((ctx, _) =>
            {
                for (int i = 0; i < ctx.ArgumentCount; i++)
                {
                    LuaValue arg = ctx.GetArgument(i);
                    object? host = UnwrapLuaValue(arg);
                    string formatted = host switch
                    {
                        null => "nil",
                        bool b => b ? "true" : "false",
                        double d => d.ToString(CultureInfo.InvariantCulture),
                        string s => s,
                        EgoCard c => $"Card: c{c.Code}",
                        EgoGroup g => $"Group({g.Count})",
                        EgoEffect e => $"Effect({e.EffectId})",
                        _ => arg.ToString() ?? "userdata"
                    };
                    _duel.Log(formatted, EgoLogType.FromScript);
                }
                return new(ctx.Return());
            });

            debugTbl["CardToStringWrapper"] = new LuaFunction(async (ctx, ct) =>
            {
                if (ctx.ArgumentCount > 0 && UnwrapLuaValue(ctx.GetArgument(0)) is EgoCard card)
                {
                    if (debugTbl["CardToString"].TryRead<LuaFunction>(out LuaFunction ctsFn))
                    {
                        LuaValue[] res = await state.CallAsync(ctsFn, [ctx.GetArgument(0)], ct);
                        if (res.Length > 0)
                            return ctx.Return(res[0]);
                    }
                    return ctx.Return($"Card: c{card.Code} (id={card.CardId})");
                }
                return ctx.Return("userdata");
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

    private static EgoChainInfo MapEdoSequentialChainInfo(int edoFlag) => edoFlag switch
    {
        1 => EgoChainInfo.TriggeringEffect,
        2 => EgoChainInfo.TriggeringPlayer,
        3 => EgoChainInfo.TriggeringController,
        4 => EgoChainInfo.TriggeringLocation,
        5 => EgoChainInfo.TriggeringLocationSymbolic,
        6 => EgoChainInfo.TriggeringSequence,
        7 => EgoChainInfo.TriggeringSequenceSymbolic,
        8 => EgoChainInfo.TargetCards,
        9 => EgoChainInfo.TargetPlayer,
        10 => EgoChainInfo.TargetParam,
        11 => EgoChainInfo.DisableReason,
        12 => EgoChainInfo.DisablePlayer,
        13 => EgoChainInfo.ChainId,
        14 => EgoChainInfo.Type,
        15 => EgoChainInfo.ExtType,
        16 => EgoChainInfo.TriggeringPosition,
        17 => EgoChainInfo.TriggeringCode,
        18 => EgoChainInfo.TriggeringCode2,
        19 => EgoChainInfo.TriggeringType,
        20 => EgoChainInfo.TriggeringLevel,
        21 => EgoChainInfo.TriggeringRank,
        22 => EgoChainInfo.TriggeringAttribute,
        23 => EgoChainInfo.TriggeringRace,
        24 => EgoChainInfo.TriggeringAttack,
        25 => EgoChainInfo.TriggeringDefense,
        26 => EgoChainInfo.TriggeringStatus,
        27 => EgoChainInfo.TriggeringSummonLocation,
        28 => EgoChainInfo.TriggeringSummonType,
        29 => EgoChainInfo.TriggeringSummonProcComplete,
        30 => EgoChainInfo.TriggeringSetcodes,
        31 => EgoChainInfo.TriggeringLink,
        32 => EgoChainInfo.TriggeringLScale,
        33 => EgoChainInfo.TriggeringRScale,
        _ => EgoChainInfo.None
    };

    private LuaValue ResolveChainInfoValue(EgoChainLink? link, EgoChainInfo info)
    {
        if (link is null)
            return LuaValue.Nil;

        switch (info)
        {
            case EgoChainInfo.ChainCount: return (double)link.ChainNumber;
            case EgoChainInfo.ChainId: return (double)link.ChainId;
            case EgoChainInfo.TriggeringEffect: return ToLuaProxy(link.Effect);
            case EgoChainInfo.TriggeringPlayer: return (double)link.TriggerPlayer;
            case EgoChainInfo.TriggeringController: return (double)link.TriggerController;
            case EgoChainInfo.TriggeringLocation: return (double)((uint)link.TriggerLocation & ~0x1C00U);
            case EgoChainInfo.TriggeringLocationSymbolic:
            {
                if (link.TriggerLocation == CardLocation.MonsterZone)
                    return (double)(uint)(link.TriggerSequence >= 5 ? EgoSymbolicLocation.EMZone : EgoSymbolicLocation.MMZone);
                if (link.TriggerLocation == CardLocation.SpellZone)
                    return (double)(uint)(link.TriggerSequence == 5 ? (uint)CardLocation.FieldZone : (uint)EgoSymbolicLocation.STZone);
                return (double)(int)link.TriggerLocation;
            }
            case EgoChainInfo.TriggeringSequence: return (double)link.TriggerSequence;
            case EgoChainInfo.TriggeringSequenceSymbolic:
            {
                if (link.TriggerLocation == CardLocation.FieldZone || (link.TriggerLocation == CardLocation.SpellZone && link.TriggerSequence == 5))
                    return 0.0;
                if (link.TriggerLocation == CardLocation.MonsterZone && link.TriggerSequence >= 5)
                    return (double)(link.TriggerSequence - 5);
                if (link.TriggerLocation == CardLocation.PendulumZone && _duel is not null)
                {
                    (int pLeft, _) = _duel.Zones.GetPendulumZoneSlots();
                    return link.TriggerSequence == pLeft || link.TriggerSequence == 0 ? 0.0 : 1.0;
                }
                return (double)link.TriggerSequence;
            }
            case EgoChainInfo.TriggeringPosition: return (double)(int)link.TriggerPosition;
            case EgoChainInfo.TriggeringCode: return (double)(link.TriggerCode != 0 ? link.TriggerCode : link.Handler.GetCode());
            case EgoChainInfo.TriggeringCode2: return (double)link.Handler.GetAnotherCode();
            case EgoChainInfo.TriggeringType: return (double)link.Handler.GetTypeFlags();
            case EgoChainInfo.TriggeringLevel: return (double)link.Handler.GetLevel();
            case EgoChainInfo.TriggeringRank: return (double)link.Handler.GetRank();
            case EgoChainInfo.TriggeringLScale: return (double)link.Handler.GetLeftScale();
            case EgoChainInfo.TriggeringRScale: return (double)link.Handler.GetRightScale();
            case EgoChainInfo.TriggeringLink: return (double)link.Handler.GetLink();
            case EgoChainInfo.TriggeringAttribute: return (double)link.Handler.GetAttribute();
            case EgoChainInfo.TriggeringRace: return (double)link.Handler.GetRace();
            case EgoChainInfo.TriggeringAttack: return (double)link.Handler.GetAttack();
            case EgoChainInfo.TriggeringDefense: return (double)link.Handler.GetDefense();
            case EgoChainInfo.TriggeringStatus: return (double)(uint)link.Handler.Status;
            case EgoChainInfo.TriggeringSummonLocation: return (double)(uint)link.Handler.SummonLocation;
            case EgoChainInfo.TriggeringSummonType: return (double)(uint)link.Handler.SummonType;
            case EgoChainInfo.TriggeringSummonProcComplete: return link.Handler.IsStatus(EgoCardStatus.ProcComplete);
            case EgoChainInfo.TriggeringSetcodes:
            {
                ushort[] setCodes = link.Handler.GetEffectiveSetCodes();
                LuaTable tbl = new();
                for (int i = 0; i < setCodes.Length; i++)
                    tbl[i + 1] = (double)setCodes[i];
                return tbl;
            }
            case EgoChainInfo.TargetCards: return ToLuaProxy(link.Context.Targets.Clone());
            case EgoChainInfo.TargetPlayer: return (double)link.Context.TargetPlayer;
            case EgoChainInfo.TargetParam: return (double)link.Context.TargetParam;
            case EgoChainInfo.DisableReason: return link.DisableReason is not null ? ToLuaProxy(link.DisableReason) : LuaValue.Nil;
            case EgoChainInfo.DisablePlayer: return (double)link.DisablePlayer;
            case EgoChainInfo.Type:
            {
                uint ct = link.Handler.GetTypeFlags() & 0x7U;
                return (double)(ct == ((uint)CardType.Monster | (uint)CardType.Trap) ? (uint)CardType.Monster : ct);
            }
            case EgoChainInfo.ExtType: return (double)link.Handler.GetTypeFlags();
            default: return LuaValue.Nil;
        }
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
