using System.Globalization;
using System.Numerics;
using NLua;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;

namespace YGOProSharp.EgoOcg.Scripting;

public sealed partial class EraScriptEgoRuntime
{
    private static bool IsExcluded(EgoCard candidate, object? exVal) => exVal switch
    {
        EgoCard exCard => ReferenceEquals(candidate, exCard),
        EgoGroup exGroup => exGroup.Contains(candidate),
        _ => false
    };

    private bool EvalFilter(object? filterVal, EgoCard candidate, object?[] extraArgs)
    {
        if (filterVal is null)
            return true;
        if (filterVal is not LuaFunction fn)
            return true;

        object?[] callArgs = new object?[1 + extraArgs.Length];
        callArgs[0] = candidate;
        for (int i = 0; i < extraArgs.Length; i++)
            callArgs[1 + i] = extraArgs[i];

        try
        {
            object?[] res = InvokeLuaSync(fn, callArgs);
            return res.Length > 0 && IsLuaTruthy(res[0]);
        }
        catch (Exception ex)
        {
            _duel?.Log($"[LuaError] Filter callback (c{candidate.OriginalCode}): {ExtractLuaMessage(ex)}", EgoLogType.Error);
            return false;
        }
    }

    private double EvalNumericSelector(object? fnVal, EgoCard candidate, object?[] extraArgs)
    {
        if (fnVal is not LuaFunction fn)
            return 0.0;

        object?[] callArgs = new object?[1 + extraArgs.Length];
        callArgs[0] = candidate;
        for (int i = 0; i < extraArgs.Length; i++)
            callArgs[1 + i] = extraArgs[i];

        try
        {
            object?[] res = InvokeLuaSync(fn, callArgs);
            return res.Length > 0 && res[0] is not null && IsNumeric(res[0])
                ? Convert.ToDouble(res[0], CultureInfo.InvariantCulture)
                : 0.0;
        }
        catch (Exception ex)
        {
            _duel?.Log($"[LuaError] Numeric selector (c{candidate.OriginalCode}): {ExtractLuaMessage(ex)}", EgoLogType.Error);
            return 0.0;
        }
    }

    private (int V1, int V2) EvalSumPair(object? fnVal, EgoCard candidate, object?[] extraArgs)
    {
        if (fnVal is not LuaFunction fn)
            return ((int)candidate.GetLevel(), 0);

        object?[] callArgs = new object?[1 + extraArgs.Length];
        callArgs[0] = candidate;
        for (int i = 0; i < extraArgs.Length; i++)
            callArgs[1 + i] = extraArgs[i];

        try
        {
            object?[] res = InvokeLuaSync(fn, callArgs);
            if (res.Length >= 2 && IsNumeric(res[0]) && IsNumeric(res[1]))
                return (ToInt32Unchecked(res[0]!), ToInt32Unchecked(res[1]!));
            int raw = res.Length >= 1 && res[0] is not null && IsNumeric(res[0]) ? ToInt32Unchecked(res[0]!) : 0;
            return (raw & 0xFFFF, (raw >> 16) & 0xFFFF);
        }
        catch (Exception ex)
        {
            _duel?.Log($"[LuaError] Sum selector (c{candidate.OriginalCode}): {ExtractLuaMessage(ex)}", EgoLogType.Error);
            return (0, 0);
        }
    }

    private EgoGroup CollectFiltered(
        int player,
        CardLocation selfLoc,
        CardLocation oppLoc,
        object? filterVal,
        object? exVal,
        object?[] extraArgs,
        bool requireTargetable)
    {
        EgoGroup all = _duel!.GetMatchingGroup(player, selfLoc, oppLoc);
        EgoGroup matched = new();
        foreach (EgoCard card in all)
        {
            if (IsExcluded(card, exVal))
                continue;
            if (requireTargetable && !card.CanBeTargetedByEffect(_duel!.Chains.ActiveContextLink?.Effect, player))
                continue;
            if (EvalFilter(filterVal, card, extraArgs))
                matched.AddCard(card);
        }
        return matched;
    }

    private void InstallDuelAndGroupCallbacks()
    {
        if (_duel is null)
            return;

        // ==================== Duel 过滤、多返回与协程挂起原语 ====================
        if (_duelLibTable is { } duelTbl)
        {
            duelTbl["GetMatchingGroup"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Count >= 3 && IsNumeric(ctx.Get(0)))
                {
                    return HostReturn.Single(_duel.GetMatchingGroup(
                        ctx.GetInt32(0),
                        (CardLocation)ctx.GetInt32(1),
                        (CardLocation)ctx.GetInt32(2)));
                }
                return HostReturn.Single(CollectFiltered(
                    ctx.GetInt32(1),
                    (CardLocation)ctx.GetInt32(2),
                    (CardLocation)ctx.GetInt32(3),
                    ctx.Get(0),
                    ctx.Get(4),
                    ctx.Slice(5),
                    requireTargetable: false));
            });

            duelTbl["GetMatchingGroupCount"] = CreateLuaCallback(ctx =>
                HostReturn.Single((long)CollectFiltered(
                    ctx.GetInt32(1),
                    (CardLocation)ctx.GetInt32(2),
                    (CardLocation)ctx.GetInt32(3),
                    ctx.Get(0),
                    ctx.Get(4),
                    ctx.Slice(5),
                    requireTargetable: false).Count));

            duelTbl["GetFirstMatchingCard"] = CreateLuaCallback(ctx =>
                HostReturn.Single(CollectFiltered(
                    ctx.GetInt32(1),
                    (CardLocation)ctx.GetInt32(2),
                    (CardLocation)ctx.GetInt32(3),
                    ctx.Get(0),
                    ctx.Get(4),
                    ctx.Slice(5),
                    requireTargetable: false).GetFirst()));

            duelTbl["IsExistingMatchingCard"] = CreateLuaCallback(ctx =>
                HostReturn.Single(CollectFiltered(
                    ctx.GetInt32(1),
                    (CardLocation)ctx.GetInt32(2),
                    (CardLocation)ctx.GetInt32(3),
                    ctx.Get(0),
                    ctx.Get(5),
                    ctx.Slice(6),
                    requireTargetable: false).Count >= Math.Max(1, ctx.GetInt32(4, 1))));

            duelTbl["IsExistingTarget"] = CreateLuaCallback(ctx =>
                HostReturn.Single(CollectFiltered(
                    ctx.GetInt32(1),
                    (CardLocation)ctx.GetInt32(2),
                    (CardLocation)ctx.GetInt32(3),
                    ctx.Get(0),
                    ctx.Get(5),
                    ctx.Slice(6),
                    requireTargetable: true).Count >= Math.Max(1, ctx.GetInt32(4, 1))));

            duelTbl["GetTargetCount"] = CreateLuaCallback(ctx =>
                HostReturn.Single((long)CollectFiltered(
                    ctx.GetInt32(1),
                    (CardLocation)ctx.GetInt32(2),
                    (CardLocation)ctx.GetInt32(3),
                    ctx.Get(0),
                    ctx.Get(4),
                    ctx.Slice(5),
                    requireTargetable: true).Count));

            duelTbl["SelectMatchingCard"] = CreateLuaCallback(ctx =>
            {
                int selPlayer = ctx.GetInt32(0);
                int player = ctx.GetInt32(2, selPlayer);
                int min = ctx.GetInt32(5, 1);
                int max = ctx.GetInt32(6, min);
                EgoGroup candidates = CollectFiltered(
                    player,
                    (CardLocation)ctx.GetInt32(3),
                    (CardLocation)ctx.GetInt32(4),
                    ctx.Get(1),
                    ctx.Get(7),
                    ctx.Slice(8),
                    requireTargetable: false);
                List<EgoCard> pool = [.. candidates];
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                {
                    IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(selPlayer, pool, min, max, cancelable: false, null, ct);
                    return HostReturn.Single(new EgoGroup(chosen));
                });
            });

            duelTbl["SelectTarget"] = CreateLuaCallback(ctx =>
            {
                int selPlayer = ctx.GetInt32(0);
                int player = ctx.GetInt32(2, selPlayer);
                int min = ctx.GetInt32(5, 1);
                int max = ctx.GetInt32(6, min);
                EgoGroup candidates = CollectFiltered(
                    player,
                    (CardLocation)ctx.GetInt32(3),
                    (CardLocation)ctx.GetInt32(4),
                    ctx.Get(1),
                    ctx.Get(7),
                    ctx.Slice(8),
                    requireTargetable: true);
                List<EgoCard> pool = [.. candidates];
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                {
                    IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(selPlayer, pool, min, max, cancelable: false, null, ct);
                    EgoGroup result = new(chosen);
                    _duel.LuaBridge.DuelSetTargetCard(result);
                    return HostReturn.Single(result);
                });
            });

            duelTbl["SelectYesNo"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                uint desc = ctx.GetUInt32(1);
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                    HostReturn.Single(await _duel.SelectYesNoAsync(player, $"desc:{desc}", desc, ct)));
            });

            duelTbl["SelectEffectYesNo"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                uint desc = ctx.GetUInt32(2);
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                    HostReturn.Single(await _duel.SelectYesNoAsync(player, $"effect_yn:{desc}", desc, ct)));
            });

            duelTbl["SelectOption"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                List<string> opts = [];
                ForEachNumberInArgsOrTable(ctx, 1, ctx.Count - 1, v =>
                    opts.Add(unchecked((uint)v).ToString(CultureInfo.InvariantCulture)));
                if (opts.Count == 0)
                {
                    for (int i = 1; i < ctx.Count; i++)
                        opts.Add(ctx.GetString(i) ?? $"opt{i}");
                }
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                    HostReturn.Single((long)await _duel.SelectOptionAsync(player, opts, null, ct)));
            });

            duelTbl["DiscardHand"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                int min = ctx.GetInt32(2, 1);
                int max = ctx.GetInt32(3, min);
                EgoReason reason = (EgoReason)ctx.GetUInt32(4, (uint)(EgoReason.Discard | EgoReason.Effect));
                EgoGroup candidates = CollectFiltered(player, CardLocation.Hand, 0, ctx.Get(1), ctx.Get(5), ctx.Slice(6), requireTargetable: false);
                List<EgoCard> pool = [.. candidates];
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                {
                    IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(player, pool, min, max, cancelable: false, null, ct);
                    int sent = 0;
                    foreach (EgoCard c in chosen)
                        sent += _duel.SendToGrave(c, reason | EgoReason.Discard);
                    return HostReturn.Single((long)sent);
                });
            });

            duelTbl["GetChainInfo"] = CreateLuaCallback(ctx =>
            {
                EgoChainLink? link = _duel.Chains.GetChainLink(ctx.GetInt32(0));
                if (link is null || ctx.Count < 2)
                    return HostReturn.Zero;

                bool edoSequentialMode = _lua["CHAININFO_TRIGGERING_CONTROLER"] is { } ctrlObj &&
                                         IsNumeric(ctrlObj) && ToInt32Unchecked(ctrlObj) == 3;
                List<object?> results = [];
                ForEachNumberInArgsOrTable(ctx, 1, ctx.Count - 1, rawVal =>
                {
                    EgoChainInfo info = edoSequentialMode ? MapEdoSequentialChainInfo((int)rawVal) : (EgoChainInfo)unchecked((ulong)rawVal);
                    results.Add(ResolveChainInfoValue(link, info));
                });
                return results.Count == 0 ? HostReturn.Zero : HostReturn.Many([.. results]);
            });

            duelTbl["GetChainEvent"] = CreateLuaCallback(ctx =>
            {
                EgoChainLink? link = _duel.Chains.GetChainLink(ctx.GetInt32(0));
                if (link is null)
                    return HostReturn.Zero;
                return HostReturn.Many([
                    link.Context.EventGroup,
                    (long)link.Context.EventPlayer,
                    (long)link.Context.EventValue,
                    link.Context.ReasonEffect,
                    (long)(uint)link.Context.Reason,
                    (long)link.Context.ReasonPlayer
                ]);
            });

            duelTbl["CheckEvent"] = CreateLuaCallback(ctx =>
            {
                EgoEffectCode ev = (EgoEffectCode)ctx.GetUInt32(0);
                bool getInfo = ctx.GetBool(1);
                if (!_duel.Events.TryGetMatchingEventInfo(ev, _duel.Chains.ActiveContextLink, out EgoEffectContext? infoCtx) || infoCtx is null)
                    return HostReturn.Single(false);
                if (!getInfo)
                    return HostReturn.Single(true);
                return HostReturn.Many([
                    true,
                    infoCtx.EventGroup,
                    (long)infoCtx.EventPlayer,
                    (long)infoCtx.EventValue,
                    infoCtx.ReasonEffect,
                    (long)(uint)infoCtx.Reason,
                    (long)infoCtx.ReasonPlayer
                ]);
            });

            LuaFunction MakeOperationInfoQuery(bool possible) => CreateLuaCallback(ctx =>
            {
                EgoChainLink? link = _duel.Chains.GetChainLink(ctx.GetInt32(0));
                if (link is null)
                    return HostReturn.Zero;
                ulong category = ctx.GetUInt64(1);
                List<EgoOperationInfo> list = possible ? link.PossibleOperationInfos : link.OperationInfos;
                for (int i = 0; i < list.Count; i++)
                {
                    EgoOperationInfo op = list[i];
                    if (op.Category == category || (op.Category & category) != 0)
                        return HostReturn.Many([true, op.Targets?.Clone(), (long)op.TargetCount, (long)op.TargetPlayer, (long)op.TargetParam]);
                }
                return HostReturn.Single(false);
            });
            duelTbl["GetOperationInfo"] = MakeOperationInfoQuery(possible: false);
            duelTbl["GetPossibleOperationInfo"] = MakeOperationInfoQuery(possible: true);

            duelTbl["GetFirstTarget"] = CreateLuaCallback(_ =>
            {
                EgoChainLink? link = _duel.Chains.ActiveContextLink;
                if (link is null || link.Context.Targets.Count == 0)
                    return HostReturn.Single(null);
                return HostReturn.Many([.. link.Context.Targets.Cast<object?>()]);
            });

            duelTbl["TossCoin"] = CreateLuaCallback(ctx =>
            {
                byte[] res = _duel.TossCoin(ctx.GetInt32(0), ctx.GetInt32(1, 1));
                return HostReturn.Many([.. res.Select(static b => (object?)(long)b)]);
            });

            duelTbl["TossDice"] = CreateLuaCallback(ctx =>
            {
                byte[] res = _duel.TossDice(ctx.GetInt32(0), ctx.GetInt32(1, 1));
                return HostReturn.Many([.. res.Select(static b => (object?)(long)b)]);
            });

            duelTbl["GetCoinResult"] = CreateLuaCallback(_ =>
            {
                ReadOnlySpan<byte> res = _duel.GetLastCoinResults();
                if (res.Length == 0)
                    return HostReturn.Zero;
                object?[] vals = new object?[res.Length];
                for (int i = 0; i < res.Length; i++) vals[i] = (long)res[i];
                return HostReturn.Many(vals);
            });

            duelTbl["GetDiceResult"] = CreateLuaCallback(_ =>
            {
                ReadOnlySpan<byte> res = _duel.GetLastDiceResults();
                object?[] vals = new object?[5];
                for (int i = 0; i < 5; i++) vals[i] = i < res.Length ? (long)res[i] : 0L;
                return HostReturn.Many(vals);
            });

            duelTbl["SetCoinResult"] = CreateLuaCallback(ctx =>
            {
                int[] vals = new int[ctx.Count];
                for (int i = 0; i < ctx.Count; i++) vals[i] = ctx.GetInt32(i);
                _duel.SetCoinResults(vals);
                return HostReturn.Zero;
            });

            duelTbl["SetDiceResult"] = CreateLuaCallback(ctx =>
            {
                int[] vals = new int[ctx.Count];
                for (int i = 0; i < ctx.Count; i++) vals[i] = ctx.GetInt32(i, 1);
                _duel.SetDiceResults(vals);
                return HostReturn.Zero;
            });

            duelTbl["CheckSynchroMaterial"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard sc)
                    return HostReturn.Single(false);
                int minc = Math.Max(1, ctx.GetInt32(3, 1));
                int maxc = Math.Max(minc, ctx.GetInt32(4, 99));
                uint targetLv = sc.GetLevel();
                if (targetLv == 0)
                    return HostReturn.Single(false);
                EgoCard? smat = ctx.Get(5) as EgoCard;
                List<EgoCard> pool = ctx.Get(6) is EgoGroup mg
                    ? [.. mg]
                    : [.. _duel.Players[sc.Controller].EnumerateMonsters().Where(static m => m.IsFaceUp && m.GetLevel() > 0 && !m.HasActiveEffect(EgoEffectCode.CannotBeSynchroMaterial))];

                List<EgoCard> tuners = [.. pool.Where(m => m.IsType(CardType.Tuner) && EvalFilter(ctx.Get(1), m, []))];
                List<EgoCard> nonTuners = [.. pool.Where(m => EvalFilter(ctx.Get(2), m, []))];

                foreach (EgoCard t in tuners)
                {
                    int rem = (int)targetLv - (int)t.GetLevel();
                    if (rem <= 0) continue;
                    List<EgoCard> others = [.. nonTuners.Where(x => !ReferenceEquals(x, t))];
                    if (smat is not null && !ReferenceEquals(smat, t))
                    {
                        if (!others.Contains(smat)) continue;
                        int afterSmat = rem - (int)smat.GetLevel();
                        if (afterSmat == 0 && minc <= 1) return HostReturn.Single(true);
                        if (afterSmat > 0 && CanReachLevelSum([.. others.Where(x => !ReferenceEquals(x, smat))], 0, afterSmat, Math.Max(0, minc - 1), Math.Max(0, maxc - 1), 0))
                            return HostReturn.Single(true);
                        continue;
                    }
                    if (CanReachLevelSum(others, 0, rem, minc, maxc, 0))
                        return HostReturn.Single(true);
                }
                return HostReturn.Single(false);
            });

            duelTbl["CheckTunerMaterial"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard sc || ctx.Get(1) is not EgoCard tuner)
                    return HostReturn.Single(false);
                int minc = Math.Max(1, ctx.GetInt32(4, 1));
                int maxc = Math.Max(minc, ctx.GetInt32(5, 99));
                int rem = (int)sc.GetLevel() - (int)tuner.GetLevel();
                if (rem <= 0)
                    return HostReturn.Single(false);
                List<EgoCard> pool = ctx.Get(6) is EgoGroup mg
                    ? [.. mg]
                    : [.. _duel.Players[sc.Controller].EnumerateMonsters().Where(static m => m.IsFaceUp && m.GetLevel() > 0 && !m.HasActiveEffect(EgoEffectCode.CannotBeSynchroMaterial))];
                List<EgoCard> others = [.. pool.Where(m => !ReferenceEquals(m, tuner) && EvalFilter(ctx.Get(3), m, []))];
                return HostReturn.Single(CanReachLevelSum(others, 0, rem, minc, maxc, 0));
            });

            duelTbl["CheckXyzMaterial"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard xyzc)
                    return HostReturn.Single(false);
                uint lv = ctx.GetUInt32(2, xyzc.GetRank());
                int minc = Math.Max(1, ctx.GetInt32(3, 2));
                List<EgoCard> pool = ctx.Get(5) is EgoGroup og
                    ? [.. og]
                    : [.. _duel.Players[xyzc.Controller].EnumerateMonsters().Where(static m => m.IsFaceUp && !m.IsType(CardType.Token) && !m.HasActiveEffect(EgoEffectCode.CannotBeXyzMaterial))];
                int matched = pool.Count(m => m.GetXyzLevel(xyzc, lv) != 0 && EvalFilter(ctx.Get(1), m, []));
                return HostReturn.Single(matched >= minc);
            });

            duelTbl["SelectSynchroMaterial"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                if (ctx.Get(1) is not EgoCard sc)
                    return HostReturn.Single(new EgoGroup());
                int minc = Math.Max(1, ctx.GetInt32(4, 1));
                int maxc = Math.Max(minc, ctx.GetInt32(5, 99));
                EgoCard? smat = ctx.Get(6) as EgoCard;
                List<EgoCard> pool = ctx.Get(7) is EgoGroup mg
                    ? [.. mg]
                    : [.. _duel.Players[player].EnumerateMonsters().Where(static m => m.IsFaceUp && m.GetLevel() > 0 && !m.HasActiveEffect(EgoEffectCode.CannotBeSynchroMaterial))];

                List<EgoCard> tuners = [.. pool.Where(m => m.IsType(CardType.Tuner) && EvalFilter(ctx.Get(2), m, []))];
                List<EgoCard> nonTuners = [.. pool.Where(m => EvalFilter(ctx.Get(3), m, []))];
                uint targetLv = sc.GetLevel();

                List<EgoCard> validTuners = [];
                foreach (EgoCard t in tuners)
                {
                    int rem = (int)targetLv - (int)t.GetLevel();
                    if (rem <= 0) continue;
                    List<EgoCard> others = [.. nonTuners.Where(x => !ReferenceEquals(x, t))];
                    if (CanReachLevelSum(others, 0, rem, minc, maxc, 0))
                        validTuners.Add(t);
                }
                if (validTuners.Count == 0)
                    return HostReturn.Single(new EgoGroup());

                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                {
                    EgoCard chosenTuner = validTuners.Count == 1
                        ? validTuners[0]
                        : (await _duel.SelectCardsAsync(player, validTuners, 1, 1, cancelable: true, null, ct)).FirstOrDefault()!;
                    if (chosenTuner is null)
                        return HostReturn.Single(new EgoGroup());

                    int rem = (int)targetLv - (int)chosenTuner.GetLevel();
                    List<EgoCard> others = [.. nonTuners.Where(x => !ReferenceEquals(x, chosenTuner))];
                    List<EgoCard> chosenNonTuners = [];
                    if (smat is not null && !ReferenceEquals(smat, chosenTuner) && others.Contains(smat))
                    {
                        chosenNonTuners.Add(smat);
                        rem -= (int)smat.GetLevel();
                        others.Remove(smat);
                    }
                    if (rem > 0)
                    {
                        (int V1, int V2)[] lvVals = [.. others.Select(static c => ((int)c.GetLevel(), 0))];
                        if (!TryFindSumEqualSubset([.. others], lvVals, 0, rem, Math.Max(1, minc - chosenNonTuners.Count), Math.Max(1, maxc - chosenNonTuners.Count), chosenNonTuners))
                            return HostReturn.Single(new EgoGroup());
                    }
                    EgoGroup res = new([chosenTuner, .. chosenNonTuners]);
                    return HostReturn.Single(res);
                });
            });

            duelTbl["SelectTunerMaterial"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                if (ctx.Get(1) is not EgoCard sc || ctx.Get(2) is not EgoCard tuner)
                    return HostReturn.Single(new EgoGroup());
                int minc = Math.Max(1, ctx.GetInt32(5, 1));
                int maxc = Math.Max(minc, ctx.GetInt32(6, minc));
                int rem = (int)sc.GetLevel() - (int)tuner.GetLevel();
                List<EgoCard> rawPool = ctx.Get(7) is EgoGroup mg ? [.. mg] : [.. _duel.LuaBridge.DuelGetSynchroMaterial(player)];
                List<EgoCard> others = [.. rawPool.Where(c => !ReferenceEquals(c, tuner) && EvalFilter(ctx.Get(4), c, []))];
                (int V1, int V2)[] lvVals = [.. others.Select(static c => ((int)c.GetLevel(), 0))];
                List<EgoCard> solution = [];
                if (rem <= 0 || !TryFindSumEqualSubset([.. others], lvVals, 0, rem, minc, maxc, solution))
                    return HostReturn.Single(new EgoGroup());
                EgoGroup res = new([tuner, .. solution]);
                return HostReturn.Single(res);
            });

            duelTbl["SelectXyzMaterial"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                if (ctx.Get(1) is not EgoCard xyzc)
                    return HostReturn.Single(new EgoGroup());
                uint lv = ctx.GetUInt32(3, xyzc.GetRank());
                int minc = Math.Max(1, ctx.GetInt32(4, 2));
                int maxc = Math.Max(minc, ctx.GetInt32(5, minc));
                List<EgoCard> pool = [.. _duel.Players[player].EnumerateMonsters().Where(m => m.IsFaceUp && !m.IsType(CardType.Token) && !m.HasActiveEffect(EgoEffectCode.CannotBeXyzMaterial) && m.GetXyzLevel(xyzc, lv) != 0 && EvalFilter(ctx.Get(2), m, []))];
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                {
                    IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(player, pool, minc, maxc, cancelable: true, null, ct);
                    return HostReturn.Single(new EgoGroup(chosen));
                });
            });

            // Duel.SelectFusionMaterial：通过纯 Lua 桥接调用 fc 的 EFFECT_FUSION_MATERIAL.Operation，零 C 调用边界支持内部协程挂起
            _lua["__ego_prepare_fusion_op"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                if (ctx.Get(1) is not EgoCard fc)
                    return HostReturn.Zero;
                _duel.LuaBridge.DuelSetFusionMaterial(null);
                EgoEffect? matEff = fc.Effects.FirstOrDefault(static e => e.IsActive && e.Code == EgoEffectCode.FusionMaterial);
                if (matEff?.RawOperation is LuaFunction opFn)
                    return HostReturn.Pair(matEff, opFn);
                EgoGroup fallbackPool = ctx.Get(2) as EgoGroup ?? _duel.LuaBridge.DuelGetFusionMaterial(player);
                return HostReturn.Pair(null, fallbackPool);
            });
            _lua["__ego_grab_fusion_mat"] = CreateLuaCallback(_ => HostReturn.Single(_duel.LuaBridge.GrabFusionMaterials()));
            _lua.DoString("""
                do
                    local prep = __ego_prepare_fusion_op
                    local grab = __ego_grab_fusion_mat
                    __ego_prepare_fusion_op = nil
                    __ego_grab_fusion_mat = nil
                    Duel.SelectFusionMaterial = function(player, fc, mg, gc, chkf)
                        local eff, op_or_pool = prep(player, fc, mg)
                        if eff ~= nil and op_or_pool ~= nil then
                            op_or_pool(eff, player, mg, 0, 0, nil, 0, 0, gc, chkf or 0xff)
                            return grab()
                        end
                        if op_or_pool ~= nil and op_or_pool:GetCount() >= 2 then
                            return op_or_pool:Select(player, 2, 2, nil)
                        end
                        return Group.CreateGroup()
                    end
                end
                """, "<ego_fusion_shim>.lua");

            duelTbl["GetFusionMaterial"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0, -1);
                if ((uint)player > 1U)
                    return HostReturn.Zero;
                CardLocation loc = (CardLocation)ctx.GetUInt32(1, (uint)(CardLocation.Hand | CardLocation.MonsterZone));
                EgoGroup baseGroup = _duel.GetMatchingGroup(player, loc, 0, static c => c.IsMonster && !c.HasActiveEffect(EgoEffectCode.CannotBeMaterial));
                return HostReturn.Pair(baseGroup.Clone(), baseGroup);
            });

            duelTbl["GetReleaseGroup"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                CardLocation locs = ctx.GetBool(1) ? (CardLocation.MonsterZone | CardLocation.Hand) : CardLocation.MonsterZone;
                return HostReturn.Single(_duel.GetMatchingGroup(player, locs, 0, static c => !c.HasActiveEffect(EgoEffectCode.CannotRelease)));
            });

            duelTbl["CheckReleaseGroup"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                int count = Math.Max(1, ctx.GetInt32(2, 1));
                object?[] extra = ctx.Slice(4);
                int matched = _duel.GetMatchingGroup(player, CardLocation.MonsterZone, 0)
                    .Count(c => !c.HasActiveEffect(EgoEffectCode.CannotRelease) && !IsExcluded(c, ctx.Get(3)) && EvalFilter(ctx.Get(1), c, extra));
                return HostReturn.Single(matched >= count);
            });

            duelTbl["SelectReleaseGroup"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                int min = Math.Max(1, ctx.GetInt32(2, 1));
                int max = Math.Max(min, ctx.GetInt32(3, min));
                object?[] extra = ctx.Slice(5);
                List<EgoCard> pool = [.. _duel.GetMatchingGroup(player, CardLocation.MonsterZone, 0)
                    .Where(c => !c.HasActiveEffect(EgoEffectCode.CannotRelease) && !IsExcluded(c, ctx.Get(4)) && EvalFilter(ctx.Get(1), c, extra))];
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                    HostReturn.Single(new EgoGroup(await _duel.SelectCardsAsync(player, pool, min, max, cancelable: false, null, ct))));
            });

            duelTbl["CheckReleaseGroupEx"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                int count = Math.Max(1, ctx.GetInt32(2, 1));
                bool modernSig = ctx.Count >= 5 && IsNumeric(ctx.Get(3)) && ctx.Get(4) is bool;
                bool useHand = !modernSig || ctx.GetBool(4);
                object? ex = modernSig ? ctx.Get(5) : ctx.Get(3);
                object?[] extra = ctx.Slice(modernSig ? 6 : 4);
                CardLocation locs = useHand ? (CardLocation.MonsterZone | CardLocation.Hand) : CardLocation.MonsterZone;
                int matched = _duel.GetMatchingGroup(player, locs, 0)
                    .Count(c => !c.HasActiveEffect(EgoEffectCode.CannotRelease) && !IsExcluded(c, ex) && EvalFilter(ctx.Get(1), c, extra));
                return HostReturn.Single(matched >= count);
            });

            duelTbl["SelectReleaseGroupEx"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                int min = Math.Max(1, ctx.GetInt32(2, 1));
                int max = Math.Max(min, ctx.GetInt32(3, min));
                bool modernSig = ctx.Count >= 6 && IsNumeric(ctx.Get(4)) && ctx.Get(5) is bool;
                bool useHand = !modernSig || ctx.GetBool(5);
                object? ex = modernSig ? ctx.Get(6) : ctx.Get(4);
                object?[] extra = ctx.Slice(modernSig ? 7 : 5);
                CardLocation locs = useHand ? (CardLocation.MonsterZone | CardLocation.Hand) : CardLocation.MonsterZone;
                List<EgoCard> pool = [.. _duel.GetMatchingGroup(player, locs, 0)
                    .Where(c => !c.HasActiveEffect(EgoEffectCode.CannotRelease) && !IsExcluded(c, ex) && EvalFilter(ctx.Get(1), c, extra))];
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                    HostReturn.Single(new EgoGroup(await _duel.SelectCardsAsync(player, pool, min, max, cancelable: false, null, ct))));
            });

            duelTbl["SelectTribute"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                EgoCard? target = ctx.Get(1) as EgoCard;
                int min = Math.Max(0, ctx.GetInt32(2, 1));
                int max = Math.Max(min, ctx.GetInt32(3, min));
                EgoGroup poolGrp = ctx.Get(4) as EgoGroup ?? (target is not null ? _duel.GetTributeGroup(target) : new EgoGroup());
                List<EgoCard> pool = [.. poolGrp];
                if (pool.Count == 0 || max == 0)
                    return HostReturn.Single(new EgoGroup());
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                    HostReturn.Single(new EgoGroup(await _duel.SelectCardsAsync(player, pool, Math.Min(min, pool.Count), Math.Min(max, pool.Count), cancelable: false, null, ct))));
            });

            duelTbl["SpecialSummon"] = CreateLuaCallback(ctx =>
            {
                object? target = ctx.Get(0);
                if (target is null)
                    return HostReturn.Single(0L);

                EgoSummonType sumType;
                int sumPlayer, destPlayer;
                bool noCheck = false, noLimit = false;
                CardPosition allowedPos;
                uint zone = 0xFFU;

                if (ctx.Count >= 4 && ctx.Get(3) is not null)
                {
                    uint st = ctx.GetUInt32(1);
                    sumType = st == 0 ? EgoSummonType.Special : ((EgoSummonType)st | EgoSummonType.Special);
                    sumPlayer = ctx.GetInt32(2);
                    destPlayer = ctx.GetInt32(3, sumPlayer);
                    noCheck = ctx.GetBool(4);
                    noLimit = ctx.GetBool(5);
                    uint rawPos = ctx.GetUInt32(6, (uint)CardPosition.FaceUp);
                    allowedPos = rawPos == 0 ? CardPosition.FaceUp : (CardPosition)rawPos;
                    zone = ctx.GetUInt32(7, 0xFFU);
                }
                else
                {
                    sumType = EgoSummonType.Special;
                    sumPlayer = ctx.GetInt32(1);
                    destPlayer = sumPlayer;
                    uint rawPos = ctx.GetUInt32(2, (uint)CardPosition.FaceUpAttack);
                    allowedPos = rawPos == 0 ? CardPosition.FaceUpAttack : (CardPosition)rawPos;
                }

                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                {
                    if (target is EgoCard single)
                    {
                        bool ok = await _duel.SpecialSummonAsync(single, destPlayer, allowedPos, sumType, sumPlayer, zone, ct, noCheck, noLimit);
                        return HostReturn.Single(ok ? 1L : 0L);
                    }
                    if (target is EgoGroup grp)
                    {
                        int count = await _duel.SpecialSummonGroupAsync(grp, destPlayer, allowedPos, sumType, sumPlayer, zone, noCheck, noLimit, ct);
                        return HostReturn.Single((long)count);
                    }
                    return HostReturn.Single(0L);
                });
            });

            duelTbl["SpecialSummonStep"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card)
                    return HostReturn.Single(false);
                uint st = ctx.GetUInt32(1);
                EgoSummonType sumType = st == 0 ? EgoSummonType.Special : ((EgoSummonType)st | EgoSummonType.Special);
                int sumPlayer = ctx.GetInt32(2);
                int destPlayer = ctx.GetInt32(3, sumPlayer);
                bool noCheck = ctx.GetBool(4);
                bool noLimit = ctx.GetBool(5);
                uint rawPos = ctx.GetUInt32(6, (uint)CardPosition.FaceUp);
                CardPosition allowedPos = rawPos == 0 ? CardPosition.FaceUp : (CardPosition)rawPos;
                uint zone = ctx.GetUInt32(7, 0xFFU);

                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                {
                    bool ok = await _duel.SpecialSummonStepAsync(card, destPlayer, allowedPos, sumType, sumPlayer, zone, noCheck, noLimit, ct);
                    return HostReturn.Single(ok);
                });
            });

            duelTbl["MoveToField"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card || ctx.Count < 5)
                    return HostReturn.Single(false);
                int movePlayer = ctx.GetInt32(1);
                int targetPlayer = ctx.GetInt32(2, movePlayer);
                CardLocation dest = (CardLocation)ctx.GetUInt32(3, (uint)CardLocation.MonsterZone);
                CardPosition pos = (CardPosition)ctx.GetUInt32(4, (uint)CardPosition.FaceUp);
                bool enabled = ctx.Count <= 5 || ctx.GetBool(5, true);
                uint zone = ctx.GetUInt32(6, 0xFFU);
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                    HostReturn.Single(await _duel.MoveToFieldAsync(card, movePlayer, targetPlayer, dest, pos, enabled, zone, ct)));
            });

            duelTbl["SelectField"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                int count = ctx.GetInt32(1, 1);
                CardLocation s = (CardLocation)ctx.GetUInt32(2);
                CardLocation o = (CardLocation)ctx.GetUInt32(3);
                uint filter = ctx.GetUInt32(4);
                uint hint = ctx.GetUInt32(5);
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                    HostReturn.Single((long)await _duel.SelectFieldZoneMaskAsync(player, count, s, o, filter, requireEmpty: false, isDisableField: false, hint, ct)));
            });

            duelTbl["SelectDisableField"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                int count = ctx.GetInt32(1, 1);
                CardLocation s = (CardLocation)ctx.GetUInt32(2);
                CardLocation o = (CardLocation)ctx.GetUInt32(3);
                uint filter = ctx.GetUInt32(4);
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                    HostReturn.Single((long)await _duel.SelectFieldZoneMaskAsync(player, count, s, o, filter, requireEmpty: true, isDisableField: true, 0U, ct)));
            });

            duelTbl["SelectFieldZone"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                int count = ctx.GetInt32(1, 1);
                CardLocation s = (CardLocation)ctx.GetUInt32(2);
                CardLocation o = (CardLocation)ctx.GetUInt32(3);
                uint filter = ctx.GetUInt32(4);
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                    HostReturn.Single((long)await _duel.SelectFieldZoneMaskAsync(player, count, s, o, filter, requireEmpty: false, isDisableField: false, 0U, ct)));
            });

            duelTbl["RemoveOverlayCard"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                CardLocation s = (CardLocation)ctx.GetInt32(1);
                CardLocation o = (CardLocation)ctx.GetInt32(2);
                int min = Math.Max(1, ctx.GetInt32(3, 1));
                int max = Math.Max(min, ctx.GetInt32(4, min));
                EgoReason reason = (EgoReason)ctx.GetUInt32(5, (uint)EgoReason.Cost);
                EgoGroup mats = _duel.GetOverlayGroup(player, s, o);
                if (mats.Count < min)
                    return HostReturn.Single(0L);
                List<EgoCard> pool = [.. mats];
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                {
                    IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(player, pool, min, Math.Min(max, pool.Count), cancelable: false, null, ct);
                    int removed = 0;
                    foreach (EgoCard c in chosen)
                        removed += _duel.SendToGrave(c, reason);
                    return HostReturn.Single((long)removed);
                });
            });

            duelTbl["SelectPosition"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                EgoCard? card = ctx.Get(1) as EgoCard;
                CardPosition allowed = (CardPosition)ctx.GetUInt32(2, (uint)CardPosition.FaceUpAttack);
                if (card is null)
                    return HostReturn.Single((long)(int)allowed);
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                    HostReturn.Single((long)(int)await _duel.SelectPositionAsync(player, card, allowed, ct)));
            });

            LuaFunction fnAnnounceRange = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                int min = ctx.GetInt32(1, 1);
                int max = ctx.GetInt32(2, 12);
                if (min > max) (min, max) = (max, min);
                HashSet<int> excluded = [];
                if (ctx.Count > 3)
                    ForEachNumberInArgsOrTable(ctx, 3, ctx.Count - 1, v => excluded.Add(unchecked((int)v)));
                List<int> options = [];
                for (int val = min; val <= max; val++)
                {
                    if (!excluded.Contains(val)) options.Add(val);
                }
                if (options.Count == 0)
                    return HostReturn.Zero;
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                {
                    int idx = await _duel.SelectOptionAsync(player, [.. options.Select(static l => l.ToString(CultureInfo.InvariantCulture))], null, ct);
                    idx = Math.Clamp(idx, 0, options.Count - 1);
                    return HostReturn.Pair((long)options[idx], (long)idx);
                });
            });
            duelTbl["AnnounceLevel"] = fnAnnounceRange;
            duelTbl["AnnounceNumberRange"] = fnAnnounceRange;

            duelTbl["AnnounceNumber"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                List<int> nums = [];
                if (ctx.Count > 1)
                    ForEachNumberInArgsOrTable(ctx, 1, ctx.Count - 1, v => nums.Add(unchecked((int)v)));
                if (nums.Count == 0)
                    return HostReturn.Pair(0L, 0L);
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                {
                    int idx = await _duel.SelectOptionAsync(player, [.. nums.Select(static n => n.ToString(CultureInfo.InvariantCulture))], null, ct);
                    idx = Math.Clamp(idx, 0, nums.Count - 1);
                    return HostReturn.Pair((long)nums[idx], (long)idx);
                });
            });

            duelTbl["AnnounceType"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                {
                    int idx = await _duel.SelectOptionAsync(player, ["70", "71", "72"], null, ct);
                    return HostReturn.Single((long)Math.Clamp(idx, 0, 2));
                });
            });

            duelTbl["AnnounceCoin"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                {
                    int idx = await _duel.SelectOptionAsync(player, ["60", "61"], null, ct);
                    return HostReturn.Single((long)Math.Clamp(idx, 0, 1));
                });
            });

            duelTbl["AnnounceCard"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                EgoPlayerField pf = _duel.GetPlayerField(1 - player);
                uint code = pf.MainDeck.FirstOrDefault()?.OriginalCode ?? _duel.GetPlayerField(player).MainDeck.FirstOrDefault()?.OriginalCode ?? 0U;
                return HostReturn.Single((long)code);
            });

            duelTbl["SelectCardsFromCodes"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0, -1);
                if ((uint)player > 1U || ctx.Count < 6)
                    return HostReturn.Zero;
                int min = Math.Max(0, ctx.GetInt32(1, 1));
                int max = Math.Max(min, ctx.GetInt32(2, min));
                bool cancelable = ctx.GetBool(3);
                bool retIndex = ctx.GetBool(4);
                List<(uint Code, int OneBasedIndex)> candidates = [];
                ForEachNumberInArgsOrTable(ctx, 5, ctx.Count - 1, v => candidates.Add((unchecked((uint)v), candidates.Count + 1)));
                if (candidates.Count == 0 || max == 0)
                    return cancelable ? HostReturn.Single(null) : HostReturn.Zero;

                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                {
                    int takeCount = Math.Clamp(min > 0 ? min : 1, 1, Math.Min(max, candidates.Count));
                    List<(uint Code, int OneBasedIndex)> picked = new(takeCount);
                    if (takeCount == 1 && candidates.Count > 1)
                    {
                        int optIdx = await _duel.SelectOptionAsync(player, [.. candidates.Select(static c => c.Code.ToString(CultureInfo.InvariantCulture))], null, ct);
                        if (cancelable && optIdx < 0)
                            return HostReturn.Single(null);
                        picked.Add(candidates[Math.Clamp(optIdx, 0, candidates.Count - 1)]);
                    }
                    else
                    {
                        for (int i = 0; i < takeCount; i++)
                            picked.Add(candidates[i]);
                    }

                    object?[] rets = new object?[picked.Count];
                    lock (_luaSync)
                    {
                        for (int i = 0; i < picked.Count; i++)
                        {
                            if (retIndex)
                            {
                                LuaTable pair = CreateLuaTable();
                                pair[1] = (long)picked[i].Code;
                                pair[2] = (long)picked[i].OneBasedIndex;
                                rets[i] = pair;
                            }
                            else
                            {
                                rets[i] = (long)picked[i].Code;
                            }
                        }
                    }
                    return HostReturn.Many(rets);
                });
            });

            duelTbl["IsPlayerAffectedByEffect"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0, -1);
                if ((uint)player > 1U)
                    return HostReturn.Single(null);
                EgoEffectCode code = (EgoEffectCode)ctx.GetUInt32(1);
                List<object?> hits = [];
                foreach (EgoEffect eff in _duel.EnumeratePlayerEffects(player, code))
                {
                    if (_duel.Chains.CanUseEffectCountLimit(player, eff))
                        hits.Add(eff);
                }
                return hits.Count == 0 ? HostReturn.Single(null) : HostReturn.Many([.. hits]);
            });

            duelTbl["GetPlayerEffect"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0, -1);
                if ((uint)player > 1U)
                    return HostReturn.Single(null);
                uint rawCode = ctx.GetUInt32(1);
                EgoEffectCode? code = rawCode == 0U ? null : (EgoEffectCode)rawCode;
                List<object?> hits = [.. _duel.EnumeratePlayerEffects(player, code).Cast<object?>()];
                return hits.Count == 0 ? HostReturn.Single(null) : HostReturn.Many([.. hits]);
            });

            duelTbl["GetFlagEffectLabel"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0, -1);
                if ((uint)player > 1U)
                    return HostReturn.Zero;
                List<long> labels = _duel.GetPlayerFlagEffectLabels(player, ctx.GetUInt32(1));
                return labels.Count == 0 ? HostReturn.Single(null) : HostReturn.Many([.. labels.Select(static l => (object?)l)]);
            });

            duelTbl["GetActivityCount"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0, -1);
                if ((uint)player > 1U || ctx.Count < 2)
                    return HostReturn.Zero;
                List<object?> counts = [];
                ForEachNumberInArgsOrTable(ctx, 1, ctx.Count - 1, v => counts.Add((long)_duel.GetActivityCount(player, unchecked((int)v))));
                return counts.Count == 0 ? HostReturn.Zero : HostReturn.Many([.. counts]);
            });

            duelTbl["AddCustomActivityCounter"] = CreateLuaCallback(ctx =>
            {
                uint counterId = ctx.GetUInt32(0);
                int activityType = ctx.GetInt32(1);
                if ((EgoActivityType)activityType == EgoActivityType.Chain)
                {
                    Func<EgoEffect, int, int, bool>? chainFilterFn = null;
                    if (ctx.Get(2) is LuaFunction luaChainFn)
                    {
                        chainFilterFn = (eff, tp, cid) =>
                        {
                            try
                            {
                                object?[] r = InvokeLuaSyncLocked(luaChainFn, [eff, (long)tp, (long)cid]);
                                return r.Length > 0 && IsLuaTruthy(r[0]);
                            }
                            catch (Exception ex)
                            {
                                _duel.Log($"[LuaError] CustomActivityCounter(Chain): {ExtractLuaMessage(ex)}", EgoLogType.Error);
                                return true;
                            }
                        };
                    }
                    _duel.RegisterCustomChainActivityCounter(counterId, chainFilterFn);
                    return HostReturn.Zero;
                }

                Func<EgoCard, bool>? filterFn = null;
                if (ctx.Get(2) is LuaFunction luaFn)
                {
                    filterFn = card =>
                    {
                        try
                        {
                            object?[] r = InvokeLuaSyncLocked(luaFn, [card]);
                            return r.Length > 0 && IsLuaTruthy(r[0]);
                        }
                        catch (Exception ex)
                        {
                            _duel.Log($"[LuaError] CustomActivityCounter: {ExtractLuaMessage(ex)}", EgoLogType.Error);
                            return true;
                        }
                    };
                }
                _duel.RegisterCustomActivityCounter(counterId, activityType, filterFn);
                return HostReturn.Zero;
            });

            duelTbl["GetCustomActivityCount"] = CreateLuaCallback(ctx =>
                HostReturn.Single((long)_duel.GetCustomActivityCount(ctx.GetUInt32(0), ctx.GetInt32(1), ctx.GetInt32(2))));

            duelTbl["GetLocationCount"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0, -1);
                if ((uint)player > 1U) return HostReturn.Zero;
                int uplayer = ctx.Get(2) is not null ? ctx.GetInt32(2, -1) : -1;
                (int cnt, uint mask) = _duel.GetLocationCountWithMask(player, (CardLocation)ctx.GetInt32(1), uplayer, ctx.GetUInt32(3, 1U), ctx.GetUInt32(4, 0xFFU));
                return HostReturn.Pair((long)cnt, (long)mask);
            });

            duelTbl["GetMZoneCount"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0, -1);
                if ((uint)player > 1U) return HostReturn.Zero;
                int uplayer = ctx.Get(2) is not null ? ctx.GetInt32(2, -1) : -1;
                (int cnt, uint mask) = _duel.GetMZoneCountWithMask(player, ctx.Get(1), uplayer, ctx.GetUInt32(3, 1U), ctx.GetUInt32(4, 0xFFU));
                return HostReturn.Pair((long)cnt, (long)mask);
            });

            duelTbl["GetLocationCountFromEx"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0, -1);
                if ((uint)player > 1U) return HostReturn.Zero;
                int uplayer = ctx.Get(1) is not null ? ctx.GetInt32(1, -1) : -1;
                object? scOrType = ctx.Get(3) switch { null => null, EgoCard sc => sc, _ => ctx.GetUInt32(3) };
                (int cnt, uint mask) = _duel.GetLocationCountFromExWithMask(player, uplayer, ctx.Get(2), scOrType, ctx.GetUInt32(4, 0xFFU));
                return HostReturn.Pair((long)cnt, (long)mask);
            });

            duelTbl["GetSZoneCount"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0, -1);
                if ((uint)player > 1U) return HostReturn.Zero;
                int uplayer = ctx.Get(2) is not null ? ctx.GetInt32(2, -1) : -1;
                (int cnt, uint mask) = _duel.GetSZoneCount(player, ctx.Get(1), uplayer, ctx.GetUInt32(3, 1U), ctx.GetUInt32(4, 0xFFU));
                return HostReturn.Pair((long)cnt, (long)mask);
            });

            duelTbl["GetBattleMonster"] = CreateLuaCallback(ctx =>
            {
                int player = ctx.GetInt32(0);
                EgoCard? attacker = _duel.Battle.CurrentAttacker;
                EgoCard? defender = _duel.Battle.CurrentAttackTarget;
                EgoCard? ResolveSide(int p) =>
                    attacker is not null && attacker.Controller == p ? attacker :
                    defender is not null && defender.Controller == p ? defender : null;
                return HostReturn.Pair(ResolveSide(player), ResolveSide(1 - player));
            });

            duelTbl["GetEnvironment"] = CreateLuaCallback(_ =>
            {
                (uint code, int p) = _duel.GetEnvironment();
                return HostReturn.Pair((long)code, (long)p);
            });

            duelTbl["GetCardSetcodeFromCode"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Count < 1) return HostReturn.Zero;
                EgoCardData? data = _duel.TryReadCardData(ctx.GetUInt32(0));
                return data is null || data.Code == 0 || data.SetCodes.Length == 0
                    ? HostReturn.Zero
                    : HostReturn.Many([.. data.SetCodes.Select(static s => (object?)(long)s)]);
            });

            duelTbl["GetRandomNumber"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Count < 1) return HostReturn.Single(0L);
                int min = ctx.Count > 1 ? ctx.GetInt32(0) : 0;
                int max = ctx.Count > 1 ? ctx.GetInt32(1) : ctx.GetInt32(0);
                if (min > max) (min, max) = (max, min);
                return HostReturn.Single((long)_duel.Rng.NextRange(min, max));
            });

            duelTbl["LoadScript"] = CreateLuaCallback(ctx =>
            {
                string? scriptName = ctx.GetString(0);
                if (string.IsNullOrEmpty(scriptName))
                    return HostReturn.Single(false);
                bool checkCache = ctx.Count < 2 || ctx.Get(1) is null || ctx.GetBool(1, true);
                bool ok = _duel.LoadScript(scriptName);
                if (checkCache)
                    return HostReturn.Single(ok);
                object? exports = _lua["edopro_exports"];
                _lua["edopro_exports"] = null;
                return HostReturn.Pair(ok, exports);
            });

            duelTbl["ChangeChainOperation"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Count >= 2 && ctx.Get(1) is LuaFunction opFn)
                    _duel.Chains.ChangeChainOperation(ctx.GetInt32(0), null, BindAsyncOperation(opFn), opFn);
                return HostReturn.Zero;
            });
        }

        // ==================== Group 元方法、过滤与协程选卡原语 ====================
        if (_groupLibTable is { } groupTbl)
        {
            static void AddCardOrGroup(EgoGroup g, object? item)
            {
                if (item is EgoCard c) g.AddCard(c);
                else if (item is EgoGroup sub) g.Merge(sub);
            }

            groupTbl["__len"] = CreateLuaCallback(ctx => HostReturn.Single(ctx.Get(0) is EgoGroup grp ? (long)grp.Count : 0L));
            groupTbl["__add"] = CreateLuaCallback(ctx =>
            {
                EgoGroup res = new();
                AddCardOrGroup(res, ctx.Get(0));
                AddCardOrGroup(res, ctx.Get(1));
                return HostReturn.Single(res);
            });
            groupTbl["__bor"] = groupTbl["__add"];
            groupTbl["__sub"] = CreateLuaCallback(ctx =>
            {
                EgoGroup res = new();
                AddCardOrGroup(res, ctx.Get(0));
                if (ctx.Get(1) is EgoGroup g1) res.Sub(g1);
                else if (ctx.Get(1) is EgoCard c1) res.RemoveCard(c1);
                return HostReturn.Single(res);
            });
            groupTbl["__band"] = CreateLuaCallback(ctx =>
            {
                EgoGroup left = new();
                AddCardOrGroup(left, ctx.Get(0));
                EgoGroup res = new();
                if (ctx.Get(1) is EgoGroup g1)
                {
                    foreach (EgoCard c in g1)
                        if (left.Contains(c)) res.AddCard(c);
                }
                else if (ctx.Get(1) is EgoCard c1 && left.Contains(c1))
                {
                    res.AddCard(c1);
                }
                return HostReturn.Single(res);
            });
            groupTbl["__bxor"] = CreateLuaCallback(ctx =>
            {
                EgoGroup res = new();
                AddCardOrGroup(res, ctx.Get(0));
                if (ctx.Get(1) is EgoGroup g1)
                {
                    foreach (EgoCard c in g1)
                        if (!res.RemoveCard(c)) res.AddCard(c);
                }
                else if (ctx.Get(1) is EgoCard c1 && !res.RemoveCard(c1))
                {
                    res.AddCard(c1);
                }
                return HostReturn.Single(res);
            });
            groupTbl["__eq"] = CreateLuaCallback(ctx => HostReturn.Single(ctx.Get(0) is EgoGroup g0 && ctx.Get(1) is EgoGroup g1 && g0.Count == g1.Count));
            groupTbl["__lt"] = CreateLuaCallback(ctx => HostReturn.Single(ctx.Get(0) is EgoGroup g0 && ctx.Get(1) is EgoGroup g1 && g0.Count < g1.Count));
            groupTbl["__le"] = CreateLuaCallback(ctx => HostReturn.Single(ctx.Get(0) is EgoGroup g0 && ctx.Get(1) is EgoGroup g1 && g0.Count <= g1.Count));

            LuaFunction fnCreateOrFromCards = CreateLuaCallback(ctx =>
            {
                EgoGroup g = new();
                if (ctx.Count == 1 && ctx.Get(0) is LuaTable argTbl)
                {
                    for (long idx = 1; ; idx++)
                    {
                        object? rawElem = NormalizeFromLua(argTbl[idx]);
                        if (rawElem is null) break;
                        AddCardOrGroup(g, rawElem);
                    }
                    return HostReturn.Single(g);
                }
                for (int i = 0; i < ctx.Count; i++)
                    AddCardOrGroup(g, ctx.Get(i));
                return HostReturn.Single(g);
            });
            groupTbl["CreateGroup"] = fnCreateOrFromCards;
            groupTbl["FromCards"] = fnCreateOrFromCards;

            groupTbl["Filter"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp)
                    return HostReturn.Single(new EgoGroup());
                object?[] extra = ctx.Slice(3);
                EgoGroup res = new();
                foreach (EgoCard c in grp)
                {
                    if (!IsExcluded(c, ctx.Get(2)) && EvalFilter(ctx.Get(1), c, extra))
                        res.AddCard(c);
                }
                return HostReturn.Single(res);
            });

            groupTbl["FilterCount"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp)
                    return HostReturn.Single(0L);
                object?[] extra = ctx.Slice(3);
                int count = 0;
                foreach (EgoCard c in grp)
                {
                    if (!IsExcluded(c, ctx.Get(2)) && EvalFilter(ctx.Get(1), c, extra))
                        count++;
                }
                return HostReturn.Single((long)count);
            });

            groupTbl["IsExists"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp)
                    return HostReturn.Single(false);
                int minCount = Math.Max(1, ctx.GetInt32(2, 1));
                object?[] extra = ctx.Slice(4);
                int found = 0;
                foreach (EgoCard c in grp)
                {
                    if (!IsExcluded(c, ctx.Get(3)) && EvalFilter(ctx.Get(1), c, extra) && ++found >= minCount)
                        return HostReturn.Single(true);
                }
                return HostReturn.Single(false);
            });

            groupTbl["SearchCard"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp)
                    return HostReturn.Single(null);
                object?[] extra = ctx.Slice(2);
                foreach (EgoCard c in grp)
                {
                    if (EvalFilter(ctx.Get(1), c, extra))
                        return HostReturn.Single(c);
                }
                return HostReturn.Single(null);
            });

            groupTbl["ForEach"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is EgoGroup grp && ctx.Get(1) is LuaFunction fn)
                {
                    foreach (EgoCard c in grp.ToList())
                    {
                        try
                        {
                            _ = InvokeLuaSync(fn, [c]);
                        }
                        catch (Exception ex)
                        {
                            _duel.Log($"[LuaError] Group.ForEach: {ExtractLuaMessage(ex)}", EgoLogType.Error);
                        }
                    }
                }
                return HostReturn.Zero;
            });

            groupTbl["Select"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp)
                    return HostReturn.Single(new EgoGroup());
                int player = ctx.GetInt32(1);
                if ((uint)player > 1U)
                    return HostReturn.Zero;
                int min = ctx.GetInt32(2, 1);
                int max = ctx.GetInt32(3, min);
                bool cancelable = ctx.Count > 4 && ctx.Get(4) is bool b && b;
                object? ex = ctx.Get(ctx.Count > 4 && ctx.Get(4) is bool ? 5 : 4);
                List<EgoCard> pool = [.. grp.Where(c => !IsExcluded(c, ex))];
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                {
                    IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(player, pool, min, max, cancelable, null, ct);
                    return cancelable && chosen.Count == 0 ? HostReturn.Single(null) : HostReturn.Single(new EgoGroup(chosen));
                });
            });

            groupTbl["FilterSelect"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp)
                    return HostReturn.Single(new EgoGroup());
                int player = ctx.GetInt32(1);
                if ((uint)player > 1U)
                    return HostReturn.Zero;
                int min = ctx.GetInt32(3, 1);
                int max = ctx.GetInt32(4, min);
                bool hasCancelBool = ctx.Count > 5 && ctx.Get(5) is bool;
                bool cancelable = hasCancelBool && ctx.GetBool(5);
                int exIdx = hasCancelBool ? 6 : 5;
                object? ex = ctx.Get(exIdx);
                object?[] extra = ctx.Slice(exIdx + 1);
                List<EgoCard> pool = [.. grp.Where(c => !IsExcluded(c, ex) && EvalFilter(ctx.Get(2), c, extra))];
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                {
                    IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(player, pool, min, max, cancelable, null, ct);
                    return cancelable && chosen.Count == 0 ? HostReturn.Single(null) : HostReturn.Single(new EgoGroup(chosen));
                });
            });

            groupTbl["CancelableSelect"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp)
                    return HostReturn.Single(null);
                int player = ctx.GetInt32(1);
                int min = ctx.GetInt32(2, 1);
                int max = ctx.GetInt32(3, min);
                List<EgoCard> pool = [.. grp.Where(c => !IsExcluded(c, ctx.Get(4)))];
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                {
                    IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(player, pool, min, max, cancelable: true, null, ct);
                    return chosen.Count == 0 ? HostReturn.Single(null) : HostReturn.Single(new EgoGroup(chosen));
                });
            });

            groupTbl["SelectUnselect"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp)
                    return HostReturn.Single(null);
                EgoGroup? cg = ctx.Get(1) as EgoGroup;
                int player = ctx.GetInt32(2);
                if ((uint)player > 1U)
                    return HostReturn.Zero;
                if (cg is not null)
                {
                    foreach (EgoCard c in grp)
                        if (cg.Contains(c)) return HostReturn.Zero;
                }
                bool finishable = ctx.GetBool(3);
                bool cancelable = ctx.GetBool(4);
                int min = ctx.GetInt32(5, 1);
                int max = ctx.GetInt32(6, 1);
                if (min > max)
                    return HostReturn.Zero;
                List<EgoCard> selectCards = [.. grp];
                List<EgoCard> unselectCards = cg is not null ? [.. cg] : [];
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                    HostReturn.Single(await _duel.SelectUnselectCardAsync(player, selectCards, unselectCards, finishable, cancelable, min, max, ct)));
            });

            groupTbl["GetSum"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp || ctx.Count < 2)
                    return HostReturn.Single(0L);
                object?[] extra = ctx.Slice(2);
                double sum = 0.0;
                foreach (EgoCard c in grp)
                    sum += EvalNumericSelector(ctx.Get(1), c, extra);
                return HostReturn.Single(sum == Math.Truncate(sum) ? (object?)(long)sum : sum);
            });

            groupTbl["GetClass"] = CreateLuaCallback(ctx =>
            {
                LuaTable resTbl = CreateLuaTable();
                if (ctx.Get(0) is EgoGroup grp && ctx.Count >= 2)
                {
                    object?[] extra = ctx.Slice(2);
                    SortedSet<long> distinct = [];
                    foreach (EgoCard c in grp)
                        distinct.Add((long)EvalNumericSelector(ctx.Get(1), c, extra));
                    int idx = 1;
                    foreach (long val in distinct)
                        resTbl[idx++] = val;
                }
                return HostReturn.Single(resTbl);
            });

            groupTbl["GetClassCount"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp || ctx.Count < 2)
                    return HostReturn.Single(0L);
                object?[] extra = ctx.Slice(2);
                HashSet<double> distinct = [];
                foreach (EgoCard c in grp)
                    distinct.Add(EvalNumericSelector(ctx.Get(1), c, extra));
                return HostReturn.Single((long)distinct.Count);
            });

            groupTbl["GetMinGroup"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp || ctx.Count < 2 || grp.Count == 0)
                    return HostReturn.Zero;
                object?[] extra = ctx.Slice(2);
                double minVal = double.PositiveInfinity;
                EgoGroup best = new();
                foreach (EgoCard c in grp)
                {
                    double v = EvalNumericSelector(ctx.Get(1), c, extra);
                    if (v < minVal) { minVal = v; best.Clear(); best.AddCard(c); }
                    else if (v == minVal) best.AddCard(c);
                }
                double finalV = double.IsInfinity(minVal) ? 0.0 : minVal;
                return HostReturn.Pair(best, finalV == Math.Truncate(finalV) ? (long)finalV : finalV);
            });

            groupTbl["GetMaxGroup"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp || ctx.Count < 2 || grp.Count == 0)
                    return HostReturn.Zero;
                object?[] extra = ctx.Slice(2);
                double maxVal = double.NegativeInfinity;
                EgoGroup best = new();
                foreach (EgoCard c in grp)
                {
                    double v = EvalNumericSelector(ctx.Get(1), c, extra);
                    if (v > maxVal) { maxVal = v; best.Clear(); best.AddCard(c); }
                    else if (v == maxVal) best.AddCard(c);
                }
                double finalV = double.IsInfinity(maxVal) ? 0.0 : maxVal;
                return HostReturn.Pair(best, finalV == Math.Truncate(finalV) ? (long)finalV : finalV);
            });

            groupTbl["CheckSubGroup"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp || ctx.Count < 2)
                    return HostReturn.Single(false);
                int min = Math.Max(1, ctx.GetInt32(2, 1));
                int max = Math.Max(min, ctx.GetInt32(3, min));
                EgoGroup must = _bridge?.DuelGrabSelectedCard() ?? new EgoGroup();
                if (grp.Count < min || must.Count > max)
                    return HostReturn.Single(false);
                foreach (EgoCard m in must)
                {
                    if (!grp.Contains(m))
                        return HostReturn.Single(false);
                }
                if (ctx.Get(1) is not LuaFunction fn)
                    return HostReturn.Single(true);
                EgoCard[] cards = [.. grp.Where(c => !must.Contains(c))];
                List<EgoCard> seed = [.. must];
                return HostReturn.Single(CheckSubGroupRecursive(fn, cards, 0, min, Math.Min(max, seed.Count + cards.Length), seed, ctx.Slice(4)));
            });

            groupTbl["SelectSubGroup"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp || ctx.Count < 2)
                    return HostReturn.Single(new EgoGroup());
                int player = ctx.GetInt32(1);
                bool cancelable = ctx.GetBool(3);
                int min = Math.Max(1, ctx.GetInt32(4, 1));
                int max = Math.Max(min, ctx.GetInt32(5, min));
                EgoGroup must = _bridge?.DuelGrabSelectedCard() ?? new EgoGroup();
                List<EgoCard> forced = [.. must.Where(grp.Contains)];
                List<EgoCard> pool = [.. grp.Where(c => !forced.Contains(c))];
                int remMin = Math.Max(0, min - forced.Count);
                int remMax = Math.Max(remMin, max - forced.Count);
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                {
                    if (remMax == 0 || pool.Count == 0)
                        return HostReturn.Single(new EgoGroup(forced));
                    IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(player, pool, remMin, Math.Min(remMax, pool.Count), cancelable, null, ct);
                    if (cancelable && remMin > 0 && chosen.Count == 0)
                        return HostReturn.Single(null);
                    List<EgoCard> merged = [.. forced, .. chosen];
                    return HostReturn.Single(new EgoGroup(merged));
                });
            });

            groupTbl["CheckSubGroupEach"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp || ctx.Get(1) is not LuaTable checksTbl)
                    return HostReturn.Single(false);
                List<LuaFunction> checks = ReadFunctionList(checksTbl);
                if (checks.Count == 0 || grp.Count < checks.Count)
                    return HostReturn.Single(false);
                EgoCard[] cards = [.. grp];
                return HostReturn.Single(CheckSubGroupEachRecursive(checks, 0, cards, new HashSet<EgoCard>(ReferenceEqualityComparer.Instance), new List<EgoCard>(checks.Count), ctx.Get(2) as LuaFunction, ctx.Slice(3)));
            });

            groupTbl["SelectSubGroupEach"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp || ctx.Get(2) is not LuaTable checksTbl)
                    return HostReturn.Single(null);
                int player = ctx.GetInt32(1);
                List<LuaFunction> checks = ReadFunctionList(checksTbl);
                if (checks.Count == 0 || grp.Count < checks.Count)
                    return HostReturn.Single(null);
                bool cancelable = ctx.GetBool(3);
                EgoCard[] cards = [.. grp];
                if (!CheckSubGroupEachRecursive(checks, 0, cards, new HashSet<EgoCard>(ReferenceEqualityComparer.Instance), new List<EgoCard>(checks.Count), ctx.Get(4) as LuaFunction, ctx.Slice(5)))
                    return HostReturn.Single(null);
                List<EgoCard> pool = [.. grp];
                return ScheduleOrRunImmediate(ctx.IsYieldable, async ct =>
                {
                    IReadOnlyList<EgoCard> chosen = await _duel.SelectCardsAsync(player, pool, checks.Count, checks.Count, cancelable, null, ct);
                    return chosen.Count == 0 ? HostReturn.Single(null) : HostReturn.Single(new EgoGroup(chosen));
                });
            });

            groupTbl["Match"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp)
                    return HostReturn.Single(new EgoGroup());
                object?[] extra = ctx.Slice(3);
                List<EgoCard> kept = [.. grp.Where(c => !IsExcluded(c, ctx.Get(2)) && EvalFilter(ctx.Get(1), c, extra))];
                grp.Clear();
                foreach (EgoCard c in kept) grp.AddCard(c);
                return HostReturn.Single(grp);
            });

            groupTbl["Split"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp)
                    return HostReturn.Pair(new EgoGroup(), new EgoGroup());
                object?[] extra = ctx.Slice(3);
                EgoGroup matching = new(), remaining = new();
                foreach (EgoCard c in grp)
                {
                    if (!IsExcluded(c, ctx.Get(2)) && EvalFilter(ctx.Get(1), c, extra)) matching.AddCard(c);
                    else remaining.AddCard(c);
                }
                return HostReturn.Pair(matching, remaining);
            });

            groupTbl["Remove"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp || ctx.Count < 2)
                    return HostReturn.Zero;
                object?[] extra = ctx.Slice(3);
                List<EgoCard> toRemove = [.. grp.Where(c => !IsExcluded(c, ctx.Get(2)) && EvalFilter(ctx.Get(1), c, extra))];
                foreach (EgoCard c in toRemove) grp.RemoveCard(c);
                return HostReturn.Single(grp);
            });

            groupTbl["GetBinClassCount"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp || ctx.Count < 2)
                    return HostReturn.Single(0L);
                object?[] extra = ctx.Slice(2);
                ulong mask = 0UL;
                foreach (EgoCard c in grp) mask |= unchecked((ulong)(long)EvalNumericSelector(ctx.Get(1), c, extra));
                return HostReturn.Single((long)BitOperations.PopCount(mask));
            });

            groupTbl["GetBitwiseOr"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp || ctx.Count < 2)
                    return HostReturn.Single(0L);
                object?[] extra = ctx.Slice(2);
                ulong mask = 0UL;
                foreach (EgoCard c in grp) mask |= unchecked((ulong)(long)EvalNumericSelector(ctx.Get(1), c, extra));
                return HostReturn.Single(unchecked((long)mask));
            });

            groupTbl["GetBitwiseAnd"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp || ctx.Count < 2)
                    return HostReturn.Single(-1L);
                object?[] extra = ctx.Slice(2);
                ulong mask = ulong.MaxValue;
                for (int i = 0; i < grp.Count; i++) mask &= unchecked((ulong)(long)EvalNumericSelector(ctx.Get(1), grp[i], extra));
                return HostReturn.Single(unchecked((long)mask));
            });

            groupTbl["CheckWithSumEqual"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp || ctx.Count < 3)
                    return HostReturn.Pair(false, false);
                int targetSum = ctx.GetInt32(2);
                int min = ctx.GetInt32(3, 1);
                int max = ctx.GetInt32(4, 99);
                object?[] extra = ctx.Slice(5);
                EgoGroup must = _bridge?.DuelGrabSelectedCard() ?? new EgoGroup();
                Dictionary<EgoCard, (int, int)> vals = new(ReferenceEqualityComparer.Instance);
                foreach (EgoCard m in must) vals[m] = EvalSumPair(ctx.Get(1), m, extra);
                foreach (EgoCard c in grp)
                    if (!vals.ContainsKey(c)) vals[c] = EvalSumPair(ctx.Get(1), c, extra);
                (bool found, bool shouldContinue) = grp.CheckWithSumEqual(c => vals[c], targetSum, min, max, must.Count > 0 ? must : null);
                return HostReturn.Pair(found, shouldContinue);
            });

            groupTbl["CheckWithSumGreater"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp || ctx.Count < 3)
                    return HostReturn.Pair(false, false);
                int targetSum = ctx.GetInt32(2);
                object?[] extra = ctx.Slice(3);
                EgoGroup must = _bridge?.DuelGrabSelectedCard() ?? new EgoGroup();
                Dictionary<EgoCard, (int, int)> vals = new(ReferenceEqualityComparer.Instance);
                foreach (EgoCard m in must) vals[m] = EvalSumPair(ctx.Get(1), m, extra);
                foreach (EgoCard c in grp)
                    if (!vals.ContainsKey(c)) vals[c] = EvalSumPair(ctx.Get(1), c, extra);
                (bool found, bool shouldContinue) = grp.CheckWithSumGreater(c => vals[c], targetSum, must.Count > 0 ? must : null);
                return HostReturn.Pair(found, shouldContinue);
            });

            groupTbl["SelectWithSumEqual"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp || ctx.Count < 4)
                    return HostReturn.Single(new EgoGroup());
                int player = ctx.GetInt32(1);
                if ((uint)player > 1U)
                    return HostReturn.Zero;
                int targetSum = ctx.GetInt32(3);
                int min = Math.Max(0, ctx.GetInt32(4, 1));
                int max = Math.Max(min, ctx.GetInt32(5, 99));
                object?[] extra = ctx.Slice(6);
                EgoGroup must = _bridge?.DuelGrabSelectedCard() ?? new EgoGroup();
                List<EgoCard> forced = [.. must];
                int forcedSum = 0;
                foreach (EgoCard m in forced)
                {
                    (int mv1, int mv2) = EvalSumPair(ctx.Get(2), m, extra);
                    forcedSum += mv1 > 0 ? mv1 : mv2;
                }
                EgoCard[] optional = [.. grp.Where(c => !forced.Contains(c))];
                (int V1, int V2)[] vals = new (int, int)[optional.Length];
                for (int i = 0; i < optional.Length; i++)
                    vals[i] = EvalSumPair(ctx.Get(2), optional[i], extra);

                List<EgoCard> solution = [.. forced];
                int remMin = Math.Max(0, min - forced.Count);
                if (TryFindSumEqualSubset(optional, vals, 0, targetSum - forcedSum, Math.Min(min, solution.Count + remMin), Math.Min(max, forced.Count + optional.Length), solution))
                    return HostReturn.Single(new EgoGroup(solution));
                return HostReturn.Single(new EgoGroup());
            });

            groupTbl["SelectWithSumGreater"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoGroup grp || ctx.Count < 4)
                    return HostReturn.Single(new EgoGroup());
                int player = ctx.GetInt32(1);
                if ((uint)player > 1U)
                    return HostReturn.Zero;
                int targetSum = ctx.GetInt32(3);
                object?[] extra = ctx.Slice(4);
                EgoGroup must = _bridge?.DuelGrabSelectedCard() ?? new EgoGroup();
                List<EgoCard> picked = [];
                int acc = 0;
                foreach (EgoCard m in must)
                {
                    (int mv1, int mv2) = EvalSumPair(ctx.Get(2), m, extra);
                    int mv = Math.Max(mv1, mv2);
                    if (mv > 0) { picked.Add(m); acc += mv; }
                }
                if (acc >= targetSum)
                    return HostReturn.Single(new EgoGroup(picked));
                foreach (EgoCard c in grp)
                {
                    if (picked.Contains(c)) continue;
                    (int v1, int v2) = EvalSumPair(ctx.Get(2), c, extra);
                    int v = Math.Max(v1, v2);
                    if (v <= 0) continue;
                    picked.Add(c);
                    acc += v;
                    if (acc >= targetSum)
                        return HostReturn.Single(new EgoGroup(picked));
                }
                return HostReturn.Single(new EgoGroup());
            });
        }
    }

    private static List<LuaFunction> ReadFunctionList(LuaTable checksTbl)
    {
        List<LuaFunction> list = [];
        for (long idx = 1; ; idx++)
        {
            object? fnVal = checksTbl[idx];
            if (fnVal is null) break;
            if (fnVal is LuaFunction fn) list.Add(fn);
        }
        return list;
    }

    private bool CheckSubGroupRecursive(
        LuaFunction predicate,
        EgoCard[] cards,
        int startIndex,
        int min,
        int max,
        List<EgoCard> current,
        object?[] extraArgs)
    {
        if (current.Count >= min)
        {
            object?[] callArgs = new object?[1 + extraArgs.Length];
            callArgs[0] = new EgoGroup(current);
            for (int i = 0; i < extraArgs.Length; i++) callArgs[1 + i] = extraArgs[i];
            try
            {
                object?[] res = InvokeLuaSync(predicate, callArgs);
                if (res.Length > 0 && IsLuaTruthy(res[0]))
                    return true;
            }
            catch (Exception ex)
            {
                _duel?.Log($"[LuaError] Group.CheckSubGroup: {ExtractLuaMessage(ex)}", EgoLogType.Error);
                return false;
            }
        }
        if (current.Count >= max)
            return false;
        int maxBranch = Math.Min(cards.Length, startIndex + 24);
        for (int i = startIndex; i < maxBranch; i++)
        {
            current.Add(cards[i]);
            if (CheckSubGroupRecursive(predicate, cards, i + 1, min, max, current, extraArgs))
                return true;
            current.RemoveAt(current.Count - 1);
        }
        return false;
    }

    private bool CheckSubGroupEachRecursive(
        List<LuaFunction> checks,
        int checkIndex,
        EgoCard[] cards,
        HashSet<EgoCard> used,
        List<EgoCard> picked,
        LuaFunction? goalFn,
        object?[] extraArgs)
    {
        if (checkIndex >= checks.Count)
        {
            if (goalFn is null)
                return true;
            object?[] callArgs = new object?[1 + extraArgs.Length];
            callArgs[0] = new EgoGroup(picked);
            for (int i = 0; i < extraArgs.Length; i++) callArgs[1 + i] = extraArgs[i];
            try
            {
                object?[] res = InvokeLuaSync(goalFn, callArgs);
                return res.Length > 0 && IsLuaTruthy(res[0]);
            }
            catch (Exception ex)
            {
                _duel?.Log($"[LuaError] Group.CheckSubGroupEach(goal): {ExtractLuaMessage(ex)}", EgoLogType.Error);
                return false;
            }
        }

        LuaFunction checkFn = checks[checkIndex];
        int limit = Math.Min(cards.Length, 24);
        for (int i = 0; i < limit; i++)
        {
            EgoCard c = cards[i];
            if (used.Contains(c)) continue;
            bool match;
            try
            {
                object?[] res = InvokeLuaSync(checkFn, [c]);
                match = res.Length > 0 && IsLuaTruthy(res[0]);
            }
            catch (Exception ex)
            {
                _duel?.Log($"[LuaError] Group.CheckSubGroupEach(item): {ExtractLuaMessage(ex)}", EgoLogType.Error);
                match = false;
            }
            if (!match) continue;
            used.Add(c);
            picked.Add(c);
            if (CheckSubGroupEachRecursive(checks, checkIndex + 1, cards, used, picked, goalFn, extraArgs))
                return true;
            picked.RemoveAt(picked.Count - 1);
            used.Remove(c);
        }
        return false;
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

    private object? ResolveChainInfoValue(EgoChainLink? link, EgoChainInfo info)
    {
        if (link is null)
            return null;

        switch (info)
        {
            case EgoChainInfo.ChainCount: return (long)link.ChainNumber;
            case EgoChainInfo.ChainId: return (long)link.ChainId;
            case EgoChainInfo.TriggeringEffect: return link.Effect;
            case EgoChainInfo.TriggeringPlayer: return (long)link.TriggerPlayer;
            case EgoChainInfo.TriggeringController: return (long)link.TriggerController;
            case EgoChainInfo.TriggeringLocation: return (long)((uint)link.TriggerLocation & ~0x1C00U);
            case EgoChainInfo.TriggeringLocationSymbolic:
                if (link.TriggerLocation == CardLocation.MonsterZone)
                    return (long)(uint)(link.TriggerSequence >= 5 ? EgoSymbolicLocation.EMZone : EgoSymbolicLocation.MMZone);
                if (link.TriggerLocation == CardLocation.SpellZone)
                    return (long)(uint)(link.TriggerSequence == 5 ? (uint)CardLocation.FieldZone : (uint)EgoSymbolicLocation.STZone);
                return (long)(int)link.TriggerLocation;
            case EgoChainInfo.TriggeringSequence: return (long)link.TriggerSequence;
            case EgoChainInfo.TriggeringSequenceSymbolic:
                if (link.TriggerLocation == CardLocation.FieldZone || (link.TriggerLocation == CardLocation.SpellZone && link.TriggerSequence == 5))
                    return 0L;
                if (link.TriggerLocation == CardLocation.MonsterZone && link.TriggerSequence >= 5)
                    return (long)(link.TriggerSequence - 5);
                if (link.TriggerLocation == CardLocation.PendulumZone && _duel is not null)
                {
                    (int pLeft, _) = _duel.Zones.GetPendulumZoneSlots();
                    return link.TriggerSequence == pLeft || link.TriggerSequence == 0 ? 0L : 1L;
                }
                return (long)link.TriggerSequence;
            case EgoChainInfo.TriggeringPosition: return (long)(int)link.TriggerPosition;
            case EgoChainInfo.TriggeringCode: return (long)(link.TriggerCode != 0 ? link.TriggerCode : link.Handler.GetCode());
            case EgoChainInfo.TriggeringCode2: return (long)link.Handler.GetAnotherCode();
            case EgoChainInfo.TriggeringType: return (long)link.Handler.GetTypeFlags();
            case EgoChainInfo.TriggeringLevel: return (long)link.Handler.GetLevel();
            case EgoChainInfo.TriggeringRank: return (long)link.Handler.GetRank();
            case EgoChainInfo.TriggeringLScale: return (long)link.Handler.GetLeftScale();
            case EgoChainInfo.TriggeringRScale: return (long)link.Handler.GetRightScale();
            case EgoChainInfo.TriggeringLink: return (long)link.Handler.GetLink();
            case EgoChainInfo.TriggeringAttribute: return (long)link.Handler.GetAttribute();
            case EgoChainInfo.TriggeringRace: return unchecked((long)link.Handler.GetRace());
            case EgoChainInfo.TriggeringAttack: return (long)link.Handler.GetAttack();
            case EgoChainInfo.TriggeringDefense: return (long)link.Handler.GetDefense();
            case EgoChainInfo.TriggeringStatus: return (long)(uint)link.Handler.Status;
            case EgoChainInfo.TriggeringSummonLocation: return (long)(uint)link.Handler.SummonLocation;
            case EgoChainInfo.TriggeringSummonType: return (long)(uint)link.Handler.SummonType;
            case EgoChainInfo.TriggeringSummonProcComplete: return link.Handler.IsStatus(EgoCardStatus.ProcComplete);
            case EgoChainInfo.TriggeringSetcodes:
            {
                ushort[] setCodes = link.Handler.GetEffectiveSetCodes();
                LuaTable tbl = CreateLuaTable();
                for (int i = 0; i < setCodes.Length; i++)
                    tbl[i + 1] = (long)setCodes[i];
                return tbl;
            }
            case EgoChainInfo.TargetCards: return link.Context.Targets.Clone();
            case EgoChainInfo.TargetPlayer: return (long)link.Context.TargetPlayer;
            case EgoChainInfo.TargetParam: return (long)link.Context.TargetParam;
            case EgoChainInfo.DisableReason: return link.DisableReason;
            case EgoChainInfo.DisablePlayer: return (long)link.DisablePlayer;
            case EgoChainInfo.Type:
            {
                uint ct = link.Handler.GetTypeFlags() & 0x7U;
                return (long)(ct == ((uint)CardType.Monster | (uint)CardType.Trap) ? (uint)CardType.Monster : ct);
            }
            case EgoChainInfo.ExtType: return (long)link.Handler.GetTypeFlags();
            default: return null;
        }
    }
}
