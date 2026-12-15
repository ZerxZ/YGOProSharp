using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Abstractions.Scripting;

namespace WindBot.Game.AI.Lua;

/// <summary>在加载期把脚本声明转换为 C# 计划。每局的进度仍由协议适配器维护。</summary>
internal sealed class LuaStrategyDsl(ILuaScriptContext context, Func<bool> active = null)
{
    private delegate void Action4(object code, object score, object arg, object last = null);

    private readonly List<BotEffectPlan> _effects = [];
    private readonly List<BotSummonPlan> _summons = [];
    private readonly List<BotSkill> _skills = [];
    private BotBattlePlan _battle;
    private bool _canContinue;
    private bool _closed;
    private int _count;

    internal void Bind()
    {
        List<string> wrappers = [];
        void Register(string name, Delegate callback)
        {
            context.SetGlobal(name, callback);
            // 独立评分脚本只获得 Lua 函数，不能通过委托访问宿主实例。
            if (active == null)
                wrappers.Add($"do local f = {name}; {name} = function(...) f(...) end end");
        }

        Register("plan_search", (Action4)Search);
        Register("then_search", (Action4)ThenSearch);
        Register("then_summon", (LuaDslAction2)ThenSummon);
        Register("interrupted_search", (Action4)InterruptedSearch);
        Register("interrupted_summon", (LuaDslAction2)InterruptedSummon);
        Register("plan_summon", (LuaDslAction2)Summon);
        Register("plan_summon_search", (Action4)SummonSearch);
        Register("plan_special", (LuaDslAction3)Special);
        Register("plan_material_summon", (Action4)MaterialSummon);
        Register("plan_battle", (LuaDslAction2)Battle);
        Register("plan_chain", (LuaDslAction3)Chain);
        Register("plan_card", (LuaDslAction3)Card);
        if (wrappers.Count != 0)
            context.DoString(string.Join("\n", wrappers), "windbot-plan");
    }

    internal void EndGroup() => _canContinue = false;

    internal WindBotPlayer Build(BotSkill score = null)
    {
        _closed = true;
        if (score != null)
            _skills.Add(score);
        if (_skills.Count == 0 && _effects.Count == 0 && _summons.Count == 0 && _battle == null)
            return null;
        var player = new WindBotPlayer([.. _skills]).WithEffectPlans([.. _effects]).WithSummonPlans([.. _summons]);
        return _battle == null ? player : player.WithBattlePlan(_battle);
    }

    private bool Begin(string name, bool continuation = false)
    {
        if (_closed)
            throw new InvalidOperationException($"{name} 只能在加载脚本时声明。");
        if (active?.Invoke() == false)
            return false;
        if (++_count > 256)
            throw new InvalidDataException("单个策略最多声明 256 项计划或分支。");
        if (continuation && !_canContinue)
            throw new InvalidDataException($"{name} 必须跟在同一作用域的 plan_search 后。");
        if (!continuation)
            EndGroup();
        return true;
    }

    private void Search(object source, object score, object targets, object max = null)
    {
        if (!Begin("plan_search")) return;
        _effects.Add(SearchPlan(source, score, targets, max));
        _canContinue = true;
    }

    private void ThenSearch(object source, object score, object targets, object max = null)
    {
        if (Begin("then_search", true))
            _effects[^1] = _effects[^1].Then(SearchPlan(source, score, targets, max)).PlanAhead();
    }

    private void ThenSummon(object code, object score)
    {
        if (Begin("then_summon", true))
            _effects[^1] = _effects[^1].ThenSummon(new BotSummonPlan(Code(code), Int(score))).PlanAhead();
    }

    private void InterruptedSearch(object source, object score, object targets, object max = null)
    {
        if (Begin("interrupted_search", true))
            _effects[^1] = _effects[^1].OnInterrupted(SearchPlan(source, score, targets, max));
    }

    private void InterruptedSummon(object code, object score)
    {
        if (Begin("interrupted_summon", true))
            _effects[^1] = _effects[^1].SummonOnInterrupted(new BotSummonPlan(Code(code), Int(score)));
    }

    private BotEffectPlan SearchPlan(object source, object score, object targets, object max)
    {
        var step = BotEffectStep.Search(Codes(targets));
        if (max != null)
            step = step.TakeBetween(1, Int(max));
        return new(Code(source), CardLocation.Hand, null, Int(score), step);
    }

    private void Summon(object code, object score)
    {
        if (Begin("plan_summon"))
            _summons.Add(new(Code(code), Int(score)));
    }

    private void SummonSearch(object code, object score, object description, object targets)
    {
        if (!Begin("plan_summon_search")) return;
        var trigger = new BotEffectPlan(Code(code), CardLocation.MonsterZone, Int(description), Int(score),
            BotEffectStep.Search(Codes(targets)));
        _summons.Add(new(trigger.SourceCode, trigger.Score, trigger));
    }

    private void Special(object code, object score, object from)
    {
        if (!Begin("plan_special")) return;
        var location = Named<CardLocation>(from);
        _summons.Add(new(Code(code), Int(score), kind: BotActionKind.SpecialSummon, from: location));
    }

    private void MaterialSummon(object code, object score, object kind, object priorities)
    {
        if (!Begin("plan_material_summon")) return;
        var materials = new BotMaterialPlan(Named<BotMaterialKind>(kind), Codes(priorities));
        var from = materials.Kind == BotMaterialKind.Pendulum ? CardLocation.SpellZone : CardLocation.Extra;
        _summons.Add(new(Code(code), Int(score), kind: BotActionKind.SpecialSummon, from: from, materials: materials));
    }

    private void Battle(object score, object enterScore = null)
    {
        if (!Begin("plan_battle")) return;
        if (_battle != null)
            throw new InvalidDataException("同一个策略只能声明一次 plan_battle。");
        _battle = new(Int(score)) { EnterBattleScore = enterScore == null ? null : Int(enterScore) };
    }

    private void Chain(object code, object score, object description = null)
    {
        if (Begin("plan_chain"))
            _skills.Add(BotSkills.ChainEffect(Code(code), description == null ? null : Int(description), Int(score)));
    }

    private void Card(object code, object hint, object score)
    {
        if (Begin("plan_card"))
            _skills.Add(BotSkills.PreferCard(Code(code), Int(hint), Int(score)));
    }

    private int[] Codes(object value)
    {
        if (!context.TryConvertList<object>(value, out var values))
            return [Code(value)];
        if (values == null || values.Count is < 1 or > 128)
            throw new InvalidDataException("卡号列表需要 1 到 128 项。");
        return values.Select(Code).ToArray();
    }

    private static int Code(object value)
    {
        int code = Int(value);
        return code > 0 ? code : throw new InvalidDataException("卡号必须是正整数。");
    }

    private static int Int(object value) => value switch
    {
        int n => n,
        long n when n is >= int.MinValue and <= int.MaxValue => (int)n,
        double n when n is >= int.MinValue and <= int.MaxValue && n == Math.Truncate(n) => (int)n,
        _ => throw new InvalidDataException("计划参数需要 32 位整数。")
    };

    private static T Named<T>(object value) where T : struct, Enum =>
        value is string name && Enum.TryParse<T>(name, true, out var result)
            && string.Equals(Enum.GetName(result), name, StringComparison.OrdinalIgnoreCase)
            ? result : throw new InvalidDataException($"未知的 {typeof(T).Name} 名称 '{value}'。");
}
