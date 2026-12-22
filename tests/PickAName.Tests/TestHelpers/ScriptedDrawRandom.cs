using PickAName.Core.Sessions;

namespace PickAName.Tests.TestHelpers;

/// <summary>
/// A draw source that returns the indices a test scripted, in order (CAP-05 plan A9), and keeps the
/// count it was asked for each time, so a test can check how many were eligible. It refuses to make a
/// pick nobody scripted, so a test never passes on an index it didn't choose. Thread-safe.
/// </summary>
public sealed class ScriptedDrawRandom : IDrawRandom
{
    private readonly Lock _gate = new();
    private readonly Queue<int> _picks = new();
    private readonly List<int> _counts = [];

    /// <summary>Queues the next picks, as indices into the eligible entrants in join order.</summary>
    public ScriptedDrawRandom Next(params int[] indices)
    {
        lock (_gate)
        {
            foreach (var index in indices)
            {
                _picks.Enqueue(index);
            }
        }

        return this;
    }

    /// <summary>The count each call was given, in order.</summary>
    public IReadOnlyList<int> Counts
    {
        get
        {
            lock (_gate)
            {
                return _counts.ToArray();
            }
        }
    }

    public int NextIndex(int count)
    {
        lock (_gate)
        {
            _counts.Add(count);
            if (!_picks.TryDequeue(out var index))
            {
                throw new InvalidOperationException("No scripted pick left for a draw over " + count + " eligible entrants.");
            }

            return index;
        }
    }
}
