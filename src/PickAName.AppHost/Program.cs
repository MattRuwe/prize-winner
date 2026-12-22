var builder = DistributedApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------------------------
// Instance isolation
// ---------------------------------------------------------------------------------------------
// More than one copy of this stack runs on one machine: one per git worktree, several more when
// the E2E suite is sharded, and other projects made from the same template. Every fixed port is
// therefore scoped to the instance, or the second stack fails to bind, or an E2E run resets the
// first one's sessions.
//
// tools/run-dev.sh claims a port slot and exports PICKANAME_INSTANCE and PICKANAME_UI_PORT. A bare
// `dotnet run` or `aspire run` falls back to the worktree folder's name and the project's base
// port from tools/project.conf.
var repoRoot = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", ".."));

var instance = Environment.GetEnvironmentVariable("PICKANAME_INSTANCE");
if (string.IsNullOrWhiteSpace(instance))
{
    instance = Path.GetFileName(repoRoot);
}
instance = SanitizeInstanceName(instance);

var uiPort = int.TryParse(Environment.GetEnvironmentVariable("PICKANAME_UI_PORT"), out var configuredPort)
    ? configuredPort
    : ReadProjectConf(repoRoot, "UI_PORT_BASE") ?? 5100;
var uiBaseUrl = $"http://localhost:{uiPort}";

var ui = builder.AddProject<Projects.PickAName_UI>("ui")
    .WithEndpoint("http", endpoint =>
    {
        endpoint.Port = uiPort;
        endpoint.IsExternal = true;
    })
    // Every link the app builds starts here (join links, CAP-03). Without it a worktree's links
    // would point at the primary checkout's port.
    .WithEnvironment("App__BaseUrl", uiBaseUrl);


builder.Build().Run();

static string SanitizeInstanceName(string value)
{
    var chars = value.ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-').ToArray();
    var name = new string(chars).Trim('-');
    return string.IsNullOrEmpty(name) ? "default" : name;
}

// tools/project.conf is a bash-sourced KEY=VALUE file; the tooling and this host share it.
static int? ReadProjectConf(string root, string key)
{
    var path = Path.Combine(root, "tools", "project.conf");
    if (!File.Exists(path))
    {
        return null;
    }

    foreach (var line in File.ReadLines(path))
    {
        var trimmed = line.Trim();
        if (trimmed.StartsWith(key + "=", StringComparison.Ordinal)
            && int.TryParse(trimmed[(key.Length + 1)..].Trim('"', '\''), out var value))
        {
            return value;
        }
    }
    return null;
}
