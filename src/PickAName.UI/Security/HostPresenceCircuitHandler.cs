using Microsoft.AspNetCore.Components.Server.Circuits;
using PickAName.Core.Sessions;

namespace PickAName.UI.Security;

/// <summary>
/// Reports a circuit's connection going up and down to the session engine, which counts it only while
/// that circuit's tab shows a host screen (CAP-03-BR-05; plan A8). Scoped; registered once as itself,
/// with <see cref="CircuitHandler"/> mapped to that registration, so the circuit and the components
/// share one instance (pre-build review Phase 3, m1).
/// </summary>
public sealed class HostPresenceCircuitHandler(CircuitIdentity identity, RaffleSessionService sessions) : CircuitHandler
{
    public override Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        identity.CircuitId = circuit.Id;
        return Task.CompletedTask;
    }

    // CAP-03-BR-05: a host tab reconnecting stops the absence timer (UC-02 step 3).
    public override Task OnConnectionUpAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        sessions.HostConnected(circuit.Id);

        // CAP-05 plan, pre-build review Phase 4, M1: the host screen replays its starfield calls.
        identity.RaiseConnectionUp();
        return Task.CompletedTask;
    }

    // CAP-03-BR-05: the last connected host tab dropping starts it.
    public override Task OnConnectionDownAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        sessions.HostDisconnected(circuit.Id);
        return Task.CompletedTask;
    }

    public override Task OnCircuitClosedAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        sessions.HostCircuitClosed(circuit.Id);
        return Task.CompletedTask;
    }
}
