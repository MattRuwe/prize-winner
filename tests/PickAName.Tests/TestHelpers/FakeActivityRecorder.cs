using PickAName.Core.Telemetry;

namespace PickAName.Tests.TestHelpers;

/// <summary>One recorded activity event, as the service handed it to the recorder.</summary>
public sealed record RecordedActivity(
    string Action,
    string ActionCategory,
    ActivityOutcome Outcome,
    IReadOnlyDictionary<string, object?> Properties);

/// <summary>Keeps what services record, so a test can assert it exactly (PR-TEST-16: proves the call site).</summary>
public sealed class FakeActivityRecorder : IActivityRecorder
{
    private readonly Lock _gate = new();
    private readonly List<RecordedActivity> _events = [];

    public IReadOnlyList<RecordedActivity> Events
    {
        get
        {
            lock (_gate)
            {
                return _events.ToArray();
            }
        }
    }

    public IReadOnlyList<RecordedActivity> Named(string action) => Events.Where(e => e.Action == action).ToArray();

    public void Record(string action, string actionCategory, ActivityOutcome outcome,
        IReadOnlyList<KeyValuePair<string, object?>> properties)
    {
        lock (_gate)
        {
            _events.Add(new RecordedActivity(action, actionCategory, outcome,
                properties.ToDictionary(p => p.Key, p => p.Value)));
        }
    }
}
