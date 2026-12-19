using System.Globalization;
using NLua;
using YGOProSharp.Engines.Managed.Rules;
using YGOProSharp.Engines.Managed.State;

namespace YGOProSharp.Engines.Managed.Scripting;

/// <summary>
/// 唯一 NLua 5.4 原语宿主桥接器（Layer 3: Scripting）。
/// 仅接受基础数值/字符串句柄参数，所有状态变更严格转发至 ManagedDuelRulesEngine 与 ManagedChainPipeline。
/// </summary>
internal sealed class ManagedLuaApiBridge(ManagedDuelRulesEngine rules)
{
    private ManagedChainLink? _activeChainLink;

    public void SetActiveChainLink(ManagedChainLink? link) => _activeChainLink = link;

    public void RegisterFunctions(Lua lua)
    {
        Register(lua, "__ego_b_card_int", nameof(CardGetInt));
        Register(lua, "__ego_b_card_check", nameof(CardCheck));
        Register(lua, "__ego_b_card_register_effect", nameof(CardRegisterEffect));
        Register(lua, "__ego_b_eff_create", nameof(EffectCreate));
        Register(lua, "__ego_b_eff_set_num", nameof(EffectSetNumber));
        Register(lua, "__ego_b_eff_set_count_limit", nameof(EffectSetCountLimit));
        Register(lua, "__ego_b_eff_set_reset", nameof(EffectSetReset));
        Register(lua, "__ego_b_eff_set_cb", nameof(EffectSetCallback));
        Register(lua, "__ego_b_eff_set_hook", nameof(EffectSetEgoHook));
        Register(lua, "__ego_b_eff_get_card", nameof(EffectGetCard));
        Register(lua, "__ego_b_eff_get_num", nameof(EffectGetNumber));
        Register(lua, "__ego_b_duel_check_lp", nameof(DuelCheckLpCost));
        Register(lua, "__ego_b_duel_pay_lp", nameof(DuelPayLpCost));
        Register(lua, "__ego_b_duel_damage", nameof(DuelDamage));
        Register(lua, "__ego_b_duel_recover", nameof(DuelRecover));
        Register(lua, "__ego_b_duel_draw", nameof(DuelDraw));
        Register(lua, "__ego_b_duel_shuffle_deck", nameof(DuelShuffleDeck));
        Register(lua, "__ego_b_duel_destroy", nameof(DuelDestroy));
        Register(lua, "__ego_b_duel_send_to_grave", nameof(DuelSendToGrave));
        Register(lua, "__ego_b_duel_special_summon", nameof(DuelSpecialSummon));
        Register(lua, "__ego_b_duel_location_count", nameof(DuelGetLocationCount));
        Register(lua, "__ego_b_duel_int", nameof(DuelGetInt));
        Register(lua, "__ego_b_duel_negate_chain", nameof(DuelNegateChain));
        Register(lua, "__ego_b_duel_overlay", nameof(DuelOverlay));
        Register(lua, "__ego_b_duel_field_group", nameof(DuelGetFieldGroupCsv));
        Register(lua, "__ego_b_begin_select_cards", nameof(BeginSelectCards));
        Register(lua, "__ego_b_take_selected_cards", nameof(TakeSelectedCardsCsv));
        Register(lua, "__ego_b_begin_select_yesno", nameof(BeginSelectYesNo));
        Register(lua, "__ego_b_begin_select_option", nameof(BeginSelectOption));
        Register(lua, "__ego_b_duel_first_target", nameof(DuelGetFirstTarget));
        Register(lua, "__ego_b_duel_target_cards", nameof(DuelGetTargetCardsCsv));
        Register(lua, "__ego_b_skill_energy", nameof(SkillEnergy));
    }

    public long CardGetInt(int cardId, int field)
    {
        if (rules.State.TryGetCard(cardId) is not ManagedCardInstance c) return 0;
        return field switch
        {
            1 => c.EffectiveCode,
            2 => c.PrintedCode,
            3 => c.Controller,
            4 => c.Owner,
            5 => c.Location,
            6 => c.Sequence,
            7 => c.Position,
            8 => c.Data.Level,
            9 => c.CurrentAttack,
            10 => c.Data.Attack,
            11 => c.CurrentDefense,
            12 => c.Data.Defense,
            13 => c.Data.Type,
            14 => c.Data.Attribute,
            15 => unchecked((long)c.Data.Race),
            _ => 0,
        };
    }

    public bool CardCheck(int cardId, int checkKind, long arg)
    {
        if (rules.State.TryGetCard(cardId) is not ManagedCardInstance c) return false;
        return checkKind switch
        {
            1 => c.Data.MatchesSetCode((ushort)arg),
            2 => (_activeChainLink ?? rules.Chains.ActiveContextLink)?.IsTargetStillRelated(c) == true,
            _ => false,
        };
    }

    public bool CardRegisterEffect(int cardId, int effectId, bool forced)
    {
        ManagedCardInstance? card = rules.State.TryGetCard(cardId);
        ManagedEffectInstance? eff = rules.State.TryGetEffect(effectId);
        if (card is null || eff is null) return false;
        eff.IsForced |= forced || (eff.EffectType & (OcgConstants.EffectTypeTriggerF | OcgConstants.EffectTypeQuickF)) != 0;
        rules.RegisterEffect(card, eff);
        return true;
    }

    public int EffectCreate(int ownerCardId)
    {
        ManagedCardInstance? owner = rules.State.TryGetCard(ownerCardId);
        if (owner is null) return 0;
        var eff = new ManagedEffectInstance(rules.State.AllocateEffectId(), owner);
        rules.State.EffectsById[eff.EffectId] = eff;
        return eff.EffectId;
    }

    public void EffectSetNumber(int effectId, int field, long value)
    {
        if (rules.State.TryGetEffect(effectId) is not ManagedEffectInstance eff) return;
        switch (field)
        {
            case 1: eff.EffectType = unchecked((uint)value); break;
            case 2: eff.EffectCode = unchecked((uint)value); break;
            case 3: eff.Range = unchecked((byte)value); break;
            case 4: eff.Description = unchecked((ulong)value); break;
            case 5: eff.Category = unchecked((ulong)value); break;
            case 6: eff.Property = unchecked((ulong)value); break;
            case 7: eff.NumericValue = unchecked((int)value); break;
        }
    }

    public void EffectSetCountLimit(int effectId, int count, long code)
    {
        if (rules.State.TryGetEffect(effectId) is not ManagedEffectInstance eff) return;
        eff.CountLimit = Math.Max(1, count);
        eff.CountLimitCode = unchecked((uint)code);
    }

    public void EffectSetReset(int effectId, long flags, int count)
    {
        if (rules.State.TryGetEffect(effectId) is not ManagedEffectInstance eff) return;
        eff.ResetFlags = unchecked((uint)flags);
        eff.ResetPhaseRemaining = Math.Max(1, count);
    }

    public void EffectSetCallback(int effectId, int slot, int cbId)
    {
        if (rules.State.TryGetEffect(effectId) is not ManagedEffectInstance eff) return;
        switch (slot)
        {
            case 1: eff.ConditionCallbackId = cbId; break;
            case 2: eff.CostCallbackId = cbId; break;
            case 3: eff.TargetCallbackId = cbId; break;
            case 4: eff.OperationCallbackId = cbId; break;
        }
    }

    public void EffectSetEgoHook(int effectId, string hookId)
    {
        if (rules.State.TryGetEffect(effectId) is ManagedEffectInstance eff)
        {
            eff.EgoPostResolveHookId = string.IsNullOrWhiteSpace(hookId) ? null : hookId.Trim();
        }
    }

    public int EffectGetCard(int effectId, int slot)
    {
        if (rules.State.TryGetEffect(effectId) is not ManagedEffectInstance eff) return 0;
        return slot == 1 ? eff.HandlerCard.InstanceId : eff.OwnerCard.InstanceId;
    }

    public long EffectGetNumber(int effectId, int slot)
    {
        if (rules.State.TryGetEffect(effectId) is not ManagedEffectInstance eff) return 0;
        return slot == 1 ? eff.EffectCode : eff.NumericValue;
    }

    public bool DuelCheckLpCost(int player, int amount) =>
        player is 0 or 1 && rules.CheckLpCost((byte)player, amount);

    public void DuelPayLpCost(int player, int amount)
    {
        if (player is 0 or 1) rules.PayLpCost((byte)player, amount);
    }

    public int DuelDamage(int player, int amount, long reason) =>
        player is 0 or 1 ? rules.InflictDamage((byte)player, amount, unchecked((uint)reason)) : 0;

    public int DuelRecover(int player, int amount, long reason) =>
        player is 0 or 1 ? rules.RecoverLp((byte)player, amount, unchecked((uint)reason)) : 0;

    public int DuelDraw(int player, int count, long reason) =>
        player is 0 or 1 ? rules.DrawCards((byte)player, count, unchecked((uint)reason)) : 0;

    public void DuelShuffleDeck(int player)
    {
        if (player is 0 or 1) rules.ShuffleDeck((byte)player);
    }

    public int DuelDestroy(string cardIdsCsv, long reason) =>
        rules.DestroyCards(ResolveCardCsv(cardIdsCsv), unchecked((uint)reason));

    public int DuelSendToGrave(string cardIdsCsv, long reason) =>
        rules.SendToGrave(ResolveCardCsv(cardIdsCsv), unchecked((uint)reason));

    public int DuelSpecialSummon(string cardIdsCsv, int targetPlayer, long position) =>
        targetPlayer is 0 or 1
            ? rules.SpecialSummonCards(ResolveCardCsv(cardIdsCsv), (byte)targetPlayer, unchecked((byte)position), OcgConstants.ReasonEffect)
            : 0;

    public int DuelGetLocationCount(int player, int location)
    {
        if (player is not (0 or 1)) return 0;
        ManagedPlayerState ps = rules.State.Players[player];
        int free = 0;
        if (location == OcgConstants.LocationMonsterZone)
        {
            for (int i = 0; i < 5; i++) if (ps.MonsterZones[i] is null) free++;
        }
        else if (location == OcgConstants.LocationSpellZone)
        {
            for (int i = 0; i < 5; i++) if (ps.SpellZones[i] is null) free++;
        }

        return free;
    }

    public int DuelGetInt(int kind, int arg) => kind switch
    {
        1 => arg is 0 or 1 ? rules.State.Players[arg].LifePoints : 0,
        2 => rules.State.TurnNumber,
        3 => rules.State.TurnPlayer,
        4 => rules.State.CurrentPhase,
        5 => rules.State.BuildingChainCount,
        6 => rules.State.ReadyChainCount,
        _ => 0,
    };

    public bool DuelNegateChain(int chainNumber)
    {
        int idx = chainNumber - 1;
        if ((uint)idx >= (uint)rules.State.ChainStack.Count) return false;
        rules.State.ChainStack[idx].IsNegated = true;
        return true;
    }

    public void DuelOverlay(int hostCardId, string materialCsv)
    {
        if (rules.State.TryGetCard(hostCardId) is not ManagedCardInstance host) return;
        foreach (ManagedCardInstance mat in ResolveCardCsv(materialCsv))
        {
            rules.OverlayCard(host, mat, OcgConstants.ReasonMaterial);
        }
    }

    public string DuelGetFieldGroupCsv(int player, int selfLoc, int oppLoc)
    {
        if (player is not (0 or 1)) return string.Empty;
        var ids = new List<string>();
        if (selfLoc != 0)
        {
            foreach (ManagedCardInstance c in rules.State.Players[player].EnumerateLocation((byte)selfLoc))
            {
                ids.Add(c.InstanceId.ToString(CultureInfo.InvariantCulture));
            }
        }

        if (oppLoc != 0)
        {
            foreach (ManagedCardInstance c in rules.State.Players[1 - player].EnumerateLocation((byte)oppLoc))
            {
                ids.Add(c.InstanceId.ToString(CultureInfo.InvariantCulture));
            }
        }

        return string.Join(',', ids);
    }

    public int BeginSelectCards(int player, string candidateCsv, int minCount, int maxCount, bool cancelable, bool registerAsChainTargets)
    {
        List<ManagedCardInstance> candidates = ResolveCardCsv(candidateCsv);
        return rules.ScriptPrompts.BeginCardSelection((byte)(player & 1), candidates, minCount, maxCount, cancelable, registerAsChainTargets);
    }

    public string TakeSelectedCardsCsv()
    {
        IReadOnlyList<ManagedCardInstance> chosen = rules.ScriptPrompts.ConsumeLastSelection();
        return string.Join(',', chosen.Select(c => c.InstanceId.ToString(CultureInfo.InvariantCulture)));
    }

    public int BeginSelectYesNo(int player, long description) =>
        rules.ScriptPrompts.BeginYesNo((byte)(player & 1), unchecked((ulong)description));

    public int BeginSelectOption(int player, string optionsCsv)
    {
        var list = new List<ulong>();
        foreach (string part in optionsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            if (ulong.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong v))
            {
                list.Add(v);
            }
        }

        return rules.ScriptPrompts.BeginOption((byte)(player & 1), list);
    }

    public int DuelGetFirstTarget()
    {
        ManagedChainLink? link = _activeChainLink ?? rules.Chains.ActiveContextLink;
        return link is { Targets.Count: > 0 } ? link.Targets[0].Card.InstanceId : 0;
    }

    public string DuelGetTargetCardsCsv(int effectId, bool onlyRelated)
    {
        ManagedChainLink? link = _activeChainLink ?? rules.Chains.ActiveContextLink;
        if (link is null) return string.Empty;
        var ids = new List<string>();
        foreach (var (card, snapFieldId) in link.Targets)
        {
            if (!onlyRelated || card.FieldId == snapFieldId)
            {
                ids.Add(card.InstanceId.ToString(CultureInfo.InvariantCulture));
            }
        }

        return string.Join(',', ids);
    }

    public int SkillEnergy(int player) =>
        player is 0 or 1 ? rules.State.Players[player].SkillEnergy : 0;

    private List<ManagedCardInstance> ResolveCardCsv(string csv)
    {
        var result = new List<ManagedCardInstance>();
        if (string.IsNullOrWhiteSpace(csv)) return result;
        foreach (string part in csv.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            if (int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) &&
                rules.State.TryGetCard(id) is ManagedCardInstance card)
            {
                result.Add(card);
            }
        }

        return result;
    }

    private void Register(Lua lua, string luaName, string methodName)
    {
        var method = typeof(ManagedLuaApiBridge).GetMethod(methodName)
            ?? throw new InvalidOperationException($"Missing bridge method '{methodName}'.");
        lua.RegisterFunction(luaName, this, method);
    }
}
