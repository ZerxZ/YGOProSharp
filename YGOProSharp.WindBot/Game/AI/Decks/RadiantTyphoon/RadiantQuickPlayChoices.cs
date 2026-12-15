namespace WindBot.Game.AI.Decks;

/// <summary>速攻魔法的两个分支分别每回合一次。后续选卡依赖的是当前连锁环节实际选择的分支。</summary>
internal sealed class RadiantQuickPlayChoices
{
    private readonly HashSet<(int CardId, int Offset)> _used = [];
    private readonly Dictionary<ChainInfo, (int CardId, int Offset)> _selected = [];

    public bool Used(int cardId, int offset) => _used.Contains((cardId, offset));

    public void Record(ChainInfo link, int cardId, int offset)
    {
        _used.Add((cardId, offset));
        if (link != null) _selected[link] = (cardId, offset);
    }

    public bool IsResolving(ChainInfo link, int cardId, int offset) =>
        link != null && link.IsActivateCode(cardId)
        && _selected.TryGetValue(link, out var choice) && choice == (cardId, offset);

    public void EndChain() => _selected.Clear();

    public void NewTurn()
    {
        EndChain();
        _used.Clear();
    }
}
