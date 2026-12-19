using System.Collections.Frozen;
using YGOProSharp.Contracts.Cards;
using YGOProSharp.Data.Catalog;

namespace YGOProSharp.Data.Diy;

public sealed record PublishSnapshotOutcome(
    bool Succeeded,
    string? ErrorCode,
    string? ErrorMessage,
    string? SnapshotId,
    string? PreviousSnapshotId);

/// <summary>不可变已发布 DIY 脚本覆写快照存储，随 CardCatalogStore 同步原子切换。</summary>
public sealed class PublishedScriptOverlayStore
{
    private FrozenDictionary<string, byte[]> _scripts = FrozenDictionary<string, byte[]>.Empty;

    public IReadOnlyDictionary<string, byte[]> Current => Volatile.Read(ref _scripts);

    public void MergeAndSwap(IReadOnlyDictionary<string, byte[]> newScripts)
    {
        if (newScripts.Count == 0) return;
        var merged = new Dictionary<string, byte[]>(Volatile.Read(ref _scripts), StringComparer.OrdinalIgnoreCase);
        foreach (var (path, bytes) in newScripts)
        {
            merged[path.Replace('\\', '/')] = bytes.ToArray();
        }

        Volatile.Write(ref _scripts, merged.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase));
    }
}

/// <summary>
/// Working Copy -> 预检复核 -> 原子快照替换发布器（AtomicSnapshotPublisher）。
/// 在单一发布临界区内复核 baseSnapshotId、revision 与 preflightId；
/// 任何冲突或异常均完整保留旧快照与工作副本，进行中的小局继续持有旧快照，新检索与新局自动读取新快照。
/// </summary>
public sealed class AtomicSnapshotPublisher(CardCatalogStore catalogStore, PublishedScriptOverlayStore scriptOverlays)
{
    private readonly Lock _publishLock = new();

    public PublishSnapshotOutcome TryPublish(
        CdbWorkingCopy workingCopy,
        string revision,
        string baseSnapshotId,
        string preflightId)
    {
        ArgumentNullException.ThrowIfNull(workingCopy);

        lock (_publishLock)
        {
            CardCatalogSnapshot live = catalogStore.Current;
            if (!string.Equals(live.SnapshotId, baseSnapshotId, StringComparison.Ordinal) ||
                !string.Equals(workingCopy.BaseSnapshotId, live.SnapshotId, StringComparison.Ordinal))
            {
                return new PublishSnapshotOutcome(false, "snapshot_changed", "基础卡库快照已更新，请基于最新快照重新预检后再发布。", null, null);
            }

            if (!workingCopy.MatchesPublishToken(revision, preflightId))
            {
                return new PublishSnapshotOutcome(false, "preflight_stale", "工作副本版本或预检凭证已失效，请重新执行预检。", null, null);
            }

            IReadOnlyList<CardDefinition> stagedCards;
            IReadOnlyDictionary<string, byte[]> stagedScripts;
            try
            {
                stagedCards = workingCopy.ReadStagedCards();
                stagedScripts = workingCopy.SnapshotStagedScripts();
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or InvalidOperationException)
            {
                return new PublishSnapshotOutcome(false, "working_copy_read_failed", $"读取工作副本失败，旧快照已保留：{ex.Message}", null, null);
            }

            var nextSnapshot = new CardCatalogSnapshot(stagedCards, version: live.Version + 1);
            scriptOverlays.MergeAndSwap(stagedScripts);
            CardCatalogSnapshot previous = catalogStore.Swap(nextSnapshot);

            return new PublishSnapshotOutcome(true, null, null, nextSnapshot.SnapshotId, previous.SnapshotId);
        }
    }
}
