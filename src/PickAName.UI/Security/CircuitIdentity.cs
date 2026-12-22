namespace PickAName.UI.Security;

/// <summary>
/// The id of the circuit this scope belongs to, filled by <see cref="HostPresenceCircuitHandler"/> when
/// the circuit opens (pre-build review Phase 3, m1). Null during prerender, which has no circuit.
/// </summary>
public sealed class CircuitIdentity
{
    public string? CircuitId { get; internal set; }

    /// <summary>
    /// Raised when this circuit's connection comes back after a drop. Calls to the browser made while it
    /// was down are lost, so a component that keeps browser state replays it (CAP-05 plan, pre-build
    /// review Phase 4, M1). Handlers run on the circuit's connection thread and must marshal with
    /// InvokeAsync.
    /// </summary>
    public event Action? ConnectionUp;

    internal void RaiseConnectionUp() => ConnectionUp?.Invoke();
}
