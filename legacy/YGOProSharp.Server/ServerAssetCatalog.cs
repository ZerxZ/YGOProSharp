using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace YGOProSharp.Server;

/// <summary>同一宿主的卡库、脚本、规则和预设卡组从同一代快照取值。</summary>
internal sealed class ServerAssetCatalog : ReloadableCardRepository, IScriptProvider, IDisposable
{
    private sealed record Snapshot(
        ICardRepository Cards,
        IScriptProvider Scripts,
        IReadOnlyList<Banlist> Banlists,
        ServerOptions Options) : Catalog(Cards);

    private Snapshot Active => (Snapshot)CurrentCatalog;
    public ServerOptions Options => Active.Options;
    public IReadOnlyList<Banlist> Banlists => Active.Banlists;
    private bool _disposed;

    public ServerAssetCatalog(ICardRepository cards, IScriptProvider scripts, IReadOnlyList<Banlist> banlists, ServerOptions options)
        : base(new Snapshot(cards, scripts, banlists, options))
    {
    }

    public long Replace(ICardRepository cards, IScriptProvider scripts, IReadOnlyList<Banlist> banlists, ServerOptions options)
    {
        Snapshot next = new(cards, scripts, banlists, options);
        IScriptProvider? retired = null;
        try
        {
            return Publish(previous =>
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                BanlistManager.Publish(banlists);
                retired = ((Snapshot)previous).Scripts;
                return next;
            });
        }
        finally
        {
            // 没有发布的新候选也要回收。脚本读取使用同一把锁，发布后旧资源已不再被读取。
            ((retired ?? scripts) as IDisposable)?.Dispose();
        }
    }

    public bool TryGetScript(string scriptName, out byte[] script)
    {
        lock (PublicationGate)
        {
            if (!_disposed)
                return Active.Scripts.TryGetScript(scriptName, out script);
            script = [];
            return false;
        }
    }

    public void Dispose()
    {
        lock (PublicationGate)
        {
            if (_disposed)
                return;
            _disposed = true;
            (Active.Scripts as IDisposable)?.Dispose();
        }
    }
}
