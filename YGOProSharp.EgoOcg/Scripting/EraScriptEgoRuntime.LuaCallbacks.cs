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
                    mt["__len"] = new LuaFunction((ctx, _) =>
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

                    mt["__add"] = new LuaFunction((ctx, _) =>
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

                    mt["__sub"] = new LuaFunction((ctx, _) =>
                    {
                        EgoGroup res = ctx.ArgumentCount > 0 && UnwrapLuaValue(ctx.GetArgument(0)) is EgoGroup g0
                            ? g0.Clone()
                            : new EgoGroup();
                        if (ctx.ArgumentCount > 1)
                        {
                            object? rhs = UnwrapLuaValue(ctx.GetArgument(1));
                            if (rhs is EgoGroup g1) res.Sub(g1);
                            else if (rhs is EgoCard c1) res.RemoveCard(c1);
                        }
                        return new(ctx.Return(ToLuaProxy(res)));
                    });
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

        // ===== Card 变参重载（IsCode / IsSetCard）=====

        if (cardTbl is not null)
        {
            cardTbl["IsCode"] = new LuaFunction((ctx, _) =>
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

            cardTbl["IsSetCard"] = new LuaFunction((ctx, _) =>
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
        }

        // ===== Effect EDOPro 扩展表参数支持（SetCountLimit(e, count, {code, hoptIdx}, flag)）=====
        if (_effectLibTable is LuaTable effectTbl)
        {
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
