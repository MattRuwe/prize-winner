using System.Text.RegularExpressions;
using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;
using PickAName.UI.Components.Looks;

namespace PickAName.Tests.Architecture;

/// <summary>
/// CAP-07-BR-01, BR-03: every look a host can pick has all its parts (more-looks plan B1; docs/dev/adding-a-look.md): a
/// <see cref="LookParts"/> with a label and winner's words, a picture, a stylesheet, a shape for the name board, and a
/// line in the browser tests' and the load test's lists. Classic's styles are the variables on <c>:root</c> in
/// <c>app.css</c>, and it has no board. Every other look's block sets each of those colors and fonts itself, and the ones
/// <c>looks.css</c> uses; one left out would show in Classic's navy, or not at all (session-looks plan A2).
/// <c>--pan-rail</c> belongs to the enlarged QR view (CAP-03-BR-14), so no look sets it. The files every look shares name
/// no look, so a new one changes none of them.
/// </summary>
[TestClass]
public partial class LookStylesGuardTests
{
    private const string QrViewsOwn = "--pan-rail";

    private const string WebRoot = "src/PickAName.UI/wwwroot/";

    /// <summary>What every look shares. "classic" is in both: it is the look they leave alone.</summary>
    private static readonly string[] Shared = ["css/looks.css", "js/nameboard.js", "js/confetti.js"];

    /// <summary>Lists in projects that can't see <see cref="SessionLook"/>.</summary>
    private static readonly string[] Lists = ["tests/PickAName.E2ETests/PageObjects/Looks.cs", "tools/load/PickAName.LoadTest/Program.cs"];

    /// <summary>MudBlazor works these out from a color on the server, so a look has to set them itself.</summary>
    private static readonly string[] MudBlazor =
        new[] { "primary", "secondary", "warning", "error", "info" }
            .SelectMany(color => new[] { "", "-rgb", "-text", "-darken", "-lighten", "-hover" }.Select(part => $"--mud-palette-{color}{part}"))
            .Concat(["--mud-palette-surface", "--mud-palette-background", "--mud-palette-text-primary", "--mud-palette-text-secondary"])
            .ToArray();

    [GeneratedRegex(@"(--[a-z0-9-]+)\s*:")]
    private static partial Regex Variable();

    // One of the look's own variables, used with nothing to fall back on.
    [GeneratedRegex(@"var\((--(?:pan-[a-z-]+|newest-[a-z]+|label-(?:[a-z]+|\d)|confetti-\d))\)")]
    private static partial Regex Needed();

    [TestMethod]
    public void EveryLookHasAllItsParts()
    {
        var looks = Enum.GetValues<SessionLook>();
        var classics = VariablesIn(Block(ReadWeb("app.css")!, ":root")!);
        var shared = Needed().Matches(WithoutComments(ReadWeb("css/looks.css")!)).Select(m => m.Groups[1].Value).ToArray();
        string[] required = [.. classics.Concat(shared).Concat(MudBlazor).Distinct()];

        Assert.IsGreaterThanOrEqualTo(5, looks.Length, "Too few looks checked; has SessionLook moved?");
        Assert.IsGreaterThanOrEqualTo(15, classics.Length, "Too few variables on :root in app.css; has Classic moved?");
        Assert.IsGreaterThanOrEqualTo(20, shared.Distinct().Count(), "Too few variables used in looks.css.");

        var problems = new List<string>();
        foreach (var look in looks)
        {
            var parts = LookRegistry.All.SingleOrDefault(p => p.Look == look);
            if (parts is null)
            {
                problems.Add($"{look}: no {look}Look.razor in src/PickAName.UI/Components/Looks");
                continue;
            }

            if (string.IsNullOrWhiteSpace(parts.Label)) problems.Add($"{look}: no label");
            if (parts.StillScene(SampleNames.Draw()) is null) problems.Add($"{look}: no still scene");
            if (look != SessionLook.Classic && parts.WinnerWords is null) problems.Add($"{look}: no words for the winner's card");
            if (ReadWeb(parts.Picture) is null) problems.Add($"{look}: no picture at wwwroot/{parts.Picture}");
            problems.AddRange(Lists.Where(l => !Read(l)!.Contains($"\"{parts.Attribute}\"")).Select(l => $"{look}: not in {l}"));
            if (look != SessionLook.Classic) problems.AddRange(Problems(parts.Attribute, ReadWeb, required));
        }

        Assert.IsEmpty(problems, "See docs/dev/adding-a-look.md:\n" + string.Join("\n", problems));
    }

    // A look's stylesheet and board shape, and what the other files say about it, as a function of the files.
    [TestMethod]
    public void TheGuardCatchesEachMissingPart()
    {
        var files = new Dictionary<string, string>
        {
            ["css/looks.css"] = ".look { color: var(--pan-ink); } [data-look=\"named\"] .sky { color: red; } /* not \"whole\" */",
            ["css/looks/whole.css"] = "body:has([data-look=\"whole\"]) { --pan-paper: #fff; --pan-ink: #000; }",
            ["js/looks/whole.js"] = "window.nameboard.shapes['whole'] = {};",
            ["css/looks/half.css"] = "body:has([data-look=\"half\"]) { --pan-paper: #fff; /* --pan-ink: #000; */ }",
            ["js/looks/half.js"] = "window.nameboard.shapes['whole'] = {};",
            ["css/looks/wide.css"] = "body:has([data-look=\"wide\"]) { --pan-paper: #fff; --pan-ink: #000; --pan-rail: 30rem; }",
            ["js/looks/wide.js"] = "window.nameboard.shapes['wide'] = {};",
            ["css/looks/unstyled.css"] = "[data-look=\"unstyled\"] .sky { color: red; }",
            ["js/looks/unstyled.js"] = "window.nameboard.shapes['unstyled'] = {};",
            ["css/looks/named.css"] = "body:has([data-look=\"named\"]) { --pan-paper: #fff; --pan-ink: #000; }",
            ["js/looks/named.js"] = "window.nameboard.shapes['named'] = {};",
        };

        var problems = new[] { "whole", "half", "wide", "unstyled", "named", "nothing" }
            .SelectMany(look => Problems(look, files.GetValueOrDefault, ["--pan-paper", "--pan-ink", "--pan-rail"]));

        CollectionAssert.AreEqual(new[]
        {
            "half: its block doesn't set --pan-ink",
            "half: js/looks/half.js doesn't set window.nameboard.shapes['half']",
            "wide: its block sets --pan-rail, which only the enlarged QR view may change",
            "unstyled: no body:has([data-look=\"unstyled\"]) { ... } block in css/looks/unstyled.css",
            "named: css/looks.css names it, and every look shares that file",
            "nothing: no css/looks/nothing.css",
            "nothing: no js/looks/nothing.js",
        }, problems.ToArray());
    }

    internal static IEnumerable<string> Problems(string look, Func<string, string?> read, string[] required)
    {
        var selector = $"body:has([data-look=\"{look}\"])";
        if (read($"css/looks/{look}.css") is not { } css)
        {
            yield return $"{look}: no css/looks/{look}.css";
        }
        else if (Block(css, selector) is not { } block)
        {
            yield return $"{look}: no {selector} {{ ... }} block in css/looks/{look}.css";
        }
        else
        {
            var set = VariablesIn(block);
            foreach (var missing in required.Where(v => v != QrViewsOwn).Except(set)) yield return $"{look}: its block doesn't set {missing}";
            if (set.Contains(QrViewsOwn)) yield return $"{look}: its block sets {QrViewsOwn}, which only the enlarged QR view may change";
        }

        if (read($"js/looks/{look}.js") is not { } js)
        {
            yield return $"{look}: no js/looks/{look}.js";
        }
        else if (!js.Contains($"window.nameboard.shapes['{look}'] ="))
        {
            yield return $"{look}: js/looks/{look}.js doesn't set window.nameboard.shapes['{look}']";
        }

        foreach (var file in Shared.Where(f => read(f) is { } text && Regex.IsMatch(WithoutComments(text), $"[\"']{look}[\"']")))
        {
            yield return $"{look}: {file} names it, and every look shares that file";
        }
    }

    /// <summary>What is between the braces of the rule with exactly this selector, comments left out.</summary>
    private static string? Block(string css, string selector)
    {
        var rule = Regex.Match(WithoutComments(css), @"(?:^|\})\s*" + Regex.Escape(selector) + @"\s*\{([^}]*)\}");
        return rule.Success ? rule.Groups[1].Value : null;
    }

    private static string WithoutComments(string text) => Regex.Replace(text, @"/\*.*?\*/", "", RegexOptions.Singleline);

    private static string[] VariablesIn(string block) =>
        Variable().Matches(block).Select(m => m.Groups[1].Value).Distinct().ToArray();

    private static string? ReadWeb(string file) => Read(WebRoot + file);

    private static string? Read(string file) =>
        Path.Combine(RepoRoot.Path, file) is var path && File.Exists(path) ? File.ReadAllText(path) : null;
}
