using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using YGOProSharp.Abstractions.Logging;
using YGOProSharp.Persistence.Caching;
using YGOProSharp.Persistence.Entities;
using YGOProSharp.Persistence.Security;

namespace YGOProSharp.Persistence;

public sealed partial class OperationalStore
{
    // ==================== 5. 对局战报落库与云录像 R#<id> ====================

    public async Task<DuelRecordEntity> SaveDuelRecordAsync(
        SaveDuelRecordRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using OperationalDbContext db = _dbManager.CreateDbContext();
        DuelRecordEntity record = new()
        {
            RoomName = request.RoomName,
            RoomIdentifier = request.RoomIdentifier,
            Mode = request.Mode,
            Region = request.Region,
            MasterRule = request.MasterRule,
            StartLp = request.StartLp,
            HostInfoJson = request.HostInfoJson,
            RandomDeckMode = request.RandomDeckMode,
            IsSuddenDeath = request.IsSuddenDeath,
            DuelCount = request.DuelCount,
            TurnCount = request.TurnCount,
            WinnerTeam = request.WinnerTeam,
            WinReason = request.WinReason,
            Seed = request.Seed,
            DecisionTimelineJson = request.DecisionTimelineJson,
            StartedAt = request.StartedAt,
            EndedAt = request.EndedAt
        };

        foreach (SaveDuelPlayerSlot slot in request.Players)
        {
            record.Players.Add(new DuelRecordPlayerEntity
            {
                SeatIndex = slot.SeatIndex,
                TeamId = slot.TeamId,
                PlayerName = slot.PlayerName,
                RealName = slot.RealName,
                SeatType = slot.SeatType,
                ClientIp = slot.ClientIp,
                StartDeckYdk = slot.StartDeckYdk,
                IngameDeckYdk = slot.IngameDeckYdk,
                IsWinner = slot.IsWinner
            });
        }

        // 基于开局身份去重。结束时间、动态生成的房号后缀可能随重试而改变。
        string key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            JsonSerializer.SerializeToUtf8Bytes(new { request.RoomName, request.StartedAt, request.Seed, request.DuelCount })));
        Task<DuelRecordEntity?> FindSavedAsync() => db.DuelRecords.AsNoTracking().Include(r => r.Players)
            .SingleOrDefaultAsync(r => EF.Property<string>(r, "ArchiveKey") == key, cancellationToken);
        if (await FindSavedAsync().ConfigureAwait(false) is { } existing)
            return existing;

        using ReplayPublication files = new(Path.GetFullPath(_options.ReplayDirectory));
        await files.StageAsync("yrp", request.YrpBytes, cancellationToken).ConfigureAwait(false);
        await files.StageAsync("obs", request.ObserverPacketFrames, cancellationToken).ConfigureAwait(false);

        // 大文件先暂存，只有申请编号、改名与记录提交占用数据库写事务。
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        db.DuelRecords.Add(record);
        db.Entry(record).Property("ArchiveKey").CurrentValue = key;
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            await tx.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            if (await FindSavedAsync().ConfigureAwait(false) is { } concurrent)
                return concurrent;
            throw;
        }

        try
        {
            files.Prepare(record.Id);
            record.YrpPath = files.Publish("yrp");
            record.ObserverFramesPath = files.Publish("obs");
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch
        {
            files.Rollback();
            throw;
        }
        // 提交时连接中断无法判断是否已生效。保留日志，在下次启动时由已提交的记录判定。
        await tx.CommitAsync(CancellationToken.None).ConfigureAwait(false);
        files.Complete();

        _logger.LogInformation("Saved duel record R#{ReplayId} for room '{RoomName}' (Mode={Mode}, WinnerTeam={WinnerTeam}).", record.Id, record.RoomName, record.Mode, record.WinnerTeam);
        return record;
    }

    public async Task<IReadOnlyList<DuelRecordEntity>> ListDuelRecordsAsync(
        int limit = 50,
        long? beforeId = null,
        string? playerFilter = null,
        CancellationToken cancellationToken = default)
    {
        int clamped = Math.Clamp(limit, 1, 200);
        await using OperationalDbContext db = _dbManager.CreateDbContext();
        IQueryable<DuelRecordEntity> q = db.DuelRecords
            .AsNoTracking()
            .Include(r => r.Players);

        if (beforeId.HasValue)
            q = q.Where(r => r.Id < beforeId.Value);

        if (!string.IsNullOrWhiteSpace(playerFilter))
        {
            // SQLite 的 lower 只转换 ASCII。遇到带大小写的非 ASCII 字母时，
            // 使用 EF SQLite 的 REGEXP 做忽略大小写的字面量匹配，仍在分页前筛选。
            string kw = playerFilter.Trim().ToLowerInvariant();
            if (db.Database.IsSqlite() && kw.EnumerateRunes().Any(static c => !c.IsAscii && Rune.ToUpperInvariant(c) != c))
            {
                string pattern = "(?i)" + Regex.Escape(kw);
                q = q.Where(r => Regex.IsMatch(r.RoomName, pattern) || r.Players.Any(p => Regex.IsMatch(p.PlayerName, pattern)));
            }
            else
            {
                q = q.Where(r => r.RoomName.ToLower().Contains(kw) || r.Players.Any(p => p.PlayerName.ToLower().Contains(kw)));
            }
        }

        return await q.OrderByDescending(r => r.Id).Take(clamped).ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<DuelRecordEntity?> GetDuelRecordByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        await using OperationalDbContext db = _dbManager.CreateDbContext();
        return await db.DuelRecords
            .AsNoTracking()
            .Include(r => r.Players)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<byte[]?> GetReplayYrpBytesAsync(long id, CancellationToken cancellationToken = default)
    {
        // SQLite 回滚后可以复用编号，未提交战报的空查询不能进入录像缓存。
        await using var db = _dbManager.CreateDbContext();
        string? path = await db.DuelRecords.Where(r => r.Id == id).Select(r => r.YrpPath)
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(path)) return null;
        string fullPath = ResolveReplayFilePath(path);
        if (!File.Exists(fullPath)) return null;
        return await _cache.GetOrCreateAsync<byte[]>(
            "replay",
            $"yrp:{id}:{path}",
            async ct => await File.ReadAllBytesAsync(fullPath, ct).ConfigureAwait(false),
            ttl: TimeSpan.FromMinutes(10),
            l1Ttl: TimeSpan.FromMinutes(5),
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public async Task<byte[]?> GetReplayObserverFramesAsync(long id, CancellationToken cancellationToken = default)
    {
        DuelRecordEntity? record = await GetDuelRecordByIdAsync(id, cancellationToken).ConfigureAwait(false);
        if (record is null || string.IsNullOrWhiteSpace(record.ObserverFramesPath))
            return null;

        string fullPath = ResolveReplayFilePath(record.ObserverFramesPath);
        return File.Exists(fullPath) ? await File.ReadAllBytesAsync(fullPath, cancellationToken).ConfigureAwait(false) : null;
    }

    private string ResolveReplayFilePath(string storedRelativeOrFull)
    {
        string replayRoot = Path.GetFullPath(_options.ReplayDirectory);
        string fileName = Path.GetFileName(storedRelativeOrFull);
        return Path.Combine(replayRoot, fileName);
    }
}
