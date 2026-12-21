using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using TemplateApp.Shared.Constants;
using TemplateApp.Tests.TestHelpers;

namespace TemplateApp.Tests.Architecture;

/// <summary>
/// Who can open each page, computed from the compiled app and compared with a checked-in snapshot
/// (Fixtures/route-authorization.json).
///
/// <para>
/// Almost no test asserts that anyone is <em>refused</em> anywhere, so a check widened by one
/// keystroke opens a page to the wrong people and the suite stays green. This makes every change to
/// who can open what show up in review as a diff to the snapshot. When the change is intended,
/// regenerate it: <c>UPDATE_SNAPSHOTS=1 dotnet test --filter RouteAuthorizationSnapshotTests</c>.
/// </para>
/// </summary>
[TestClass]
public class RouteAuthorizationSnapshotTests
{
    private const string Anonymous = "*anonymous*";
    private const string Undecided = "*UNDECIDED*";

    private static string SnapshotPath => Path.Combine(RepoRoot.Path, "tests", "TemplateApp.Tests", "Fixtures", "route-authorization.json");

    [TestMethod]
    public void WhoCanOpenEachPageMatchesTheSnapshot()
    {
        var current = Compute(typeof(Program).Assembly);
        Assert.IsGreaterThanOrEqualTo(5, current.Count, "Too few routed pages found; is the guard reading the web app?");

        var json = JsonSerializer.Serialize(current, new JsonSerializerOptions { WriteIndented = true }) + "\n";
        if (Environment.GetEnvironmentVariable("UPDATE_SNAPSHOTS") == "1")
        {
            File.WriteAllText(SnapshotPath, json);
            return;
        }

        Assert.IsTrue(File.Exists(SnapshotPath), $"No snapshot at {SnapshotPath}. Create it with UPDATE_SNAPSHOTS=1.");
        Assert.AreEqual(File.ReadAllText(SnapshotPath).ReplaceLineEndings("\n"), json,
            "Who can open a page changed. If that is intended, regenerate the snapshot with UPDATE_SNAPSHOTS=1 and review the diff.");
    }

    [TestMethod]
    public void AC_02_07_EveryPageDecidesWhoMayOpenIt()
    {
        // CAP-02-BR-06: a page names a permission or says it is public. Forgetting is not an answer.
        var undecided = Compute(typeof(Program).Assembly).Where(r => r.Value.Contains(Undecided)).Select(r => r.Key).ToList();
        Assert.IsEmpty(undecided, "Add [Authorize(Policy = Permissions.X)] or [AllowAnonymous] to:\n" + string.Join("\n", undecided));
    }

    [TestMethod]
    public void TheGuardCatchesAPageThatDecidesNothing()
    {
        var routes = Compute(typeof(PlantedPage).Assembly);
        CollectionAssert.AreEqual(new[] { Undecided }, routes["/planted-undecided"]);
        CollectionAssert.AreEqual(new[] { Roles.Administrator }, routes["/planted-admin"]);
    }

    /// <summary>Every routed component, with the built-in roles that can open it.</summary>
    internal static SortedDictionary<string, List<string>> Compute(Assembly assembly)
    {
        var result = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var type in assembly.GetTypes().Where(t => typeof(IComponent).IsAssignableFrom(t) && !t.IsAbstract))
        {
            foreach (var route in type.GetCustomAttributes<RouteAttribute>())
            {
                var authorize = type.GetCustomAttributes<AuthorizeAttribute>().ToList();
                result[route.Template] =
                    type.GetCustomAttribute<AllowAnonymousAttribute>() is not null ? [Anonymous]
                    : authorize.Count == 0 ? [Undecided]
                    : Roles.All.Where(role => authorize.All(a => Grants(role, a))).Order(StringComparer.Ordinal).ToList();
            }
        }
        return result;
    }

    private static bool Grants(string role, AuthorizeAttribute attribute)
    {
        if (attribute.Roles is { } roles && !roles.Split(',').Select(r => r.Trim()).Contains(role))
        {
            return false;
        }
        return attribute.Policy is null || Permissions.GrantedBy([role]).Contains(attribute.Policy);
    }
}

[Route("/planted-undecided")]
internal sealed class PlantedPage : ComponentBase;

[Route("/planted-admin")]
[Authorize(Policy = Permissions.UsersManage)]
internal sealed class PlantedAdminPage : ComponentBase;
