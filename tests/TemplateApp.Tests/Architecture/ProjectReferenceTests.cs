using System.Xml.Linq;
using TemplateApp.Core.Data;
using TemplateApp.Tests.TestHelpers;

namespace TemplateApp.Tests.Architecture;

/// <summary>
/// PR-ARCH-01 and PR-ARCH-09: dependencies point one way. <c>Shared</c> references nothing,
/// <c>Core</c> references only <c>Shared</c> and nothing web-shaped, and no project references
/// <c>UI</c>. Every host other than the web app (background jobs, anything added later) references
/// Core, so a business rule that lands in UI, or a web type that leaks into Core, is a rule those
/// hosts can't reach or can't load. The AppHost is exempt: it references every project to run it,
/// not to call it.
/// </summary>
[TestClass]
public class ProjectReferenceTests
{
    /// <summary>Packages that make a project web-shaped. Identity's EF stores are not on the list: they
    /// hold users and roles and need no web host.</summary>
    private static readonly string[] WebPackagePrefixes =
    [
        "MudBlazor",
        "Microsoft.AspNetCore.Components",
        "Microsoft.AspNetCore.Mvc",
        "Microsoft.AspNetCore.Http",
        "ModelContextProtocol",
        "Aspire.Hosting",
    ];

    /// <summary>Assemblies that, referenced from Core's compiled output, mean a web type got in.</summary>
    private static readonly string[] WebAssemblyPrefixes =
    [
        "TemplateApp.UI",
        "MudBlazor",
        "Microsoft.AspNetCore.Components",
        "Microsoft.AspNetCore.Mvc",
        "Microsoft.AspNetCore.Http",
        "Microsoft.JSInterop",
    ];

    [TestMethod]
    public void ProjectReferencesPointOneWay()
    {
        var projects = RepoRoot.SourceFiles("src", "*.csproj")
            .Select(f => (Name: Path.GetFileNameWithoutExtension(f), Xml: File.ReadAllText(f)))
            .ToList();

        Assert.IsGreaterThanOrEqualTo(5, projects.Count, "Too few projects scanned; has the layout changed?");
        Assert.IsTrue(projects.Any(p => p.Name == "TemplateApp.Core"), "TemplateApp.Core.csproj wasn't found.");

        var offenders = projects.SelectMany(p => Check(p.Name, p.Xml)).ToList();
        Assert.IsEmpty(offenders, "Dependency direction broken (PR-ARCH-09):\n" + string.Join("\n", offenders));
    }

    [TestMethod]
    public void CoreLoadsNoWebAssembly()
    {
        var referenced = typeof(AppDbContext).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? "")
            .ToList();

        Assert.IsGreaterThanOrEqualTo(3, referenced.Count, "Core's referenced assemblies look empty; is this the right assembly?");
        var web = referenced.Where(n => WebAssemblyPrefixes.Any(p => n.StartsWith(p, StringComparison.Ordinal))).ToList();
        Assert.IsEmpty(web, "TemplateApp.Core references web assemblies (PR-ARCH-01): " + string.Join(", ", web));
    }

    [TestMethod]
    public void TheGuardCatchesBadReferences()
    {
        const string coreWithWeb = """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <ProjectReference Include="..\TemplateApp.Shared\TemplateApp.Shared.csproj" />
                <ProjectReference Include="..\TemplateApp.UI\TemplateApp.UI.csproj" />
                <PackageReference Include="MudBlazor" />
                <PackageReference Include="Microsoft.AspNetCore.Identity.EntityFrameworkCore" />
                <FrameworkReference Include="Microsoft.AspNetCore.App" />
              </ItemGroup>
            </Project>
            """;
        const string sharedWithReference = """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <ProjectReference Include="..\TemplateApp.Core\TemplateApp.Core.csproj" />
              </ItemGroup>
            </Project>
            """;
        const string appHost = """
            <Project Sdk="Aspire.AppHost.Sdk/13.2.1">
              <ItemGroup>
                <ProjectReference Include="..\TemplateApp.UI\TemplateApp.UI.csproj" />
              </ItemGroup>
            </Project>
            """;

        // Core: references UI, references a project other than Shared (UI again), a web package, the
        // web framework. The Identity stores package is allowed.
        Assert.HasCount(4, Check("TemplateApp.Core", coreWithWeb).ToList());
        Assert.HasCount(1, Check("TemplateApp.Shared", sharedWithReference).ToList());
        Assert.IsEmpty(Check("TemplateApp.AppHost", appHost).ToList());
    }

    internal static IEnumerable<string> Check(string project, string csprojXml)
    {
        var doc = XDocument.Parse(csprojXml);
        string Include(XElement e) => (string?)e.Attribute("Include") ?? "";
        var projectRefs = doc.Descendants("ProjectReference")
            .Select(e => Path.GetFileNameWithoutExtension(Include(e).Replace('\\', '/')))
            .ToList();
        var packages = doc.Descendants("PackageReference").Select(Include).ToList();
        var frameworks = doc.Descendants("FrameworkReference").Select(Include).ToList();

        if (project.EndsWith(".AppHost", StringComparison.Ordinal))
        {
            yield break;
        }

        foreach (var r in projectRefs.Where(r => r.EndsWith(".UI", StringComparison.Ordinal)))
        {
            yield return $"{project} references {r}; nothing may reference the web app";
        }

        if (project.EndsWith(".Shared", StringComparison.Ordinal))
        {
            foreach (var r in projectRefs)
            {
                yield return $"{project} references {r}; Shared references nothing";
            }
        }

        if (project.EndsWith(".Core", StringComparison.Ordinal))
        {
            foreach (var r in projectRefs.Where(r => !r.EndsWith(".Shared", StringComparison.Ordinal)))
            {
                yield return $"{project} references {r}; Core references only Shared";
            }

            foreach (var p in packages.Where(p => WebPackagePrefixes.Any(w => p.StartsWith(w, StringComparison.Ordinal))))
            {
                yield return $"{project} references the web package {p}; it belongs in UI";
            }

            foreach (var f in frameworks.Where(f => f == "Microsoft.AspNetCore.App"))
            {
                yield return $"{project} references the {f} framework; Core must load without a web host";
            }
        }
    }
}
