using System.Text;
using Microsoft.Extensions.Logging;
using YGOProSharp.Abstractions.Logging;

namespace YGOProSharp.Core;

public sealed partial class DiyPackageManager
{
    private bool IsWorkingCopy { get; init; }

    /// <summary>同包的所有写入共用文件租约，覆盖管理端、门户和独立管理器实例。</summary>
    private FileStream? EnterWrite(string packageId)
    {
        if (IsWorkingCopy) return null;
        EnsureValidPackageId(packageId);
        return AcquireLease(Path.Combine(_diyRootPath, ".edits"), packageId, recovering: false);
    }

    private static FileStream AcquireLease(string root, string id, bool recovering)
    {
        Directory.CreateDirectory(root);
        var lease = File.Open(EnsureSafeDirectoryChild(root, "." + id + ".lock"), FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);
        try
        {
            if (!recovering && Directory.Exists(EnsureSafeDirectoryChild(root, id)))
                throw new IOException($"工作包 {id} 有未完成的发布，请先恢复。");
            return lease;
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }

    public PackageEdit BeginPackageEdit(string packageId, Guid? proposalId = null) =>
        new(this, packageId, GetPackageDirectory(packageId), proposalId, scriptsOnly: false);

    // 独立的脚本目录也复用同一套提交、回滚及恢复流程。目录由宿主指定，不从提案读取。
    public PackageEdit BeginScriptDirectoryEdit(string directory, Guid proposalId) =>
        new(this, "scripts", Path.GetFullPath(directory), proposalId, scriptsOnly: true);

    /// <summary>先在副本上完成所有写入，发布后保留原目录，直到上层明确确认提交。</summary>
    public sealed class PackageEdit : IDisposable
    {
        private readonly string _id;
        private readonly string _target;
        private readonly string _workspace;
        private readonly FileStream _lease;
        private readonly Guid? _proposalId;
        private readonly bool _scriptsOnly;
        private bool _published;
        private bool _committed;
        private bool _disposed;

        public DiyPackageManager WorkingCopy { get; }
        public bool IsPublished => _published;
        public string DirectoryPath => WorkingCopy.GetPackageDirectory(_id);

        internal PackageEdit(DiyPackageManager owner, string id, string target, Guid? proposalId, bool scriptsOnly)
        {
            _id = id;
            _target = target;
            _scriptsOnly = scriptsOnly;
            _proposalId = proposalId;
            string root = Path.Combine(owner._diyRootPath, scriptsOnly ? ".script-edits" : ".edits");
            _lease = AcquireLease(root, id, recovering: false);
            _workspace = Path.Combine(root, id);
            WorkingCopy = new DiyPackageManager(_workspace, owner._databaseManager, owner._serverRootPath) { IsWorkingCopy = true };
            try
            {
                if (Directory.Exists(target))
                    CopyDirectoryRecursively(target, DirectoryPath);
                else
                    Directory.CreateDirectory(DirectoryPath);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Publish()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_published) throw new InvalidOperationException("同一副本不能重复发布。");
            if (!_scriptsOnly)
            {
                DiyPackageValidationReport report = WorkingCopy.ValidatePackage(_id);
                if (!report.IsValid) throw new InvalidDataException(string.Join(" ", report.Errors));
            }

            Directory.CreateDirectory(Path.GetDirectoryName(_target)!);
            if (_proposalId.HasValue)
                WriteFileAtomically(Path.Combine(_workspace, "proposal"), Encoding.UTF8.GetBytes(_proposalId.Value.ToString("N")));
            if (Directory.Exists(_target))
                Directory.Move(_target, Path.Combine(_workspace, "original"));
            else
                WriteFileAtomically(Path.Combine(_workspace, "new"), []);
            Directory.Move(DirectoryPath, _target);
            _published = true;
        }

        public void Commit()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!_published) throw new InvalidOperationException("必须先发布工作副本。");
            // 审批由已提交的数据库记录作为恢复依据，单卡写入使用本地提交标记。
            if (!_proposalId.HasValue)
                WriteFileAtomically(Path.Combine(_workspace, "committed"), []);
            _committed = true;
        }

        // 数据库提交结果未知时，保留原件和恢复日志，由下一次启动查询实际结果。
        public void DeferRecovery()
        {
            if (!_published || !_proposalId.HasValue)
                throw new InvalidOperationException("只有已发布的提案可延后恢复。");
            _disposed = true;
            _lease.Dispose();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { FinishEdit(_workspace, _target, _committed); }
            finally { _lease.Dispose(); }
        }
    }

    private static void FinishEdit(string workspace, string target, bool committed)
    {
        if (!Directory.Exists(workspace)) return;
        string original = Path.Combine(workspace, "original");
        if (!committed)
        {
            // 移走新版本后再恢复旧目录。恢复失败时必须保留原件供下一次启动重试。
            if ((Directory.Exists(original) || File.Exists(Path.Combine(workspace, "new"))) && Directory.Exists(target))
                Directory.Move(target, Path.Combine(workspace, "discarded"));
            if (Directory.Exists(original))
                Directory.Move(original, target);
        }

        try
        {
            // 先移出待恢复集合，避免清理中断导致重复回滚。
            string retired = Path.Combine(Path.GetDirectoryName(workspace)!, $".retired-{Guid.NewGuid():N}");
            Directory.Move(workspace, retired);
            Directory.Delete(retired, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.CreateLogger<DiyPackageManager>().LogWarning(ex, "回收工作副本失败 {Workspace}", workspace);
        }
    }

    public async Task<bool> RecoverEditsAsync(Func<Guid, Task<bool>> approved, string? scriptDirectory = null)
    {
        bool recovered = false;
        foreach (bool scriptsOnly in new[] { false, true })
        {
            string root = Path.Combine(_diyRootPath, scriptsOnly ? ".script-edits" : ".edits");
            if (!Directory.Exists(root) || (scriptsOnly && scriptDirectory is null)) continue;
            foreach (string workspace in Directory.EnumerateDirectories(root))
            {
                string id = Path.GetFileName(workspace);
                if (!IsValidPackageId(id) || (scriptsOnly && id != "scripts") || IsReparsePoint(workspace)) continue;
                FileStream lease;
                try { lease = AcquireLease(root, id, recovering: true); }
                catch (IOException) { continue; } // 另一个进程持有租约。
                using (lease)
                {
                    if (!Directory.Exists(workspace)) continue;
                    string proposal = Path.Combine(workspace, "proposal");
                    bool committed = File.Exists(proposal)
                        ? await approved(Guid.ParseExact(File.ReadAllText(proposal), "N")).ConfigureAwait(false)
                        : File.Exists(Path.Combine(workspace, "committed"));
                    FinishEdit(workspace, scriptsOnly ? Path.GetFullPath(scriptDirectory!) : GetPackageDirectory(id), committed);
                    recovered = true;
                }
            }
        }
        return recovered;
    }
}
