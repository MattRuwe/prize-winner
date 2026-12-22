namespace PickAName.UI.Security;

/// <summary>
/// The id of the circuit this scope belongs to, filled by <see cref="HostPresenceCircuitHandler"/> when
/// the circuit opens (pre-build review Phase 3, m1). Null during prerender, which has no circuit.
/// </summary>
public sealed class CircuitIdentity
{
    public string? CircuitId { get; internal set; }
}
