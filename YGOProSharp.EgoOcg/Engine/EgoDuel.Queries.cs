using System.Runtime.CompilerServices;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Protocol;

namespace YGOProSharp.EgoOcg.Engine;

public sealed partial class EgoDuel
{
    // 同一局的单卡和整区查询共用上次发送的属性。被删除的卡可以随对象一起回收。
    internal ConditionalWeakTable<EgoCard, EgoQuerySerializer.CardCache> ClassicQueryCache { get; } = new();

    public int QueryCard(int player, CardLocation location, int sequence, Span<byte> destination, uint queryFlag, bool useCache) =>
        Zones.QueryCard(player, location, sequence, destination, queryFlag, useCache);

    public int QueryFieldCard(int player, CardLocation location, Span<byte> destination, uint queryFlag, bool useCache) =>
        Zones.QueryFieldCard(player, location, destination, queryFlag, useCache);

    /// <summary>EDO/KCG 单卡查询。默认返回内核全量数据，在线分发时须显式选择经授权的视角。</summary>
    public byte[] QueryCard(in EgoQueryInfo info, EgoQueryViewer viewer = EgoQueryViewer.OmniscientReplay) =>
        EgoModernQuerySerializer.QueryCard(this, info, viewer);

    /// <summary>EDO/KCG 整区查询。长度前缀不计自身，空槽为两个零字节。</summary>
    public byte[] QueryLocation(in EgoQueryInfo info, EgoQueryViewer viewer = EgoQueryViewer.OmniscientReplay) =>
        EgoModernQuerySerializer.QueryLocation(this, info, viewer);

    /// <summary>EDO/KCG 场面快照，从规则低 32 位起始，不含 MSG_RELOAD_FIELD。</summary>
    public byte[] QueryField() => EgoModernQuerySerializer.QueryField(this);
}

public sealed partial class EgoDuelSession
{
    /// <inheritdoc cref="EgoDuel.QueryCard(in EgoQueryInfo,EgoQueryViewer)"/>
    public byte[] QueryCard(in EgoQueryInfo info, EgoQueryViewer viewer = EgoQueryViewer.OmniscientReplay)
    {
        ThrowIfDisposed();
        return Duel.QueryCard(info, viewer);
    }

    /// <inheritdoc cref="EgoDuel.QueryLocation"/>
    public byte[] QueryLocation(in EgoQueryInfo info, EgoQueryViewer viewer = EgoQueryViewer.OmniscientReplay)
    {
        ThrowIfDisposed();
        return Duel.QueryLocation(info, viewer);
    }

    /// <inheritdoc cref="EgoDuel.QueryField"/>
    public byte[] QueryField()
    {
        ThrowIfDisposed();
        return Duel.QueryField();
    }
}
