using System.Text.RegularExpressions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Architecture;

/// <summary>
/// A2, PR-TEST-12: the web app runs as exactly one replica. Live sessions are held in one process's
/// memory (CAP-03-DEC-09), so a second replica would silently hold half of them. Raising the replica
/// count looks like a harmless scaling fix; this guard says why it isn't.
/// </summary>
[TestClass]
public partial class SingleInstanceTests
{
    private static readonly (string File, string Parameter)[] ReplicaParameters =
    [
        ("infra/main.bicep", "webMaxReplicas"),
        ("infra/modules/web-app.bicep", "maxReplicas"),
    ];

    [TestMethod]
    public void WebAppNeverScalesPastOneReplica()
    {
        var problems = new List<string>();
        foreach (var (relative, parameter) in ReplicaParameters)
        {
            var path = Path.Combine(RepoRoot.Path, relative);
            // Scan floor: a moved or renamed file must fail here, not pass by finding nothing.
            Assert.IsTrue(File.Exists(path), $"{relative} wasn't found; has infra/ moved?");
            problems.AddRange(Check(relative, File.ReadAllText(path), parameter));
        }

        Assert.IsEmpty(problems, "The web app must never run more than one replica (A2, CAP-03-DEC-09):\n" + string.Join("\n", problems));
    }

    [TestMethod]
    public void TheGuardCatchesTwoReplicas()
    {
        const string twoReplicas = """
            @maxValue(1)
            param maxReplicas int = 2
            """;
        const string noCap = """
            @description('Scale out under load.')
            param maxReplicas int = 1
            """;
        const string capOnAnotherParameter = """
            @maxValue(1)
            param minReplicas int = 1

            param maxReplicas int = 1
            """;
        const string highCap = """
            @maxValue(3)
            param maxReplicas int = 1
            """;
        const string good = """
            @description('Never more than 1.')
            @maxValue(1)
            param maxReplicas int = 1
            """;

        Assert.HasCount(1, Check("planted", twoReplicas, "maxReplicas").ToList());
        Assert.HasCount(1, Check("planted", noCap, "maxReplicas").ToList());
        Assert.HasCount(1, Check("planted", capOnAnotherParameter, "maxReplicas").ToList());
        Assert.HasCount(1, Check("planted", highCap, "maxReplicas").ToList());
        Assert.HasCount(1, Check("planted", "param minReplicas int = 1", "maxReplicas").ToList());
        Assert.IsEmpty(Check("planted", good, "maxReplicas").ToList());
    }

    /// <summary>
    /// The parameter must exist, default to at most 1, and carry <c>@maxValue(1)</c> among the
    /// decorators directly above it.
    /// </summary>
    internal static IEnumerable<string> Check(string file, string bicep, string parameter)
    {
        var lines = bicep.Replace("\r\n", "\n").Split('\n');
        var index = Array.FindIndex(lines, l => ParamLine(parameter).IsMatch(l));
        if (index < 0)
        {
            yield return $"{file}: parameter {parameter} wasn't found";
            yield break;
        }

        var match = ParamLine(parameter).Match(lines[index]);
        if (!int.TryParse(match.Groups["value"].Value, out var defaultValue) || defaultValue > 1)
        {
            yield return $"{file}: {parameter} defaults to '{match.Groups["value"].Value}'; it must be 1";
        }

        var hasCap = false;
        for (var i = index - 1; i >= 0 && lines[i].TrimStart().StartsWith('@'); i--)
        {
            hasCap |= MaxValueOne().IsMatch(lines[i]);
        }
        if (!hasCap)
        {
            yield return $"{file}: {parameter} has no @maxValue(1) decorator";
        }
    }

    private static Regex ParamLine(string parameter) =>
        new($@"^\s*param\s+{Regex.Escape(parameter)}\s+int\s*=\s*(?<value>.+?)\s*$");

    [GeneratedRegex(@"^\s*@maxValue\(\s*1\s*\)\s*$")]
    private static partial Regex MaxValueOne();
}
