namespace PickAName.UI.Components.Sessions;

/// <summary>
/// How long a host tab cycles the starfield: from now until the reveal lands, on the server's timestamp
/// clock (plan A10; CAP-05-BR-07, DEC-12). A tab opened mid-reveal gets only the remainder (AC-05-12).
/// </summary>
public static class RevealRemaining
{
    /// <summary>Whole milliseconds left, never negative; 0 at or after the end, or with no reveal.</summary>
    public static int Milliseconds(long now, long? revealEndsAt, long timestampFrequency)
    {
        if (revealEndsAt is not { } end || end <= now || timestampFrequency <= 0)
        {
            return 0;
        }

        var ms = (end - now) * 1000 / timestampFrequency;
        return ms > int.MaxValue ? int.MaxValue : (int)ms;
    }
}
