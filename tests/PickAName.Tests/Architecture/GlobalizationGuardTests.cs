using System.Text.RegularExpressions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Architecture;

/// <summary>
/// Entrant names are normalized and case-folded (CAP-04-CALC-01, CAP-04 plan A3), which needs ICU.
/// Invariant globalization mode, or a base image without ICU (Alpine, plain chiseled), would make the
/// comparison quietly wrong or throw, so no project, build file or image may turn it on (pre-build
/// review m4). Chiseled images with ICU (<c>-extra</c>) are allowed.
/// </summary>
[TestClass]
public partial class GlobalizationGuardTests
{
    [GeneratedRegex(@"InvariantGlobalization|DOTNET_SYSTEM_GLOBALIZATION_INVARIANT", RegexOptions.IgnoreCase)]
    private static partial Regex InvariantSwitch();

    [GeneratedRegex(@"^\s*FROM\s+(?:--\S+\s+)*(?<image>\S+)", RegexOptions.IgnoreCase)]
    private static partial Regex FromLine();

    [TestMethod]
    public void NoProjectRunsInvariantGlobalization()
    {
        var projects = new[] { "src", "tests", "tools" }
            .SelectMany(d => RepoRoot.SourceFiles(d, "*.csproj"))
            .ToList();
        var buildFiles = new[] { "Directory.Build.props", "Directory.Build.targets" }
            .Select(f => Path.Combine(RepoRoot.Path, f))
            .Where(File.Exists)
            .ToList();
        var dockerfiles = new[] { "src", "tools" }
            .SelectMany(d => RepoRoot.SourceFiles(d, "Dockerfile*"))
            .ToList();

        // Scan floor: every project, both build files and the web app's Dockerfile.
        Assert.IsGreaterThanOrEqualTo(6, projects.Count, "Too few projects scanned; has the layout changed?");
        Assert.HasCount(2, buildFiles, "Directory.Build.props and .targets");
        CollectionAssert.Contains(dockerfiles.Select(RepoRoot.Relative).ToList(), "src/PickAName.UI/Dockerfile");

        var offenders = projects.Concat(buildFiles).Concat(dockerfiles)
            .SelectMany(f => Scan(RepoRoot.Relative(f), File.ReadAllLines(f)))
            .ToList();
        Assert.IsEmpty(offenders, "Invariant globalization or an image without ICU:\n" + string.Join("\n", offenders));
    }

    [TestMethod]
    public void TheGuardCatchesIt()
    {
        var offenders = Scan("planted",
        [
            "<InvariantGlobalization>true</InvariantGlobalization>",
            "ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1",
            "FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS final",
            "FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled",
            "FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra AS final",
            "FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final",
            "FROM --platform=linux/amd64 mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build",
        ]);

        Assert.HasCount(5, offenders);
        Assert.IsFalse(offenders.Any(o => o.Contains("chiseled-extra")), "chiseled-extra carries ICU");
        Assert.IsFalse(offenders.Any(o => o.EndsWith("aspnet:10.0 AS final")), "the full image carries ICU");
    }

    internal static IEnumerable<string> Scan(string relative, string[] lines) =>
        lines.Select((line, i) => (line, i))
            .Where(x => InvariantSwitch().IsMatch(x.line) || IsImageWithoutIcu(x.line))
            .Select(x => $"{relative}:{x.i + 1}: {x.line.Trim()}");

    private static bool IsImageWithoutIcu(string line)
    {
        var match = FromLine().Match(line);
        if (!match.Success)
        {
            return false;
        }

        var image = match.Groups["image"].Value.ToLowerInvariant();
        var tag = image.Contains(':') ? image[(image.LastIndexOf(':') + 1)..] : "";
        return tag.Contains("alpine") || (tag.Contains("chiseled") && !tag.Contains("chiseled-extra"));
    }
}
