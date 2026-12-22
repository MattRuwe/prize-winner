using System.Diagnostics;
using Microsoft.Extensions.Options;
using PickAName.Core.Telemetry;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Telemetry;

/// <summary>
/// PR-TEST-16: the real emitter, once. What reaches a logging provider through the real logging
/// scopes (the same path the OpenTelemetry exporter reads), not what a fake was handed.
/// </summary>
[TestClass]
public class UserActivityEmissionTests
{
    private const string Action = "EmissionTestAction";

    private static readonly IReadOnlyList<KeyValuePair<string, object?>> Extra =
    [
        new("sessionId", "k7Qm2xVt9LpR"),
        new("hasName", true),
        new("entrantCount", 2),
    ];

    // NF-ACT-01, NF-ACT-02, PR-TEST-16
    [TestMethod]
    public void TheRealEmitterWritesEachPropertyAndTheTraceId()
    {
        var started = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == CoreTelemetry.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStarted = a => { if (a.OperationName == Action) { lock (started) { started.Add(a); } } },
        };
        ActivitySource.AddActivityListener(listener);
        var sink = new CapturingLoggerProvider();
        using var factory = LoggerFactory.Create(b => b.AddProvider(sink));
        var recorder = new UserActivityRecorder(factory.CreateLogger<UserActivityRecorder>(), Monitor(enabled: true));

        // No request, so nothing is current: the recorder starts its own activity (plan A14).
        Assert.IsNull(Activity.Current);
        recorder.Record(Action, "Create", ActivityOutcome.Success, Extra);

        var entry = sink.Entries.Single();
        Assert.AreEqual("UserActivity " + Action, entry.Message);
        Assert.AreEqual(LogLevel.Information, entry.Level);
        Assert.AreEqual(9000, entry.EventId);
        var traceId = started.Single().TraceId.ToString();
        CollectionAssert.AreEquivalent(new Dictionary<string, object?>
        {
            ["actorUserId"] = null,
            ["actorRole"] = null,
            ["actionCategory"] = "Create",
            ["outcome"] = "Success",
            ["traceId"] = traceId,
            ["sessionId"] = "k7Qm2xVt9LpR",
            ["hasName"] = true,
            ["entrantCount"] = 2,
        }.ToList(), entry.ScopeProperties.ToList());
        Assert.MatchesRegex(new System.Text.RegularExpressions.Regex("^[0-9a-f]{32}$"), traceId);

        // NF-ACT-02: inside a request, the event carries that request's trace id.
        sink.Clear();
        using (var request = new Activity("request").Start())
        {
            recorder.Record(Action, "Delete", ActivityOutcome.Success, Extra);
            Assert.AreEqual(request.TraceId.ToString(), sink.Entries.Single().ScopeProperties["traceId"]);
        }
    }

    // NF-ACT-07: the master switch, read from UserActivity:Enabled.
    [TestMethod]
    [DataRow("false", 0)]
    [DataRow("true", 1)]
    [DataRow(null, 1, DisplayName = "not configured: on by default")]
    public void DisabledEmitsNothing(string? enabled, int expected)
    {
        var sink = new CapturingLoggerProvider();
        var settings = new Dictionary<string, string?> { ["App:BaseUrl"] = "https://www.picka.name" };
        if (enabled is not null)
        {
            settings["UserActivity:Enabled"] = enabled;
        }

        using var provider = CoreServices.Build(settings, logging: b => b.AddProvider(sink));

        provider.GetRequiredService<IActivityRecorder>().Record(Action, "Create", ActivityOutcome.Success, Extra);

        Assert.HasCount(expected, sink.Entries.Where(e => e.Message.StartsWith("UserActivity", StringComparison.Ordinal)).ToList());
    }

    // NF-ACT-06: a failure to log never fails the action, and is logged on the error stream.
    [TestMethod]
    public void AFailureToEmitIsLoggedAndNeverThrown()
    {
        var sink = new CapturingLoggerProvider { ThrowOnEventId = 9000 };
        using var factory = LoggerFactory.Create(b => b.AddProvider(sink));
        var recorder = new UserActivityRecorder(factory.CreateLogger<UserActivityRecorder>(), Monitor(enabled: true));

        recorder.Record(Action, "Create", ActivityOutcome.Success, Extra);

        var error = sink.Entries.Single();
        Assert.AreEqual(LogLevel.Error, error.Level);
        Assert.AreEqual("Could not record activity event " + Action, error.Message);
        Assert.IsNotNull(error.Exception);
    }

    // Plan A14 (pre-build review m12): ServiceDefaults traces Core's source, or circuit and timer
    // events would carry a trace id that reaches no exporter.
    [TestMethod]
    public void ServiceDefaultsTracesTheCoreSource()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot.Path, "src", "PickAName.ServiceDefaults", "Extensions.cs"));

        StringAssert.Contains(source, ".AddSource(\"" + CoreTelemetry.ActivitySourceName + "\")");
    }

    private static IOptionsMonitor<UserActivityOptions> Monitor(bool enabled) =>
        new StaticMonitor(new UserActivityOptions { Enabled = enabled });

    private sealed class StaticMonitor(UserActivityOptions value) : IOptionsMonitor<UserActivityOptions>
    {
        public UserActivityOptions CurrentValue => value;
        public UserActivityOptions Get(string? name) => value;
        public IDisposable? OnChange(Action<UserActivityOptions, string?> listener) => null;
    }
}
