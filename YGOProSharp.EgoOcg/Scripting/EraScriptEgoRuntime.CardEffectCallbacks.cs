using System.Globalization;
using System.Runtime.InteropServices;
using NLua;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Scripting;

public sealed partial class EraScriptEgoRuntime
{
    public void RefreshCardCode(EgoCard card)
    {
        lock (_luaSync)
        {
            if (!_disposed && _objectToHandle.TryGetValue(card, out int handle))
                _updateCardCodeFn.Call((long)handle, (long)card.OriginalCode);
        }
    }

    private static ushort[]? ReadSetCodes(HostCallContext ctx, int index)
    {
        if (ctx.Get(index) is null)
            return null;
        List<ushort> codes = [];
        ForEachNumberInArgsOrTable(ctx, index, index, value => codes.Add(unchecked((ushort)value)));
        return [.. codes];
    }

    private HostReturn SetEntityCode(HostCallContext ctx)
    {
        if (_bridge is null || ctx.Get(0) is not EgoCard card)
            return HostReturn.Zero;

        uint? UInt(int index) => ctx.Get(index) is null ? null : ctx.GetUInt32(index);
        int? Int(int index) => ctx.Get(index) is null ? null : ctx.GetInt32(index);
        // KCG 的可选图片编号和可选重置参数块都会影响后续参数的位置。
        int sets = IsNumeric(ctx.Get(3)) ? 4 : 3;
        int property = sets + 10;
        bool temporary = IsNumeric(ctx.Get(property));
        int replace = property + (temporary ? 3 : 0);
        EgoEffect? result = _bridge.CardSetEntityCode(card, ctx.GetUInt32(1), UInt(2),
            sets == 4 ? ctx.GetUInt32(3) : 0, ReadSetCodes(ctx, sets), UInt(sets + 1), Int(sets + 2),
            UInt(sets + 3), ctx.Get(sets + 4) is null ? null : ctx.GetUInt64(sets + 4),
            Int(sets + 5), Int(sets + 6), UInt(sets + 7), UInt(sets + 8), UInt(sets + 9),
            temporary ? ctx.GetUInt64(property) : null,
            temporary ? (EgoResetFlags)ctx.GetUInt32(property + 1) : EgoResetFlags.None,
            temporary ? ctx.Get(property + 2) as EgoCard : null,
            ctx.GetBool(replace), ctx.GetUInt32(replace + 1), ctx.GetUInt32(replace + 2),
            ctx.GetUInt32(replace + 3), ctx.Get(replace + 4) as EgoCard, ctx.GetBool(replace + 5));
        return HostReturn.Single(result);
    }

    private static bool MatchAnyNumberInArgsOrTable(HostCallContext ctx, int startIdx, int endIdxInclusive, Func<long, bool> predicate)
    {
        if (ctx.Count <= startIdx)
            return false;

        if (ctx.Get(startIdx) is LuaTable tbl)
        {
            // EDO 使用 lua_next，而非 ipairs。支持带空洞和以字符串为键的检索表。
            foreach (object? elem in tbl.Values)
            {
                if (elem is not null && IsNumeric(elem) && predicate(ToInt64Unchecked(elem)))
                    return true;
            }
            return false;
        }

        int maxIdx = Math.Min(endIdxInclusive, ctx.Count - 1);
        for (int i = startIdx; i <= maxIdx; i++)
        {
            object? arg = ctx.Get(i);
            if (arg is not null && IsNumeric(arg) && predicate(ToInt64Unchecked(arg)))
                return true;
        }
        return false;
    }

    private static void ForEachNumberInArgsOrTable(HostCallContext ctx, int startIdx, int endIdxInclusive, Action<long> action)
    {
        if (ctx.Count <= startIdx)
            return;

        if (ctx.Get(startIdx) is LuaTable tbl)
        {
            foreach (object? elem in tbl.Values)
            {
                if (elem is not null && IsNumeric(elem))
                    action(ToInt64Unchecked(elem));
            }
            return;
        }

        int maxIdx = Math.Min(endIdxInclusive, ctx.Count - 1);
        for (int i = startIdx; i <= maxIdx; i++)
        {
            object? arg = ctx.Get(i);
            if (arg is not null && IsNumeric(arg))
                action(ToInt64Unchecked(arg));
        }
    }

    private void InstallCardEffectDebugCallbacks()
    {
        if (_duel is null)
            return;

        // ==================== Card 多返回与变参重载 ====================
        if (_cardLibTable is { } cardTbl)
        {
            cardTbl["GetCode"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card)
                    return HostReturn.Zero;
                if (ctx.Count > 1)
                {
                    ulong sumType = ctx.GetUInt64(2);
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
                    return codes.Count == 0
                        ? HostReturn.Single(null)
                        : HostReturn.Many([.. codes.Select(static c => (object?)(long)c)]);
                }
                uint c1 = card.GetCode();
                uint c2 = card.GetAnotherCode();
                return c2 != 0 ? HostReturn.Pair((long)c1, (long)c2) : HostReturn.Single((long)c1);
            });

            cardTbl["GetCodeAlias"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card || _bridge is null)
                    return HostReturn.Zero;
                var (scoped, unrestricted) = _bridge.GetCodeAliases(card);
                return HostReturn.Pair(scoped, unrestricted);
            });

            cardTbl["GetOriginalCodeRule"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card)
                    return HostReturn.Zero;
                (uint c1, uint c2) = card.GetOriginalCodeRule();
                return c2 != 0 ? HostReturn.Pair((long)c1, (long)c2) : HostReturn.Single((long)c1);
            });

            cardTbl["GetFusionCode"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card)
                    return HostReturn.Zero;
                List<object?> vals = [(long)card.GetCode()];
                uint c2 = card.GetAnotherCode();
                if (c2 != 0) vals.Add((long)c2);
                foreach (EgoEffect eff in card.GetActiveEffects(EgoEffectCode.AddFusionCode))
                    vals.Add((long)unchecked((uint)eff.EvaluateIntValue(card)));
                return HostReturn.Many([.. vals]);
            });

            cardTbl["GetLinkCode"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card)
                    return HostReturn.Zero;
                List<object?> vals = [(long)card.GetCode()];
                uint c2 = card.GetAnotherCode();
                if (c2 != 0) vals.Add((long)c2);
                foreach (EgoEffect eff in card.GetActiveEffects(EgoEffectCode.AddLinkCode))
                    vals.Add((long)unchecked((uint)eff.EvaluateIntValue(card)));
                return HostReturn.Many([.. vals]);
            });

            cardTbl["GetSetCard"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card)
                    return HostReturn.Single(null);
                ushort[] sc = card.GetEffectiveSetCodes();
                return sc.Length == 0 ? HostReturn.Single(null) : HostReturn.Many([.. sc.Select(static x => (object?)(long)x)]);
            });

            cardTbl["GetOriginalSetCard"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card)
                    return HostReturn.Zero;
                ushort[] sc = card.GetOriginalSetCodes();
                return sc.Length == 0 ? HostReturn.Zero : HostReturn.Many([.. sc.Select(static x => (object?)(long)x)]);
            });

            cardTbl["GetPreviousSetCard"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card)
                    return HostReturn.Single(null);
                ushort[] sc = card.GetPreviousSetCodes();
                return sc.Length == 0 ? HostReturn.Single(null) : HostReturn.Many([.. sc.Select(static x => (object?)(long)x)]);
            });

            cardTbl["IsCode"] = CreateLuaCallback(ctx =>
                ctx.Get(0) is EgoCard card && ctx.Count >= 2
                    ? HostReturn.Single(MatchAnyNumberInArgsOrTable(ctx, 1, ctx.Count - 1, v => card.IsCode(unchecked((uint)v))))
                    : HostReturn.Single(false));

            cardTbl["IsOriginalCode"] = CreateLuaCallback(ctx =>
                ctx.Get(0) is EgoCard card && ctx.Count >= 2
                    ? HostReturn.Single(MatchAnyNumberInArgsOrTable(ctx, 1, ctx.Count - 1, v => card.OriginalCode == unchecked((uint)v)))
                    : HostReturn.Single(false));

            cardTbl["IsOriginalCodeRule"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card || ctx.Count < 2)
                    return HostReturn.Single(false);
                (uint c1, uint c2) = card.GetOriginalCodeRule();
                return HostReturn.Single(MatchAnyNumberInArgsOrTable(ctx, 1, ctx.Count - 1, v =>
                {
                    uint t = unchecked((uint)v);
                    return c1 == t || (c2 != 0 && c2 == t);
                }));
            });

            cardTbl["IsSummonCode"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card || ctx.Count < 5)
                    return HostReturn.Single(false);
                EgoCard? scard = ctx.Get(1) as EgoCard;
                ulong sumType = ctx.GetUInt64(2);
                int player = ctx.GetInt32(3, -1);
                return HostReturn.Single(MatchAnyNumberInArgsOrTable(ctx, 4, ctx.Count - 1, v =>
                    _bridge?.CardIsSummonCode(card, scard, sumType, player, unchecked((uint)v)) ?? card.IsCode(unchecked((uint)v))));
            });

            cardTbl["IsFusionCode"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card || ctx.Count < 2)
                    return HostReturn.Single(false);
                List<EgoEffect> extra = card.GetActiveEffects(EgoEffectCode.AddFusionCode);
                return HostReturn.Single(MatchAnyNumberInArgsOrTable(ctx, 1, ctx.Count - 1, v =>
                {
                    uint t = unchecked((uint)v);
                    return card.IsCode(t) || extra.Any(e => unchecked((uint)e.EvaluateIntValue(card)) == t);
                }));
            });

            cardTbl["IsLinkCode"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card || ctx.Count < 2)
                    return HostReturn.Single(false);
                List<EgoEffect> extra = card.GetActiveEffects(EgoEffectCode.AddLinkCode);
                return HostReturn.Single(MatchAnyNumberInArgsOrTable(ctx, 1, ctx.Count - 1, v =>
                {
                    uint t = unchecked((uint)v);
                    return card.IsCode(t) || extra.Any(e => unchecked((uint)e.EvaluateIntValue(card)) == t);
                }));
            });

            cardTbl["IsSetCard"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card || ctx.Count < 2)
                    return HostReturn.Single(false);
                bool hasSummonCtx = ctx.Count > 2 && (ctx.Get(2) is null or EgoCard);
                int endIdx = hasSummonCtx ? 1 : ctx.Count - 1;
                return HostReturn.Single(MatchAnyNumberInArgsOrTable(ctx, 1, endIdx, v => card.IsSetCard(unchecked((uint)v))));
            });

            cardTbl["IsOriginalSetCard"] = CreateLuaCallback(ctx =>
                ctx.Get(0) is EgoCard card && ctx.Count >= 2
                    ? HostReturn.Single(MatchAnyNumberInArgsOrTable(ctx, 1, ctx.Count - 1, v => card.IsOriginalSetCard(unchecked((uint)v))))
                    : HostReturn.Single(false));

            cardTbl["IsPreviousSetCard"] = CreateLuaCallback(ctx =>
                ctx.Get(0) is EgoCard card && ctx.Count >= 2
                    ? HostReturn.Single(MatchAnyNumberInArgsOrTable(ctx, 1, ctx.Count - 1, v => card.IsPreviousSetCard(unchecked((uint)v))))
                    : HostReturn.Single(false));

            cardTbl["IsFusionSetCard"] = cardTbl["IsSetCard"];
            cardTbl["IsLinkSetCard"] = cardTbl["IsSetCard"];

            // 托管 API 与经典查询包保留 uint，KCG 负等级在 Lua 中要作为有符号整数返回。
            void BindSignedStat(string method, Func<EgoCard, uint> read) =>
                cardTbl[method] = CreateLuaCallback(ctx => ctx.Get(0) is EgoCard card
                    ? HostReturn.Single(unchecked((int)read(card)))
                    : HostReturn.Zero);

            BindSignedStat("GetLevel", static c => c.GetLevel());
            BindSignedStat("GetOriginalLevel", static c => c.GetOriginalLevel());
            BindSignedStat("GetRank", static c => c.GetRank());
            BindSignedStat("GetOriginalRank", static c => c.GetOriginalRank());

            cardTbl["IsLevel"] = CreateLuaCallback(ctx =>
                ctx.Get(0) is EgoCard card && ctx.Count >= 2
                    ? HostReturn.Single(MatchAnyNumberInArgsOrTable(ctx, 1, ctx.Count - 1, v => card.GetLevel() == unchecked((uint)v)))
                    : HostReturn.Single(false));

            cardTbl["IsRank"] = CreateLuaCallback(ctx =>
                ctx.Get(0) is EgoCard card && ctx.Count >= 2
                    ? HostReturn.Single(MatchAnyNumberInArgsOrTable(ctx, 1, ctx.Count - 1, v => card.GetRank() == unchecked((uint)v)))
                    : HostReturn.Single(false));

            cardTbl["IsLink"] = CreateLuaCallback(ctx =>
                ctx.Get(0) is EgoCard card && ctx.Count >= 2
                    ? HostReturn.Single(MatchAnyNumberInArgsOrTable(ctx, 1, ctx.Count - 1, v => card.GetLink() == unchecked((uint)v)))
                    : HostReturn.Single(false));

            cardTbl["IsAttack"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card || ctx.Count < 2 || (!card.IsMonster && !card.HasActiveEffect(EgoEffectCode.PreMonster)))
                    return HostReturn.Single(false);
                int atk = card.GetAttack();
                return HostReturn.Single(MatchAnyNumberInArgsOrTable(ctx, 1, ctx.Count - 1, v => atk == unchecked((int)v)));
            });

            cardTbl["IsDefense"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card || ctx.Count < 2 || card.IsType(CardType.Link) || (!card.IsMonster && !card.HasActiveEffect(EgoEffectCode.PreMonster)))
                    return HostReturn.Single(false);
                int def = card.GetDefense();
                return HostReturn.Single(MatchAnyNumberInArgsOrTable(ctx, 1, ctx.Count - 1, v => def == unchecked((int)v)));
            });

            cardTbl["IsSummonType"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card || ctx.Count < 2)
                    return HostReturn.Single(false);
                uint info = (uint)card.SummonType & 0xFF00FFFFU;
                return HostReturn.Single(MatchAnyNumberInArgsOrTable(ctx, 1, ctx.Count - 1, v =>
                {
                    uint t = unchecked((uint)v);
                    return (info & t) == t;
                }));
            });

            cardTbl["IsHasEffect"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card || ctx.Count < 2)
                    return HostReturn.Single(null);
                EgoEffectCode code = (EgoEffectCode)ctx.GetUInt32(1);
                int checkPlayer = ctx.GetInt32(2, -1);
                List<object?> results = [];
                foreach (EgoEffect hit in card.GetActiveEffects(code))
                {
                    if ((uint)checkPlayer > 1U || _duel.Chains.CanUseEffectCountLimit(checkPlayer, hit))
                        results.Add(hit);
                }
                return results.Count == 0 ? HostReturn.Single(null) : HostReturn.Many([.. results]);
            });

            cardTbl["GetCardEffect"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card)
                    return HostReturn.Single(null);
                EgoEffectCode code = (EgoEffectCode)ctx.GetUInt32(1);
                List<EgoEffect> hits = code == EgoEffectCode.None ? [.. card.EnumerateAppliedEffects()] : card.GetActiveEffects(code);
                return hits.Count == 0 ? HostReturn.Single(null) : HostReturn.Many([.. hits.Cast<object?>()]);
            });

            cardTbl["GetOwnEffects"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card)
                    return HostReturn.Zero;
                List<object?> vals = [];
                for (int i = 0; i < card.Effects.Count; i++)
                {
                    if (card.Effects[i].IsActive)
                        vals.Add(card.Effects[i]);
                }
                return vals.Count == 0 ? HostReturn.Zero : HostReturn.Many([.. vals]);
            });

            void BindRegisteredEffects(string method, EgoEffectType category)
            {
                cardTbl[method] = CreateLuaCallback(ctx =>
                {
                    if (ctx.Get(0) is not EgoCard card)
                        return HostReturn.Single(null);
                    bool own = category != EgoEffectType.Field && ctx.GetBool(1);
                    EgoEffect[] matches = [.. EgoLuaBridge.EnumerateRegisteredEffects(card, category, own)];
                    return matches.Length == 0 ? HostReturn.Single(null) : HostReturn.Many(matches);
                });
            }

            BindRegisteredEffects("GetTriggerEffect", EgoEffectType.Actions);
            BindRegisteredEffects("GetFieldEffect", EgoEffectType.Field);
            BindRegisteredEffects("GetEquipEffect", EgoEffectType.Equip);
            BindRegisteredEffects("GetTargetEffect", EgoEffectType.Target);
            BindRegisteredEffects("GetXMaterialEffect", EgoEffectType.XMaterial);

            cardTbl["GetActivateEffect"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card)
                    return HostReturn.Zero;
                List<object?> vals = [];
                for (int i = 0; i < card.Effects.Count; i++)
                {
                    if (card.Effects[i].IsActive && (card.Effects[i].Type & EgoEffectType.Activate) != 0)
                        vals.Add(card.Effects[i]);
                }
                return vals.Count == 0 ? HostReturn.Zero : HostReturn.Many([.. vals]);
            });

            cardTbl["CheckActivateEffect"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card)
                    return HostReturn.Zero;
                bool neglectCon = ctx.GetBool(1);
                bool neglectCost = ctx.GetBool(2);
                bool copyInfo = ctx.GetBool(3);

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
                        return HostReturn.Single(eff);

                    return HostReturn.Many([
                        eff,
                        evalCtx.EventGroup,
                        (long)evalCtx.EventPlayer,
                        (long)evalCtx.EventValue,
                        evalCtx.ReasonEffect,
                        (long)(uint)evalCtx.Reason,
                        (long)evalCtx.ReasonPlayer
                    ]);
                }
                return HostReturn.Zero;
            });

            cardTbl["GetHandSynchro"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card)
                    return HostReturn.Zero;
                EgoEffect? eff = _bridge?.CardGetHandSynchro(card);
                if (eff is null)
                    return HostReturn.Zero;
                int min = eff.IsHasProperty(EgoEffectFlag.SpSumParam) && eff.TargetRangeSelf > 0 ? (int)eff.TargetRangeSelf : 0;
                int max = eff.IsHasProperty(EgoEffectFlag.SpSumParam) && eff.TargetRangeOpp > 0 ? (int)eff.TargetRangeOpp : 99;
                return HostReturn.Many([eff, eff.RawTarget as LuaFunction, (long)min, (long)max]);
            });

            cardTbl["GetFlagEffectLabel"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card || ctx.Count < 2)
                    return HostReturn.Single(null);
                List<long> labels = card.GetFlagEffectLabels(ctx.GetUInt32(1));
                return labels.Count == 0 ? HostReturn.Single(null) : HostReturn.Many([.. labels.Select(static l => (object?)l)]);
            });

            cardTbl["GetAllCounters"] = CreateLuaCallback(ctx =>
            {
                LuaTable tbl = CreateLuaTable();
                if (ctx.Get(0) is EgoCard card)
                {
                    foreach (KeyValuePair<ushort, ushort> kv in card.Counters)
                        tbl[(long)kv.Key] = (long)kv.Value;
                }
                return HostReturn.Single(tbl);
            });

            void BindCardDataProperty(string luaName, Func<EgoCard, long> getter, Action<EgoCard, long> setter)
            {
                cardTbl[luaName] = CreateLuaCallback(ctx =>
                {
                    if (ctx.Get(0) is not EgoCard card)
                        return HostReturn.Zero;
                    if (ctx.Count > 1)
                    {
                        setter(card, ctx.GetInt64(1));
                        if (luaName is "Code" or "Alias")
                            RefreshCardCode(card);
                        return HostReturn.Zero;
                    }
                    return HostReturn.Single(getter(card));
                });
            }

            BindCardDataProperty("Code", static c => c.Data.Code, static (c, v) => c.Data.Code = unchecked((uint)v));
            BindCardDataProperty("Alias", static c => c.Data.Alias, static (c, v) => c.Data.Alias = unchecked((uint)v));
            BindCardDataProperty("Type", static c => c.Data.Type, static (c, v) => c.Data.Type = unchecked((uint)v));
            BindCardDataProperty("Level", static c => c.Data.SignedLevel, static (c, v) => c.Data.SignedLevel = unchecked((int)v));
            BindCardDataProperty("Attribute", static c => c.Data.Attribute, static (c, v) => c.Data.Attribute = unchecked((uint)v));
            BindCardDataProperty("Race", static c => unchecked((long)c.Data.Race), static (c, v) => c.Data.Race = (EgoRace)unchecked((ulong)v));
            BindCardDataProperty("Attack", static c => c.Data.Attack, static (c, v) => c.Data.Attack = unchecked((int)v));
            BindCardDataProperty("Defense", static c => c.Data.Defense, static (c, v) => c.Data.Defense = unchecked((int)v));
            BindCardDataProperty("Rscale", static c => c.Data.RScale, static (c, v) => c.Data.RScale = unchecked((uint)v));
            BindCardDataProperty("Lscale", static c => c.Data.LScale, static (c, v) => c.Data.LScale = unchecked((uint)v));
            BindCardDataProperty("LinkMarker", static c => c.Data.LinkMarker, static (c, v) => c.Data.LinkMarker = unchecked((uint)v));
            BindCardDataProperty("Cover", static c => c.Cover, static (c, v) => c.Cover = unchecked((uint)v));

            cardTbl["Setcode"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card)
                    return HostReturn.Zero;
                if (ctx.Count > 1)
                {
                    SortedSet<ushort> setCodes = [];
                    ForEachNumberInArgsOrTable(ctx, 1, ctx.Count - 1, v =>
                    {
                        ushort sc = unchecked((ushort)v);
                        if (sc != 0) setCodes.Add(sc);
                    });
                    card.Data.SetCodes = [.. setCodes];
                    return HostReturn.Zero;
                }
                return card.Data.SetCodes.Length == 0
                    ? HostReturn.Zero
                    : HostReturn.Many([.. card.Data.SetCodes.Select(static s => (object?)(long)s)]);
            });

            cardTbl["GetRealCode"] = CreateLuaCallback(ctx => ctx.Get(0) is EgoCard card
                ? HostReturn.Many([card.Data.RealCode, card.Data.Code, card.Data.RealAlias])
                : HostReturn.Zero);

            cardTbl["SetEntityCode"] = CreateLuaCallback(SetEntityCode);
            cardTbl["SetCardData"] = CreateLuaCallback(ctx =>
            {
                if (_bridge is null || ctx.Get(0) is not EgoCard card)
                    return HostReturn.Zero;
                var field = (EgoCardDataField)ctx.GetInt32(1);
                object? value = field == EgoCardDataField.Setcode ? ReadSetCodes(ctx, 2) : ctx.Get(2);
                return HostReturn.Single(_bridge.CardSetCardData(card, field, value,
                    IsNumeric(ctx.Get(3)) ? ctx.GetUInt64(3) : null,
                    (EgoResetFlags)ctx.GetUInt32(4), ctx.Get(5) as EgoCard));
            });

            cardTbl["Recreate"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card || ctx.Count < 2)
                    return HostReturn.Zero;
                uint code = ctx.GetUInt32(1);
                if (!card.Recreate(code))
                    return HostReturn.Zero;
                if (ctx.Get(2) is not null) card.Data.Alias = ctx.GetUInt32(2, card.Data.Alias);
                if (ctx.Get(3) is not null)
                {
                    SortedSet<ushort> setCodes = [.. card.Data.SetCodes];
                    ForEachNumberInArgsOrTable(ctx, 3, 3, v => { ushort sc = unchecked((ushort)v); if (sc != 0) setCodes.Add(sc); });
                    card.Data.SetCodes = [.. setCodes];
                }
                if (ctx.Get(4) is not null) card.Data.Type = ctx.GetUInt32(4, card.Data.Type);
                if (ctx.Get(5) is not null) card.Data.Level = ctx.GetUInt32(5, card.Data.Level);
                if (ctx.Get(6) is not null) card.Data.Attribute = ctx.GetUInt32(6, card.Data.Attribute);
                if (ctx.Get(7) is not null) card.Data.Race = (EgoRace)ctx.GetUInt64(7, (ulong)card.Data.Race);
                if (ctx.Get(8) is not null) card.Data.Attack = ctx.GetInt32(8, card.Data.Attack);
                if (ctx.Get(9) is not null) card.Data.Defense = ctx.GetInt32(9, card.Data.Defense);
                if (ctx.Get(10) is not null) card.Data.LScale = ctx.GetUInt32(10, card.Data.LScale);
                if (ctx.Get(11) is not null) card.Data.RScale = ctx.GetUInt32(11, card.Data.RScale);
                if (ctx.Get(12) is not null) card.Data.LinkMarker = ctx.GetUInt32(12, card.Data.LinkMarker);
                RefreshCardCode(card);
                if (ctx.GetBool(13)) _duel.CopyCardEffects(card, code, EgoResetFlags.None, 1, replaceExisting: true);
                return HostReturn.Zero;
            });

            cardTbl["CheckFusionMaterial"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard fc)
                    return HostReturn.Single(false);
                EgoEffect? matEff = fc.Effects.FirstOrDefault(static e => e.IsActive && e.Code == EgoEffectCode.FusionMaterial);
                if (matEff?.RawCondition is not LuaFunction condFn)
                    return HostReturn.Single(false);

                object? mgArg = ctx.Get(1);
                object? gcArg = ctx.Get(2);
                long chkf = ctx.GetInt32(3, 0xFF);
                try
                {
                    object?[] res = InvokeLuaSync(condFn, [matEff, mgArg, gcArg, chkf]);
                    return HostReturn.Single(res.Length > 0 && IsLuaTruthy(res[0]));
                }
                catch (Exception ex)
                {
                    _duel.Log($"[LuaError] Card.CheckFusionMaterial (c{fc.OriginalCode}): {ExtractLuaMessage(ex)}", EgoLogType.Error);
                    return HostReturn.Single(false);
                }
            });

            cardTbl["GetSpecialSummonInfo"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card || ctx.Count < 2)
                    return HostReturn.Zero;
                int n = ctx.Count - 1;
                object?[] results = new object?[n];
                for (int i = 0; i < n; i++)
                {
                    results[i] = ctx.GetUInt32(1 + i) switch
                    {
                        0x01 => (long)card.Code,
                        0x02 => (long)card.OriginalCode,
                        0x04 => (long)card.GetTypeFlags(),
                        0x08 => (long)card.GetLevel(),
                        0x10 => (long)card.GetAttribute(),
                        0x20 => unchecked((long)card.GetRace()),
                        0x40 => (long)card.GetAttack(),
                        0x80 => (long)card.GetDefense(),
                        0x100 => card.ReasonEffect,
                        0x200 => (long)card.ReasonPlayer,
                        _ => 0L
                    };
                }
                return HostReturn.Many(results);
            });

            cardTbl["GetUnionCount"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card)
                    return HostReturn.Pair(0L, 0L);
                int total = 0, oldUnion = 0;
                for (int i = 0; i < card.EquipCards.Count; i++)
                {
                    EgoCard eq = card.EquipCards[i];
                    if (eq.HasActiveEffect(EgoEffectCode.OldUnionStatus)) { total++; oldUnion++; }
                    else if (eq.HasActiveEffect(EgoEffectCode.UnionStatus)) total++;
                }
                return HostReturn.Pair((long)total, (long)oldUnion);
            });

            cardTbl["GetPreviousCodeOnField"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card)
                    return HostReturn.Single(0L);
                uint code1 = card.PreviousCodeOnField != 0 ? card.PreviousCodeOnField : card.GetCode();
                uint code2 = card.PreviousCode2OnField;
                return code2 != 0 && code2 != code1 ? HostReturn.Pair((long)code1, (long)code2) : HostReturn.Single((long)code1);
            });

            cardTbl["GetTributeRequirement"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card)
                    return HostReturn.Pair(0L, 0L);
                (int minT, int maxT) = card.GetTributeRequirement();
                return HostReturn.Pair((long)minT, (long)maxT);
            });

            cardTbl["GetAttackableTarget"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card)
                    return HostReturn.Pair(new EgoGroup(), false);
                List<EgoCard> targets = _duel.Battle.GetAttackableTargets(card, out bool canDirect);
                return HostReturn.Pair(new EgoGroup(targets), canDirect);
            });

            cardTbl["GetTunerLimit"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card)
                    return HostReturn.Zero;
                EgoEffect? eff = card.GetActiveEffects(EgoEffectCode.TunerMaterialLimit).FirstOrDefault();
                if (eff is null)
                    return HostReturn.Zero;
                object? valArg = eff.IntValue != 0 ? (long)eff.IntValue : null;
                int min = eff.IsHasProperty(EgoEffectFlag.SpSumParam) && eff.TargetRangeSelf > 0 ? (int)eff.TargetRangeSelf : 0;
                int max = eff.IsHasProperty(EgoEffectFlag.SpSumParam) && eff.TargetRangeOpp > 0 ? (int)eff.TargetRangeOpp : 99;
                return HostReturn.Many([eff, eff.RawTarget as LuaFunction, valArg, (long)min, (long)max]);
            });

            LuaFunction MakeEffectPropertyCheck(bool initialOnly) => CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoCard card || ctx.Get(1) is not LuaFunction fn)
                    return HostReturn.Single(false);
                foreach (EgoEffect eff in card.Effects)
                {
                    if (!eff.IsActive) continue;
                    if (initialOnly && !eff.IsHasProperty(EgoEffectFlag.Initial)) continue;
                    try
                    {
                        object?[] res = InvokeLuaSync(fn, [eff]);
                        if (res.Length > 0 && IsLuaTruthy(res[0]))
                            return HostReturn.Single(true);
                    }
                    catch (Exception ex)
                    {
                        _duel.Log($"[LuaError] Card.IsEffectProperty (c{card.OriginalCode}): {ExtractLuaMessage(ex)}", EgoLogType.Error);
                    }
                }
                return HostReturn.Single(false);
            });
            cardTbl["IsEffectProperty"] = MakeEffectPropertyCheck(initialOnly: false);
            cardTbl["IsOriginalEffectProperty"] = MakeEffectPropertyCheck(initialOnly: true);

            cardTbl["ResetNegateEffect"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is EgoCard card)
                    ForEachNumberInArgsOrTable(ctx, 1, ctx.Count - 1, v => card.ResetEffects(unchecked((uint)v), (uint)EgoResetFlags.Card));
                return HostReturn.Zero;
            });
        }

        // ==================== Effect 多返回值与表参数支持 ====================
        if (_effectLibTable is { } effectTbl)
        {
            effectTbl["SetLabel"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoEffect eff)
                    return HostReturn.Zero;
                List<long> labels = [];
                if (ctx.Count == 2 && ctx.Get(1) is LuaTable lblTbl)
                {
                    for (long idx = 1; ; idx++)
                    {
                        object? item = lblTbl[idx];
                        if (item is null) break;
                        labels.Add(IsNumeric(item) ? ToInt64Unchecked(item) : 0L);
                    }
                }
                else
                {
                    for (int i = 1; i < ctx.Count; i++)
                    {
                        object? v = ctx.Get(i);
                        labels.Add(v is not null && IsNumeric(v) ? ToInt64Unchecked(v) : 0L);
                    }
                }
                eff.SetLabels(CollectionsMarshal.AsSpan(labels));
                return HostReturn.Zero;
            });

            effectTbl["GetLabel"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoEffect eff)
                    return HostReturn.Single(0L);
                return eff.Labels.Count == 0
                    ? HostReturn.Single(eff.Label)
                    : HostReturn.Many([.. eff.Labels.Select(static l => (object?)l)]);
            });

            effectTbl["GetProperty"] = CreateLuaCallback(ctx =>
                ctx.Get(0) is EgoEffect eff
                    ? HostReturn.Pair(unchecked((long)eff.Property), unchecked((long)eff.Property2))
                    : HostReturn.Zero);

            effectTbl["GetReset"] = CreateLuaCallback(ctx =>
                ctx.Get(0) is EgoEffect eff
                    ? HostReturn.Pair((long)(uint)eff.Reset, (long)eff.ResetCount)
                    : HostReturn.Pair(0L, 0L));

            effectTbl["GetTargetRange"] = CreateLuaCallback(ctx =>
                ctx.Get(0) is EgoEffect eff
                    ? HostReturn.Pair((long)eff.TargetRangeSelf, (long)eff.TargetRangeOpp)
                    : HostReturn.Pair(0L, 0L));

            effectTbl["GetHintTiming"] = CreateLuaCallback(ctx =>
                ctx.Get(0) is EgoEffect eff
                    ? HostReturn.Pair((long)eff.HintTimingSelf, (long)eff.HintTimingOpp)
                    : HostReturn.Pair(0L, 0L));

            effectTbl["GetCountLimit"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoEffect eff)
                    return HostReturn.Many([0L, 0L, 0L, 0L, 0L]);
                int handlerPlayer = eff.IsFieldGlobal ? eff.FieldPlayer : eff.Handler.Controller;
                int remaining = _duel.Chains.GetRemainingCountLimit(handlerPlayer, eff);
                return HostReturn.Many([
                    (long)remaining,
                    (long)eff.CountLimit,
                    (long)eff.CountLimitCode,
                    (long)eff.ShiftedCountFlag,
                    (long)eff.CountLimitHoptIndex
                ]);
            });

            effectTbl["SetCountLimit"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is not EgoEffect eff || ctx.Count < 2)
                    return HostReturn.Zero;
                int count = ctx.GetInt32(1, 1);
                uint code = 0;
                byte hoptIndex = 0;
                if (ctx.Count > 2)
                {
                    if (ctx.Get(2) is LuaTable tbl)
                    {
                        if (tbl[1] is { } cVal && IsNumeric(cVal)) code = ToUInt32Unchecked(cVal);
                        if (tbl[2] is { } idxVal && IsNumeric(idxVal)) hoptIndex = unchecked((byte)ToInt32Unchecked(idxVal));
                    }
                    else
                    {
                        code = ctx.GetUInt32(2);
                    }
                }
                uint flag = ctx.GetUInt32(3);
                // 经典 SetCountLimit 把 0x40000000 用作连锁限制，低 28 位为 1 时独立计次。
                // 表形式属于现代接口，即使在 Classic 对局中也保留原始卡密和子索引。
                if (_duel!.Options.Profile == Engine.EgoApiProfile.Classic && ctx.Get(2) is not LuaTable)
                {
                    if ((code & 0x40000000U) != 0)
                    {
                        code &= ~0x40000000U;
                        flag |= (uint)EgoEffectCountFlag.Chain;
                    }
                    if ((code & 0x0FFFFFFFU) == 1)
                    {
                        code &= 0xF0000000U;
                        flag |= (uint)EgoEffectCountFlag.Single;
                    }
                }
                eff.SetCountLimit(count, code, flag, hoptIndex);
                return HostReturn.Zero;
            });
        }

        // ==================== Debug 变参日志与 CardToStringWrapper ====================
        if (_debugLibTable is { } debugTbl)
        {
            debugTbl["Message"] = CreateLuaCallback(ctx =>
            {
                for (int i = 0; i < ctx.Count; i++)
                {
                    object? arg = ctx.Get(i);
                    string formatted = arg switch
                    {
                        null => "nil",
                        bool b => b ? "true" : "false",
                        long l => l.ToString(CultureInfo.InvariantCulture),
                        double d => d.ToString(CultureInfo.InvariantCulture),
                        string s => s,
                        EgoCard c => $"Card: c{c.Code}",
                        EgoGroup g => $"Group({g.Count})",
                        EgoEffect e => $"Effect({e.EffectId})",
                        _ => Convert.ToString(arg, CultureInfo.InvariantCulture) ?? "userdata"
                    };
                    _duel.Log(formatted, EgoLogType.FromScript);
                }
                return HostReturn.Zero;
            });

            debugTbl["CardToStringWrapper"] = CreateLuaCallback(ctx =>
            {
                if (ctx.Get(0) is EgoCard card)
                {
                    if (debugTbl["CardToString"] is LuaFunction ctsFn)
                    {
                        try
                        {
                            object?[] res = InvokeLuaSync(ctsFn, [card]);
                            if (res.Length > 0)
                                return HostReturn.Single(res[0]);
                        }
                        catch (Exception ex)
                        {
                            _duel.Log($"[LuaError] Debug.CardToString: {ExtractLuaMessage(ex)}", EgoLogType.Error);
                        }
                    }
                    return HostReturn.Single($"Card: c{card.Code} (id={card.CardId})");
                }
                return HostReturn.Single("userdata");
            });
        }
    }
}
