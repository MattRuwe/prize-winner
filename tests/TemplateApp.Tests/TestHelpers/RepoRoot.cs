namespace TemplateApp.Tests.TestHelpers;

public static class RepoRoot
{
    private static readonly Lazy<string> Root = new(() =>
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(System.IO.Path.Combine(dir.FullName, "TemplateApp.slnx")))
        {
            dir = dir.Parent;
        }
        Assert.IsNotNull(dir, "Could not find the repository root (no TemplateApp.slnx above the test output).");
        return dir.FullName;
    });

    public static string Path => Root.Value;

    public static string Relative(string fullPath) =>
        System.IO.Path.GetRelativePath(Root.Value, fullPath).Replace('\\', '/');

    /// <summary>Every source file of a kind under <paramref name="relativeDirectory"/>, without build output.</summary>
    public static IEnumerable<string> SourceFiles(string relativeDirectory, string pattern)
    {
        var dir = System.IO.Path.Combine(Root.Value, relativeDirectory);
        if (!Directory.Exists(dir))
        {
            yield break;
        }

        foreach (var file in Directory.EnumerateFiles(dir, pattern, SearchOption.AllDirectories))
        {
            var relative = Relative(file);
            if (!relative.Contains("/bin/") && !relative.Contains("/obj/"))
            {
                yield return file;
            }
        }
    }
}
