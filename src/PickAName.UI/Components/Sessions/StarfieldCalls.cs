using PickAName.Core.Sessions;

namespace PickAName.UI.Components.Sessions;

/// <summary>
/// What a host tab's starfield shows of the draw (plan A11): the draw state, the draw number and the
/// landed winner's name. The host screen keeps the last one the starfield confirmed applying.
/// </summary>
public sealed record StarfieldDrawState(DrawState State, int DrawNumber, string? ShownWinnerName)
{
    public static StarfieldDrawState From(DrawView draw) => new(draw.State, draw.DrawNumber, draw.ShownWinnerName);
}

/// <summary>The starfield's draw calls (plan A11; starfield.js).</summary>
public enum StarfieldCallKind
{
    /// <summary>Cycle the names until the reveal's remainder runs out (CAP-05-UC-01 step 5, 4.alt.1).</summary>
    StartReveal,
    /// <summary>Highlight the winner (CAP-05-UC-01 step 6).</summary>
    Land,
    /// <summary>Stop a reveal the server stopped, highlighting nothing (CAP-05-UC-01 5.exc.2).</summary>
    StopReveal,
    /// <summary>Clear a landed winner's highlight (CAP-05-UC-03 step 2).</summary>
    ClearWinner,
}

/// <summary>One starfield call: for a reveal, its draw number; for a landing, the winner's name.</summary>
public sealed record StarfieldCall(StarfieldCallKind Kind, int DrawNumber, string? WinnerName = null);

/// <summary>
/// The pure mapping from what the starfield last applied to what the newest snapshot says (plan A11;
/// pre-build review Phase 4, M3). Total over (applied, next), first match wins; at most one call per
/// change, and none when only the names or the version changed (a join). Null "applied" means nothing
/// is known to be applied: a tab's first render, or after the starfield restarted or the connection
/// came back (M1).
/// </summary>
public static class StarfieldCalls
{
    public static StarfieldCall? Between(StarfieldDrawState? applied, StarfieldDrawState next)
    {
        if (next.State == DrawState.Revealing)
        {
            // CAP-05-BR-07: a new reveal, or the remainder of one this tab hasn't shown (4.alt.1).
            return applied is null || applied.State != DrawState.Revealing || applied.DrawNumber != next.DrawNumber
                ? new StarfieldCall(StarfieldCallKind.StartReveal, next.DrawNumber)
                : null;
        }

        if (next.ShownWinnerName is not null)
        {
            // CAP-05-UC-01 step 6 and 9: the landed winner, also in a tab opened after the landing.
            return applied is null
                   || !string.Equals(applied.ShownWinnerName, next.ShownWinnerName, StringComparison.Ordinal)
                   || applied.DrawNumber != next.DrawNumber
                ? new StarfieldCall(StarfieldCallKind.Land, next.DrawNumber, next.ShownWinnerName)
                : null;
        }

        // Ready with no winner shown.
        if (applied is null)
        {
            // After a draw, a starfield in an unknown state may still cycle or highlight a winner who
            // has since been removed (CAP-05-BR-11). A fresh starfield ignores the call.
            return next.DrawNumber > 0 ? new StarfieldCall(StarfieldCallKind.StopReveal, next.DrawNumber) : null;
        }

        if (applied.State == DrawState.Revealing)
        {
            // CAP-05-UC-01 5.exc.2: the revealing winner was removed; the reveal stops without landing.
            return new StarfieldCall(StarfieldCallKind.StopReveal, next.DrawNumber);
        }

        // CAP-05-UC-03 step 2: the shown winner was removed.
        return applied.ShownWinnerName is not null ? new StarfieldCall(StarfieldCallKind.ClearWinner, next.DrawNumber) : null;
    }
}
