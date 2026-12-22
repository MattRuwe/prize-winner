using Microsoft.Extensions.Hosting;

namespace PickAName.Core.Sessions;

/// <summary>
/// CAP-03-UC-04: every 15 seconds, ends sessions whose host has been absent for CAP-03-CFG-01, so a
/// session ends at most 15 seconds late (plan A9). The timer runs on the injected
/// <see cref="TimeProvider"/>. A failing sweep is logged and the next tick runs anyway (pre-build
/// review m4): one bad sweep must not stop expiry for the life of the process.
/// </summary>
internal sealed class SessionExpiryService(
    ISessionExpirySweep sweep,
    TimeProvider time,
    ILogger<SessionExpiryService> logger) : BackgroundService
{
    internal static readonly TimeSpan Interval = TimeSpan.FromSeconds(15);

    private readonly TaskCompletionSource _timerStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Raised after each sweep with whether it succeeded; the tests wait on it (m5).</summary>
    internal event Action<bool>? SweepFinished;

    /// <summary>
    /// Completes once the timer exists. ExecuteAsync runs on a background thread (.NET 10), so a test
    /// that moves a fake clock waits for this first.
    /// </summary>
    internal Task TimerStarted => _timerStarted.Task;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, time);
        _timerStarted.TrySetResult();
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            RunSweep();
        }
    }

    internal void RunSweep()
    {
        bool succeeded;
        try
        {
            var expired = sweep.ExpireAbsentSessions();
            if (expired > 0)
            {
                logger.LogInformation("Expired {Count} abandoned sessions", expired);
            }

            succeeded = true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "The session expiry sweep failed; the next one runs in {Interval}", Interval);
            succeeded = false;
        }

        SweepFinished?.Invoke(succeeded);
    }
}
