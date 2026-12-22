using System.Diagnostics;

namespace PickAName.Core.Telemetry;

/// <summary>Who did something, as recorded on a <see cref="UserActivity"/> event.</summary>
public sealed record ActivityActor(string? UserId, string? Role)
{
    public static readonly ActivityActor Anonymous = new(null, null);

}

/// <summary>
/// Structured "who did what" events. Each one is a log line whose message starts with
/// <c>UserActivity</c> and whose properties name the actor, so one query answers "who did what, and
/// when" in the Aspire dashboard locally and in Application Insights in production:
///
/// <code>
/// AppTraces | where Message startswith 'UserActivity'
///   | extend uid = tostring(Properties['actorUserId']), role = tostring(Properties['actorRole'])
/// </code>
///
/// <para>
/// The request's identity is NOT on Application Insights' request rows: <c>AppRequests.UserId</c> is
/// always empty, and counting distinct values of it returns 1 at any traffic level. These events are
/// where identity lives.
/// </para>
/// <para>
/// Services call it through <see cref="IActivityRecorder"/>, which adds the master switch and the
/// failure handling (NF-ACT-06, NF-ACT-07).
/// </para>
/// </summary>
public static partial class UserActivity
{
    public static void Record(ILogger logger, string action, ActivityActor actor)
    {
        // A list of pairs, not an object: the logging provider turns each pair into its own property.
        // An object or dictionary VALUE in a scope arrives as its type name and every field is lost.
        var properties = new List<KeyValuePair<string, object?>>
        {
            new("actorUserId", actor.UserId),
            new("actorRole", actor.Role),
        };

        using (logger.BeginScope(properties))
        {
            Log(logger, action);
        }
    }

    /// <summary>
    /// An event with its category, outcome and the action's own properties (NF-ACT-01), and the
    /// current trace id (NF-ACT-02). Each property value must be a string, number or boolean, never
    /// an object (see the note above).
    /// </summary>
    public static void Record(ILogger logger, string action, string actionCategory, string outcome,
        ActivityActor actor, IReadOnlyList<KeyValuePair<string, object?>> extra)
    {
        var properties = new List<KeyValuePair<string, object?>>(extra.Count + 5)
        {
            new("actorUserId", actor.UserId),
            new("actorRole", actor.Role),
            new("actionCategory", actionCategory),
            new("outcome", outcome),
            new("traceId", Activity.Current?.TraceId.ToString()),
        };
        properties.AddRange(extra);

        using (logger.BeginScope(properties))
        {
            Log(logger, action);
        }
    }

    [LoggerMessage(EventId = 9000, Level = LogLevel.Information, Message = "UserActivity {action}")]
    private static partial void Log(ILogger logger, string action);
}
