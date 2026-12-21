using System.Text.RegularExpressions;
using TemplateApp.Tests.TestHelpers;

namespace TemplateApp.Tests.Architecture;

/// <summary>
/// Nothing renders raw HTML. Razor escapes every <c>@value</c>; a <c>MarkupString</c> turns that off,
/// so text a person typed (a name, a note) becomes script running in an administrator's session.
/// If a page truly needs to render markup, sanitize it in one reviewed place and add that file to
/// <see cref="Allowed"/> with the reason.
/// </summary>
[TestClass]
public partial class HtmlEscapingGuardTests
{
    private static readonly Dictionary<string, string> Allowed = new();

    [GeneratedRegex(@"\bMarkupString\b|\bAddMarkupContent\b|@\(\(MarkupString\)")]
    private static partial Regex RawHtml();

    [TestMethod]
    public void NoPageRendersRawHtml()
    {
        var files = RepoRoot.SourceFiles("src/TemplateApp.UI", "*.razor")
            .Concat(RepoRoot.SourceFiles("src/TemplateApp.UI", "*.cs"))
            .Where(f => !Allowed.ContainsKey(RepoRoot.Relative(f)))
            .ToList();

        Assert.IsGreaterThanOrEqualTo(10, files.Count, "Too few files scanned; has the layout changed?");
        var offenders = files.SelectMany(f => Scan(RepoRoot.Relative(f), File.ReadAllLines(f))).ToList();
        Assert.IsEmpty(offenders, "Raw HTML rendering:\n" + string.Join("\n", offenders));
    }

    [TestMethod]
    public void TheGuardCatchesRawHtml()
    {
        var offenders = Scan("planted.razor",
        [
            "<p>@customer.Name</p>",
            "<p>@((MarkupString)customer.Notes)</p>",
            "@code { private MarkupString _html; }",
        ]);
        Assert.HasCount(2, offenders);
    }

    internal static IEnumerable<string> Scan(string relative, string[] lines) =>
        lines.Select((line, i) => (line, i))
            .Where(x => RawHtml().IsMatch(x.line))
            .Select(x => $"{relative}:{x.i + 1}: {x.line.Trim()}");
}
