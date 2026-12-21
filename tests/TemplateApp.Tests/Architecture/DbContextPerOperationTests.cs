using System.Text.RegularExpressions;
using TemplateApp.Tests.TestHelpers;

namespace TemplateApp.Tests.Architecture;

/// <summary>
/// Keeps services off a shared DbContext.
///
/// <para>
/// Blazor Server gives every scoped service on a circuit the same instance for the circuit's whole
/// life, and it does not serialize async event handlers. While one handler awaits something slow,
/// the next click lands on the same context, EF's concurrency detector throws "a second operation
/// was started on this context instance", and the circuit dies: every button afterward does
/// nothing. Unit tests cannot see it (they are single-threaded), and it only shows up under real use.
/// </para>
///
/// <para>
/// The fix is structural: a service takes <c>IDbContextFactory&lt;AppDbContext&gt;</c> and opens one
/// context per public operation. Private helpers take the operation's context as a parameter, so
/// one operation stays atomic. A source scan, because the thing to forbid is the authoring pattern.
/// docs/dev/data-access.md has the rules.
/// </para>
/// </summary>
[TestClass]
public partial class DbContextPerOperationTests
{
    /// <summary>Files that may hold or take a context, each for a reason that does not generalize.</summary>
    private static readonly Dictionary<string, string> Allowed = new()
    {
        ["src/TemplateApp.Core/Data/AppDbContext.cs"] = "the context itself",
        ["src/TemplateApp.Core/Data/DesignTimeDbContextFactory.cs"] = "builds a context for EF's tooling; consumes none",
        ["src/TemplateApp.Core/Data/TenantDbContextFactory.cs"] = "builds contexts; consumes none",
        ["src/TemplateApp.Core/Data/TestDataReset.cs"] = "a static step run inside the E2E reset's own operation",
    };

    private static readonly string[] ScannedProjects = ["src/TemplateApp.Core", "src/TemplateApp.UI", "src/TemplateApp.Functions"];

    [GeneratedRegex(@"^\s*(?:(?:private|protected|internal|public|static|readonly)\s+)*AppDbContext\s+_?\w+\s*[;=]")]
    private static partial Regex HeldField();

    [GeneratedRegex(@"(?<![<\w])AppDbContext\s+\w+\s*[,)=]")]
    private static partial Regex ContextParameter();

    [GeneratedRegex(@"^\s*(?:public\s|(?:(?:public|internal|sealed|static|partial|abstract|file)\s+)*(?:class|record)\s+\w+[^{;]*\()")]
    private static partial Regex SignatureStart();

    [TestMethod]
    public void NoServiceHoldsOrIsHandedAContext()
    {
        var offenders = new List<string>();
        var scanned = 0;

        foreach (var file in ScannedProjects.SelectMany(p => RepoRoot.SourceFiles(p, "*.cs")))
        {
            var relative = RepoRoot.Relative(file);
            if (relative.Contains("/Migrations/") || Allowed.ContainsKey(relative))
            {
                continue;
            }
            scanned++;
            offenders.AddRange(Scan(relative, File.ReadAllLines(file)));
        }

        // A scan that quietly stopped finding files would pass forever.
        Assert.IsGreaterThanOrEqualTo(10, scanned, $"Only {scanned} source files were scanned; has the layout changed?");
        Assert.IsEmpty(offenders,
            "Take IDbContextFactory<AppDbContext> and open one context per public operation " +
            "(docs/dev/data-access.md):\n" + string.Join("\n", offenders));
    }

    [TestMethod]
    public void TheScanCatchesEveryShapeItForbids()
    {
        string[] planted =
        [
            "public sealed class FieldService",
            "{",
            "    private readonly AppDbContext _db;",
            "}",
            "public sealed class PrimaryService(AppDbContext db)",
            "{",
            "}",
            "public sealed class MethodService",
            "{",
            "    public Task SaveAsync(",
            "        AppDbContext context, int id)",
            "    {",
            "    }",
            "    private Task HelperAsync(AppDbContext context) => Task.CompletedTask;",
            "    public sealed class Fine(IDbContextFactory<AppDbContext> contexts) { }",
            "}",
        ];

        var offenders = Scan("planted.cs", planted);

        Assert.HasCount(3, offenders, string.Join("\n", offenders));
        Assert.IsTrue(offenders.Any(o => o.Contains("_db")));
        Assert.IsTrue(offenders.Any(o => o.Contains("PrimaryService")));
        Assert.IsTrue(offenders.Any(o => o.Contains("SaveAsync")), "A wrapped public signature must still be caught.");
    }

    internal static List<string> Scan(string relative, string[] lines)
    {
        var offenders = new List<string>();
        for (var i = 0; i < lines.Length; i++)
        {
            if (HeldField().IsMatch(lines[i]))
            {
                offenders.Add($"{relative}:{i + 1}: holds a context: {lines[i].Trim()}");
                continue;
            }

            if (!SignatureStart().IsMatch(lines[i]))
            {
                continue;
            }

            // Join a wrapped signature up to its body, so a parameter on the next line is seen.
            var signature = lines[i];
            for (var j = i; j < lines.Length - 1 && j < i + 12 && !EndsSignature(lines[j]); j++)
            {
                signature += " " + lines[j + 1].Trim();
            }
            var end = signature.IndexOfAny(['{', ';']);
            var arrow = signature.IndexOf("=>", StringComparison.Ordinal);
            if (arrow >= 0 && (end < 0 || arrow < end)) end = arrow;
            if (end >= 0) signature = signature[..end];

            if (ContextParameter().IsMatch(signature))
            {
                offenders.Add($"{relative}:{i + 1}: takes a context: {signature.Trim()}");
            }
        }
        return offenders;
    }

    private static bool EndsSignature(string line) => line.Contains('{') || line.Contains("=>") || line.Contains(';');
}
