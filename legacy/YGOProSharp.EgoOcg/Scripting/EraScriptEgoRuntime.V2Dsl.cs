using System.Globalization;
using NLua;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Formats;

namespace YGOProSharp.EgoOcg.Scripting;

public sealed partial class EraScriptEgoRuntime
{
    private sealed record V2HookRegistration(
        string HookKind,
        string FunctionName,
        IReadOnlyDictionary<string, object?> Options,
        LuaFunction Handler);

    private readonly Dictionary<EgoCardKey, LuaFunction> _cardV2SetupFunctions = [];
    private readonly Dictionary<EgoCardKey, List<V2HookRegistration>> _cardV2Hooks = [];
    private readonly Dictionary<EgoCardKey, LuaFunction> _dslCards = [];
    private readonly Dictionary<string, EgoLuaComponent[]> _sharedComponents = new(StringComparer.Ordinal);
    private EgoCardDsl? _currentDsl;
    private List<V2HookRegistration>? _loadingHooks;

    private void InstallV2HookInterceptor()
    {
        foreach (string command in EgoCardDsl.Commands)
        {
            _lua[command] = CreateLuaCallback(ctx =>
            {
                if (_currentDsl is null)
                    throw new InvalidOperationException($"{command} 只能在加载脚本时调用。");
                for (int i = 0; i < ctx.Count; i++)
                {
                    if (ctx.Get(i) is not LuaTable table)
                        continue;
                    var fields = new Dictionary<string, object?>(StringComparer.Ordinal);
                    foreach (object key in table.Keys)
                    {
                        if (key is not string name)
                            throw new InvalidDataException("组件配置需要具名字段。");
                        fields.Add(name, table[key]);
                    }
                    ctx.Args[i] = fields;
                }
                _currentDsl.Apply(command, ctx.Args);
                return HostReturn.Zero;
            });
        }

        _lua["__era_register_hook"] = CreateLuaCallback(ctx =>
        {
            string attrName = ctx.GetString(0) ?? string.Empty;
            string fnName = ctx.GetString(1) ?? string.Empty;
            LuaTable? argsTbl = ctx.Get(2) as LuaTable;
            LuaFunction? handler = ctx.Get(3) as LuaFunction;

            if (handler is null || _loadingHooks is null)
                return HostReturn.Zero;

            Dictionary<string, object?> options = ReadLuaDictionary(argsTbl);
            _loadingHooks.Add(new V2HookRegistration(attrName, fnName, options, handler));
            return HostReturn.Zero;
        });
    }

    private bool InvokeV2InitialHooksAndSetup(EgoCard card)
    {
        bool invokedAny = false;

        if (_dslCards.TryGetValue(card.CardKey, out var script) ||
            _dslCards.TryGetValue(EgoCardKey.FromLegacyCode(card.OriginalCode), out script))
        {
            EnterExecutionScope();
            try
            {
                _ = InvokeLuaSync(script, [card]);
                invokedAny = true;
            }
            catch (Exception ex)
            {
                _duel?.Log($"[LuaError] 初始化卡片组件 ({card.CardKey})：{ExtractLuaMessage(ex)}", EgoLogType.Error);
            }
            finally
            {
                ExitExecutionScope();
            }
        }

        if (TryGetV2Hooks(card, out List<V2HookRegistration>? hooks) && hooks is { Count: > 0 })
        {
            foreach (V2HookRegistration hook in hooks)
                RegisterV2HookEffect(card, hook);
            invokedAny = true;
        }

        if (TryGetV2Setup(card, out LuaFunction? setupFn) && setupFn is not null)
        {
            EnterExecutionScope();
            try
            {
                LuaTable cardBuilder = BuildV2CardBuilderTable(card);
                _ = InvokeLuaSync(setupFn, [cardBuilder]);
                invokedAny = true;
            }
            catch (TimeoutException)
            {
                _duel?.Log($"EgoV2 setup timed out ({card.CardKey}).", EgoLogType.Error);
            }
            catch (Exception ex)
            {
                _duel?.Log($"[LuaError] EgoV2 setup ({card.CardKey}): {ExtractLuaMessage(ex)}", EgoLogType.Error);
            }
            finally
            {
                ExitExecutionScope();
            }
        }

        return invokedAny;
    }

    private void RegisterV2HookEffect(EgoCard card, V2HookRegistration hook)
    {
        if (_duel is null)
            return;

        EgoEffectType effType = hook.HookKind.ToLowerInvariant() switch
        {
            "quick" => EgoEffectType.QuickOptional,
            "ignition" => EgoEffectType.Ignition,
            "trigger" => ReadBoolOption(hook.Options, "forced") ? (EgoEffectType.Single | EgoEffectType.TriggerForced) : (EgoEffectType.Single | EgoEffectType.TriggerOptional),
            "continuous" => EgoEffectType.Continuous | EgoEffectType.Field,
            _ => EgoEffectType.Activate
        };

        EgoEffectCode effCode = hook.Options.TryGetValue("event", out object? evObj) && evObj is string evName
            ? ParseEventCode(evName)
            : EgoEffectCode.FreeChain;

        RegisterV2EffectSpec(card, effType, effCode, hook.Options, explicitResolve: hook.Handler);
    }

    private LuaTable BuildV2CardBuilderTable(EgoCard card)
    {
        LuaTable tbl = CreateLuaTable();
        tbl["key"] = card.CardKey.Value;
        tbl["code"] = (long)card.Code;
        tbl["name"] = card.DisplayName ?? card.CardKey.Value;

        void BindRegistrar(string methodName, EgoEffectType defaultType, bool expectsEventName)
        {
            tbl[methodName] = CreateLuaCallback(ctx =>
            {
                int argOffset = ctx.Count > 0 && ctx.Get(0) is LuaTable firstTbl && firstTbl.Equals(tbl) ? 1 : 0;
                EgoEffectCode code = EgoEffectCode.FreeChain;
                LuaTable? specTbl;

                if (expectsEventName)
                {
                    code = ParseEventCode(ctx.GetString(argOffset) ?? string.Empty);
                    specTbl = ctx.Get(argOffset + 1) as LuaTable;
                }
                else
                {
                    specTbl = ctx.Get(argOffset) as LuaTable;
                }

                if (specTbl is not null)
                {
                    Dictionary<string, object?> opts = ReadLuaDictionary(specTbl);
                    if (!expectsEventName && opts.GetValueOrDefault("event") is string eventName)
                        code = ParseEventCode(eventName);
                    EgoEffectType resolvedType = defaultType;
                    if (expectsEventName && ReadBoolOption(opts, "forced"))
                        resolvedType = EgoEffectType.Single | EgoEffectType.TriggerForced;
                    RegisterV2EffectSpec(card, resolvedType, code, opts, explicitResolve: null);
                }
                return HostReturn.Zero;
            });
        }

        BindRegistrar("on_activate", EgoEffectType.Activate, expectsEventName: false);
        BindRegistrar("on_quick", EgoEffectType.QuickOptional, expectsEventName: false);
        BindRegistrar("on_ignition", EgoEffectType.Ignition, expectsEventName: false);
        BindRegistrar("on_trigger", EgoEffectType.Single | EgoEffectType.TriggerOptional, expectsEventName: true);
        BindRegistrar("on_continuous", EgoEffectType.Continuous | EgoEffectType.Field, expectsEventName: false);
        return tbl;
    }

    private void RegisterV2EffectSpec(
        EgoCard card,
        EgoEffectType effectType,
        EgoEffectCode effectCode,
        IReadOnlyDictionary<string, object?> opts,
        LuaFunction? explicitResolve)
    {
        if (_duel is null)
            return;

        EgoEffect eff = _duel.CreateEffect(card);
        eff.Type = effectType;
        eff.Code = effectCode;

        if (opts.TryGetValue("range", out object? rangeObj) && rangeObj is string rangeStr)
            eff.Range = ParseLocationRange(rangeStr);
        else if ((effectType & (EgoEffectType.TriggerOptional | EgoEffectType.TriggerForced)) != 0)
            eff.Range = CardLocation.MonsterZone | CardLocation.SpellZone | CardLocation.Grave | CardLocation.Hand;

        if (ReadBoolOption(opts, "once") || ReadBoolOption(opts, "once_per_turn"))
        {
            eff.CountLimit = 1;
            eff.CountLimitCode = card.OriginalCode;
        }
        else if (opts.TryGetValue("count_limit", out object? cl) && cl is not null && IsNumeric(cl))
        {
            eff.CountLimit = ToInt32Unchecked(cl);
            eff.CountLimitCode = card.OriginalCode;
        }

        if (opts.TryGetValue("desc", out object? descObj) && descObj is not null && IsNumeric(descObj))
            eff.Description = ToUInt32Unchecked(descObj);

        int costLp = opts.TryGetValue("cost_lp", out object? lpObj) && lpObj is not null && IsNumeric(lpObj)
            ? ToInt32Unchecked(lpObj)
            : 0;

        LuaFunction? whenFn = opts.TryGetValue("when", out object? w) ? w as LuaFunction : null;
        if (whenFn is not null || costLp > 0)
        {
            eff.Condition = ctx =>
            {
                if (costLp > 0 && ctx.Duel.GetPlayerField(ctx.TriggerPlayer).LifePoints < costLp)
                    return false;
                if (whenFn is null)
                    return true;
                try
                {
                    lock (_luaSync)
                    {
                        LuaTable ctxTbl = BuildV2EffectContextTable(ctx);
                        object?[] res = InvokeLuaSync(whenFn, [ctxTbl]);
                        return res.Length > 0 && IsLuaTruthy(res[0]);
                    }
                }
                catch (Exception ex)
                {
                    _duel?.Log($"[LuaError] V2 when ({card.CardKey}): {ExtractLuaMessage(ex)}", EgoLogType.Error);
                    return false;
                }
            };
        }

        LuaFunction? costFn = opts.TryGetValue("cost", out object? c) ? c as LuaFunction : null;
        if (costFn is not null || costLp > 0)
        {
            eff.AsyncCost = async (ctx, ct) =>
            {
                if (costLp > 0 && !ctx.Duel.PayLpCost(ctx.TriggerPlayer, costLp))
                    return false;
                if (costFn is null)
                    return true;
                LuaTable ctxTbl;
                lock (_luaSync) ctxTbl = BuildV2EffectContextTable(ctx);
                object?[] res = await InvokeLuaCoroutineAsync(costFn, [ctxTbl], $"{card.CardKey}:cost", ct);
                return res.Length == 0 || res[0] is null || IsLuaTruthy(res[0]);
            };
        }

        LuaFunction? resolveFn = explicitResolve ?? (opts.TryGetValue("resolve", out object? r) ? r as LuaFunction : null);
        if (resolveFn is not null)
        {
            eff.AsyncOperation = async (ctx, ct) =>
            {
                LuaTable ctxTbl;
                lock (_luaSync) ctxTbl = BuildV2EffectContextTable(ctx);
                _ = await InvokeLuaCoroutineAsync(resolveFn, [ctxTbl], $"{card.CardKey}:resolve", ct);
            };
        }

        card.RegisterEffect(eff);
    }

    private LuaTable BuildV2EffectContextTable(EgoEffectContext ctx)
    {
        LuaTable tbl = CreateLuaTable();
        tbl["self"] = BuildV2PlayerViewTable(ctx.Duel, ctx.TriggerPlayer);
        tbl["opponent"] = BuildV2PlayerViewTable(ctx.Duel, 1 - ctx.TriggerPlayer);
        tbl["card"] = BuildV2CardViewTable(ctx.Handler);
        tbl["chain_link"] = (long)ctx.ChainLinkNumber;
        tbl["turn"] = (long)ctx.Duel.TurnCount;
        tbl["phase"] = (long)(int)ctx.Duel.CurrentPhase;

        int SkipSelf(HostCallContext call) => call.Count > 0 && call.Get(0) is LuaTable t && t.Equals(tbl) ? 1 : 0;

        tbl["select_card"] = CreateLuaCallback(call =>
        {
            int off = SkipSelf(call);
            List<EgoCard> candidates = ExtractCardList(call.Get(off));
            string? prompt = call.GetString(off + 1);
            if (candidates.Count == 0)
                return HostReturn.Single(null);
            return ScheduleOrRunImmediate(call.IsYieldable, async ct =>
            {
                IReadOnlyList<EgoCard> chosen = await ctx.Duel.SelectCardsAsync(ctx.TriggerPlayer, candidates, 1, 1, cancelable: false, prompt, ct);
                if (chosen.Count == 0)
                    return HostReturn.Single(null);
                lock (_luaSync)
                    return HostReturn.Single(BuildV2CardViewTable(chosen[0]));
            });
        });

        tbl["select_cards"] = CreateLuaCallback(call =>
        {
            int off = SkipSelf(call);
            List<EgoCard> candidates = ExtractCardList(call.Get(off));
            int min = call.GetInt32(off + 1, 1);
            int max = call.GetInt32(off + 2, min);
            bool cancelable = call.GetBool(off + 3);
            string? prompt = call.GetString(off + 4);
            return ScheduleOrRunImmediate(call.IsYieldable, async ct =>
            {
                IReadOnlyList<EgoCard> chosen = await ctx.Duel.SelectCardsAsync(ctx.TriggerPlayer, candidates, min, max, cancelable, prompt, ct);
                lock (_luaSync)
                    return HostReturn.Single(BuildCardViewArray(chosen));
            });
        });

        tbl["ask_yes_no"] = CreateLuaCallback(call =>
        {
            int off = SkipSelf(call);
            string prompt = call.GetString(off) ?? string.Empty;
            return ScheduleOrRunImmediate(call.IsYieldable, async ct =>
            {
                bool accepted = await ctx.Duel.SelectYesNoAsync(ctx.TriggerPlayer, prompt, 0, ct);
                return HostReturn.Single(accepted);
            });
        });

        tbl["choose_option"] = CreateLuaCallback(call =>
        {
            int off = SkipSelf(call);
            List<string> options = [];
            if (call.Get(off) is LuaTable optTbl)
            {
                for (long i = 1; ; i++)
                {
                    object? item = optTbl[i];
                    if (item is null) break;
                    options.Add(Convert.ToString(item, CultureInfo.InvariantCulture) ?? string.Empty);
                }
            }
            string? prompt = call.GetString(off + 1);
            return ScheduleOrRunImmediate(call.IsYieldable, async ct =>
            {
                int idx = await ctx.Duel.SelectOptionAsync(ctx.TriggerPlayer, options, prompt, ct);
                return HostReturn.Single((long)idx);
            });
        });

        tbl["destroy"] = CreateLuaCallback(call =>
        {
            int total = 0;
            foreach (EgoCard c in ExtractCardList(call.Get(SkipSelf(call))))
                total += ctx.Duel.Destroy(c, EgoReason.Effect);
            return HostReturn.Single((long)total);
        });

        tbl["banish"] = CreateLuaCallback(call =>
        {
            int total = 0;
            foreach (EgoCard c in ExtractCardList(call.Get(SkipSelf(call))))
                total += ctx.Duel.Remove(c, CardPosition.FaceUpAttack, EgoReason.Effect);
            return HostReturn.Single((long)total);
        });

        tbl["send_to_grave"] = CreateLuaCallback(call =>
        {
            int total = 0;
            foreach (EgoCard c in ExtractCardList(call.Get(SkipSelf(call))))
                total += ctx.Duel.SendToGrave(c, EgoReason.Effect);
            return HostReturn.Single((long)total);
        });

        tbl["send_to_hand"] = CreateLuaCallback(call =>
        {
            int total = 0;
            foreach (EgoCard c in ExtractCardList(call.Get(SkipSelf(call))))
                total += ctx.Duel.SendToHand(c, EgoReason.Effect);
            return HostReturn.Single((long)total);
        });

        tbl["special_summon"] = CreateLuaCallback(call =>
        {
            int off = SkipSelf(call);
            EgoCard? target = TryUnwrapCard(call.Get(off));
            int tp = call.GetInt32(off + 1, ctx.TriggerPlayer);
            return HostReturn.Single(target is not null && ctx.Duel.SpecialSummon(target, tp, CardPosition.FaceUpAttack));
        });

        tbl["boost_atk"] = CreateLuaCallback(call =>
        {
            int off = SkipSelf(call);
            if (TryUnwrapCard(call.Get(off)) is { } target)
                ctx.Duel.AddAttackModifier(target, call.GetInt32(off + 1), EgoResetFlags.PhaseEnd);
            return HostReturn.Zero;
        });

        tbl["boost_def"] = CreateLuaCallback(call =>
        {
            int off = SkipSelf(call);
            if (TryUnwrapCard(call.Get(off)) is { } target)
                ctx.Duel.AddDefenseModifier(target, call.GetInt32(off + 1), EgoResetFlags.PhaseEnd);
            return HostReturn.Zero;
        });

        tbl["negate_previous"] = CreateLuaCallback(_ =>
            HostReturn.Single(ctx.ChainLinkNumber > 1 && ctx.Duel.NegateActivation(ctx.ChainLinkNumber - 1)));

        tbl["load_script"] = CreateLuaCallback(call =>
            HostReturn.Single(ctx.Duel.LoadEraScript(call.GetString(SkipSelf(call)) ?? string.Empty)));

        tbl["log"] = CreateLuaCallback(call =>
        {
            ctx.Duel.Log(call.GetString(SkipSelf(call)) ?? string.Empty, EgoLogType.FromScript);
            return HostReturn.Zero;
        });

        return tbl;
    }

    private LuaTable BuildV2PlayerViewTable(EgoDuel duel, int player)
    {
        EgoPlayerField field = duel.GetPlayerField(player);
        LuaTable tbl = CreateLuaTable();
        LuaTable mt = CreateLuaTable();

        mt["__index"] = CreateLuaCallback(call =>
        {
            string? key = call.GetString(1);
            return key switch
            {
                "id" => HostReturn.Single((long)player),
                "lp" => HostReturn.Single((long)field.LifePoints),
                "hand_count" => HostReturn.Single((long)field.Hand.Count),
                "deck_count" => HostReturn.Single((long)field.MainDeck.Count),
                "monster_count" => HostReturn.Single((long)field.GetMainMonsterCount()),
                "spell_count" => HostReturn.Single((long)field.GetSpellZoneCount()),
                "grave_count" => HostReturn.Single((long)field.Grave.Count),
                "hand" => HostReturn.Single(BuildCardViewArray(field.Hand)),
                "monsters" => HostReturn.Single(BuildCardViewArray([.. field.EnumerateMonsters()])),
                "spells" => HostReturn.Single(BuildCardViewArray([.. field.EnumerateSpells()])),
                "grave" => HostReturn.Single(BuildCardViewArray(field.Grave)),
                _ => HostReturn.Single(null)
            };
        });
        _setMetatableFn.Call(tbl, mt);

        int SkipSelf(HostCallContext call) => call.Count > 0 && call.Get(0) is LuaTable t && t.Equals(tbl) ? 1 : 0;

        tbl["draw"] = CreateLuaCallback(call => HostReturn.Single((long)duel.Draw(player, call.GetInt32(SkipSelf(call), 1), EgoReason.Effect)));
        tbl["damage"] = CreateLuaCallback(call => HostReturn.Single((long)duel.Damage(player, call.GetInt32(SkipSelf(call), 0), EgoReason.Effect)));
        tbl["recover"] = CreateLuaCallback(call => HostReturn.Single((long)duel.Recover(player, call.GetInt32(SkipSelf(call), 0), EgoReason.Effect)));
        tbl["pay_lp"] = CreateLuaCallback(call => HostReturn.Single(duel.PayLpCost(player, call.GetInt32(SkipSelf(call), 0))));
        tbl["can_pay_lp"] = CreateLuaCallback(call =>
        {
            int cost = call.GetInt32(SkipSelf(call), 0);
            return HostReturn.Single(cost <= 0 || field.LifePoints >= cost);
        });
        tbl["shuffle_deck"] = CreateLuaCallback(_ => { duel.ShuffleDeck(player); return HostReturn.Zero; });
        return tbl;
    }

    private readonly List<(LuaTable Table, EgoCard Card)> _v2CardViews = [];

    private LuaTable BuildV2CardViewTable(EgoCard card)
    {
        LuaTable tbl = CreateLuaTable();
        _v2CardViews.Add((tbl, card));

        LuaTable mt = CreateLuaTable();
        mt["__index"] = CreateLuaCallback(call =>
        {
            string? key = call.GetString(1);
            return key switch
            {
                "key" => HostReturn.Single(card.CardKey.Value),
                "code" => HostReturn.Single((long)card.Code),
                "name" => HostReturn.Single(card.DisplayName ?? card.CardKey.Value),
                "atk" => HostReturn.Single((long)card.GetAttack()),
                "def" => HostReturn.Single((long)card.GetDefense()),
                "level" => HostReturn.Single((long)card.GetLevel()),
                "controller" => HostReturn.Single((long)card.Controller),
                "owner" => HostReturn.Single((long)card.Owner),
                "is_monster" => HostReturn.Single(card.IsMonster),
                "is_spell" => HostReturn.Single(card.IsSpell),
                "is_trap" => HostReturn.Single(card.IsTrap),
                "is_faceup" => HostReturn.Single(card.IsFaceUp),
                "add_counter" => HostReturn.Single(CreateLuaCallback(cArgs =>
                {
                    int off = cArgs.Count > 0 && cArgs.Get(0) is LuaTable t && t.Equals(tbl) ? 1 : 0;
                    card.AddCounter((ushort)cArgs.GetUInt32(off), (ushort)cArgs.GetUInt32(off + 1, 1U));
                    return HostReturn.Zero;
                })),
                "get_counter" => HostReturn.Single(CreateLuaCallback(cArgs =>
                {
                    int off = cArgs.Count > 0 && cArgs.Get(0) is LuaTable t && t.Equals(tbl) ? 1 : 0;
                    return HostReturn.Single((long)card.GetCounter((ushort)cArgs.GetUInt32(off)));
                })),
                _ => HostReturn.Single(null)
            };
        });
        _setMetatableFn.Call(tbl, mt);
        return tbl;
    }

    private LuaTable BuildCardViewArray(IReadOnlyList<EgoCard> cards)
    {
        LuaTable arr = CreateLuaTable();
        for (int i = 0; i < cards.Count; i++)
            arr[i + 1] = BuildV2CardViewTable(cards[i]);
        return arr;
    }

    internal EgoCard? TryUnwrapCard(object? value)
    {
        if (value is EgoCard direct)
            return direct;
        if (value is LuaTable tbl)
        {
            for (int i = _v2CardViews.Count - 1; i >= 0; i--)
            {
                if (_v2CardViews[i].Table.Equals(tbl))
                    return _v2CardViews[i].Card;
            }
        }
        return null;
    }

    private List<EgoCard> ExtractCardList(object? value)
    {
        List<EgoCard> result = [];
        if (value is null)
            return result;
        if (TryUnwrapCard(value) is { } single)
        {
            result.Add(single);
            return result;
        }
        if (value is EgoGroup grp)
        {
            result.AddRange(grp.ToList());
            return result;
        }
        if (value is LuaTable tbl)
        {
            for (long i = 1; ; i++)
            {
                object? item = tbl[i];
                if (item is null) break;
                if (TryUnwrapCard(item) is { } card)
                    result.Add(card);
            }
        }
        return result;
    }

    private static Dictionary<string, object?> ReadLuaDictionary(LuaTable? tbl)
    {
        Dictionary<string, object?> dict = new(StringComparer.OrdinalIgnoreCase);
        if (tbl is null)
            return dict;
        foreach (object key in tbl.Keys)
        {
            if (key is string ks)
                dict[ks] = tbl[key];
        }
        return dict;
    }

    private bool TryGetV2Hooks(EgoCard card, out List<V2HookRegistration>? hooks) =>
        _cardV2Hooks.TryGetValue(card.CardKey, out hooks) ||
        _cardV2Hooks.TryGetValue(EgoCardKey.FromLegacyCode(card.OriginalCode), out hooks);

    private bool TryGetV2Setup(EgoCard card, out LuaFunction? setupFn) =>
        _cardV2SetupFunctions.TryGetValue(card.CardKey, out setupFn) ||
        _cardV2SetupFunctions.TryGetValue(EgoCardKey.FromLegacyCode(card.OriginalCode), out setupFn);

    internal static EgoEffectCode ParseEventCode(string eventName, bool strict = false) => eventName.Trim().ToLowerInvariant() switch
    {
        "summon" or "summon_success" => EgoEffectCode.EventSummonSuccess,
        "spsummon" or "special_summon" or "spsummon_success" => EgoEffectCode.EventSpSummonSuccess,
        "flip" or "flip_summon" => EgoEffectCode.EventFlipSummonSuccess,
        "attack" or "attack_announce" => EgoEffectCode.EventAttackAnnounce,
        "to_grave" or "grave" => EgoEffectCode.EventToGrave,
        "destroyed" or "destroy" => EgoEffectCode.EventDestroyed,
        _ when strict => (EgoEffectCode)EgoComponentArgs.Constant(eventName, "EVENT_"),
        _ => EgoEffectCode.FreeChain
    };

    internal static CardLocation ParseLocationRange(string range, bool strict = false) => range.Trim().ToLowerInvariant() switch
    {
        "hand" => CardLocation.Hand,
        "monster" or "mzone" => CardLocation.MonsterZone,
        "spell" or "szone" => CardLocation.SpellZone,
        "grave" or "gy" => CardLocation.Grave,
        "banished" or "removed" => CardLocation.Removed,
        "field" or "onfield" => CardLocation.Onfield,
        _ when strict => throw new InvalidDataException($"未知生效区域 '{range}'。"),
        _ => CardLocation.Onfield
    };

    private static bool ReadBoolOption(IReadOnlyDictionary<string, object?> opts, string key) =>
        opts.TryGetValue(key, out object? v) && v is bool b && b;
}
