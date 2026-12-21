using Microsoft.Azure.Functions.Worker;
using Microsoft.EntityFrameworkCore;
using TemplateApp.Core.Data;

namespace TemplateApp.Functions.Functions;

/// <summary>
/// Example timer. Replace it with real scheduled work; keep the shape:
/// <list type="bullet">
///   <item><description>The schedule is a <c>%Placeholder%</c> with its default in the Dockerfile, so a
///   deployment can change it without a build. An unresolved placeholder means the timer never fires.</description></item>
///   <item><description>The work lives in a Core service; the function only calls it.</description></item>
///   <item><description>Re-running it must be safe. A timer can fire twice, or late.</description></item>
/// </list>
/// </summary>
public sealed class HeartbeatTimer(IDbContextFactory<AppDbContext> contexts, ILogger<HeartbeatTimer> logger)
{
    [Function(nameof(HeartbeatTimer))]
    public async Task RunAsync([TimerTrigger("%Heartbeat:Schedule%")] TimerInfo timer, CancellationToken cancellationToken)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        var accounts = await db.Users.CountAsync(cancellationToken);
        logger.LogInformation("Heartbeat: the database answered, {Accounts} accounts", accounts);
    }
}
