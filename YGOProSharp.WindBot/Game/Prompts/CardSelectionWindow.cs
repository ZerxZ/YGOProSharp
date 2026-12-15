using YGOProSharp.Core;

namespace WindBot.Game;

/// <summary>从原包确定选卡的许可、张数和解放值。逐步选卡的 Min/Max 约束整组，本轮只能增减一张。</summary>
internal readonly record struct CardSelectionWindow(ClassicCardPrompt Prompt, GameMessage Message)
{
    internal bool Stepwise => Message == GameMessage.SelectUnselect;
    internal bool Tribute => Message == GameMessage.SelectTribute;
    internal bool CanStop => Prompt.Cancelable || Prompt.Finishable;
    internal int Min => Stepwise ? (Prompt.Finishable ? 0 : 1) : Prompt.Min;
    internal int Max => Stepwise ? 1 : Math.Min(63, (int)Prompt.Max);

    internal void RegisterChoices(PromptResponses responses, int[] safe = null)
    {
        if (CanStop)
            responses.Add(-1);
        // 给异常回退和 RETRY 也登记安全组合。下标始终对应原包，最后保留强制选择的完整候选。
        if (safe != null)
        {
            if (Tribute && Min > 0)
                RegisterTributes(responses, safe);
            else
                responses.AddCardGroups(safe.Length, Stepwise ? 1 : Min, Max, safe);
        }
        if (Stepwise)
        {
            // 可撤回组紧接在可选组之后，下标只有一个字节。
            responses.AddCardGroups(Math.Min(256, Prompt.Cards.Length + Prompt.Selected.Length), 1, 1);
        }
        else if (Tribute && Min > 0)
            RegisterTributes(responses);
        else
            responses.AddCardGroups(Prompt.Cards.Length, Min, Max);
    }

    private void RegisterTributes(PromptResponses responses, int[] safe = null)
    {
        // 按贡献值从高到低取最少张数。即使拿满上限也不足时，不存在合法解放。
        var entries = Prompt.Cards;
        var order = (safe ?? Enumerable.Range(0, entries.Length)).OrderByDescending(i => entries[i].Parameter);
        List<byte> indices = [];
        int required = Min, total = 0;
        foreach (int i in order)
        {
            if (total >= required || indices.Count == Max)
                break;
            indices.Add((byte)i);
            total += entries[i].Parameter;
        }
        if (total >= required)
            responses.AddMaterialGroups([(byte)indices.Count, .. indices], 0, entries.Length,
                (old, next) => (safe == null || safe.Contains(next))
                    && total - entries[old].Parameter + entries[next].Parameter >= required);
    }

    internal PromptResponses.Response? Encode(ReadOnlySpan<int> indices)
    {
        if (indices.IsEmpty && CanStop)
            return new PromptResponses.Response(-1);
        if (indices.Length > Max || Stepwise && indices.Length != 1)
            return null;

        byte[] payload = new byte[indices.Length + 1];
        payload[0] = (byte)indices.Length;
        int total = 0;
        for (int i = 0; i < indices.Length; ++i)
        {
            int index = indices[i];
            if ((uint)index >= Prompt.Cards.Length || indices[..i].Contains(index))
                return null;
            total += Tribute ? Prompt.Cards[index].Parameter : 1;
            payload[i + 1] = (byte)index;
        }
        return total < Min ? null : new PromptResponses.Response(payload);
    }
}
