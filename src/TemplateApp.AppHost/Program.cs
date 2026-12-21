var builder = DistributedApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------------------------
// Instance isolation
// ---------------------------------------------------------------------------------------------
// More than one copy of this stack runs on one machine: one per git worktree, several more when
// the E2E suite is sharded, and other projects made from the same template. Every fixed port and
// every persistent container name is therefore scoped to the instance, or the second stack either
// fails to bind or silently attaches to the first one's database, and an E2E reset wipes it.
//
// tools/run-dev.sh claims a port slot and exports TEMPLATEAPP_INSTANCE, TEMPLATEAPP_UI_PORT and
// TEMPLATEAPP_DATA_PORT. A bare `dotnet run` or `aspire run` falls back to the worktree folder's
// name and the project's base ports from tools/project.conf.
var repoRoot = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", ".."));

var instance = Environment.GetEnvironmentVariable("TEMPLATEAPP_INSTANCE");
if (string.IsNullOrWhiteSpace(instance))
{
    instance = Path.GetFileName(repoRoot);
}
instance = SanitizeInstanceName(instance);

// Containers carry the project prefix so they are obvious in `docker ps`, but a worktree is
// usually already named templateapp-something, and "templateapp-templateapp-x-sql" helps nobody.
var containerPrefix = instance.StartsWith("templateapp", StringComparison.Ordinal) ? instance : $"templateapp-{instance}";

var uiPort = int.TryParse(Environment.GetEnvironmentVariable("TEMPLATEAPP_UI_PORT"), out var configuredPort)
    ? configuredPort
    : ReadProjectConf(repoRoot, "UI_PORT_BASE") ?? 5100;
var uiBaseUrl = $"http://localhost:{uiPort}";

// The containers' ports on this machine, four in a row: SQL Server, then blobs, queues and tables.
// They must be given. Aspire saves the ones it picks for a persistent container in user secrets,
// which every worktree shares, so a second stack would ask for the first one's and come up with no
// network at all.
var dataPort = int.TryParse(Environment.GetEnvironmentVariable("TEMPLATEAPP_DATA_PORT"), out var configuredDataPort)
    ? configuredDataPort
    : ReadProjectConf(repoRoot, "DATA_PORT_BASE") ?? 26100;

// SQL Server, persistent: it survives AppHost restarts, so a restart keeps your dev data.
var sql = builder.AddSqlServer("sql")
    .WithContainerName($"{containerPrefix}-sql")
    .WithHostPort(dataPort)
    .WithLifetime(ContainerLifetime.Persistent);
var database = sql.AddDatabase("DefaultConnection");

// Azurite: blob storage (data protection keys, files) and queues.
var storage = builder.AddAzureStorage("storage")
    .RunAsEmulator(emulator => emulator
        .WithContainerName($"{containerPrefix}-storage")
        .WithBlobPort(dataPort + 1)
        .WithQueuePort(dataPort + 2)
        .WithTablePort(dataPort + 3)
        .WithLifetime(ContainerLifetime.Persistent));
var blobs = storage.AddBlobs("blobs");
// [opt:functions]
var queues = storage.AddQueues("queues");
// [/opt:functions]

var ui = builder.AddProject<Projects.TemplateApp_UI>("ui")
    .WithReference(database)
    .WaitFor(database)
    .WithReference(blobs)
    .WaitFor(blobs)
    // [opt:functions]
    .WithReference(queues)
    // [/opt:functions]
    .WithEndpoint("http", endpoint =>
    {
        endpoint.Port = uiPort;
        endpoint.IsExternal = true;
    })
    // Every link the app builds starts here. Without it a worktree's emails would point at the
    // primary checkout's port.
    .WithEnvironment("App__BaseUrl", uiBaseUrl)
    // tools/run-dev.sh --skip-seed exports SkipDevSeed=true when the database is a restored
    // production copy: migrations and built-in roles still apply, the dev accounts do not.
    .WithEnvironment("Seed__SkipDevSeed", Environment.GetEnvironmentVariable("SkipDevSeed") ?? "false");

// [opt:functions]
// The background worker runs as the same container image that deploys to Azure, built from its
// Dockerfile on each run. Named like the persistent containers even though this one is disposable:
// a generated name leaves an orphan nothing can identify after a killed run. run-dev.sh removes it
// by name on every start.
builder.AddDockerfile("functions", "../..", "src/TemplateApp.Functions/Dockerfile")
    .WithContainerName($"{containerPrefix}-functions")
    .WithReference(database)
    .WaitFor(database)
    .WaitFor(blobs)
    .WaitFor(queues)
    .WaitFor(ui) // the web app applies migrations; the worker must not query a half-built schema
    // Aspire's emulator connection strings, rewritten to the container network address for a
    // container consumer. The well-known Azurite dev key does not work: Aspire generates its own.
    .WithEnvironment("AzureWebJobsStorage", blobs)
    // Each queue trigger binds its own named connection, which needs a queue endpoint.
    .WithEnvironment("WorkItemsStorage", queues)
    .WithEnvironment("AZURE_FUNCTIONS_ENVIRONMENT", "Development");
// [/opt:functions]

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
