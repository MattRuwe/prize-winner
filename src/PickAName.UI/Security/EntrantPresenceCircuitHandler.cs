using Microsoft.AspNetCore.Components.Server.Circuits;
using PickAName.Core.Sessions;

namespace PickAName.UI.Security;

/// <summary>
/// Reports a circuit's connection going down, coming back and closing to the session engine while
/// that circuit's tab shows an entered view (CAP-04 Entrant state transitions, BR-05, BR-06; plan A5),
/// as <see cref="HostPresenceCircuitHandler"/> does for host tabs. Scoped; registered once as itself,
/// with <see cref="CircuitHandler"/> mapped to that registration, so it shares the circuit's
/// <see cref="EntrantPresence"/> with the view. A .NET 10 circuit pause closes the circuit, so the
/// entrant counts as disconnected until the resumed view attaches again.
/// </summary>
public sealed class EntrantPresenceCircuitHandler(EntrantPresence presence, RaffleSessionService sessions) : CircuitHandler
{
    // CAP-04-UC-02 step 2, UC-03 1.alt.2: the phone is back; any removal timer stops.
    public override Task OnConnectionUpAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        if (presence.Current is { } entry)
        {
            sessions.EntrantCircuitUp(entry.SessionId, entry.EntrantId, circuit.Id);
        }

        return Task.CompletedTask;
    }

    // CAP-04 Entrant state transitions: the last connected tab dropping makes the entrant Disconnected.
    public override Task OnConnectionDownAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        if (presence.Current is { } entry)
        {
            sessions.EntrantCircuitDown(entry.SessionId, entry.EntrantId, circuit.Id);
        }

        return Task.CompletedTask;
    }

    public override Task OnCircuitClosedAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        if (presence.Current is { } entry)
        {
            sessions.EntrantCircuitClosed(entry.SessionId, entry.EntrantId, circuit.Id);
        }

        return Task.CompletedTask;
    }
}
