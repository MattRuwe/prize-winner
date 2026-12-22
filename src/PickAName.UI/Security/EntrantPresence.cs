namespace PickAName.UI.Security;

/// <summary>
/// The entry this circuit's entered view is attached to, if any (CAP-04 plan A5). Scoped, so one per
/// circuit; the view sets it once attached and clears it when it lets go, and
/// <see cref="EntrantPresenceCircuitHandler"/> reads it to report the circuit's connection. Written on
/// the circuit's dispatcher and read by the handler, so it is swapped whole.
/// </summary>
public sealed class EntrantPresence
{
    private volatile Attachment? _current;

    /// <summary>The attached entry, or null when this circuit shows no entered view.</summary>
    public Attachment? Current => _current;

    public void Attach(string sessionId, string entrantId) => _current = new Attachment(sessionId, entrantId);

    /// <summary>Lets go of this entry only, so a view that is going can't clear a newer one's.</summary>
    public void Clear(string sessionId, string entrantId)
    {
        var current = _current;
        if (current is not null && current.SessionId == sessionId && current.EntrantId == entrantId)
        {
            _current = null;
        }
    }

    public sealed record Attachment(string SessionId, string EntrantId);
}
