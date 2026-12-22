using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>Plan A1, A10, A13: draws, landings and removals racing under the one lock.</summary>
[TestClass]
public class DrawConcurrencyTests
{
    // AC-05-10, CAP-05-BR-06
    [TestMethod]
    public void AC_05_10_SimultaneousDrawsMakeOneWin()
    {
        for (var i = 0; i < 1_000; i++)
        {
            var f = new SessionFixture();
            var s = f.Create();
            f.Shrink(s.SessionId);
            f.Enter(s.SessionId, "Ana");
            f.Enter(s.SessionId, "Ben");
            f.Picks.Next(1);

            using var start = new Barrier(2);
            var tabs = Enumerable.Range(0, 2)
                .Select(_ => Task.Run(() => { start.SignalAndWait(); return f.Service.Draw(s.SessionId, SessionFixture.BrowserA); }))
                .ToArray();
            Task.WaitAll(tabs);

            CollectionAssert.AreEquivalent(new[] { DrawOutcome.Started, DrawOutcome.RevealInProgress },
                tabs.Select(t => t.Result.Outcome).ToArray(), $"iteration {i}");
            Assert.HasCount(1, DrawServiceTests.WinsOf(f, s.SessionId), $"iteration {i}");
            Assert.AreEqual(1, f.DrawView(s.SessionId).DrawNumber, $"iteration {i}");
            Assert.HasCount(1, f.Activity.Named("WinnerDrawn"), $"iteration {i}");
        }
    }

    // Plan A10, A13, CAP-05-BR-11: at 3.000 s the landing and Sam's removal race. Either it landed and
    // was then cleared, or it was stopped; never a shown winner who isn't an entrant.
    [TestMethod]
    public void LandingRacingRemovalIsConsistent()
    {
        var landedThenCleared = 0;
        var stopped = 0;
        for (var i = 0; i < 1_000; i++)
        {
            var f = new SessionFixture();
            var s = f.Create(keepDisconnectedEntrants: false);
            f.Shrink(s.SessionId);
            f.Enter(s.SessionId, "Ana");
            var samHeard = new List<EntryState>();
            var sam = f.Enter(s.SessionId, "Sam", circuitId: "sam-tab", onChanged: e => { lock (samHeard) { samHeard.Add(e); } });
            f.Service.EntrantCircuitDown(s.SessionId, sam.EntrantId!, "sam-tab");
            var host = new List<RaffleSessionSnapshot>();
            f.Service.Subscribe(s.SessionId, snap => { lock (host) { host.Add(snap); } }, _ => { });
            f.Picks.Next(1);
            f.Draw(s.SessionId);
            f.Time.Advance(TimeSpan.FromMilliseconds(2_999));

            using var start = new Barrier(2);
            var timer = Task.Run(() => { start.SignalAndWait(); f.Time.Advance(TimeSpan.FromMilliseconds(1)); });
            var removal = Task.Run(() => { start.SignalAndWait(); f.Service.RemoveDisconnectedNow(s.SessionId); });
            Task.WaitAll(timer, removal);

            // Both ways end the same: Ana alone, Ready, no overlay, no win, Show Winner enabled.
            var read = f.Service.Find(s.SessionId)!;
            CollectionAssert.AreEqual(new[] { "Ana" }, read.EntrantNames.ToArray(), $"iteration {i}");
            Assert.AreEqual(new DrawView(DrawState.Ready, 1, null, null, true, false), read.Draw, $"iteration {i}");
            Assert.IsEmpty(DrawServiceTests.WinsOf(f, s.SessionId), $"iteration {i}");
            foreach (var snap in host.Where(h => h.Draw.ShownWinnerName is not null))
            {
                CollectionAssert.Contains(snap.EntrantNames.ToArray(), snap.Draw.ShownWinnerName, $"iteration {i}: a shown winner who isn't an entrant");
            }

            if (host.Any(h => h.Draw.ShownWinnerName == "Sam"))
            {
                landedThenCleared++;
            }
            else
            {
                stopped++;
            }
        }

        Assert.AreEqual(1_000, landedThenCleared + stopped);
    }
}
