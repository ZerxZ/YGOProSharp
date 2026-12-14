using Microsoft.Extensions.Logging;
using YGOProSharp.Abstractions.Logging;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.Cli;

public static class OcgExportCommand
{
    public static int Run(CliConfiguration config)
    {
        var log = AppLog.CreateLogger("YGOProSharp.Cli.ExportOcg");
        string? input = config.GetString("Input");
        string targetName = config.GetString("Target", "edo").ToLowerInvariant();
        EgoLuaApiTarget? target = targetName switch
        {
            "ygo" or "ygopro" => EgoLuaApiTarget.YgoCompat,
            "edo" or "edopro" => EgoLuaApiTarget.EdoCompat,
            "kcg" => EgoLuaApiTarget.KcgCompat,
            _ => null
        };
        if (target is null || string.IsNullOrWhiteSpace(input) || !input.EndsWith(".ers", StringComparison.OrdinalIgnoreCase))
        {
            log.LogError("用法：export-ocg Input=c123.ers [Code=123] [Target=ygo|edo|kcg] [Components=common.ers] [Output=c123.lua] [Overwrite=true]");
            return 2;
        }

        string stem = Path.GetFileNameWithoutExtension(input);
        if (!uint.TryParse(config.GetString("Code") ?? (stem.StartsWith('c') ? stem[1..] : stem), out uint code) || code == 0)
        {
            log.LogError("请通过 Code=数字 指定卡密，或使用 c数字.ers 文件名。");
            return 2;
        }

        string output = config.GetString("Output") ?? Path.Combine(Path.GetDirectoryName(input) ?? "", $"c{code}.lua");
        if (!output.EndsWith(".lua", StringComparison.OrdinalIgnoreCase))
        {
            log.LogError("Output 必须指定 .lua 文件。");
            return 2;
        }

        try
        {
            string source = File.ReadAllText(input);
            if (config.GetString("Components") is { Length: > 0 } library)
            {
                // 只接受宿主显式提供的源文件。编译器将组件和卡片作为同一份静态声明解析。
                source = File.ReadAllText(library) + "\n" + source;
            }
            var report = EgoScriptMigrator.ExportPureLua(source, target.Value, new() { TargetCardCode = code });
            foreach (string warning in report.Warnings)
                log.LogWarning("{Warning}", warning);
            if (!report.Success)
            {
                log.LogError("{Input} 导出失败。{Diagnostics}", input, string.Join(Environment.NewLine, report.Diagnostics));
                return 1;
            }

            string path = Path.GetFullPath(output);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string temp = path + $".{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllText(temp, report.OutputCode);
                File.Move(temp, path, config.GetBool("Overwrite"));
            }
            finally
            {
                File.Delete(temp);
            }
            log.LogInformation("已导出 {Target} 卡片脚本 {Output}", target, path);
            return 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or FormatException)
        {
            log.LogError("无法导出 {Input}，{Reason}", input, ex.Message);
            return 1;
        }
    }
}
