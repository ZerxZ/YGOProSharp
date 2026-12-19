using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using static YGOProSharp.EgoOcg.Scripting.EgoComponentArgs;

namespace YGOProSharp.EgoOcg.Scripting;

/// <summary>Lua 注册与 .ers 静态导出共用作用域、组件展开与参数校验。完整闭合后才提交。</summary>
internal sealed class EgoCardDsl(uint code, IReadOnlyDictionary<string, EgoLuaComponent[]>? shared = null)
{
    internal static readonly string[] Commands =
    [
        "card", "card_end", "effect", "effect_end", "component", "component_end", "add_component",
        "add_condition", "add_cost", "add_target", "set_once", "set_once_per_duel", "set_count_limit",
        "set_cost_lp", "set_min_lp", "set_description", "set_range", "set_event", "set_phase", "set_forced", "set_property",
        "set_string_id", "set_count_index", "set_hint_timing", "set_category"
    ];

    private sealed class EffectSpec
    {
        public EgoEffectType Type;
        public EgoEffectCode Event;
        public CardLocation Range;
        public EgoEffectFlag Property;
        public int Count;
        public uint CountCode;
        public EgoEffectCountFlag CountFlag;
        public uint Description;
        public int? StringIndex;
        public int? CountIndex;
        public uint? ClassicCountCode;
        public uint? SelfTiming;
        public uint? OpponentTiming;
        public EgoEffectCategory ExtraCategories;
        public int Cost;
        public int MinLp;
        public bool Forced;

        public EffectSpec(string kind) =>
            (Type, Event, Range, Property) = EgoComposerDocument.ResolveSlotHeader(kind, strict: true);
    }

    private EgoLuaCard? _card;
    private EffectSpec? _effect;
    private string? _component;
    private bool _ended;
    private readonly List<EgoLuaComponent> _parts = [];
    private int _expanded;
    internal Dictionary<string, EgoLuaComponent[]> Components { get; } = new(StringComparer.Ordinal);

    internal void Apply(string command, params object?[] args)
    {
        string Text() => args[0] is string s && !string.IsNullOrWhiteSpace(s)
            ? s : throw new InvalidDataException($"{command} 需要非空字符串。");
        bool Flag() => args[0] is bool flag ? flag : throw new InvalidDataException($"{command} 需要布尔值。");
        static uint Timing(object? value) => value is string
            ? (uint)Constant(value, "TIMING_") : (uint)Integer(value, "timing", 0, 0x0FFFFFFF);
        EffectSpec Current() => _effect ?? throw new InvalidDataException($"{command} 需要在 effect 内使用。");

        if (_ended)
            throw new InvalidDataException("card_end 之后不能再声明卡片。");
        switch (command, args.Length)
        {
            case ("card", 0 or 1) when _card is null && _component is null && code != 0:
                _card = new EgoLuaCard(code, args.Length == 0 ? null : Text());
                break;
            case ("card_end", 0) when _card is not null && _effect is null && _component is null && _card.Effects.Count > 0:
                _ended = true;
                break;
            case ("component", 1) when _component is null && _effect is null:
                string name = Text();
                if (EgoOcgComponents.IsBuiltIn(name) || Components.ContainsKey(name))
                    throw new InvalidDataException($"重复或保留的组件名 '{name}'。");
                _component = name;
                break;
            case ("component_end", 0) when _component is not null && _parts.Count > 0:
                Components.Add(_component, _parts.ToArray());
                _parts.Clear();
                _component = null;
                break;
            case ("effect", 1) when _card is not null && _effect is null && _component is null:
                _effect = new EffectSpec(Text());
                break;
            case ("set_once" or "set_once_per_duel", 1):
                Current().Count = Flag() ? 1 : 0;
                Current().CountCode = 0;
                Current().CountFlag = command == "set_once_per_duel" ? EgoEffectCountFlag.Duel : 0;
                break;
            case ("set_count_limit", 1 or 2):
                Current().Count = (int)Integer(args[0], command, max: byte.MaxValue);
                Current().CountCode = args.Length == 2 ? (uint)Integer(args[1], command, 0, uint.MaxValue) : 0;
                Current().CountFlag = 0;
                break;
            case ("set_cost_lp", 1):
                Current().Cost = (int)Integer(args[0], command);
                break;
            case ("set_min_lp", 1):
                Current().MinLp = (int)Integer(args[0], command);
                break;
            case ("set_description", 1):
                Current().Description = (uint)Integer(args[0], command, 0, uint.MaxValue);
                Current().StringIndex = null;
                break;
            case ("set_string_id", 1):
                Current().StringIndex = (int)Integer(args[0], command, 0, 15);
                break;
            case ("set_count_index", 1 or 2):
                Current().CountIndex = (int)Integer(args[0], command, 0, byte.MaxValue);
                Current().ClassicCountCode = args.Length == 2 ? (uint)Integer(args[1], command, 2, 0x0FFFFFFF) : null;
                if (Current().Count == 0)
                    Current().Count = 1;
                break;
            case ("set_hint_timing", 1 or 2):
                Current().SelfTiming = Timing(args[0]);
                Current().OpponentTiming = args.Length == 2 ? Timing(args[1]) : null;
                break;
            case ("set_category", 1):
                Current().ExtraCategories |= (EgoEffectCategory)Constant(args[0], "CATEGORY_");
                break;
            case ("set_range", 1):
                Current().Range = Zone(args[0]);
                break;
            case ("set_event", 1):
                Current().Event = args[0] is string ev ? EraScriptEgoRuntime.ParseEventCode(ev, strict: true)
                    : (EgoEffectCode)Constant(args[0], "EVENT_");
                break;
            case ("set_phase", 1):
                Current().Event = (EgoEffectCode)((uint)EgoEffectCode.EventPhase + Constant(args[0], "PHASE_"));
                break;
            case ("set_property", 1):
                Current().Property |= (EgoEffectFlag)Constant(args[0], "EFFECT_FLAG_");
                break;
            case ("set_forced", 1):
                Current().Forced = Flag();
                break;
            case ("add_component" or "add_condition" or "add_cost" or "add_target", 1 or 2 or 3)
                when _effect is not null || _component is not null:
                string key = Text();
                if (command == "add_component" && args.Length == 1 &&
                    (Components.TryGetValue(key, out var group) || shared?.TryGetValue(key, out group) == true))
                {
                    Reserve(group!.Length);
                    _parts.AddRange(group);
                }
                else
                {
                    Reserve(1);
                    _parts.Add(EgoOcgComponents.Create(key, command, args));
                }
                break;
            case ("effect_end", 0) when _effect is not null:
                FinishEffect(_effect);
                _parts.Clear();
                _effect = null;
                break;
            default:
                throw new InvalidDataException($"{command} 的参数、作用域或声明顺序不正确。");
        }
    }

    internal EgoLuaCard? Finish()
    {
        if (_component is not null || _effect is not null || (_card is not null && !_ended))
            throw new InvalidDataException("存在未闭合的 component、effect 或 card。");
        return _card;
    }

    private void FinishEffect(EffectSpec spec)
    {
        if (!_parts.Any(p => p.Operation != null))
            throw new InvalidDataException("效果至少需要一个结算动作。");
        if ((spec.Type & (EgoEffectType.TriggerOptional | EgoEffectType.Continuous)) != 0 &&
            spec.Event is EgoEffectCode.None or EgoEffectCode.FreeChain)
            throw new InvalidDataException("诱发和持续效果需要 set_event 或 set_phase。");
        if (spec.Forced)
        {
            if ((spec.Type & EgoEffectType.TriggerOptional) != 0)
                spec.Type = (spec.Type & ~EgoEffectType.TriggerOptional) | EgoEffectType.TriggerForced;
            else if (spec.Type == EgoEffectType.QuickOptional)
                spec.Type = EgoEffectType.QuickForced;
            else
                throw new InvalidDataException("只有诱发和快速效果支持 set_forced。");
        }
        if (spec.MinLp > 0)
            _parts.Insert(0, EgoOcgComponents.Create("min_lp", "add_condition", ["min_lp", spec.MinLp]));
        if (spec.Cost > 0)
            _parts.Insert(0, EgoOcgComponents.Create("pay_lp", "add_cost", ["pay_lp", spec.Cost]));

        int targets = _parts.Count(p => p.CheckCard != null);
        if (targets > 1)
            throw new InvalidDataException("一个效果只能有一组选取对象，请用 count 设置对象数量。");
        if (targets == 1)
            spec.Property |= EgoEffectFlag.CardTarget;
        if (_parts.Where(p => p.CostKey != null).GroupBy(p => p.CostKey).Any(g => g.Count() > 1))
            throw new InvalidDataException("同一种代价不能重复支付，请将数量合并到一个组件。");

        EgoEffectBlueprint header = new()
        {
            Type = spec.Type, Property = spec.Property, Code = spec.Event, Description = spec.Description, Range = spec.Range,
            CountLimit = spec.Count, CountLimitCode = spec.CountCode, CountLimitFlag = spec.CountFlag
        };
        _card!.Effects.Add(new EgoLuaEffect(header, _parts.ToArray())
        {
            StringIndex = spec.StringIndex, CountIndex = spec.CountIndex, ClassicCountCode = spec.ClassicCountCode,
            SelfTiming = spec.SelfTiming, OpponentTiming = spec.OpponentTiming, ExtraCategories = spec.ExtraCategories
        });
    }

    private void Reserve(int count)
    {
        if ((_expanded += count) > 1024)
            throw new InvalidDataException("单脚本展开的组件超过 1024 个。");
    }
}
