namespace PickAName.UI.Components.Sessions;

/// <summary>What the home page does with the session id this browser remembers (plan A10).</summary>
/// <param name="ShowEnded">Show CAP-03-WARN-04 above the button.</param>
/// <param name="ClearStoredId">Forget the stored id.</param>
public readonly record struct HostedSessionDecision(bool ShowEnded, bool ClearStoredId);

/// <summary>
/// The was-host decision (plan A10; CAP-03-UC-02 2.alt.1, AC-03-17, AC-03-18). The host screen stores
/// its session id in the browser's localStorage (<c>pickaname.hostedSession</c>) and clears it before
/// the host ends or replaces the session. When a browser comes back and the stored id names a session
/// that is no longer live (expired, or lost in a restart), it was that session's host and sees
/// CAP-03-WARN-04. It decides nothing about who is host: the cookie does that (CAP-03-BR-03).
/// </summary>
public static class HostedSessionNotice
{
    public static HostedSessionDecision Decide(string? storedId, bool storedSessionIsLive, bool browserHostsALiveSession)
    {
        if (string.IsNullOrEmpty(storedId))
        {
            return new HostedSessionDecision(ShowEnded: false, ClearStoredId: false);
        }

        if (browserHostsALiveSession)
        {
            // CAP-03-DEC-11: CAP-03-WARN-03's rules apply; a stale id is only forgotten.
            return new HostedSessionDecision(ShowEnded: false, ClearStoredId: !storedSessionIsLive);
        }

        // UC-02 2.alt.1: the session this browser hosted ended while it was away. A stored id that is
        // still live but not this browser's (its cookie was lost) is forgotten without a notice.
        return new HostedSessionDecision(ShowEnded: !storedSessionIsLive, ClearStoredId: true);
    }
}
