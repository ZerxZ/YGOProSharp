namespace WindBot;

/// <summary>一次普通选卡的数量约束。空选和撤回走专用询问逻辑。</summary>
internal readonly record struct BotSelectionSize
{
    internal int Min { get; }
    internal int Max { get; }
    internal int Preferred { get; }

    internal BotSelectionSize(int min, int max, int preferred)
    {
        // Classic 的 64 字节响应中首字节记录张数。
        if (min is < 1 or > 63)
            throw new ArgumentOutOfRangeException(nameof(min));
        if (max < min || max > 63)
            throw new ArgumentOutOfRangeException(nameof(max));
        if (preferred < min || preferred > max)
            throw new ArgumentOutOfRangeException(nameof(preferred));
        Min = min;
        Max = max;
        Preferred = preferred;
    }

    internal BotSelectionSize? Match(BotCardSelection prompt)
    {
        // 保留 Take(n) 对固定询问的严格匹配，避免误接同提示的其他步骤。
        if (Min == Max)
            return prompt.Min == Min && prompt.Max == Max ? this : null;
        int lower = Math.Max(prompt.Min, Min);
        int upper = Math.Min(prompt.Max, Max);
        if (prompt.Min < 0 || lower > upper)
            return null;
        return new BotSelectionSize(lower, upper, Math.Clamp(Preferred, lower, upper));
    }
}
