using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace YGOProSharp.Persistence;

public sealed partial class OperationalStore
{
    private sealed class ReplayPublication : IDisposable
    {
        private readonly string _root;
        private readonly string _directory;
        private readonly FileStream _lease;
        private readonly List<string> _extensions = [];
        private long _recordId;

        public ReplayPublication(string root, string? pendingDirectory = null)
        {
            _root = root;
            _directory = pendingDirectory ?? Path.Combine(root, $".pending-{Guid.NewGuid():N}");
            if (pendingDirectory is null)
                Directory.CreateDirectory(_directory);
            _lease = new FileStream(Path.Combine(_directory, "journal"),
                pendingDirectory is null ? FileMode.CreateNew : FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }

        public async Task StageAsync(string extension, byte[]? data, CancellationToken ct)
        {
            if (data is not { Length: > 0 }) return;
            await File.WriteAllBytesAsync(Path.Combine(_directory, extension), data, ct).ConfigureAwait(false);
            _extensions.Add(extension);
        }

        public void Prepare(long id)
        {
            // 移动前持久化目标编号和文件清单。只处理清单中已从暂存目录移出的文件。
            using var writer = new BinaryWriter(_lease, System.Text.Encoding.UTF8, leaveOpen: true);
            writer.Write(_extensions.Contains("yrp"));
            writer.Write(_extensions.Contains("obs"));
            writer.Write(id);
            _lease.Flush(flushToDisk: true);
            _recordId = id;
        }

        public string? Publish(string extension)
        {
            if (!_extensions.Contains(extension)) return null;
            string name = $"replay_{_recordId}.{extension}";
            File.Move(Path.Combine(_directory, extension), Path.Combine(_root, name));
            return name;
        }

        public long ReadPendingId()
        {
            if (_lease.Length != 2 + sizeof(long)) return 0;
            using var reader = new BinaryReader(_lease, System.Text.Encoding.UTF8, leaveOpen: true);
            if (reader.ReadBoolean()) _extensions.Add("yrp");
            if (reader.ReadBoolean()) _extensions.Add("obs");
            return _recordId = reader.ReadInt64();
        }

        public void Rollback()
        {
            if (_recordId <= 0) return;
            foreach (string extension in _extensions)
            {
                if (!File.Exists(Path.Combine(_directory, extension)))
                    File.Delete(Path.Combine(_root, $"replay_{_recordId}.{extension}"));
            }
            Complete();
        }

        public void Complete() => _recordId = 0;

        public void Dispose()
        {
            _lease.Dispose();
            if (_recordId != 0) return;
            try
            {
                File.Delete(Path.Combine(_directory, "journal"));
                Directory.Delete(_directory, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // 不因回收临时文件失败而把已提交的战报报告成失败。
                YGOProSharp.Abstractions.Logging.AppLog.CreateLogger<OperationalStore>()
                    .LogWarning(ex, "清理录像暂存目录失败 {Directory}", _directory);
            }
        }
    }

    private async Task RecoverReplayPublicationsAsync(CancellationToken ct)
    {
        string root = Path.GetFullPath(_options.ReplayDirectory);
        await using var db = _dbManager.CreateDbContext();
        foreach (string directory in Directory.EnumerateDirectories(root, ".pending-*"))
        {
            if (!Guid.TryParseExact(Path.GetFileName(directory)[".pending-".Length..], "N", out _) ||
                (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
                continue;
            ReplayPublication files;
            try { files = new ReplayPublication(root, directory); }
            catch (IOException) { continue; } // 另一个进程正在写入或已回收。
            using (files)
            {
                long id = files.ReadPendingId();
                if (id > 0 && !await db.DuelRecords.IgnoreQueryFilters().AnyAsync(r => r.Id == id, ct).ConfigureAwait(false))
                    files.Rollback();
                else
                    files.Complete();
            }
        }
    }
}
