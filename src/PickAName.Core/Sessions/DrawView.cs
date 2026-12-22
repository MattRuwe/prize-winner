namespace PickAName.Core.Sessions;

/// <summary>CAP-05 RaffleSession.drawState (plan A10).</summary>
public enum DrawState
{
    Ready,
    Revealing,
}

/// <summary>
/// What every host tab shows of the draw (plan A10; CAP-03-IF-03, CAP-05-BR-07). It never carries the
/// winner of a reveal still playing: <paramref name="ShownWinnerName"/> is set only once the reveal
/// landed, so nobody can read the winner early from the screen or the network.
/// </summary>
/// <param name="State">Ready or Revealing.</param>
/// <param name="DrawNumber">The latest draw's number; 0 before the first draw.</param>
/// <param name="RevealEndsAt">
/// While Revealing, when the reveal lands, as a <see cref="TimeProvider.GetTimestamp"/> value on the
/// server's clock; a tab works out the remainder with <see cref="TimeProvider.GetElapsedTime(long, long)"/>
/// (CAP-05-DEC-12). Null while Ready.
/// </param>
/// <param name="ShownWinnerName">The landed winner the overlay shows (CAP-05-UC-01 step 9); null when none.</param>
/// <param name="CanDraw">CAP-05-BR-06: entrants, Ready and the post-landing lockout over (BR-13).</param>
/// <param name="EveryoneHasWon">CAP-05-CALC-02 while Ready: CAP-05-WARN-01 shows (BR-05).</param>
public sealed record DrawView(
    DrawState State,
    int DrawNumber,
    long? RevealEndsAt,
    string? ShownWinnerName,
    bool CanDraw,
    bool EveryoneHasWon);
