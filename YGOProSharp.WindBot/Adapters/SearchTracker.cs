namespace WindBot.Game;

/// <summary>仅属于一个客户端。先等待发动被确认，再用连锁编号关联效果结算。</summary>
internal sealed class SearchTracker
{
    private BotSearchIntent _pending;
    private readonly Dictionary<int, BotSearchIntent> _confirmed = new();

    internal void Propose(BotSearchIntent search) => _pending = search;

    internal void Confirm(int link, int player, int code, int description)
    {
        var search = _pending;
        _pending = null;
        if (search == null || player != 0 || search.SourceCode != code
            || search.Description.HasValue && search.Description != description)
            return;
        _confirmed[link] = search;
    }

    internal BotSearchIntent Take(int link) =>
        _confirmed.Remove(link, out var intent) ? intent : null;

    internal void Reset()
    {
        _pending = null;
        _confirmed.Clear();
    }
}
