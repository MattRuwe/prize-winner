using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>
/// Plan A1 and A7: one lock over the store, so racing operations leave one consistent state, and
/// snapshots delivered out of order are put back in order by version.
/// </summary>
[TestClass]
public class RaffleSessionConcurrencyTests
{
    private const int Iterations = 500;

    private static void Race(Action first, Action second)
    {
        using var start = new Barrier(2);
        var a = Task.Run(() => { start.SignalAndWait(); first(); });
        var b = Task.Run(() => { start.SignalAndWait(); second(); });
        Task.WaitAll(a, b);
    }

    // Plan A7
    [TestMethod]
    public void EndDuringSubscribeReportsEnded()
    {
        var endedAtSubscribe = 0;
        var endedLater = 0;
        for (var i = 0; i < Iterations; i++)
        {
            var f = new SessionFixture();
            var s = f.Create();
            var heardEnd = 0;
            SubscribeResult? result = null;

            Race(
                () => f.Service.End(s.SessionId, SessionFixture.BrowserA),
                () => result = f.Service.Subscribe(s.SessionId, _ => { }, _ => Interlocked.Increment(ref heardEnd)));

            if (result!.IsEnded)
            {
                Assert.AreEqual(0, heardEnd, $"iteration {i}: ended at subscribe and heard an end too");
                endedAtSubscribe++;
            }
            else
            {
                Assert.AreEqual(1, heardEnd, $"iteration {i}: subscribed to a live session and never heard it end");
                endedLater++;
            }
        }

        Assert.AreEqual(Iterations, endedAtSubscribe + endedLater);
    }

    // Plan A1, CAP-03-BR-04
    [TestMethod]
    public void CreateRacingEndLeavesOneConsistentState()
    {
        for (var i = 0; i < Iterations; i++)
        {
            var f = new SessionFixture();
            var old = f.Create();
            CreateSessionResult? created = null;
            EndSessionResult? ended = null;

            Race(
                () => created = f.Service.Create(SessionFixture.BrowserA, "Next", replaceSessionId: old.SessionId),
                () => ended = f.Service.End(old.SessionId, SessionFixture.BrowserA));

            // Either way the new session is created and is the browser's only live one.
            Assert.AreEqual(CreateOutcome.Created, created!.Outcome, $"iteration {i}");
            Assert.AreEqual(created.Session!.SessionId, f.Service.FindForHost(SessionFixture.BrowserA)!.SessionId);
            Assert.IsNull(f.Service.Find(old.SessionId));
            Assert.AreEqual((1, 1, 0, 1), f.StoreCounts());

            // One AE-02 and one AE-01 after the first create, whichever won.
            var later = f.Activity.Events.Skip(1).ToArray();
            Assert.HasCount(2, later, $"iteration {i}");
            var endEvent = later.Single(e => e.Action == "RaffleSessionEnded");
            var createEvent = later.Single(e => e.Action == "RaffleSessionCreated");
            if (ended!.Success)
            {
                // The host's end won: a plain create after it. The two threads record their events
                // after the lock, so either may be recorded first.
                Assert.AreEqual("HostEnded", endEvent.Properties["endReason"]);
                Assert.IsFalse((bool)createEvent.Properties["replacedPreviousSession"]!);
            }
            else
            {
                // The replace won: the end found nothing and recorded nothing, and the replace
                // recorded AE-02 before AE-01 (UC-01 2.alt.1.3).
                Assert.AreEqual(EndOutcome.SessionNotFound, ended.Outcome);
                CollectionAssert.AreEqual(new[] { endEvent, createEvent }, later, $"iteration {i}");
                Assert.AreEqual("Replaced", endEvent.Properties["endReason"]);
                Assert.IsTrue((bool)createEvent.Properties["replacedPreviousSession"]!);
            }
        }
    }

    // Plan A1, A8
    [TestMethod]
    public void ExpiryRacingReattachKeepsOrEndsConsistently()
    {
        for (var i = 0; i < Iterations; i++)
        {
            var f = new SessionFixture();
            var s = f.Create();
            f.Time.Advance(TimeSpan.FromMinutes(30));
            HostAttachResult attach = default;

            Race(
                () => f.Service.ExpireAbsentSessions(),
                () => attach = f.Service.HostAttached(s.SessionId, "tab-1"));

            var expired = f.Activity.Named("RaffleSessionExpired").Count;
            if (attach == HostAttachResult.Attached)
            {
                Assert.IsNotNull(f.Service.Find(s.SessionId), $"iteration {i}");
                Assert.AreEqual(0, expired, $"iteration {i}");
                Assert.AreEqual((1, 1, 1, 1), f.StoreCounts(), $"iteration {i}");
            }
            else
            {
                Assert.AreEqual(HostAttachResult.SessionEnded, attach);
                Assert.IsNull(f.Service.Find(s.SessionId), $"iteration {i}");
                Assert.AreEqual(1, expired, $"iteration {i}");
                Assert.AreEqual((0, 0, 0, 0), f.StoreCounts(), $"iteration {i}: ended with a tab attached");
            }
        }
    }

    // Plan A7 (pre-build review M1): SnapshotSequencer, which the host screen and entrant view use.
    [TestMethod]
    public void StaleSnapshotsAreIgnoredByVersion()
    {
        var sequencer = new SnapshotSequencer();

        Assert.IsTrue(sequencer.Accept(Snapshot(3)), "3 is newer than nothing");
        Assert.IsFalse(sequencer.Accept(Snapshot(2)), "2 arrived after 3");
        Assert.IsFalse(sequencer.Accept(Snapshot(3)), "3 again");
        Assert.IsTrue(sequencer.Accept(Snapshot(4)));
        Assert.IsFalse(sequencer.IsEnded);

        Assert.IsTrue(sequencer.AcceptEnded());
        Assert.IsTrue(sequencer.IsEnded);
        Assert.IsFalse(sequencer.Accept(Snapshot(5)), "nothing after Ended");
        Assert.IsFalse(sequencer.AcceptEnded(), "Ended is handled once");
    }

    private static RaffleSessionSnapshot Snapshot(long version) =>
        new("k7Qm2xVt9LpR", "Holiday Party 2026", true, "https://www.picka.name/join/k7Qm2xVt9LpR", "482913", version, [], 0,
            new DrawView(DrawState.Ready, 0, null, null, false, false), QrEnlarged: true, Blocked: [], Look: SessionLook.WarpSpeed);
}
