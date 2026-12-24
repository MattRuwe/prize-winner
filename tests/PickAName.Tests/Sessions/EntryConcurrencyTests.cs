using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>Plan A1, A6: the removal timer and a reconnect race under the one lock.</summary>
[TestClass]
public class EntryConcurrencyTests
{
    // Plan A1, A6, CAP-04-BR-06
    [TestMethod]
    public void RemovalRacingReconnectIsConsistent()
    {
        var removedCount = 0;
        var keptCount = 0;
        for (var i = 0; i < 300; i++)
        {
            var f = new SessionFixture();
            var s = f.Create(keepDisconnectedEntrants: false);
            var heard = new List<EntryState>();
            var sam = f.Enter(s.SessionId, "Sam", circuitId: "tab-1", onChanged: e => { lock (heard) { heard.Add(e); } });
            var host = new List<RaffleSessionSnapshot>();
            f.Service.Subscribe(s.SessionId, snap => { lock (host) { host.Add(snap); } }, _ => { });
            f.Service.EntrantCircuitDown(s.SessionId, sam.EntrantId!, "tab-1");
            f.Time.Advance(TimeSpan.FromMilliseconds(119_999));

            using var start = new Barrier(2);
            var timer = Task.Run(() => { start.SignalAndWait(); f.Time.Advance(TimeSpan.FromMilliseconds(1)); });
            var reconnect = Task.Run(() => { start.SignalAndWait(); f.Service.EntrantCircuitUp(s.SessionId, sam.EntrantId!, "tab-1"); });
            Task.WaitAll(timer, reconnect);

            var entrants = f.Service.Find(s.SessionId)!.Entrants;
            if (entrants.Count == 1)
            {
                // The reconnect won: entered and Connected, and no removal was raised.
                Assert.IsTrue(entrants[0].IsConnected, $"iteration {i}");
                Assert.IsEmpty(heard, $"iteration {i}");
                Assert.AreEqual(1, f.EntrantCircuitCount(), $"iteration {i}");
                keptCount++;
            }
            else
            {
                // The timer won: removed, and the reconnect found no circuit to bring back.
                Assert.IsEmpty(entrants, $"iteration {i}");
                Assert.HasCount(1, heard, $"iteration {i}");
                Assert.AreEqual(RemovalCause.Disconnected, heard[0].Removed?.Cause, $"iteration {i}");
                Assert.AreEqual(0, f.EntrantCircuitCount(), $"iteration {i}");
                Assert.IsFalse(host.Any(h => h.Entrants.Any(e => e.IsConnected)), $"iteration {i}: a reconnect after the removal");
                removedCount++;
            }
        }

        Assert.AreEqual(300, removedCount + keptCount);
    }
}
