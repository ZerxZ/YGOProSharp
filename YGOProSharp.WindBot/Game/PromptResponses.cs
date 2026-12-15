using System.Buffers.Binary;
using YGOProSharp.Core;

namespace WindBot.Game;

/// <summary>一次询问的首答与有序备选。每个响应最多发送一次，提示消息不重置重试预算。</summary>
internal sealed class PromptResponses
{
    internal const int MaxRetries = 3;

    // 首答可能恰好也是一个备选，所以多留一个位置。整数响应无需为每条命令分配数组。
    private readonly Response[] _choices = new Response[MaxRetries + 1];
    private int _count;
    private int _next;
    private Response? _first;

    internal int Retries { get; private set; }
    internal bool HasAnswered => _first.HasValue;

    internal void Reset()
    {
        Array.Clear(_choices, 0, _count);
        _count = _next = Retries = 0;
        _first = null;
    }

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

    internal void AddCardGroups(int count, int take)
    {
        // 普通选卡按原始下标选连续的一组。解放、选和等有额外约束的询问由各自的求解器处理。
        if (take is < 1 or > 63)
            return;
        for (int offset = 0; offset + take <= count && _count < _choices.Length; offset++)
        {
            byte[] group = new byte[take + 1];
            group[0] = (byte)take;
            for (int i = 0; i < take; i++)
                group[i + 1] = (byte)(offset + i);
            Add(group);
        }
    }

    internal void AddIdle(ClassicIdleOptions options, ReadOnlySpan<ClassicIdleCard> cards)
    {
        // 由原包登记，保留旧版各组首项的优先级，剩余位置再填同组的其他候选。
        if (options.CanEnd)
            Add((int)ClassicIdleCommand.EndPhase);
        if (options.CanBattle)
            Add((int)ClassicIdleCommand.BattlePhase);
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

    internal void AddBattle(ClassicBattlePrompt prompt)
    {
        if (prompt.CanMainPhaseTwo)
            Add((int)BattlePhaseAction.BattleAction.ToMainPhaseTwo);
        if (prompt.CanEnd)
            Add((int)BattlePhaseAction.BattleAction.ToEndPhase);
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
            if (_choices[i].SamePayload(choice))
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
                if (_first is not { } sent || !sent.SamePayload(response))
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

        internal Response(byte[] payload)
        {
            // 选卡也可能正好占四个字节，按实际线协议内容去重。
            if (payload.Length == sizeof(int))
                Value = BinaryPrimitives.ReadInt32LittleEndian(payload);
            else
                Payload = payload;
        }

        internal bool SamePayload(Response other) =>
            Value == other.Value && Payload.AsSpan().SequenceEqual(other.Payload);
    }
}
