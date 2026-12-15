namespace WindBot.Game.AI;

/// <summary>按发动时的卡号、发动方和种类查询连锁。卡片对象仍用于选择实际目标。</summary>
internal sealed class ChainQueries(Duel duel)
{
    private readonly record struct Activation(int Id, int Alias, int Player, int Type);

    private Activation At(int index)
    {
        var card = duel.CurrentChain[index];
        if (index < duel.CurrentChainInfo.Count && duel.CurrentChainInfo[index] is { } info
            && ReferenceEquals(info.RelatedCard, card))
            return new(info.ActivateId, info.ActivateAlias, info.ActivatePlayer, info.ActivateType);

        // 兼容直接构造 CurrentChain、没有同步发动快照的本地调用方。
        return new(card.Id, card.Alias, card.Controller, card.Type);
    }

    internal bool Contains(ReadOnlySpan<int> ids, int? player = null)
    {
        for (int i = 0; i < duel.CurrentChain.Count; i++)
        {
            var link = At(i);
            if (player.HasValue && link.Player != player)
                continue;
            if (ids.Contains(link.Id) || link.Alias != 0 && ids.Contains(link.Alias))
                return true;
        }
        return false;
    }

    internal int Count(int player)
    {
        int count = 0;
        for (int i = 0; i < duel.CurrentChain.Count; i++)
            if (At(i).Player == player)
                count++;
        return count;
    }

    internal bool HasActivation(int player, CardType type = 0)
    {
        for (int i = 0; i < duel.CurrentChain.Count; i++)
        {
            var link = At(i);
            if (link.Player == player && (type == 0 || (link.Type & (int)type) != 0))
                return true;
        }
        return false;
    }
}
