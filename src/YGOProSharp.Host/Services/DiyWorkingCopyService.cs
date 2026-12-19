using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using YGOProSharp.Contracts.Cards;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Data.Diy;
using YGOProSharp.Engines.Managed.Scripting;

namespace YGOProSharp.Host.Services;

public sealed record CreateWorkingCopyRequestDto(string? BaseSnapshotId);

public sealed record WorkingCopyDto(string CopyId, string Revision, string BaseSnapshotId);

public sealed record PutCardDraftRequestDto(string? Revision, BlueprintDto? Blueprint);

public sealed record PutArchiveResponseDto(string CopyId, string Revision, string BaseSnapshotId, int ImportedCards, int ImportedScripts);

public sealed record PreflightRequestDto(string? Revision);

public sealed record PreflightResponseDto(bool Ready, IReadOnlyList<PreviewDiagnosticDto> Diagnostics, string? PreflightId);

public sealed record PublishRequestDto(string? Revision, string? BaseSnapshotId, string? PreflightId);

public sealed record PublishResponseDto(string SnapshotId, string PreviousSnapshotId);

/// <summary>
/// M6 Working Copy 隔离编辑、安全归档校验、预检与原子快照发布服务（对齐 docs/specs/api-contract.md）。
/// 预览、试玩、预检、发布彼此独立，绝不隐式触发下一步；任何冲突或失败完整保留旧快照。
/// </summary>
public sealed class DiyWorkingCopyService(
    CardCatalogStore catalogStore,
    PublishedScriptOverlayStore scriptOverlays) : IDisposable
{
    private readonly ConcurrentDictionary<string, CdbWorkingCopy> _copies = new(StringComparer.Ordinal);
    private readonly AtomicSnapshotPublisher _publisher = new(catalogStore, scriptOverlays);

    public (WorkingCopyDto? Copy, int HttpStatus, string? ErrorCode, string? ErrorMessage, string? Field) CreateCopy(
        CreateWorkingCopyRequestDto request)
    {
        CardCatalogSnapshot current = catalogStore.Current;
        if (string.IsNullOrWhiteSpace(request.BaseSnapshotId) ||
            !string.Equals(request.BaseSnapshotId, current.SnapshotId, StringComparison.Ordinal))
        {
            return (null, StatusCodes.Status409Conflict, "snapshot_changed", "基础快照已变更，请刷新最新快照后再创建工作副本。", "baseSnapshotId");
        }

        string copyId = $"wc-{Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8))}";
        var copy = new CdbWorkingCopy(copyId, current);
        _copies[copyId] = copy;
        return (new WorkingCopyDto(copy.CopyId, copy.Revision, copy.BaseSnapshotId), StatusCodes.Status201Created, null, null, null);
    }

    public (WorkingCopyDto? Copy, int HttpStatus, string? ErrorCode, string? ErrorMessage, string? Field) PutCardBlueprint(
        string copyId,
        uint cardCode,
        PutCardDraftRequestDto request)
    {
        if (!_copies.TryGetValue(copyId, out CdbWorkingCopy? copy))
        {
            return (null, StatusCodes.Status404NotFound, "copy_not_found", "目标工作副本不存在或已释放。", "copyId");
        }

        if (string.IsNullOrWhiteSpace(request.Revision))
        {
            return (null, StatusCodes.Status400BadRequest, "missing_revision", "写入工作副本必须提供 revision。", "revision");
        }

        if (request.Blueprint is null || request.Blueprint.CardCode != cardCode)
        {
            return (null, StatusCodes.Status400BadRequest, "card_code_mismatch", "请求体蓝图卡号与路径卡号不一致。", "blueprint");
        }

        var (preview, status, code, msg) = DiyBlueprintPreviewService.Evaluate(new PreviewRequestDto("blueprint", request.Blueprint));
        if (preview is null)
        {
            return (null, status, code, msg, "blueprint");
        }

        PreviewDiagnosticDto? firstErr = preview.Diagnostics.FirstOrDefault(d => d.Severity == "error");
        if (firstErr is not null)
        {
            return (null, StatusCodes.Status422UnprocessableEntity, "invalid_blueprint", firstErr.Message, "blueprint");
        }

        CardDefinition? existing = copy.ReadStagedCards().FirstOrDefault(c => c.Code == cardCode)
            ?? catalogStore.Current.TryGetCard(cardCode);

        CardDefinition updatedCard = existing is not null
            ? existing with { Description = preview.Description }
            : new CardDefinition
            {
                Code = cardCode,
                Type = 0x21u,
                Level = 4,
                Attribute = 0x10u,
                Race = 0x2UL,
                Attack = 1800,
                Defense = 1200,
                Name = string.Create(CultureInfo.InvariantCulture, $"Custom Card #{cardCode}"),
                Description = preview.Description,
            };

        string? scriptPath = preview.Lua is not null
            ? string.Create(CultureInfo.InvariantCulture, $"c{cardCode}.lua")
            : string.Create(CultureInfo.InvariantCulture, $"c{cardCode}.ers");
        byte[] scriptBytes = Encoding.UTF8.GetBytes(preview.Lua ?? preview.Ers);

        if (!copy.TryStageCardAndScript(request.Revision, updatedCard, scriptPath, scriptBytes, out string newRev))
        {
            return (null, StatusCodes.Status409Conflict, "revision_conflict", "工作副本版本已过期，请同步最新 revision。", "revision");
        }

        return (new WorkingCopyDto(copy.CopyId, newRev, copy.BaseSnapshotId), StatusCodes.Status200OK, null, null, null);
    }

    public (PutArchiveResponseDto? Result, int HttpStatus, string? ErrorCode, string? ErrorMessage, string? Field) PutArchive(
        string copyId,
        string? revision,
        Stream archiveStream)
    {
        if (!_copies.TryGetValue(copyId, out CdbWorkingCopy? copy))
        {
            return (null, StatusCodes.Status404NotFound, "copy_not_found", "目标工作副本不存在或已释放。", "copyId");
        }

        if (string.IsNullOrWhiteSpace(revision))
        {
            return (null, StatusCodes.Status400BadRequest, "missing_revision", "上传归档必须提供 revision。", "revision");
        }

        if (archiveStream.CanSeek && archiveStream.Length > ArchiveValidator.MaxArchiveCompressedBytes)
        {
            return (null, StatusCodes.Status413PayloadTooLarge, "archive_too_large", "归档体积超出安全上限。", "file");
        }

        ArchiveValidationResult validation = ArchiveValidator.Validate(archiveStream);
        if (!validation.IsValid)
        {
            return (null, StatusCodes.Status422UnprocessableEntity, "invalid_archive", string.Join("；", validation.Errors), "file");
        }

        if (!copy.TryStageArchiveEntries(revision, validation.Entries, out string newRev, out int cards, out int scripts, out string? stageErr))
        {
            return stageErr is not null
                ? (null, StatusCodes.Status422UnprocessableEntity, "invalid_cdb", stageErr, "file")
                : (null, StatusCodes.Status409Conflict, "revision_conflict", "工作副本版本已过期，请同步最新 revision。", "revision");
        }

        return (new PutArchiveResponseDto(copy.CopyId, newRev, copy.BaseSnapshotId, cards, scripts), StatusCodes.Status200OK, null, null, null);
    }

    public (PreflightResponseDto? Result, int HttpStatus, string? ErrorCode, string? ErrorMessage, string? Field) Preflight(
        string copyId,
        PreflightRequestDto request)
    {
        if (!_copies.TryGetValue(copyId, out CdbWorkingCopy? copy))
        {
            return (null, StatusCodes.Status404NotFound, "copy_not_found", "目标工作副本不存在或已释放。", "copyId");
        }

        if (string.IsNullOrWhiteSpace(request.Revision) || !string.Equals(copy.Revision, request.Revision, StringComparison.Ordinal))
        {
            return (null, StatusCodes.Status409Conflict, "revision_conflict", "工作副本版本已过期，请刷新后重新预检。", "revision");
        }

        var diagnostics = new List<PreviewDiagnosticDto>();
        try
        {
            IReadOnlyList<CardDefinition> cards = copy.ReadStagedCards();
            if (cards.Count == 0)
            {
                diagnostics.Add(new PreviewDiagnosticDto(null, "工作副本中不包含任何有效卡片记录。", "error"));
            }

            foreach (CardDefinition c in cards)
            {
                if (c.Code == 0)
                {
                    diagnostics.Add(new PreviewDiagnosticDto(null, "检测到非法零号卡密记录。", "error"));
                }
            }
        }
        catch (Exception ex)
        {
            diagnostics.Add(new PreviewDiagnosticDto(null, $"SQLite 工作副本读取校验失败：{ex.Message}", "error"));
        }

        foreach (var (scriptPath, bytes) in copy.SnapshotStagedScripts())
        {
            if (scriptPath.EndsWith(".lua", StringComparison.OrdinalIgnoreCase))
            {
                if (!ManagedLuaSandboxPolicy.TryValidateLuaSyntax(bytes, scriptPath, out string? syntaxErr))
                {
                    diagnostics.Add(new PreviewDiagnosticDto(null, $"脚本 {scriptPath} 语法或沙箱预检失败：{syntaxErr}", "error"));
                }
            }
        }

        bool ready = diagnostics.All(d => d.Severity != "error");
        string? preflightId = null;
        if (ready)
        {
            preflightId = $"pf-{Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8))}";
            if (!copy.TryRecordPreflight(request.Revision, preflightId))
            {
                return (null, StatusCodes.Status409Conflict, "revision_conflict", "预检期间工作副本发生并发变更，请重试。", "revision");
            }
        }

        return (new PreflightResponseDto(ready, diagnostics, preflightId), StatusCodes.Status200OK, null, null, null);
    }

    public (PublishResponseDto? Result, int HttpStatus, string? ErrorCode, string? ErrorMessage, string? Field) Publish(
        string copyId,
        PublishRequestDto request)
    {
        if (!_copies.TryGetValue(copyId, out CdbWorkingCopy? copy))
        {
            return (null, StatusCodes.Status404NotFound, "copy_not_found", "目标工作副本不存在或已释放。", "copyId");
        }

        if (string.IsNullOrWhiteSpace(request.Revision) ||
            string.IsNullOrWhiteSpace(request.BaseSnapshotId) ||
            string.IsNullOrWhiteSpace(request.PreflightId))
        {
            return (null, StatusCodes.Status400BadRequest, "missing_publish_fields", "发布必须提供 revision、baseSnapshotId 与 preflightId。", null);
        }

        PublishSnapshotOutcome outcome = _publisher.TryPublish(copy, request.Revision, request.BaseSnapshotId, request.PreflightId);
        if (!outcome.Succeeded)
        {
            int status = outcome.ErrorCode is "snapshot_changed" or "preflight_stale"
                ? StatusCodes.Status409Conflict
                : StatusCodes.Status422UnprocessableEntity;
            return (null, status, outcome.ErrorCode, outcome.ErrorMessage, null);
        }

        if (_copies.TryRemove(copyId, out CdbWorkingCopy? publishedCopy))
        {
            publishedCopy.Dispose();
        }

        return (new PublishResponseDto(outcome.SnapshotId!, outcome.PreviousSnapshotId!), StatusCodes.Status200OK, null, null, null);
    }

    public bool DeleteCopy(string copyId)
    {
        if (_copies.TryRemove(copyId, out CdbWorkingCopy? copy))
        {
            copy.Dispose();
            return true;
        }

        return false;
    }

    public void Dispose()
    {
        foreach (string key in _copies.Keys.ToArray())
        {
            if (_copies.TryRemove(key, out CdbWorkingCopy? copy))
            {
                copy.Dispose();
            }
        }
    }
}
