using System.Diagnostics;
using Microsoft.Extensions.Options;

namespace PickAName.Core.Telemetry;

/// <summary>Settings from the <c>UserActivity</c> section.</summary>
public sealed class UserActivityOptions
{
    public const string SectionName = "UserActivity";

    /// <summary>The master switch (NF-ACT-07). Off: no activity event is written; nothing else changes.</summary>
    public bool Enabled { get; set; } = true;
}

/// <summary>The outcome of an action, as NF-ACT-01 names them.</summary>
public enum ActivityOutcome
{
    Success,
    BusinessFailure,
    SystemFailure,
}

/// <summary>
/// Records one activity event. Services take this, not the static <see cref="UserActivity"/>
/// emitter, so their tests can use a fake and assert exactly what was recorded (CAP-03 plan A14,
/// pre-build review m6); <see cref="UserActivityRecorder"/> is the real one.
/// </summary>
public interface IActivityRecorder
{
    void Record(string action, string actionCategory, ActivityOutcome outcome,
        IReadOnlyList<KeyValuePair<string, object?>> properties);
}

/// <summary>
/// The real recorder: honors the master switch (NF-ACT-07), makes sure a trace id exists
/// (NF-ACT-02), and never lets a failure to log fail the action (NF-ACT-06).
/// </summary>
public sealed class UserActivityRecorder(
    ILogger<UserActivityRecorder> logger,
    IOptionsMonitor<UserActivityOptions> options) : IActivityRecorder
{
    public void Record(string action, string actionCategory, ActivityOutcome outcome,
        IReadOnlyList<KeyValuePair<string, object?>> properties)
    {
        if (!options.CurrentValue.Enabled)
        {
            return;
        }

        // Circuit events and the expiry timer have no request, so nothing is current (A14).
        using var started = Activity.Current is null ? CoreTelemetry.Source.StartActivity(action) : null;

        try
        {
            UserActivity.Record(logger, action, actionCategory, outcome.ToString(), ActivityActor.Anonymous, properties);
        }
        catch (Exception ex)
        {
            // NF-ACT-06: emission never fails the operation; the failure goes to the exception stream.
            logger.LogError(ex, "Could not record activity event {Action}", action);
        }
    }
}
