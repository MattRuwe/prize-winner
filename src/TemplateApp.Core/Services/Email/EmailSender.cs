using System.Collections.Concurrent;

namespace TemplateApp.Core.Services.Email;

public sealed record EmailMessage(string To, string Subject, string Body, DateTimeOffset SentAt);

/// <summary>Sends email. Code never names a provider; configuration picks the implementation.</summary>
public interface IEmailSender
{
    Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default);
}

/// <summary>
/// The Development stub: nothing leaves the machine. Messages are logged and kept in memory, so a
/// developer can read them in the Aspire dashboard and an E2E test can read them from
/// <see cref="Outbox"/>. Local runs and test suites must never reach a real person.
/// </summary>
public sealed class DevelopmentEmailSender(ILogger<DevelopmentEmailSender> logger, TimeProvider clock) : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _outbox = new();

    public IReadOnlyCollection<EmailMessage> Outbox => _outbox;

    public Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
    {
        _outbox.Enqueue(new EmailMessage(to, subject, body, clock.GetUtcNow()));
        logger.LogInformation("Development email to {To}: {Subject}", to, subject);
        return Task.CompletedTask;
    }
}
