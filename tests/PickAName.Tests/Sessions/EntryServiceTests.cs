using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>CAP-04-UC-01 and UC-02 through the session service: entering, the refusals and returning to an entry (plan A4).</summary>
[TestClass]
public class EntryServiceTests
{
    private const string BrowserA = SessionFixture.BrowserA;
    private const string BrowserB = SessionFixture.BrowserB;

    // CAP-04-WARN-01 to WARN-04, the spec's words (WARN-02 with CAP-04-CFG-02's default, 30).
    private const string Warn01 = "Enter your name to join.";
    private const string Warn02 = "Names can be up to 30 characters.";
    private const string Warn03 = "Someone here is already using that name. Try adding an initial or a nickname.";
    private const string Warn04 = "This session is full, so no more entries can be accepted. You can try again later in case a place opens up.";

    // AC-04-03, CAP-04-BR-11, CAP-03-BR-09
    [TestMethod]
    public void AC_04_03_AnEntryIsConnectedAndReachesHostSubscribers()
    {
        var f = new SessionFixture();
        var s = f.Create();
        var host = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(s.SessionId, host.Add, _ => { });

        var result = f.TryEnter(s.SessionId, "Sam Lee", circuitId: "sam-phone");

        Assert.AreEqual(EntryOutcome.Entered, result.Outcome);
        Assert.IsTrue(result.Success);
        Assert.IsTrue(result.Created);
        Assert.IsNull(result.ErrorMessage);
        Assert.IsNotNull(result.Subscription);
        Assert.AreEqual(new EntryState(2, "Holiday Party 2026", "Sam Lee", HasWon: false, Removed: null), result.State);

        // The host tab heard it once, at version 2, with the entrant connected.
        Assert.HasCount(1, host);
        Assert.AreEqual(2L, host[0].Version);
        Assert.AreEqual(new EntrantSnapshot(result.EntrantId!, "Sam Lee", true, false), host[0].Entrants.Single());

        var read = f.Service.Find(s.SessionId)!;
        Assert.AreEqual(1, read.EntrantCount);
        CollectionAssert.AreEqual(new[] { "Sam Lee" }, read.EntrantNames.ToArray());
        Assert.AreEqual(2L, read.Version);
        Assert.AreEqual(1, f.EntrantCircuitCount());
    }

    // AC-04-05, AC-04-06, CAP-04-BR-01, PR-TEST-03
    [TestMethod]
    public void AC_04_05_06_RefusalsShowTheSpecTextAndMakeNothing()
    {
        var f = new SessionFixture();
        var s = f.Create();
        var host = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(s.SessionId, host.Add, _ => { });
        var thirtyOne = string.Concat(Enumerable.Repeat("\u00E9", 31));

        var refusals = new[]
        {
            (f.TryEnter(s.SessionId, ""), EntryOutcome.Empty, Warn01),
            (f.TryEnter(s.SessionId, "   "), EntryOutcome.Empty, Warn01),
            (f.TryEnter(s.SessionId, "\u200B"), EntryOutcome.Empty, Warn01),
            (f.TryEnter(s.SessionId, thirtyOne), EntryOutcome.TooLong, Warn02),
        };

        foreach (var (result, outcome, message) in refusals)
        {
            Assert.AreEqual(outcome, result.Outcome);
            Assert.AreEqual(message, result.ErrorMessage);
            Assert.IsFalse(result.Created);
            Assert.IsNull(result.EntrantId);
            Assert.IsNull(result.State);
            Assert.IsNull(result.Subscription);
        }

        var read = f.Service.Find(s.SessionId)!;
        Assert.AreEqual(0, read.EntrantCount);
        Assert.AreEqual(1L, read.Version);
        Assert.IsEmpty(host);
        Assert.AreEqual(0, f.EntrantCircuitCount());
        Assert.IsEmpty(f.Activity.Named("EntrantJoined"));

        // AC-04-06: 30 such characters, accented letters (two forms) and emoji counted as one each, enter.
        var thirty = string.Concat(Enumerable.Repeat("\u00E9", 10)) + string.Concat(Enumerable.Repeat("e\u0301", 10))
            + string.Concat(Enumerable.Repeat("\U0001F44D\U0001F3FD", 10));
        Assert.AreEqual(EntryOutcome.Entered, f.TryEnter(s.SessionId, thirty).Outcome);
        Assert.AreEqual(1, f.Service.Find(s.SessionId)!.EntrantCount);
    }

    // CAP-04-CFG-02, CAP-04-WARN-02: the limit and the message follow configuration.
    [TestMethod]
    public void TheNameLimitFollowsConfiguration()
    {
        var f = new SessionFixture(maxEntrantNameLength: 10);
        var s = f.Create();

        var refused = f.TryEnter(s.SessionId, "Eleven char");

        Assert.AreEqual(EntryOutcome.TooLong, refused.Outcome);
        Assert.AreEqual("Names can be up to 10 characters.", refused.ErrorMessage);
        Assert.AreEqual(EntryOutcome.Entered, f.TryEnter(s.SessionId, "Ten chars!").Outcome);
    }

    // AC-04-07, AC-04-09, CAP-04-BR-02 (and the spec's worked examples)
    [TestMethod]
    public void AC_04_07_09_ATakenNameIsRefused()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Enter(s.SessionId, "Sam");
        f.Enter(s.SessionId, "sam lee");
        f.Enter(s.SessionId, "Stra\u00DFe");

        foreach (var typed in new[] { "sam", "SAM", "  Sam   Lee ", "STRASSE" })
        {
            var result = f.TryEnter(s.SessionId, typed);
            Assert.AreEqual(EntryOutcome.NameTaken, result.Outcome, typed);
            Assert.AreEqual(Warn03, result.ErrorMessage, typed);
        }

        // AC-04-09: a disconnected "Sam" in a session that keeps disconnected entrants still holds the name.
        var keep = f.Create(BrowserB, keepDisconnectedEntrants: true);
        var sam = f.Enter(keep.SessionId, "Sam", circuitId: "sam-phone");
        f.Service.EntrantCircuitDown(keep.SessionId, sam.EntrantId!, "sam-phone");
        Assert.IsFalse(f.Service.Find(keep.SessionId)!.Entrants.Single().IsConnected, "fixture: Sam is disconnected");

        var taken = f.TryEnter(keep.SessionId, "Sam");

        Assert.AreEqual(EntryOutcome.NameTaken, taken.Outcome);
        Assert.AreEqual(Warn03, taken.ErrorMessage);
        Assert.AreEqual(1, f.Service.Find(keep.SessionId)!.EntrantCount);
        Assert.AreEqual(3, f.Service.Find(s.SessionId)!.EntrantCount);
    }

    // AC-04-10, CAP-04-BR-02
    [TestMethod]
    public void AC_04_10_TwoDevicesRacingForOneNameMakeOneEntry()
    {
        for (var i = 0; i < 1000; i++)
        {
            var f = new SessionFixture();
            var s = f.Create();
            using var start = new Barrier(2);
            var racers = Enumerable.Range(0, 2)
                .Select(_ => Task.Run(() =>
                {
                    start.SignalAndWait();
                    return f.TryEnter(s.SessionId, "Sam");
                }))
                .ToArray();
            Task.WaitAll(racers);

            var outcomes = racers.Select(r => r.Result.Outcome).OrderBy(o => o).ToArray();
            CollectionAssert.AreEqual(new[] { EntryOutcome.Entered, EntryOutcome.NameTaken }, outcomes, $"iteration {i}");
            Assert.AreEqual(1, f.Service.Find(s.SessionId)!.EntrantCount, $"iteration {i}");
        }
    }

    // AC-04-12, CAP-04-UC-02, CAP-04-BR-03
    [TestMethod]
    public void AC_04_12_ADeviceReturnsToItsEntry()
    {
        var f = new SessionFixture();
        var s = f.Create();
        var phone = SessionFixture.NewCredential();
        var entered = f.Enter(s.SessionId, "Sam Lee", phone, "tab-1");
        f.Service.EntrantCircuitClosed(s.SessionId, entered.EntrantId!, "tab-1");
        var version = f.Service.Find(s.SessionId)!.Version;

        var opened = f.Service.OpenEntry(s.SessionId, phone);

        Assert.AreEqual(OpenEntryOutcome.Entered, opened.Outcome);
        Assert.AreEqual("Holiday Party 2026", opened.SessionName);
        Assert.AreEqual(new EntryState(version, "Holiday Party 2026", "Sam Lee", false, null), opened.State);
        Assert.IsNull(opened.RemovedPreviousName);
        Assert.AreEqual(0, f.EntrantCircuitCount(), "opening attaches nothing");

        var attached = f.Service.AttachEntry(s.SessionId, phone, "tab-2", _ => { }, _ => { });

        Assert.AreEqual(AttachEntryOutcome.Entered, attached.Outcome);
        Assert.AreEqual(entered.EntrantId, attached.EntrantId);
        Assert.AreEqual("Sam Lee", attached.State!.EntrantName);
        var read = f.Service.Find(s.SessionId)!;
        Assert.AreEqual(1, read.EntrantCount);
        Assert.IsTrue(read.Entrants.Single().IsConnected);
    }

    // AC-04-13, CAP-04-BR-03, CAP-04-UC-01 5.alt.1, plan A5
    [TestMethod]
    public void AC_04_13_ASecondSubmissionFromTheSameDeviceReturnsTheFirstEntry()
    {
        var f = new SessionFixture();
        var s = f.Create();
        var phone = SessionFixture.NewCredential();
        var first = f.Enter(s.SessionId, "Sam", phone, "tab-1");

        // A double tap from the same tab, then the form in a second tab with another name.
        var again = f.TryEnter(s.SessionId, "Sam", phone, "tab-1");
        var second = f.TryEnter(s.SessionId, "Ben", phone, "tab-2");

        foreach (var result in new[] { again, second })
        {
            Assert.AreEqual(EntryOutcome.Entered, result.Outcome);
            Assert.IsFalse(result.Created);
            Assert.AreEqual(first.EntrantId, result.EntrantId);
            Assert.AreEqual("Sam", result.State!.EntrantName);
            Assert.IsNotNull(result.Subscription);
        }

        var read = f.Service.Find(s.SessionId)!;
        Assert.AreEqual(1, read.EntrantCount);
        CollectionAssert.AreEqual(new[] { "Sam" }, read.EntrantNames.ToArray());
        Assert.HasCount(1, f.Activity.Named("EntrantJoined"));
        Assert.AreEqual(2, f.EntrantCircuitCount(), "both tabs are attached to the one entry");
    }

    // AC-04-14, CAP-04-BR-03
    [TestMethod]
    public void AC_04_14_AnotherDeviceCannotReachAnEntryByName()
    {
        var f = new SessionFixture();
        var s = f.Create();
        f.Enter(s.SessionId, "Sam");
        var other = SessionFixture.NewCredential();

        var opened = f.Service.OpenEntry(s.SessionId, other);
        Assert.AreEqual(OpenEntryOutcome.Form, opened.Outcome);
        Assert.IsNull(opened.State);
        Assert.IsNull(opened.RemovedPreviousName);

        Assert.AreEqual(EntryOutcome.NameTaken, f.TryEnter(s.SessionId, "Sam", other).Outcome);
        Assert.AreEqual(AttachEntryOutcome.NoEntry, f.Service.AttachEntry(s.SessionId, other, "tab-x", _ => { }, _ => { }).Outcome);
        Assert.AreEqual(1, f.EntrantCircuitCount());
    }

    // AC-04-15, CAP-04-BR-04, CAP-03-BR-11
    [TestMethod]
    public void AC_04_15_The500thEntryIsTheLast()
    {
        var f = new SessionFixture();
        var s = f.Create();
        for (var i = 1; i <= 499; i++)
        {
            f.Enter(s.SessionId, "Entrant " + i);
        }

        Assert.AreEqual(EntryOutcome.Entered, f.TryEnter(s.SessionId, "Sam").Outcome, "499 entrants: the next is entered");
        Assert.AreEqual(500, f.Service.Find(s.SessionId)!.EntrantCount);

        var refused = f.TryEnter(s.SessionId, "Ana");

        Assert.AreEqual(EntryOutcome.Full, refused.Outcome);
        Assert.AreEqual(Warn04, refused.ErrorMessage);
        var read = f.Service.Find(s.SessionId)!;
        Assert.AreEqual(500, read.EntrantCount);
        Assert.DoesNotContain("Ana", read.EntrantNames);
        // 1 at creation + 500 entries; the refusal changes nothing.
        Assert.AreEqual(501L, read.Version);
    }

    // AC-04-16, CAP-04-BR-04
    [TestMethod]
    public void AC_04_16_RacingEntriesNeverPassTheLimit()
    {
        for (var i = 0; i < 100; i++)
        {
            var f = new SessionFixture();
            var s = f.Create();
            for (var n = 1; n <= 499; n++)
            {
                f.Enter(s.SessionId, "Entrant " + n);
            }

            using var start = new Barrier(2);
            var racers = new[] { "Sam", "Ana" }
                .Select(name => Task.Run(() =>
                {
                    start.SignalAndWait();
                    return f.TryEnter(s.SessionId, name);
                }))
                .ToArray();
            Task.WaitAll(racers);

            var outcomes = racers.Select(r => r.Result.Outcome).OrderBy(o => o).ToArray();
            CollectionAssert.AreEqual(new[] { EntryOutcome.Entered, EntryOutcome.Full }, outcomes, $"iteration {i}");
            Assert.AreEqual(Warn04, racers.Single(r => r.Result.Outcome == EntryOutcome.Full).Result.ErrorMessage);
            Assert.AreEqual(500, f.Service.Find(s.SessionId)!.EntrantCount, $"iteration {i}");
        }
    }

    // AC-04-17, CAP-04-BR-04, CAP-04-DEC-10
    [TestMethod]
    public void AC_04_17_AFullSessionLetsItsEntrantsReturn()
    {
        var f = new SessionFixture();
        var s = f.Create();
        var phone = SessionFixture.NewCredential();
        var mine = f.Enter(s.SessionId, "Sam", phone);
        for (var i = 2; i <= 500; i++)
        {
            f.Enter(s.SessionId, "Entrant " + i);
        }

        Assert.AreEqual(EntryOutcome.Full, f.TryEnter(s.SessionId, "Ana").Outcome, "fixture: the session is full");

        Assert.AreEqual(OpenEntryOutcome.Entered, f.Service.OpenEntry(s.SessionId, phone).Outcome);
        var attached = f.Service.AttachEntry(s.SessionId, phone, "refreshed-tab", _ => { }, _ => { });
        Assert.AreEqual(AttachEntryOutcome.Entered, attached.Outcome);
        Assert.AreEqual(mine.EntrantId, attached.EntrantId);
        var resubmitted = f.TryEnter(s.SessionId, "Sam", phone);
        Assert.AreEqual(EntryOutcome.Entered, resubmitted.Outcome);
        Assert.IsFalse(resubmitted.Created);
        Assert.AreEqual(500, f.Service.Find(s.SessionId)!.EntrantCount);
    }

    // AC-04-23, CAP-04-BR-09, CAP-03-BR-12
    [TestMethod]
    public void AC_04_23_TheHostBrowserCannotEnterItsOwnSession()
    {
        var f = new SessionFixture();
        var s = f.Create(BrowserA);

        var opened = f.Service.OpenEntry(s.SessionId, BrowserA);
        var entered = f.TryEnter(s.SessionId, "Sam", BrowserA);

        Assert.AreEqual(OpenEntryOutcome.Host, opened.Outcome);
        Assert.IsNull(opened.State);
        Assert.AreEqual(EntryOutcome.HostCannotEnter, entered.Outcome);
        Assert.IsNull(entered.EntrantId);
        Assert.IsNull(entered.Subscription);
        Assert.AreEqual(0, f.Service.Find(s.SessionId)!.EntrantCount);
        Assert.AreEqual(1L, f.Service.Find(s.SessionId)!.Version);
        Assert.AreEqual(0, f.EntrantCircuitCount());
        Assert.IsEmpty(f.Activity.Named("EntrantJoined"));
    }

    // AC-04-24, CAP-04-DEC-12
    [TestMethod]
    public void AC_04_24_AHostOfAnotherSessionCanEnter()
    {
        var f = new SessionFixture();
        f.Create(BrowserA, name: "Session A");
        var b = f.Create(BrowserB, name: "Session B");

        var opened = f.Service.OpenEntry(b.SessionId, BrowserA);
        var entered = f.TryEnter(b.SessionId, "Sam", BrowserA);

        Assert.AreEqual(OpenEntryOutcome.Form, opened.Outcome);
        Assert.AreEqual("Session B", opened.SessionName);
        Assert.AreEqual(EntryOutcome.Entered, entered.Outcome);
        Assert.IsTrue(entered.Created);
        CollectionAssert.AreEqual(new[] { "Sam" }, f.Service.Find(b.SessionId)!.EntrantNames.ToArray());
    }

    // AC-04-25, AC-04-26, CAP-04-BR-10, CAP-03-WARN-04
    [TestMethod]
    [DataRow("never existed")]
    [DataRow("ended by the host")]
    [DataRow("replaced")]
    [DataRow("expired")]
    public void AC_04_25_26_EndedOrUnknownSessionsTakeNoEntries(string how)
    {
        var f = new SessionFixture();
        var s = f.Create();
        var phone = SessionFixture.NewCredential();
        var formEnded = new List<SessionEnded>();
        f.Service.SubscribeEnded(s.SessionId, formEnded.Add);
        var id = s.SessionId;
        switch (how)
        {
            case "never existed": id = "k7Qm2xVt9LpR"; break;
            case "ended by the host": f.Service.End(id, BrowserA); break;
            case "replaced": f.Create(name: "Next", replaceSessionId: id); break;
            case "expired": f.Service.ExpireNow(id); break;
        }

        Assert.AreEqual(OpenEntryOutcome.Ended, f.Service.OpenEntry(id, phone).Outcome);
        var entered = f.TryEnter(id, "Sam", phone);
        Assert.AreEqual(EntryOutcome.Ended, entered.Outcome);
        Assert.AreEqual("This session has ended.", entered.ErrorMessage);
        Assert.IsNull(entered.Subscription);
        Assert.AreEqual(AttachEntryOutcome.Ended, f.Service.AttachEntry(id, phone, "tab-1", _ => { }, _ => { }).Outcome);
        Assert.AreEqual(0, f.EntrantCircuitCount());
        Assert.IsEmpty(f.Activity.Named("EntrantJoined"));

        // AC-04-26: the open form heard the end (none for an id that never existed here).
        Assert.HasCount(how == "never existed" ? 0 : 1, formEnded);
    }
}
