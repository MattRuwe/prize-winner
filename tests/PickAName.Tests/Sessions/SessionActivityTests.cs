using PickAName.Core.Sessions;
using PickAName.Core.Telemetry;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>AC-03-24, CAP-03-AE-01 to AE-03, CAP-03-DEC-14, through a fake recorder (PR-TEST-16).</summary>
[TestClass]
public class SessionActivityTests
{
    // AC-03-24, CAP-03-DEC-14, PR-SEC-12
    [TestMethod]
    public void AC_03_24_EachLifecycleEventIsRecordedOnceWithoutNames()
    {
        var f = new SessionFixture();

        // Refusals record nothing: a name too long, another browser's end, an unknown id's end.
        f.Service.Create(SessionFixture.BrowserA, new string('x', 61));
        Assert.IsEmpty(f.Activity.Events);

        // Create (AE-01).
        var hosted = f.Create(name: "Holiday Party 2026", look: SessionLook.GameShow);
        f.Enter(hosted.SessionId, "Ana Lopez");
        f.Enter(hosted.SessionId, "Ben Okafor");
        f.Service.End(hosted.SessionId, SessionFixture.BrowserB);
        f.Service.End("k7Qm2xVt9LpR", SessionFixture.BrowserA);
        Assert.HasCount(1, Lifecycle(f));

        // Host end (AE-02 HostEnded).
        f.Service.End(hosted.SessionId, SessionFixture.BrowserA);

        // Replace (AE-02 Replaced, then AE-01 with replacedPreviousSession).
        var toReplace = f.Create(name: null, keepDisconnectedEntrants: false, look: SessionLook.PrizeBalls);
        f.Enter(toReplace.SessionId, "Cy Park");
        var replacement = f.Create(name: "Second drawing", replaceSessionId: toReplace.SessionId, look: SessionLook.WarpSpeed);

        // Expiry (AE-03).
        var abandoned = f.Create(SessionFixture.BrowserB, name: "Office raffle", look: SessionLook.NameStickers);
        f.Time.Advance(TimeSpan.FromMinutes(30));
        f.Service.ExpireAbsentSessions();

        // CAP-07-DEC-09: each create carries its look, as text.
        // The entries record CAP-04-AE-01, checked in AC_04_30; here only the session's own events.
        var events = Lifecycle(f);
        var expected = new (string Action, string Category, Dictionary<string, object?> Properties)[]
        {
            ("RaffleSessionCreated", "Create", new() { ["sessionId"] = hosted.SessionId, ["hasName"] = true, ["keepDisconnectedEntrants"] = true, ["replacedPreviousSession"] = false, ["look"] = "GameShow" }),
            ("RaffleSessionEnded", "Delete", new() { ["sessionId"] = hosted.SessionId, ["entrantCount"] = 2, ["winCount"] = 0, ["endReason"] = "HostEnded" }),
            ("RaffleSessionCreated", "Create", new() { ["sessionId"] = toReplace.SessionId, ["hasName"] = false, ["keepDisconnectedEntrants"] = false, ["replacedPreviousSession"] = false, ["look"] = "PrizeBalls" }),
            ("RaffleSessionEnded", "Delete", new() { ["sessionId"] = toReplace.SessionId, ["entrantCount"] = 1, ["winCount"] = 0, ["endReason"] = "Replaced" }),
            ("RaffleSessionCreated", "Create", new() { ["sessionId"] = replacement.SessionId, ["hasName"] = true, ["keepDisconnectedEntrants"] = true, ["replacedPreviousSession"] = true, ["look"] = "WarpSpeed" }),
            ("RaffleSessionCreated", "Create", new() { ["sessionId"] = abandoned.SessionId, ["hasName"] = true, ["keepDisconnectedEntrants"] = true, ["replacedPreviousSession"] = false, ["look"] = "NameStickers" }),
            // The replacement and the abandoned session were both created at the start and never
            // attached, so both expire at 30:00; the store's order isn't promised, so match by id.
        };

        Assert.HasCount(8, events);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.AreEqual(expected[i].Action, events[i].Action, $"event {i}");
            Assert.AreEqual(expected[i].Category, events[i].ActionCategory, $"event {i}");
            Assert.AreEqual(ActivityOutcome.Success, events[i].Outcome, $"event {i}");
            CollectionAssert.AreEquivalent(expected[i].Properties.ToList(), events[i].Properties.ToList(), $"event {i}");
        }

        var expiries = events.Skip(6).ToList();
        foreach (var e in expiries)
        {
            Assert.AreEqual("RaffleSessionExpired", e.Action);
            Assert.AreEqual("SessionLifecycle", e.ActionCategory);
            Assert.AreEqual(ActivityOutcome.Success, e.Outcome);
        }

        var byId = expiries.ToDictionary(e => (string)e.Properties["sessionId"]!);
        CollectionAssert.AreEquivalent(
            new Dictionary<string, object?> { ["sessionId"] = replacement.SessionId, ["entrantCount"] = 0, ["winCount"] = 0 }.ToList(),
            byId[replacement.SessionId].Properties.ToList());
        CollectionAssert.AreEquivalent(
            new Dictionary<string, object?> { ["sessionId"] = abandoned.SessionId, ["entrantCount"] = 0, ["winCount"] = 0 }.ToList(),
            byId[abandoned.SessionId].Properties.ToList());

        // No session name, entrant name or credential (or its hash) in any value.
        var forbidden = new[]
        {
            "Holiday Party 2026", "Second drawing", "Office raffle", "Ana Lopez", "Ben Okafor", "Cy Park",
            SessionFixture.BrowserA, SessionFixture.BrowserB,
            Core.Sessions.HostCredential.Hash(SessionFixture.BrowserA), Core.Sessions.HostCredential.Hash(SessionFixture.BrowserB),
        };
        foreach (var value in f.Activity.Events.SelectMany(e => e.Properties.Values).Select(v => v?.ToString() ?? ""))
        {
            foreach (var bad in forbidden)
            {
                Assert.DoesNotContain(bad, value);
            }
        }
    }

    private static List<RecordedActivity> Lifecycle(SessionFixture f) =>
        f.Activity.Events.Where(e => e.Action != "EntrantJoined").ToList();

    // AC-04-30, CAP-04-AE-01, CAP-04-DEC-13, PR-SEC-12
    [TestMethod]
    public void AC_04_30_EntrantJoinedIsRecordedOnceWithoutNames()
    {
        var f = new SessionFixture();
        var s = f.Create(keepDisconnectedEntrants: false);
        var id = s.SessionId;
        var ana = SessionFixture.NewCredential();
        var ben = SessionFixture.NewCredential();
        var before = f.Activity.Events.Count;

        // Refusals record nothing: empty, too long, the host's own browser, a taken name, an ended session.
        f.TryEnter(id, " ");
        f.TryEnter(id, new string('x', 31));
        f.TryEnter(id, "Ana Lopez", SessionFixture.BrowserA);
        f.Enter(id, "Ana Lopez", ana, "ana-tab");
        f.TryEnter(id, "ANA LOPEZ");
        f.TryEnter("k7Qm2xVt9LpR", "Cy Park");

        // A second entrant, a return to an entry, a removal, then the removed device entering again.
        var benEntry = f.Enter(id, "Ben Okafor", ben, "ben-tab");
        f.TryEnter(id, "Ben Okafor", ben, "ben-tab-2");
        f.Service.EntrantCircuitClosed(id, benEntry.EntrantId!, "ben-tab");
        f.Service.EntrantCircuitClosed(id, benEntry.EntrantId!, "ben-tab-2");
        f.Time.Advance(TimeSpan.FromMinutes(2));
        f.Enter(id, "Ben Okafor", ben, "ben-tab-3");

        var events = f.Activity.Events.Skip(before).ToList();
        var expected = new[]
        {
            new Dictionary<string, object?> { ["sessionId"] = id, ["entrantCount"] = 1, ["reentry"] = false },
            new Dictionary<string, object?> { ["sessionId"] = id, ["entrantCount"] = 2, ["reentry"] = false },
            new Dictionary<string, object?> { ["sessionId"] = id, ["entrantCount"] = 2, ["reentry"] = true },
        };
        Assert.HasCount(3, events);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.AreEqual("EntrantJoined", events[i].Action, $"event {i}");
            Assert.AreEqual("Create", events[i].ActionCategory, $"event {i}");
            Assert.AreEqual(ActivityOutcome.Success, events[i].Outcome, $"event {i}");
            CollectionAssert.AreEquivalent(expected[i].ToList(), events[i].Properties.ToList(), $"event {i}");
        }

        // No entrant or session name, credential or device key in any value.
        var forbidden = new[]
        {
            "Ana Lopez", "Ben Okafor", "Holiday Party 2026", ana, ben, SessionFixture.BrowserA,
            DeviceEntryKey.For(id, ana), DeviceEntryKey.For(id, ben),
        };
        foreach (var value in f.Activity.Events.SelectMany(e => e.Properties.Values).Select(v => v?.ToString() ?? ""))
        {
            foreach (var bad in forbidden)
            {
                Assert.DoesNotContain(bad, value);
            }
        }
    }

    // AC-05-24, CAP-05-AE-01, CAP-05-DEC-14, PR-SEC-12: CAP-05-CALC-01's worked example, one event per
    // draw at the press, exact properties; refused draws record nothing.
    [TestMethod]
    public void AC_05_24_WinnerDrawnIsRecordedOnceWithoutNames()
    {
        var f = new SessionFixture();
        var s = f.Create();
        var id = s.SessionId;
        f.Shrink(id);

        // Refused: no entrants, another browser, no credential, an ended session.
        f.Service.Draw(id, SessionFixture.BrowserA);
        f.Enter(id, "Ana Lopez");
        f.Enter(id, "Ben Okafor");
        f.Enter(id, "Cy Park");
        f.Service.Draw(id, SessionFixture.BrowserB);
        f.Service.Draw(id, null);

        // Draws 1 to 3: Ben, Cy, Ana. Refused in between: during a reveal, during the lockout.
        f.Picks.Next(1, 1, 0, 0, 2);
        f.Draw(id);
        f.Service.Draw(id, SessionFixture.BrowserA);
        f.Time.Advance(TimeSpan.FromSeconds(3));
        f.Service.Draw(id, SessionFixture.BrowserA);
        f.Time.Advance(TimeSpan.FromSeconds(2));
        f.Draw(id);
        f.LandAndUnlock();
        f.Draw(id);
        f.LandAndUnlock();

        // Dee enters; draw 4 is Dee; draw 5 starts round 2 over all four.
        f.Enter(id, "Dee Ng");
        f.Draw(id);
        f.LandAndUnlock();
        f.Draw(id);

        var expected = new[]
        {
            new Dictionary<string, object?> { ["sessionId"] = id, ["roundNumber"] = 1, ["drawNumber"] = 1, ["eligibleCount"] = 3, ["entrantCount"] = 3, ["startedNewRound"] = false },
            new Dictionary<string, object?> { ["sessionId"] = id, ["roundNumber"] = 1, ["drawNumber"] = 2, ["eligibleCount"] = 2, ["entrantCount"] = 3, ["startedNewRound"] = false },
            new Dictionary<string, object?> { ["sessionId"] = id, ["roundNumber"] = 1, ["drawNumber"] = 3, ["eligibleCount"] = 1, ["entrantCount"] = 3, ["startedNewRound"] = false },
            new Dictionary<string, object?> { ["sessionId"] = id, ["roundNumber"] = 1, ["drawNumber"] = 4, ["eligibleCount"] = 1, ["entrantCount"] = 4, ["startedNewRound"] = false },
            new Dictionary<string, object?> { ["sessionId"] = id, ["roundNumber"] = 2, ["drawNumber"] = 5, ["eligibleCount"] = 4, ["entrantCount"] = 4, ["startedNewRound"] = true },
        };
        var events = f.Activity.Named("WinnerDrawn");
        Assert.HasCount(5, events);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.AreEqual("Create", events[i].ActionCategory, $"event {i}");
            Assert.AreEqual(ActivityOutcome.Success, events[i].Outcome, $"event {i}");
            CollectionAssert.AreEquivalent(expected[i].ToList(), events[i].Properties.ToList(), $"event {i}");
        }

        // Ended: refused, nothing recorded.
        f.Service.End(id, SessionFixture.BrowserA);
        f.Service.Draw(id, SessionFixture.BrowserA);
        Assert.HasCount(5, f.Activity.Named("WinnerDrawn"));

        // No entrant or session name, credential or its hash in any value.
        var forbidden = new[]
        {
            "Ana Lopez", "Ben Okafor", "Cy Park", "Dee Ng", "Holiday Party 2026",
            SessionFixture.BrowserA, Core.Sessions.HostCredential.Hash(SessionFixture.BrowserA),
        };
        foreach (var value in f.Activity.Events.SelectMany(e => e.Properties.Values).Select(v => v?.ToString() ?? ""))
        {
            foreach (var bad in forbidden)
            {
                Assert.DoesNotContain(bad, value);
            }
        }
    }

    // AC-06-23, CAP-06-AE-01, CAP-06-DEC-11, PR-SEC-12: one event for a removal, exact properties; refusals
    // and an unblock record nothing. (A cancel never reaches the service.)
    [TestMethod]
    public void AC_06_23_EntrantRemovedByHostIsRecordedOnceWithoutNames()
    {
        var f = new SessionFixture();
        var s = f.Create();
        var id = s.SessionId;
        f.Shrink(id);
        var samPhone = SessionFixture.NewCredential();
        var ana = f.Enter(id, "Ana Lopez").EntrantId!;
        f.Enter(id, "Ben Okafor");
        var sam = f.Enter(id, "Sam Lee", samPhone).EntrantId!;
        f.Picks.Next(2);
        f.Draw(id);

        // Refused: during the reveal, another browser, no credential, an unknown entry, an unknown session.
        f.Service.RemoveByHost(id, SessionFixture.BrowserA, sam, true);
        f.LandAndUnlock();
        f.Service.RemoveByHost(id, SessionFixture.BrowserB, sam, true);
        f.Service.RemoveByHost(id, null, sam, true);
        f.Service.RemoveByHost(id, SessionFixture.BrowserA, "no-such-entry", true);
        f.Service.RemoveByHost("k7Qm2xVt9LpR", SessionFixture.BrowserA, sam, true);
        Assert.IsEmpty(f.Activity.Named("EntrantRemovedByHost"));
        var before = f.Activity.Events.Count;

        // Sam, who has won, with a block: 2 of the 3 are left. Then the unblock, twice.
        f.Service.RemoveByHost(id, SessionFixture.BrowserA, sam, true);
        var blockId = f.Service.Find(id)!.Blocked.Single().BlockId;
        f.Service.Unblock(id, SessionFixture.BrowserA, blockId);
        f.Service.Unblock(id, SessionFixture.BrowserA, blockId);

        Assert.HasCount(before + 1, f.Activity.Events, "the removal and nothing else");
        AssertRemoved(f.Activity.Events[^1], id, entrantCount: 2, blocked: true, hadWon: true);

        // Ana, who hasn't won, without a block.
        f.Service.RemoveByHost(id, SessionFixture.BrowserA, ana, false);
        Assert.HasCount(before + 2, f.Activity.Events);
        AssertRemoved(f.Activity.Events[^1], id, entrantCount: 1, blocked: false, hadWon: false);

        var forbidden = new[]
        {
            "Ana Lopez", "Ben Okafor", "Sam Lee", "Holiday Party 2026", samPhone, SessionFixture.BrowserA, DeviceEntryKey.For(id, samPhone),
        };
        foreach (var value in f.Activity.Events.SelectMany(e => e.Properties.Values).Select(v => v?.ToString() ?? ""))
        {
            foreach (var bad in forbidden)
            {
                Assert.DoesNotContain(bad, value);
            }
        }
    }

    private static void AssertRemoved(RecordedActivity recorded, string sessionId, int entrantCount, bool blocked, bool hadWon)
    {
        Assert.AreEqual("EntrantRemovedByHost", recorded.Action);
        Assert.AreEqual("Delete", recorded.ActionCategory);
        Assert.AreEqual(ActivityOutcome.Success, recorded.Outcome);
        CollectionAssert.AreEquivalent(
            new Dictionary<string, object?>
            {
                ["sessionId"] = sessionId, ["entrantCount"] = entrantCount, ["blocked"] = blocked, ["hadWon"] = hadWon,
            }.ToList(),
            recorded.Properties.ToList());
    }
}
