namespace PickAName.Core.Sessions;

/// <summary>A win as the pool sees it: whose, and in which round.</summary>
public readonly record struct PoolWin(string EntrantId, int PoolRound);

/// <summary>
/// The result of <see cref="DrawPool.Choose"/>: the winner, the round the win belongs to, whether the
/// draw started that round (CAP-05-BR-04), and how many were eligible (CAP-05-AE-01).
/// </summary>
public sealed record DrawChoice(string EntrantId, int PoolRound, bool StartedNewRound, int EligibleCount);

/// <summary>
/// CAP-05-CALC-01 and CALC-02, pure (plan A9), so they test without a session.
/// </summary>
public static class DrawPool
{
    /// <summary>
    /// CAP-05-CALC-01. <paramref name="entrants"/> are the current entrants' ids in join order, so a
    /// scripted index means the same person every run. Null when there are none (step 2).
    /// </summary>
    public static DrawChoice? Choose(IReadOnlyList<string> entrants, IEnumerable<PoolWin> wins, int poolRound, IDrawRandom random)
    {
        ArgumentNullException.ThrowIfNull(entrants);
        ArgumentNullException.ThrowIfNull(random);
        if (entrants.Count == 0)
        {
            return null;
        }

        // Step 3: eligible = no win in the current round (CAP-05-BR-02).
        var wonThisRound = WinnersIn(wins, poolRound);
        var eligible = entrants.Where(e => !wonThisRound.Contains(e)).ToList();
        var startedNewRound = false;
        if (eligible.Count == 0)
        {
            // CAP-05-BR-04: everyone has won; the round goes up by one and everyone is eligible again.
            poolRound++;
            eligible = entrants.ToList();
            startedNewRound = true;
        }

        // Step 4, CAP-05-BR-03: each eligible entrant with probability 1 / eligible.Count.
        var index = random.NextIndex(eligible.Count);
        if (index < 0 || index >= eligible.Count)
        {
            throw new InvalidOperationException($"The draw random source returned {index} for {eligible.Count} eligible entrants.");
        }

        return new DrawChoice(eligible[index], poolRound, startedNewRound, eligible.Count);
    }

    /// <summary>
    /// CAP-05-CALC-02: at least one current entrant, and every current entrant has a win in the
    /// current round. A removed entrant isn't in <paramref name="entrants"/>; a new one has no win.
    /// </summary>
    public static bool EveryoneHasWon(IReadOnlyList<string> entrants, IEnumerable<PoolWin> wins, int poolRound)
    {
        ArgumentNullException.ThrowIfNull(entrants);
        if (entrants.Count == 0)
        {
            return false;
        }

        var wonThisRound = WinnersIn(wins, poolRound);
        return entrants.All(wonThisRound.Contains);
    }

    private static HashSet<string> WinnersIn(IEnumerable<PoolWin> wins, int poolRound) =>
        wins.Where(w => w.PoolRound == poolRound).Select(w => w.EntrantId).ToHashSet(StringComparer.Ordinal);
}
