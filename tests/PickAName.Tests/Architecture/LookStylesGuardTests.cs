using System.Text.RegularExpressions;
using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;
using PickAName.UI.Components.Sessions;

namespace PickAName.Tests.Architecture;

/// <summary>
/// CAP-07-BR-01, BR-03: every look a host can pick has a label, a picture, a <c>data-look</c> value and styles.
/// Classic's styles are the variables on <c>:root</c> in <c>app.css</c>. Every other look has a block in
/// <c>looks.css</c> that sets each of those colors and fonts itself; one left out would show in Classic's navy
/// (session-looks plan A2). <c>--pan-rail</c> belongs to the enlarged QR view (CAP-03-BR-14), so no look sets it.
/// </summary>
[TestClass]
public partial class LookStylesGuardTests
{
    private const string QrViewsOwn = "--pan-rail";

    /// <summary>MudBlazor works these out from a color on the server, so a look has to set them itself.</summary>
    private static readonly string[] MudBlazor =
        new[] { "primary", "secondary", "warning", "error", "info" }
            .SelectMany(color => new[] { "", "-rgb", "-text", "-darken", "-lighten", "-hover" }.Select(part => $"--mud-palette-{color}{part}"))
            .Concat(["--mud-palette-surface", "--mud-palette-background", "--mud-palette-text-primary", "--mud-palette-text-secondary"])
            .ToArray();

    [GeneratedRegex(@"(--[a-z0-9-]+)\s*:")]
    private static partial Regex Variable();

    [TestMethod]
    public void EveryLookHasALabelAPictureAndStyles()
    {
        var looks = Enum.GetValues<SessionLook>();
        var required = VariablesIn(Block(Read("app.css"), ":root")!);

        Assert.IsGreaterThanOrEqualTo(4, looks.Length, "Too few looks checked; has SessionLook moved?");
        Assert.IsGreaterThanOrEqualTo(15, required.Length, "Too few variables on :root in app.css; has Classic moved?");

        foreach (var look in looks)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(LookNames.Label(look)), $"{look} has no label.");
            Assert.IsTrue(File.Exists(Path.Combine(RepoRoot.Path, "src/PickAName.UI/wwwroot", LookNames.Picture(look))),
                $"{look} has no picture at wwwroot/{LookNames.Picture(look)}.");
        }

        var styled = looks.Where(l => l != SessionLook.Classic).Select(l => LookNames.Attribute(l));
        var problems = Problems(Read("css/looks.css"), styled, [.. required, .. MudBlazor]);
        Assert.IsEmpty(problems, "Fix src/PickAName.UI/wwwroot/css/looks.css:\n" + string.Join("\n", problems));
    }

    [TestMethod]
    public void TheGuardCatchesAMissingBlockAMissingColorAndARailWidth()
    {
        const string css = """
            body:has([data-look="whole"]) { --pan-paper: #fff; --pan-ink: #000; }
            body:has([data-look="half"]) { --pan-paper: #fff; /* --pan-ink: #000; */ }
            body:has([data-look="wide"]) { --pan-paper: #fff; --pan-ink: #000; --pan-rail: 30rem; }
            [data-look="unstyled"] .sky { color: red; }
            """;

        var problems = Problems(css, ["whole", "half", "wide", "unstyled"], ["--pan-paper", "--pan-ink", "--pan-rail"]);

        CollectionAssert.AreEqual(new[]
        {
            "half: its block doesn't set --pan-ink",
            "wide: its block sets --pan-rail, which only the enlarged QR view may change",
            "unstyled: no body:has([data-look=\"unstyled\"]) { ... } block",
        }, problems);
    }

    internal static string[] Problems(string css, IEnumerable<string> looks, string[] required) =>
        looks.SelectMany(look =>
        {
            var selector = $"body:has([data-look=\"{look}\"])";
            if (Block(css, selector) is not { } block)
            {
                return [$"{look}: no {selector} {{ ... }} block"];
            }

            var set = VariablesIn(block);
            var problems = required.Where(v => v != QrViewsOwn).Except(set).Select(v => $"{look}: its block doesn't set {v}");
            return set.Contains(QrViewsOwn)
                ? problems.Append($"{look}: its block sets {QrViewsOwn}, which only the enlarged QR view may change")
                : problems;
        }).ToArray();

    /// <summary>What is between the braces of the rule with exactly this selector, comments left out.</summary>
    private static string? Block(string css, string selector)
    {
        var rule = Regex.Match(Regex.Replace(css, @"/\*.*?\*/", "", RegexOptions.Singleline),
            @"(?:^|\})\s*" + Regex.Escape(selector) + @"\s*\{([^}]*)\}");
        return rule.Success ? rule.Groups[1].Value : null;
    }

    private static string[] VariablesIn(string block) =>
        Variable().Matches(block).Select(m => m.Groups[1].Value).Distinct().ToArray();

    private static string Read(string file) =>
        File.ReadAllText(Path.Combine(RepoRoot.Path, "src/PickAName.UI/wwwroot", file));
}
