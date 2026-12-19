using System.Xml.Linq;
using Xunit;

namespace YGOProSharp.Architecture.Tests;

public sealed class ModuleDependencyAndBloatTests
{
    private static readonly IReadOnlyDictionary<string, HashSet<string>> AllowedProjectEdges =
        new Dictionary<string, HashSet<string>>(StringComparer.Ordinal)
        {
            ["YGOProSharp.Contracts"] = [],
            ["YGOProSharp.Protocol"] = ["YGOProSharp.Contracts"],
            ["YGOProSharp.Data"] = ["YGOProSharp.Contracts"],
            ["YGOProSharp.Engines.Native"] = ["YGOProSharp.Contracts", "YGOProSharp.Protocol"],
            ["YGOProSharp.Engines.Managed"] = ["YGOProSharp.Contracts", "YGOProSharp.Protocol"],
            ["YGOProSharp.RoomServer"] = ["YGOProSharp.Contracts", "YGOProSharp.Protocol", "YGOProSharp.Data"],
            ["YGOProSharp.Bot"] = ["YGOProSharp.Contracts", "YGOProSharp.Protocol", "YGOProSharp.Data"],
            ["YGOProSharp.Host"] =
            [
                "YGOProSharp.Contracts",
                "YGOProSharp.Protocol",
                "YGOProSharp.Data",
                "YGOProSharp.Engines.Native",
                "YGOProSharp.Engines.Managed",
                "YGOProSharp.RoomServer",
                "YGOProSharp.Bot",
            ],
        };

    private static readonly string[] ForbiddenPackagePrefixes =
    [
        "Microsoft.EntityFrameworkCore",
        "Npgsql",
        "StackExchange.Redis",
        "Microsoft.Extensions.Caching.Hybrid",
        "Konscious.Security.Cryptography",
        "OpenAI",
        "Anthropic",
        "Google.GenAI",
        "Google_GenerativeAI",
        "Microsoft.SemanticKernel",
        "OllamaSharp",
    ];

    [Fact]
    public void SrcModules_MustStrictlyMatchApprovedSevenModuleDag()
    {
        string srcRoot = Path.Combine(RepoWorkspaceLocator.FindRepositoryRoot(), "src");
        string[] csprojs = Directory.GetFiles(srcRoot, "*.csproj", SearchOption.AllDirectories);

        var discoveredNames = csprojs
            .Select(p => Path.GetFileNameWithoutExtension(p))
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            AllowedProjectEdges.Keys.OrderBy(k => k, StringComparer.Ordinal),
            discoveredNames);

        foreach (string csproj in csprojs)
        {
            string projectName = Path.GetFileNameWithoutExtension(csproj);
            XDocument doc = XDocument.Load(csproj);
            HashSet<string> allowedTargets = AllowedProjectEdges[projectName];

            foreach (XElement projectRef in doc.Descendants("ProjectReference"))
            {
                string include = (string?)projectRef.Attribute("Include") ?? string.Empty;
                string refName = Path.GetFileNameWithoutExtension(include.Replace('\\', '/'));
                Assert.True(
                    allowedTargets.Contains(refName),
                    $"Forbidden DAG edge: {projectName} -> {refName} (allowed: [{string.Join(", ", allowedTargets)}]).");
            }
        }
    }

    [Fact]
    public void SrcModules_MustExcludeHeavyOperationalBloatAndIsolateSqliteAndUnsafe()
    {
        string srcRoot = Path.Combine(RepoWorkspaceLocator.FindRepositoryRoot(), "src");
        foreach (string csproj in Directory.GetFiles(srcRoot, "*.csproj", SearchOption.AllDirectories))
        {
            string projectName = Path.GetFileNameWithoutExtension(csproj);
            XDocument doc = XDocument.Load(csproj);

            foreach (XElement pkgRef in doc.Descendants("PackageReference"))
            {
                string pkg = (string?)pkgRef.Attribute("Include") ?? string.Empty;
                foreach (string forbidden in ForbiddenPackagePrefixes)
                {
                    Assert.False(
                        pkg.StartsWith(forbidden, StringComparison.OrdinalIgnoreCase),
                        $"Forbidden bloat/LLM dependency '{pkg}' found in {projectName}.");
                }

                if (pkg.Equals("Microsoft.Data.Sqlite", StringComparison.OrdinalIgnoreCase))
                {
                    Assert.Equal("YGOProSharp.Data", projectName);
                }
            }

            bool allowsUnsafe = doc.Descendants("AllowUnsafeBlocks")
                .Any(e => string.Equals(e.Value.Trim(), "true", StringComparison.OrdinalIgnoreCase));
            if (allowsUnsafe)
            {
                Assert.Equal("YGOProSharp.Engines.Native", projectName);
            }

            foreach (XElement element in doc.Descendants())
            {
                string? packagePath = (string?)element.Attribute("PackagePath");
                if (!string.IsNullOrEmpty(packagePath))
                {
                    Assert.DoesNotContain("\\", packagePath, StringComparison.Ordinal);
                }
            }
        }
    }

    [Fact]
    public void LegacyArchive_MustPreserveIsolatedProjectsRequiredByDownstreamEgoPro()
    {
        string repoRoot = RepoWorkspaceLocator.FindRepositoryRoot();
        string legacyRoot = Path.Combine(repoRoot, "legacy");
        Assert.True(File.Exists(Path.Combine(legacyRoot, "Directory.Build.props")), "Missing legacy/Directory.Build.props isolation barrier.");

        string[] egoProRequiredProjects =
        [
            "YGOProSharp.Core",
            "YGOProSharp.Protocol",
            "YGOProSharp.NativeApi",
            "YGOProSharp.Native",
            "YGOProSharp.Server",
            "YGOProSharp.WindBot",
            "YGOProSharp.AgentBridge",
        ];

        foreach (string legacyProject in egoProRequiredProjects)
        {
            string csproj = Path.Combine(legacyRoot, legacyProject, $"{legacyProject}.csproj");
            Assert.True(File.Exists(csproj), $"Missing legacy project required by downstream EgoPro: {csproj}");
        }
    }
}
