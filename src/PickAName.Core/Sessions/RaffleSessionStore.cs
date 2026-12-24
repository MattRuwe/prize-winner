namespace PickAName.Core.Sessions;

/// <summary>
/// Every live session, in memory (CAP-03-DEC-09, plan A1). One lock, <see cref="Gate"/>, guards the
/// whole store: the session map, the host-credential, join-code and circuit indexes, the wrong-code
/// counts and every session's state. There is no per-session or per-credential lock, so nothing grows with the number of
/// browsers seen, and a check and the change it decides can't interleave with another. Work under
/// the lock is a few dictionary operations and a snapshot copy: no I/O, logging or callbacks.
///
/// <para>Only <see cref="RaffleSessionService"/> uses it; components call the service (PR-ARCH-02).</para>
/// </summary>
public sealed class RaffleSessionStore
{
    internal readonly Lock Gate = new();

    private readonly Dictionary<string, RaffleSession> _byId = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _sessionIdByHostHash = new(StringComparer.Ordinal);

    /// <summary>Which live session has each join code (CAP-03-BR-15; join-code plan A1).</summary>
    private readonly Dictionary<string, string> _sessionIdByJoinCode = new(StringComparer.Ordinal);

    private readonly WrongCodeCounter _wrongCodes = new();

    /// <summary>Which session each attached host circuit shows (pre-build review m3).</summary>
    private readonly Dictionary<string, string> _sessionIdByCircuit = new(StringComparer.Ordinal);

    /// <summary>
    /// Which entry each attached entrant circuit shows (CAP-04 plan A5). Kept apart from the host
    /// circuit index, so host presence never sees an entrant circuit (pre-build review M2).
    /// </summary>
    private readonly Dictionary<string, EntrantCircuit> _entrantByCircuit = new(StringComparer.Ordinal);

    internal int Count { get { AssertHeld(); return _byId.Count; } }

    internal int HostIndexCount { get { AssertHeld(); return _sessionIdByHostHash.Count; } }

    internal int JoinCodeIndexCount { get { AssertHeld(); return _sessionIdByJoinCode.Count; } }

    /// <summary>CAP-04-BR-16 (join-code plan A4).</summary>
    internal WrongCodeCounter WrongCodes { get { AssertHeld(); return _wrongCodes; } }

    internal int CircuitIndexCount { get { AssertHeld(); return _sessionIdByCircuit.Count; } }

    internal int EntrantCircuitIndexCount { get { AssertHeld(); return _entrantByCircuit.Count; } }

    internal IEnumerable<RaffleSession> All { get { AssertHeld(); return _byId.Values; } }

    internal void Add(RaffleSession session)
    {
        AssertHeld();
        _byId.Add(session.Id, session);
        _sessionIdByHostHash.Add(session.HostCredentialHash, session.Id);
        _sessionIdByJoinCode.Add(session.JoinCode, session.Id);
    }

    internal bool ContainsId(string sessionId)
    {
        AssertHeld();
        return _byId.ContainsKey(sessionId);
    }

    internal RaffleSession? Find(string sessionId)
    {
        AssertHeld();
        return _byId.GetValueOrDefault(sessionId);
    }

    internal RaffleSession? FindByHostHash(string hostCredentialHash)
    {
        AssertHeld();
        return _sessionIdByHostHash.TryGetValue(hostCredentialHash, out var id) ? _byId[id] : null;
    }

    /// <summary>The live session with this prepared join code, if any (CAP-04-BR-15).</summary>
    internal RaffleSession? FindByJoinCode(string joinCode)
    {
        AssertHeld();
        return _sessionIdByJoinCode.TryGetValue(joinCode, out var id) ? _byId[id] : null;
    }

    /// <summary>
    /// CAP-03-BR-06: an ended session leaves every map in one step, with its circuits, so nothing about
    /// it or its host browser is left behind, and its join code stops working (CAP-03-BR-15).
    /// </summary>
    internal void Remove(RaffleSession session)
    {
        AssertHeld();
        _byId.Remove(session.Id);
        _sessionIdByHostHash.Remove(session.HostCredentialHash);
        _sessionIdByJoinCode.Remove(session.JoinCode);
        foreach (var circuitId in session.HostCircuits.Keys)
        {
            _sessionIdByCircuit.Remove(circuitId);
        }

        foreach (var entrant in session.Entrants)
        {
            foreach (var circuitId in entrant.Circuits.Keys)
            {
                _entrantByCircuit.Remove(circuitId);
            }
        }
    }

    internal RaffleSession? FindByCircuit(string circuitId)
    {
        AssertHeld();
        return _sessionIdByCircuit.TryGetValue(circuitId, out var id) ? _byId.GetValueOrDefault(id) : null;
    }

    internal void IndexCircuit(string circuitId, string sessionId)
    {
        AssertHeld();
        _sessionIdByCircuit[circuitId] = sessionId;
    }

    internal void UnindexCircuit(string circuitId)
    {
        AssertHeld();
        _sessionIdByCircuit.Remove(circuitId);
    }

    /// <summary>The entry an entrant circuit is attached to, if any (plan A5).</summary>
    internal EntrantCircuit? FindEntrantCircuit(string circuitId)
    {
        AssertHeld();
        return _entrantByCircuit.GetValueOrDefault(circuitId);
    }

    internal void IndexEntrantCircuit(string circuitId, EntrantCircuit entry)
    {
        AssertHeld();
        _entrantByCircuit[circuitId] = entry;
    }

    internal void UnindexEntrantCircuit(string circuitId)
    {
        AssertHeld();
        _entrantByCircuit.Remove(circuitId);
    }

    /// <summary>The E2E reset (PR-TEST-14): everything goes, as in a restart.</summary>
    internal void Clear()
    {
        AssertHeld();
        _byId.Clear();
        _sessionIdByHostHash.Clear();
        _sessionIdByJoinCode.Clear();
        _wrongCodes.Clear();
        _sessionIdByCircuit.Clear();
        _entrantByCircuit.Clear();
    }

    /// <summary>A programmer error, so it throws (PR-ARCH-05): every caller must hold the one lock (plan A1).</summary>
    private void AssertHeld()
    {
        if (!Gate.IsHeldByCurrentThread)
        {
            throw new InvalidOperationException("Hold RaffleSessionStore.Gate before touching the store (CAP-03 plan A1).");
        }
    }
}

/// <summary>An attached entrant circuit's entry (plan A5).</summary>
internal sealed record EntrantCircuit(RaffleSession Session, Entrant Entrant);
