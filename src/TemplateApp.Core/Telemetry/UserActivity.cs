namespace TemplateApp.Core.Telemetry;

/// <summary>Who did something, as recorded on a <see cref="UserActivity"/> event.</summary>
public sealed record ActivityActor(string? UserId, string? Role)
{
    public static readonly ActivityActor Anonymous = new(null, null);

    // [opt:multitenancy]
    /// <summary>CAP-03-BR-08: the tenant the actor acted for.</summary>
    public int? TenantId { get; init; }
    // [/opt:multitenancy]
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
/// </summary>
public static partial class UserActivity
{
    public const string SignedIn = "signed-in";
    public const string SignInFailed = "sign-in-failed";
    public const string LockedOut = "locked-out";
    public const string SignedOut = "signed-out";
    public const string TokenIssued = "token-issued";
    public const string AccessDenied = "access-denied";

    public static void Record(ILogger logger, string action, ActivityActor actor)
    {
        // A list of pairs, not an object: the logging provider turns each pair into its own property.
        // An object or dictionary VALUE in a scope arrives as its type name and every field is lost.
        var properties = new List<KeyValuePair<string, object?>>
        {
            new("actorUserId", actor.UserId),
            new("actorRole", actor.Role),
        };
        // [opt:multitenancy]
        properties.Add(new("tenantId", actor.TenantId));
        // [/opt:multitenancy]

        using (logger.BeginScope(properties))
        {
            Log(logger, action);
        }
    }

    [LoggerMessage(EventId = 9000, Level = LogLevel.Information, Message = "UserActivity {action}")]
    private static partial void Log(ILogger logger, string action);
}
