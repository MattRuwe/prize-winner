using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;

namespace TemplateApp.E2ETests.Fixtures;

/// <summary>
/// Where the app under test is, resolved once per run. Several stacks can run on one machine (one
/// per worktree, more for sharded runs), so the address is never a constant. Highest first:
/// <list type="number">
///   <item><description><c>E2E_BASE_URL</c>: an explicit override, as the shard runner sets.</description></item>
///   <item><description><c>.aspire-instance.json</c> in this worktree, written by tools/run-dev.sh.</description></item>
///   <item><description>Slot 0's port from <c>tools/project.conf</c>.</description></item>
///   <item><description><c>appsettings.E2ETests.json</c>.</description></item>
/// </list>
/// </summary>
public static partial class TestConfig
{
    private static readonly Lazy<IConfiguration> Configuration = new(Build);

    public static string BaseUrl => Configuration.Value["TestConfiguration:BaseUrl"]?.TrimEnd('/')
        ?? throw new InvalidOperationException("No BaseUrl configured.");

    public static bool Headless => Configuration.Value.GetValue("TestConfiguration:Headless", true);

    [GeneratedRegex(@"^\s*UI_PORT_BASE=(\d+)", RegexOptions.Multiline)]
    private static partial Regex UiPortBase();

    private static IConfiguration Build()
    {
        var overrides = new Dictionary<string, string?>();

        if (FindUpward("tools/project.conf") is { } conf && UiPortBase().Match(File.ReadAllText(conf)) is { Success: true } port)
        {
            overrides["TestConfiguration:BaseUrl"] = $"http://localhost:{port.Groups[1].Value}";
        }
        if (ReadInstanceUrl() is { } instanceUrl)
        {
            overrides["TestConfiguration:BaseUrl"] = instanceUrl;
        }
        if (Environment.GetEnvironmentVariable("E2E_BASE_URL") is { Length: > 0 } envUrl)
        {
            overrides["TestConfiguration:BaseUrl"] = envUrl;
        }
        if (Environment.GetEnvironmentVariable("E2E_HEADLESS") is { Length: > 0 } headless)
        {
            overrides["TestConfiguration:Headless"] = headless;
        }

        return new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.E2ETests.json", optional: false)
            .AddInMemoryCollection(overrides)
            .Build();
    }

    private static string? ReadInstanceUrl()
    {
        if (FindUpward(".aspire-instance.json") is not { } file)
        {
            return null;
        }
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            return doc.RootElement.TryGetProperty("uiUrl", out var url) ? url.GetString() : null;
        }
        catch (JsonException)
        {
            // Half-written while the stack starts; fall back rather than fail the run.
            return null;
        }
    }

    /// <summary>Walks up from the test binary, so a worktree's tests find that worktree's files.</summary>
    private static string? FindUpward(string relative)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }
        return null;
    }
}
