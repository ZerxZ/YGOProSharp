using System.Buffers.Binary;
using WindBot.Game.AI;
using YGOProSharp.Core;

namespace WindBot.Game;

/// <summary>一次询问的首答与有序备选。每个响应最多发送一次，提示消息不重置重试预算。</summary>
internal sealed class PromptResponses
{
    internal const int MaxRetries = 3;

    // 首答可能恰好也是一个备选，所以多留一个位置。整数响应无需为每条命令分配数组。
    private readonly Response[] _choices = new Response[MaxRetries + 1];
    // 发动可能来自卡组、战术、强制连锁或重试。以实际回包识别本次效果，直到入链确认。
    private readonly Dictionary<int, int> _activations = [];
    private int _count;
    private int _next;
    private int _firstCard;
    private Response? _first;

    internal int Retries { get; private set; }
    internal bool HasChoices => _count != 0;
    internal bool HasAnswered => _first.HasValue;

    internal void Reset()
    {
        _activations.Clear();
        Array.Clear(_choices, 0, _count);
        _count = _next = _firstCard = Retries = 0;
        _first = null;
    }

    internal void RegisterActivation(int value, int code) => _activations[value] = code;

    internal int ActivationCode(int value) => _activations.GetValueOrDefault(value);

    internal void Add(int value) => Add(new Response(value));

    internal void Add(byte[] payload)
    {
        if (payload is { Length: > 0 and <= 64 })
            Add(new Response(payload));
    }

    internal void AddIndices(int count)
    {
        for (int i = 0; i < count && _count < _choices.Length; i++)
            Add(i);
    }

    internal void AddCardGroups(int count, int min, int max, int[] order = null)
    {
        byte WireIndex(int i) => (byte)(order == null ? i : order[i]);
        _firstCard = 1;
        if (min == 0)
            Add([0]);
        max = Math.Min(Math.Min(max, count), 63);
        for (int take = Math.Max(1, min); take <= max && _count < _choices.Length; take++)
        {
            // 保留连续选取的优先级，只有还需要备选时才枚举非连续组合。
            for (int start = 0; start + take <= count && _count < _choices.Length; start++)
            {
                byte[] group = new byte[take + 1];
                group[0] = (byte)take;
                for (int i = 0; i < take; i++)
                    group[i + 1] = WireIndex(start + i);
                Add(group);
            }
            if (_count == _choices.Length || take == 1 || take == count)
                continue;
            var pool = Enumerable.Range(0, count).Select(i => (byte)i).ToArray();
            foreach (var group in CardContainer.Choose(pool, take))
            {
                if (group[^1] - group[0] >= take)
                {
                    if (order != null)
                        for (int i = 0; i < take; i++)
                            group[i] = WireIndex(group[i]);
                    Add([(byte)take, .. group]);
                }
                if (_count == _choices.Length)
                    break;
            }
        }
    }

    // 在已求出的合法组合上只换一张可选素材。必选占位不参与换卡，也不占候选下标。
    internal void AddMaterialGroups(byte[] group, int mandatory, int count, Func<int, int, bool> canReplace)
    {
        _firstCard = mandatory + 1;
        Add(group);
        var selected = group.AsSpan(_firstCard);
        for (int i = 0; i < selected.Length && _count < _choices.Length; ++i)
        {
            for (int next = 0; next < count && _count < _choices.Length; ++next)
            {
                if (selected.Contains((byte)next) || !canReplace(selected[i], next))
                    continue;
                byte[] alternative = [.. group];
                alternative[_firstCard + i] = (byte)next;
                Add(alternative);
            }
        }
    }

    internal void AddIdle(ClassicIdleOptions options, ReadOnlySpan<ClassicIdleCard> cards, IEnumerable<MainPhaseAction> preferred = null)
    {
        foreach (var card in cards)
            if (card.Command == ClassicIdleCommand.Activate)
                RegisterActivation(card.Response, card.Code);

        // 由原包登记，保留旧版各组首项的优先级，剩余位置再填同组的其他候选。
        if (options.CanEnd)
            Add((int)ClassicIdleCommand.EndPhase);
        if (options.CanBattle)
            Add((int)ClassicIdleCommand.BattlePhase);
        if (preferred != null)
            foreach (var action in preferred)
            {
                Add(action.ToValue());
                if (_count == _choices.Length)
                    return;
            }
        foreach (var choice in cards)
            if (choice.Index == 0)
                Add(choice.Response);
        if (options.CanShuffle)
            Add((int)ClassicIdleCommand.ShuffleHand);
        foreach (var choice in cards)
        {
            if (_count == _choices.Length)
                break;
            if (choice.Index != 0)
                Add(choice.Response);
        }
    }

    internal void AddBattle(ClassicBattlePrompt prompt, IEnumerable<int> preferred = null)
    {
        for (int i = 0; i < prompt.Effects.Length; i++)
            RegisterActivation(BattlePhaseAction.Encode(BattlePhaseAction.BattleAction.Activate, i), prompt.Effects[i].Code);

        if (prompt.CanMainPhaseTwo)
            Add((int)BattlePhaseAction.BattleAction.ToMainPhaseTwo);
        if (prompt.CanEnd)
            Add((int)BattlePhaseAction.BattleAction.ToEndPhase);
        if (preferred != null)
            foreach (int index in preferred)
            {
                Add(BattlePhaseAction.Encode(BattlePhaseAction.BattleAction.Activate, index));
                if (_count == _choices.Length)
                    return;
            }
        int count = Math.Max(prompt.Attackers.Length, prompt.Effects.Length);
        for (int i = 0; i < count && _count < _choices.Length; i++)
        {
            if (i < prompt.Attackers.Length)
                Add(BattlePhaseAction.Encode(BattlePhaseAction.BattleAction.Attack, i));
            if (i < prompt.Effects.Length)
                Add(BattlePhaseAction.Encode(BattlePhaseAction.BattleAction.Activate, i));
        }
    }

    private void Add(Response choice)
    {
        if (_count == _choices.Length)
            return;
        for (int i = 0; i < _count; i++)
            if (_choices[i].Matches(choice, _firstCard))
                return;
        _choices[_count++] = choice;
    }

    internal void Record(Response response) => _first ??= response;

    internal bool TryTake(out Response response)
    {
        // 首次决策异常时，直接取首个备选不算重试。其余备选只向前读取。
        if (!HasAnswered || ++Retries <= MaxRetries)
        {
            while (_next < _count)
            {
                response = _choices[_next++];
                if (_first is not { } sent || !sent.Matches(response, _firstCard))
                    return true;
            }
        }
        response = default;
        return false;
    }

    internal readonly struct Response
    {
        internal int Value { get; }
        internal byte[] Payload { get; }

        internal Response(int value) => Value = value;

        internal Response(byte[] payload) => Payload = payload;

        // 整数和恰好四字节的响应也可能具有相同的线协议内容。
        private bool MatchesInt(int value) => Payload == null
            ? Value == value
            : Payload.Length == sizeof(int) && BinaryPrimitives.ReadInt32LittleEndian(Payload) == value;

        internal bool Matches(Response other, int firstCard)
        {
            if (Payload == null)
                return other.MatchesInt(Value);
            if (other.Payload == null)
                return MatchesInt(other.Value);
            if (firstCard == 0)
                return Payload.AsSpan().SequenceEqual(other.Payload);

            // 已校验下标互异，只比较可选组的集合。不能因排序不同再次提交同一组素材。
            if (Payload.Length != other.Payload.Length)
                return false;
            var indices = other.Payload.AsSpan(firstCard);
            foreach (byte index in Payload.AsSpan(firstCard))
                if (!indices.Contains(index))
                    return false;
            return true;
        }
    }
}
