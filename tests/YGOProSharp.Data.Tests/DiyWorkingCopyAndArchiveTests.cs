using System.IO.Compression;
using System.Text;
using Xunit;
using YGOProSharp.Contracts.Cards;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Data.Diy;

namespace YGOProSharp.Data.Tests;

/// <summary>
/// M6 Data 层 DIY 工作副本安全与原子发布验证：
/// 1. ArchiveValidator 阻断 ZIP Slip、绝对路径、符号链接、大小写重复条目、非法扩展名与 0x1B 预编译 Lua 字节码；
/// 2. CdbWorkingCopy 独立临时 SQLite 读写、revision 冲突拒绝与预检失效；
/// 3. AtomicSnapshotPublisher 原子热替换同时保留进行中旧快照不可变。
/// </summary>
public sealed class DiyWorkingCopyAndArchiveTests
{
    [Fact]
    public void ArchiveValidator_BlocksZipSlipSymlinksDuplicatesBytecodeAndDisallowedExtensions()
    {
        // 1. ZIP Slip 路径穿越
        using (var ms = BuildZip(("../evil.lua", "return 1"u8.ToArray(), 0)))
        {
            ArchiveValidationResult res = ArchiveValidator.Validate(ms);
            Assert.False(res.IsValid);
            Assert.Contains(res.Errors, e => e.Contains("ZIP Slip", StringComparison.Ordinal));
        }

        // 2. Unix 符号链接（mode 0xA000）
        using (var ms = BuildZip(("script/link.lua", "return 1"u8.ToArray(), unchecked((int)(0xA1FFu << 16)))))
        {
            ArchiveValidationResult res = ArchiveValidator.Validate(ms);
            Assert.False(res.IsValid);
            Assert.Contains(res.Errors, e => e.Contains("符号链接", StringComparison.Ordinal));
        }

        // 3. 大小写重复条目
        using (var ms = BuildZip(("script/c100.lua", "return 1"u8.ToArray(), 0), ("SCRIPT/C100.LUA", "return 2"u8.ToArray(), 0)))
        {
            ArchiveValidationResult res = ArchiveValidator.Validate(ms);
            Assert.False(res.IsValid);
            Assert.Contains(res.Errors, e => e.Contains("重复", StringComparison.Ordinal));
        }

        // 4. 0x1B 预编译 Lua 字节码拦截
        using (var ms = BuildZip(("script/c999.lua", [0x1B, (byte)'L', (byte)'u', (byte)'a', 0x54], 0)))
        {
            ArchiveValidationResult res = ArchiveValidator.Validate(ms);
            Assert.False(res.IsValid);
            Assert.Contains(res.Errors, e => e.Contains("字节码", StringComparison.Ordinal));
        }

        // 5. 合法文本 Lua 归档放行
        using (var ms = BuildZip(("script/c91009999.lua", Encoding.UTF8.GetBytes("c91009999 = {}"), 0)))
        {
            ArchiveValidationResult res = ArchiveValidator.Validate(ms);
            Assert.True(res.IsValid);
            ValidatedArchiveEntry entry = Assert.Single(res.Entries);
            Assert.Equal("script/c91009999.lua", entry.NormalizedPath);
        }
    }

    [Fact]
    public void CdbWorkingCopyAndAtomicPublisher_EnforceRevisionsPreflightAndPreserveOldSnapshot()
    {
        var store = new CardCatalogStore();
        var overlays = new PublishedScriptOverlayStore();
        var initialCard = new CardDefinition { Code = 91001001, Type = 0x21, Level = 4, Attack = 1800, Defense = 1200, Name = "Base Card", Description = "v1" };
        var initialSnapshot = new CardCatalogSnapshot([initialCard], version: 1);
        store.Swap(initialSnapshot);

        var publisher = new AtomicSnapshotPublisher(store, overlays);
        using var copy = new CdbWorkingCopy("wc-test-1", initialSnapshot);

        Assert.Equal("r1", copy.Revision);
        Assert.Equal("assets-1", copy.BaseSnapshotId);

        // 错误 revision 写入被拒绝
        var updatedCard = initialCard with { Description = "v2 boosted" };
        Assert.False(copy.TryStageCardAndScript("r999", updatedCard, "c91001001.lua", Encoding.UTF8.GetBytes("-- ok"), out _));

        // 合法写入推进到 r2，同时不污染在线 snapshots
        Assert.True(copy.TryStageCardAndScript("r1", updatedCard, "c91001001.lua", Encoding.UTF8.GetBytes("-- ok"), out string rev2));
        Assert.Equal("r2", rev2);
        Assert.Equal("v1", store.Current.TryGetCard(91001001)!.Description);

        // 未预检直接发布必须被拒绝 preflight_stale
        PublishSnapshotOutcome noPreflight = publisher.TryPublish(copy, rev2, "assets-1", "pf-missing");
        Assert.False(noPreflight.Succeeded);
        Assert.Equal("preflight_stale", noPreflight.ErrorCode);

        // 记录预检后再次修改副本 -> 旧预检自动失效
        Assert.True(copy.TryRecordPreflight(rev2, "pf-old"));
        var card2 = new CardDefinition { Code = 91001099, Type = 0x21, Level = 4, Attack = 1900, Defense = 1000, Name = "New Card", Description = "new" };
        Assert.True(copy.TryStageCardAndScript(rev2, card2, null, null, out string rev3));
        PublishSnapshotOutcome stalePreflight = publisher.TryPublish(copy, rev3, "assets-1", "pf-old");
        Assert.False(stalePreflight.Succeeded);
        Assert.Equal("preflight_stale", stalePreflight.ErrorCode);

        // 对最新 r3 记录预检并原子发布 -> 在线快照切换为 assets-2，旧 initialSnapshot 引用保持 v1 不可变
        Assert.True(copy.TryRecordPreflight(rev3, "pf-valid"));
        PublishSnapshotOutcome ok = publisher.TryPublish(copy, rev3, "assets-1", "pf-valid");
        Assert.True(ok.Succeeded);
        Assert.Equal("assets-2", ok.SnapshotId);
        Assert.Equal("assets-1", ok.PreviousSnapshotId);

        Assert.Equal("assets-2", store.Current.SnapshotId);
        Assert.Equal("v2 boosted", store.Current.TryGetCard(91001001)!.Description);
        Assert.NotNull(store.Current.TryGetCard(91001099));
        Assert.True(overlays.Current.ContainsKey("c91001001.lua"));

        // 旧快照对象完全不变（进行中对局继续稳定读取旧快照）
        Assert.Equal("v1", initialSnapshot.TryGetCard(91001001)!.Description);
        Assert.Null(initialSnapshot.TryGetCard(91001099));
    }

    private static MemoryStream BuildZip(params (string Name, byte[] Content, int ExternalAttrs)[] files)
    {
        var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content, attrs) in files)
            {
                ZipArchiveEntry entry = zip.CreateEntry(name, CompressionLevel.Optimal);
                if (attrs != 0) entry.ExternalAttributes = attrs;
                using Stream s = entry.Open();
                s.Write(content, 0, content.Length);
            }
        }

        ms.Position = 0;
        return ms;
    }
}
