using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

public sealed partial class EgoDuel
{
    // 直接从托管入口发起的询问进入引擎调度队列，Lua 协程则直接 await 对应操作，避免嵌套协程。
    internal void RequestCardChoice(Func<CancellationToken, Task> ask) =>
        RunOrReserveAction(() =>
        {
            if (Interactions.StartAndPump(ask) is { } prompt)
                IssuePrompt(prompt);
        });

    public async ValueTask<uint> AnnounceCardAsync(int player, IReadOnlyList<ulong> filter, CancellationToken ct = default)
    {
        if ((uint)player > 1 || filter.Count > byte.MaxValue)
            return 0;
        var program = filter.Select(EgoDeclaration.Normalize).ToList();
        if (program.All(op => (EgoDeclareOpcode)op is EgoDeclareOpcode.AllowAliases or EgoDeclareOpcode.AllowTokens))
        {
            program.Add(EgoDeclaration.DefaultTypes);
            program.Add((ulong)EgoDeclareOpcode.Istype);
        }
        if (!EgoDeclaration.Matches(program))
            return 0;
        var answer = await Interactions.SuspendAsync(new EgoAnnounceCardPrompt(player, program.AsReadOnly()), ct);
        if (answer is not EgoDeclaredCardAnswer { Code: not 0 } declared)
            return 0;
        Hint(8, player, declared.Code);
        return declared.Code;
    }

    private void HandleDeclarationResponse(EgoAnnounceCardPrompt prompt)
    {
        uint code = unchecked((uint)_responseInt);
        if (code == 0 || _responseBytes is { Length: < 4 } ||
            TryReadCardData(code) is not { } data || data.Code != code || !EgoDeclaration.Matches(prompt.Opcodes, data))
        {
            RejectAndRetry(prompt);
            return;
        }
        ResumeCoroutine(new EgoDeclaredCardAnswer(code));
    }

    // 卡密候选不是场上实体。临时对象没有位置，也不占用决斗内部的 CardId 或加载卡片脚本。
    internal async ValueTask<EgoCardsSelectedAnswer> SelectCodesAsync(int player, IReadOnlyList<uint> codes,
        int min, int max, bool cancelable, CancellationToken ct)
    {
        if ((uint)player > 1 || max < 1 || codes.Count == 0)
            return new([], Canceled: cancelable);
        int count = Options.Profile == EgoApiProfile.Classic ? Math.Min(codes.Count, byte.MaxValue) : codes.Count;
        max = Math.Min(max, count);
        min = Math.Clamp(min, 0, max);
        var candidates = new EgoCard[count];
        for (int i = 0; i < count; i++)
            candidates[i] = new EgoCard((uint)(i + 1), new EgoCardData { Code = codes[i] }, player);
        return await SelectCardsWithResultAsync(player, candidates, min, max, cancelable || min == 0, ct: ct);
    }

    public async ValueTask SortDeckAsync(int player, int targetPlayer, int count, bool bottom, CancellationToken ct = default)
    {
        if ((uint)player > 1 || (uint)targetPlayer > 1 || count < 1 ||
            (Options.Profile != EgoApiProfile.Classic && count > 64))
            return;
        var deck = Players[targetPlayer].MainDeck;
        count = Math.Min(Math.Min(count, deck.Count), byte.MaxValue);
        if (count == 0)
            return;
        var candidates = new EgoCard[count];
        for (int i = 0; i < count; i++)
            candidates[i] = deck[bottom ? i : deck.Count - i - 1];
        var answer = await Interactions.SuspendAsync(new EgoSortCardPrompt(player, targetPlayer, bottom, candidates), ct);
        if (answer is not EgoSortedCardsAnswer { Ranks: { } ranks } || deck.Count < count)
            return;

        // 回复的第 i 个字节是候选 i 的新名次，0 表示这些卡中最先被抽到的一张。
        var ordered = new EgoCard[count];
        for (int i = 0; i < count; i++)
        {
            if (candidates[i] != deck[bottom ? i : deck.Count - i - 1])
                return;
            ordered[ranks[i]] = candidates[i];
        }
        if (Options.Profile == EgoApiProfile.Classic)
        {
            int end = bottom ? count : deck.Count;
            for (int i = 0; i < count; i++)
            {
                int slot = end - 1 - i;
                deck[slot] = ordered[i];
                ordered[i].Sequence = slot;
            }
            foreach (var card in ordered)
                EmitEvent(new EgoDeckReorderedEvent(targetPlayer, card.Sequence, card.Sequence, card.Position,
                    EgoReason.Effect, player, card == ordered[0]));
            return;
        }

        // 现代客户端通过每次移至顶/底的匿名移动更新牌堆，下次移动使用上次移动后的序号。
        for (int i = 0; i < count; i++)
        {
            var card = ordered[bottom ? i : count - i - 1];
            int from = card.Sequence;
            deck.RemoveAt(card.Sequence);
            deck.Insert(bottom ? 0 : deck.Count, card);
            int start = bottom ? 0 : deck.Count - count;
            for (int j = start; j < start + count; j++)
                deck[j].Sequence = j;
            EmitEvent(new EgoDeckReorderedEvent(targetPlayer, from, card.Sequence, card.Position,
                card.Reason, card.ReasonPlayer, i == 0));
        }
    }

    private void HandleSortResponse(EgoSortCardPrompt prompt)
    {
        if (_responseInt == -1 || _responseBytes is [byte.MaxValue, ..])
        {
            ResumeCoroutine(new EgoSortedCardsAnswer(null));
            return;
        }
        int count = prompt.Candidates.Count;
        ReadOnlySpan<byte> ranks = _responseBytes;
        if (_responseBytes is null && count == 1 && _responseInt == 0)
            ranks = [0];
        if (ranks.Length < count || (ranks.Length > count &&
            (Options.Profile != EgoApiProfile.Classic || ranks[count..].IndexOfAnyExcept((byte)0) >= 0)))
        {
            RejectAndRetry(prompt);
            return;
        }
        Span<bool> seen = stackalloc bool[count];
        seen.Clear();
        foreach (byte rank in ranks[..count])
        {
            if (rank >= count || seen[rank])
            {
                RejectAndRetry(prompt);
                return;
            }
            seen[rank] = true;
        }
        ResumeCoroutine(new EgoSortedCardsAnswer(ranks[..count].ToArray()));
    }
}
