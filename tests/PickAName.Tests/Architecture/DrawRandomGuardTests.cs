using System.Text.RegularExpressions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Architecture;

/// <summary>
/// CAP-05-BR-03, plan A9 (PR-TEST-13): the draw's randomness comes only from IDrawRandom, whose one
/// production implementation is CryptoDrawRandom. <c>System.Random</c> is predictable from its outputs,
/// so nothing in the session engine may use it. <c>RandomNumberGenerator</c> is allowed (SessionIds.cs
/// uses it for session ids, CryptoDrawRandom for draws; pre-build review Phase 3, m6).
/// </summary>
[TestClass]
public partial class DrawRandomGuardTests
{
    [GeneratedRegex(@"\bnew\s+(System\.)?Random\s*\(|\bRandom\.Shared\b|\bSystem\.Random\b|\bRandom\s+\w+\s*[=;,)]")]
    private static partial Regex SystemRandom();

    [TestMethod]
    public void NothingInSessionsUsesSystemRandom()
    {
        var files = RepoRoot.SourceFiles("src/PickAName.Core/Sessions", "*.cs").ToList();

        Assert.IsGreaterThanOrEqualTo(15, files.Count, "Too few files scanned; has src/PickAName.Core/Sessions moved?");
        Assert.IsTrue(files.Any(f => f.EndsWith("CryptoDrawRandom.cs", StringComparison.Ordinal)), "the scan must include CryptoDrawRandom.cs");
        var offenders = files.SelectMany(f => Scan(RepoRoot.Relative(f), File.ReadAllLines(f))).ToList();
        Assert.IsEmpty(offenders,
            "System.Random in the session engine (CAP-05-BR-03, PR-TEST-13). Draws pick through IDrawRandom " +
            "(CryptoDrawRandom); ids use RandomNumberGenerator:\n" + string.Join("\n", offenders));
    }

    [TestMethod]
    public void TheGuardCatchesIt()
    {
        var offenders = Scan("planted.cs",
        [
            "var random = new Random();",
            "var index = Random.Shared.Next(count);",
            "private readonly System.Random _random = new(42);",
            "private static readonly Random Rng = new();",
            "return RandomNumberGenerator.GetInt32(count);",
            "public static string NewSessionId() => RandomNumberGenerator.GetString(Alphabet, Length);",
            "private readonly IDrawRandom _random;",
            "// CAP-05-BR-03: random, uniformly",
        ]);

        CollectionAssert.AreEqual(new[]
        {
            "planted.cs:1: var random = new Random();",
            "planted.cs:2: var index = Random.Shared.Next(count);",
            "planted.cs:3: private readonly System.Random _random = new(42);",
            "planted.cs:4: private static readonly Random Rng = new();",
        }, offenders.ToArray());
    }

    internal static IEnumerable<string> Scan(string relative, string[] lines) =>
        lines.Select((line, i) => (line, i))
            .Where(x => SystemRandom().IsMatch(x.line))
            .Select(x => $"{relative}:{x.i + 1}: {x.line.Trim()}");
}
