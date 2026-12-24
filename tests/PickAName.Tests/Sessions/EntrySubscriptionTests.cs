using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>Plan A5 and A7: phones hear their own entry and the end, never every join.</summary>
[TestClass]
public class EntrySubscriptionTests
{
    /// <summary>CAP-04-WARN-05 with the default CAP-04-CFG-01.</summary>
    private const string Warn05 = "You were removed from the drawing because your phone was disconnected for more than 2 minutes. Enter your name to join again.";

    // Plan A7, CAP-04-BR-11, CAP-03-IF-02
    [TestMethod]
    public void AnEntrantHearsOnlyItsOwnChangesAndTheEnd()
    {
        var f = new SessionFixture();
        var s = f.Create(keepDisconnectedEntrants: false);
        var heard = new List<EntryState>[100];
        var ended = new int[100];
        var ids = new string[100];
        for (var i = 0; i < 100; i++)
        {
            var n = i;
            heard[n] = [];
            ids[n] = f.Enter(s.SessionId, "Entrant " + n, circuitId: "tab-" + n,
                onChanged: heard[n].Add, onEnded: _ => Interlocked.Increment(ref ended[n])).EntrantId!;
        }

        // Another joins: no phone hears it.
        f.Enter(s.SessionId, "Late");
        Assert.IsTrue(heard.All(h => h.Count == 0));

        // Entrant 7 drops and is removed: only entrant 7 hears, once.
        f.Service.EntrantCircuitDown(s.SessionId, ids[7], "tab-7");
        f.Time.Advance(TimeSpan.FromMinutes(2));
        var version = f.Service.Find(s.SessionId)!.Version;
        Assert.HasCount(1, heard[7]);
        Assert.AreEqual(new EntryState(version, "Holiday Party 2026", "Entrant 7", HasWon: false,
            new RemovalNotice(RemovalCause.Disconnected, Warn05)), heard[7][0]);
        Assert.AreEqual(1, heard.Count(h => h.Count > 0));

        // The session ends: every remaining entrant hears it once; entrant 7 is no longer subscribed.
        f.Service.End(s.SessionId, SessionFixture.BrowserA);
        for (var i = 0; i < 100; i++)
        {
            Assert.AreEqual(i == 7 ? 0 : 1, ended[i], $"entrant {i}");
        }
    }

    // Plan A7, CAP-03-IF-02, CAP-04-UC-01 4.exc.5
    [TestMethod]
    public void AnOpenFormHearsTheEnd()
    {
        var f = new SessionFixture();
        var s = f.Create();
        var ended = new List<SessionEnded>();
        f.Service.SubscribeEnded(s.SessionId, ended.Add);
        f.Enter(s.SessionId, "Sam");

        f.Service.End(s.SessionId, SessionFixture.BrowserA);

        Assert.HasCount(1, ended);
        Assert.AreEqual(new SessionEnded(s.SessionId, EndReason.HostEnded, 3), ended[0]);
    }

    // Plan A5 (review round 2 m1)
    [TestMethod]
    public void AttachEntryAttachesAndSubscribesInOneStep()
    {
        var f = new SessionFixture();
        var s = f.Create(keepDisconnectedEntrants: false);
        var phone = SessionFixture.NewCredential();
        var sam = f.Enter(s.SessionId, "Sam", phone, "tab-1");
        var heard = new List<EntryState>();

        var attached = f.Service.AttachEntry(s.SessionId, phone, "tab-2", heard.Add, _ => { });

        Assert.AreEqual(AttachEntryOutcome.Entered, attached.Outcome);
        Assert.AreEqual(sam.EntrantId, attached.EntrantId);
        Assert.AreEqual(new EntryState(2, "Holiday Party 2026", "Sam", false, null), attached.State);
        Assert.IsNotNull(attached.Subscription);
        Assert.AreEqual(2, f.EntrantCircuitCount());

        // A removal right after the attach is heard by that subscriber.
        f.Service.EntrantDetached(s.SessionId, sam.EntrantId!, "tab-1");
        f.Service.EntrantCircuitDown(s.SessionId, sam.EntrantId!, "tab-2");
        f.Time.Advance(TimeSpan.FromMinutes(2));
        Assert.HasCount(1, heard);
        Assert.AreEqual(new RemovalNotice(RemovalCause.Disconnected, Warn05), heard[0].Removed);
        Assert.AreEqual("Sam", heard[0].EntrantName);

        // The entry went before this tab attached: Removed with the name and WARN-05, nothing attached.
        var late = f.Service.AttachEntry(s.SessionId, phone, "tab-3", _ => { }, _ => { });
        Assert.AreEqual(AttachEntryOutcome.Removed, late.Outcome);
        Assert.AreEqual("Sam", late.RemovedPreviousName);
        Assert.AreEqual(new RemovalNotice(RemovalCause.Disconnected, Warn05), late.Removed);
        Assert.IsNull(late.Subscription);
        Assert.AreEqual(0, f.EntrantCircuitCount());

        // An ended session: Ended.
        f.Service.End(s.SessionId, SessionFixture.BrowserA);
        Assert.AreEqual(AttachEntryOutcome.Ended, f.Service.AttachEntry(s.SessionId, phone, "tab-4", _ => { }, _ => { }).Outcome);
    }

    // Pre-build review m5: a repeat from the same circuit replaces its subscription.
    [TestMethod]
    public void ARepeatFromTheSameCircuitReplacesItsSubscription()
    {
        var f = new SessionFixture();
        var s = f.Create(keepDisconnectedEntrants: false);
        var phone = SessionFixture.NewCredential();
        var first = new List<EntryState>();
        var second = new List<EntryState>();
        var third = new List<EntryState>();
        var firstEnded = 0;
        var thirdEnded = 0;

        var entered = f.Enter(s.SessionId, "Sam", phone, "tab-1", first.Add, _ => firstEnded++);
        f.TryEnter(s.SessionId, "Sam", phone, "tab-1", second.Add);
        var attached = f.Service.AttachEntry(s.SessionId, phone, "tab-1", third.Add, _ => thirdEnded++);

        // Disposing a replaced subscription leaves the current one in place.
        entered.Subscription!.Dispose();
        Assert.AreEqual(1, f.EntrantCircuitCount());

        f.Service.EntrantCircuitDown(s.SessionId, entered.EntrantId!, "tab-1");
        f.Time.Advance(TimeSpan.FromMinutes(2));

        Assert.IsEmpty(first);
        Assert.IsEmpty(second);
        Assert.HasCount(1, third);
        Assert.AreEqual(RemovalCause.Disconnected, third[0].Removed?.Cause);
        Assert.IsNotNull(attached.Subscription);

        // The same for the end.
        var again = f.Enter(s.SessionId, "Sam", phone, "tab-1", first.Add, _ => firstEnded++);
        f.Service.AttachEntry(s.SessionId, phone, "tab-1", third.Add, _ => thirdEnded++);
        f.Service.End(s.SessionId, SessionFixture.BrowserA);
        Assert.AreEqual(0, firstEnded);
        Assert.AreEqual(1, thirdEnded);
        Assert.IsNotNull(again.Subscription);
    }

    // Plan A7: a disposed entry subscription hears nothing.
    [TestMethod]
    public void ADisposedEntrySubscriptionHearsNothing()
    {
        var f = new SessionFixture();
        var s = f.Create(keepDisconnectedEntrants: false);
        var heard = new List<EntryState>();
        var ended = 0;
        var sam = f.Enter(s.SessionId, "Sam", circuitId: "tab-1", onChanged: heard.Add, onEnded: _ => ended++);

        sam.Subscription!.Dispose();
        f.Service.EntrantCircuitDown(s.SessionId, sam.EntrantId!, "tab-1");
        f.Time.Advance(TimeSpan.FromMinutes(2));
        f.Service.End(s.SessionId, SessionFixture.BrowserA);

        Assert.IsEmpty(heard);
        Assert.AreEqual(0, ended);
    }
}
