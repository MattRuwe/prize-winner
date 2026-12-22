namespace PickAName.Tests.TestHelpers;

/// <summary>One log line and the scope properties active when it was written.</summary>
public sealed record CapturedLog(
    LogLevel Level,
    int EventId,
    string Message,
    Exception? Exception,
    IReadOnlyDictionary<string, object?> ScopeProperties);

/// <summary>
/// A logging provider that reads scopes the way exporters do (through the external scope provider),
/// so a test sees what really reaches telemetry (PR-TEST-16).
/// </summary>
public sealed class CapturingLoggerProvider : ILoggerProvider, ISupportExternalScope
{
    private readonly Lock _gate = new();
    private readonly List<CapturedLog> _entries = [];
    private IExternalScopeProvider _scopes = new LoggerExternalScopeProvider();

    /// <summary>When set, writing an entry with this event id throws, as a broken exporter might.</summary>
    public int? ThrowOnEventId { get; init; }

    public IReadOnlyList<CapturedLog> Entries
    {
        get
        {
            lock (_gate)
            {
                return _entries.ToArray();
            }
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _entries.Clear();
        }
    }

    public ILogger CreateLogger(string categoryName) => new Logger(this);

    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => _scopes = scopeProvider;

    public void Dispose()
    {
    }

    private sealed class Logger(CapturingLoggerProvider owner) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => owner._scopes.Push(state);

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (owner.ThrowOnEventId == eventId.Id)
            {
                throw new InvalidOperationException("The log sink is down.");
            }

            var properties = new Dictionary<string, object?>();
            owner._scopes.ForEachScope((scope, props) =>
            {
                if (scope is IEnumerable<KeyValuePair<string, object?>> pairs)
                {
                    foreach (var pair in pairs)
                    {
                        props[pair.Key] = pair.Value;
                    }
                }
            }, properties);

            lock (owner._gate)
            {
                owner._entries.Add(new CapturedLog(logLevel, eventId.Id, formatter(state, exception), exception, properties));
            }
        }
    }
}
