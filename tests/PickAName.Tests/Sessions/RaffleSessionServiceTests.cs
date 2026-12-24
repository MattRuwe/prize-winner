using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>CAP-03 create, find, end and replace (UC-01 to UC-03), against the spec's values.</summary>
[TestClass]
public class RaffleSessionServiceTests
{
    private const string BrowserA = SessionFixture.BrowserA;
    private const string BrowserB = SessionFixture.BrowserB;

    // 60 characters: 18 for "Holiday Party 2026", 42 for the rest (counted by hand: " for the whole
    // company and family members!" = 1+3+1+3+1+5+1+7+1+3+1+6+1+8 = 42).
    private const string Name60 = "Holiday Party 2026 for the whole company and family members!";
    private const string Name61 = Name60 + "!";

    // CAP-03-WARN-01 with CAP-03-CFG-03's default.
    private const string Warn01 = "Session names can be up to 60 characters.";

    // AC-03-01, CAP-03-BR-02
    [TestMethod]
    public void AC_03_01_CreateKeepsTheNameAndKeepDisconnectedDefaultsOn()
    {
        var f = new SessionFixture();

        var result = f.Service.Create(BrowserA, "Holiday Party 2026");

        Assert.AreEqual(CreateOutcome.Created, result.Outcome);
        Assert.IsTrue(result.Success);
        Assert.IsNull(result.ErrorMessage);
        Assert.IsNull(result.HostedSessionId);
        var created = result.Session!;
        Assert.MatchesRegex(new Regex("^[A-Za-z0-9]{12}$"), created.SessionId);
        Assert.AreEqual("Holiday Party 2026", created.Name);
        Assert.IsTrue(created.KeepDisconnectedEntrants);
        Assert.AreEqual("https://www.picka.name/join/" + created.SessionId, created.JoinLink);
        Assert.AreEqual(0, created.EntrantCount);
        Assert.AreEqual(0, created.WinCount);
        Assert.AreEqual(1L, created.Version);
        // CAP-05 RaffleSession: Ready, no draw yet, no winner shown; no entrants, so no draw (BR-06).
        Assert.AreEqual(new DrawView(DrawState.Ready, 0, null, null, false, false), created.Draw);

        // A fresh read through the service, by id and by host.
        var read = f.Service.Find(created.SessionId)!;
        Assert.AreEqual("Holiday Party 2026", read.Name);
        Assert.IsTrue(read.KeepDisconnectedEntrants);
        Assert.AreEqual(created.JoinLink, read.JoinLink);
        Assert.AreEqual(0, read.EntrantCount);
        Assert.AreEqual(created.SessionId, f.Service.FindForHost(BrowserA)!.SessionId);
        Assert.AreEqual(1, f.Service.LiveSessionCount);
    }

    // AC-03-02, CAP-03-BR-01
    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public void AC_03_02_BlankOrSpacesOnlyNameMeansNoName(string? name)
    {
        var f = new SessionFixture();

        var result = f.Service.Create(BrowserA, name);

        Assert.AreEqual(CreateOutcome.Created, result.Outcome);
        Assert.IsNull(result.Session!.Name);
        Assert.IsNull(f.Service.Find(result.Session.SessionId)!.Name);
    }

    // AC-03-03, CAP-03-BR-01
    [TestMethod]
    [DataRow(Name60)]
    [DataRow("  " + Name60 + "   ")]
    public void AC_03_03_SixtyCharactersAreAccepted(string typed)
    {
        var f = new SessionFixture();

        var result = f.Service.Create(BrowserA, typed);

        Assert.AreEqual(CreateOutcome.Created, result.Outcome);
        Assert.AreEqual(Name60, result.Session!.Name);
        Assert.AreEqual(Name60, f.Service.Find(result.Session.SessionId)!.Name);
    }

    // AC-03-27, CAP-03-BR-01: user-perceived characters, after trimming.
    [TestMethod]
    public void AC_03_27_NamesAreCountedInUserPerceivedCharacters()
    {
        // Four user-perceived characters: a party popper (one surrogate pair), a thumbs-up with a skin
        // tone (two surrogate pairs), "é" written as e + combining acute, and a precomposed "ñ". That is
        // 2 + 4 + 2 + 1 = 9 UTF-16 code units for 4 characters; 15 of them are 60 characters (135 code
        // units), so a count of code units would refuse it.
        const string four = "\uD83C\uDF89\uD83D\uDC4D\uD83C\uDFFDe\u0301\u00F1";
        var sixty = string.Concat(Enumerable.Repeat(four, 15));
        Assert.AreEqual(135, sixty.Length, "fixture: the name must be longer than 60 code units");

        var accepted = new SessionFixture().Service.Create(BrowserA, " " + sixty + " ");
        Assert.AreEqual(CreateOutcome.Created, accepted.Outcome);
        Assert.AreEqual(sixty, accepted.Session!.Name);

        var f = new SessionFixture();
        var refused = f.Service.Create(BrowserA, sixty + "\u00F1");
        Assert.AreEqual(CreateOutcome.NameTooLong, refused.Outcome);
        Assert.AreEqual(Warn01, refused.ErrorMessage);
        Assert.AreEqual(0, f.Service.LiveSessionCount);
    }

    // AC-03-04, CAP-03-BR-01, PR-TEST-03, CAP-03-DEC-14
    [TestMethod]
    public void AC_03_04_SixtyOneCharactersAreRefused()
    {
        var f = new SessionFixture();

        var result = f.Service.Create(BrowserA, Name61);

        Assert.AreEqual(CreateOutcome.NameTooLong, result.Outcome);
        Assert.IsFalse(result.Success);
        Assert.AreEqual(Warn01, result.ErrorMessage);
        Assert.IsNull(result.Session);
        Assert.AreEqual(0, f.Service.LiveSessionCount);
        Assert.IsNull(f.Service.FindForHost(BrowserA));
        Assert.IsEmpty(f.Activity.Events);
    }

    // CAP-03-WARN-01: the number is the configured CAP-03-CFG-03 value.
    [TestMethod]
    public void TheNameLimitMessageNamesTheConfiguredLength()
    {
        var f = new SessionFixture(maxNameLength: 20);

        var result = f.Service.Create(BrowserA, "Twenty-one characters");

        Assert.AreEqual(CreateOutcome.NameTooLong, result.Outcome);
        Assert.AreEqual("Session names can be up to 20 characters.", result.ErrorMessage);
    }

    // AC-03-05, CAP-03-BR-02
    [TestMethod]
    public void AC_03_05_KeepDisconnectedOffIsKeptAndHasNoSetter()
    {
        var f = new SessionFixture();

        var created = f.Create(keepDisconnectedEntrants: false);

        Assert.IsFalse(created.KeepDisconnectedEntrants);
        Assert.IsFalse(f.Service.Find(created.SessionId)!.KeepDisconnectedEntrants);

        // BR-02: nothing can change it while live: no service method mentions it, and the session's
        // property can only be set when the session is built (init-only).
        var methods = typeof(RaffleSessionService).GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(m => m.Name.Contains("Keep", StringComparison.OrdinalIgnoreCase))
            .Select(m => m.Name)
            .ToList();
        Assert.IsEmpty(methods);
        var setter = typeof(RaffleSession).GetProperty(nameof(RaffleSession.KeepDisconnectedEntrants))!.SetMethod!;
        CollectionAssert.Contains(setter.ReturnParameter.GetRequiredCustomModifiers(), typeof(IsExternalInit));
    }

    // AC-03-08, AC-03-09, CAP-03-BR-03, CAP-03-BR-12
    [TestMethod]
    public void AC_03_08_09_OnlyTheCreatingCredentialResolvesAsHost()
    {
        var f = new SessionFixture();
        var created = f.Create();

        Assert.AreEqual(ViewerRole.Host, f.Service.ResolveViewer(created.SessionId, BrowserA));
        Assert.AreEqual(ViewerRole.Entrant, f.Service.ResolveViewer(created.SessionId, BrowserB));
        Assert.AreEqual(ViewerRole.Entrant, f.Service.ResolveViewer(created.SessionId, null));
        Assert.AreEqual(ViewerRole.Entrant, f.Service.ResolveViewer(created.SessionId, ""));
    }

    // AC-03-10, CAP-03-BR-03, CAP-03-BR-06, CAP-03-IF-02
    [TestMethod]
    public void AC_03_10_HostEndRemovesTheSessionAndRaisesEnded()
    {
        var f = new SessionFixture();
        var created = f.Create();
        var ended = new List<SessionEnded>();
        f.Service.Subscribe(created.SessionId, _ => { }, ended.Add);

        var result = f.Service.End(created.SessionId, BrowserA);

        Assert.AreEqual(EndOutcome.Ended, result.Outcome);
        Assert.IsTrue(result.Success);
        Assert.IsNull(result.ErrorMessage);
        // Version 1 at creation; the end is stamped with the next one (plan A7).
        Assert.HasCount(1, ended);
        Assert.AreEqual(new SessionEnded(created.SessionId, EndReason.HostEnded, 2), ended[0]);
        Assert.IsNull(f.Service.Find(created.SessionId));
        Assert.IsNull(f.Service.FindForHost(BrowserA));
        Assert.AreEqual(ViewerRole.Ended, f.Service.ResolveViewer(created.SessionId, BrowserA));
        Assert.AreEqual(0, f.Service.LiveSessionCount);

        // A second end finds nothing and raises nothing.
        var again = f.Service.End(created.SessionId, BrowserA);
        Assert.AreEqual(EndOutcome.SessionNotFound, again.Outcome);
        Assert.AreEqual("This session has ended.", again.ErrorMessage);
        Assert.HasCount(1, ended);
    }

    // CAP-03-BR-03, CAP-03-DEC-14
    [TestMethod]
    public void EndWithAnotherCredentialIsRefused()
    {
        var f = new SessionFixture();
        var created = f.Create();
        var ended = new List<SessionEnded>();
        f.Service.Subscribe(created.SessionId, _ => { }, ended.Add);

        var result = f.Service.End(created.SessionId, BrowserB);

        Assert.AreEqual(EndOutcome.NotTheHost, result.Outcome);
        Assert.AreEqual("Only the browser that created this session can end it.", result.ErrorMessage);
        Assert.IsEmpty(ended);
        Assert.AreEqual("Holiday Party 2026", f.Service.Find(created.SessionId)!.Name);
        Assert.AreEqual(1L, f.Service.Find(created.SessionId)!.Version);
        Assert.AreEqual(created.SessionId, f.Service.FindForHost(BrowserA)!.SessionId);
        Assert.HasCount(1, f.Activity.Events, "only the create is recorded");
    }

    // AC-03-12, CAP-03-BR-04
    [TestMethod]
    public void AC_03_12_CreateWhileHostingIsRefusedWithoutReplace()
    {
        var f = new SessionFixture();
        var live = f.Create();
        var ended = new List<SessionEnded>();
        f.Service.Subscribe(live.SessionId, _ => { }, ended.Add);

        var result = f.Service.Create(BrowserA, "Second drawing");

        Assert.AreEqual(CreateOutcome.AlreadyHosting, result.Outcome);
        Assert.IsFalse(result.Success);
        Assert.AreEqual(live.SessionId, result.HostedSessionId);
        Assert.AreEqual("Holiday Party 2026", result.HostedSessionName);
        Assert.IsNull(result.Session);
        Assert.AreEqual(1, f.Service.LiveSessionCount);
        Assert.AreEqual(live.SessionId, f.Service.FindForHost(BrowserA)!.SessionId);
        Assert.IsEmpty(ended);
        Assert.HasCount(1, f.Activity.Events);
    }

    // CAP-03-BR-04, plan A22: another tab replaced the session after WARN-03 was shown here.
    [TestMethod]
    public void ReplaceNamingAnotherSessionIsRefused()
    {
        var f = new SessionFixture();
        var first = f.Create();
        var second = f.Create(name: "Second", replaceSessionId: first.SessionId);
        var eventsBefore = f.Activity.Events.Count;

        var result = f.Service.Create(BrowserA, "Typed here", replaceSessionId: first.SessionId);

        Assert.AreEqual(CreateOutcome.AlreadyHosting, result.Outcome);
        Assert.AreEqual(second.SessionId, result.HostedSessionId);
        Assert.AreEqual("Second", result.HostedSessionName);
        Assert.IsNotNull(f.Service.Find(second.SessionId));
        Assert.AreEqual(1, f.Service.LiveSessionCount);
        Assert.HasCount(eventsBefore, f.Activity.Events);
    }

    // Plan A22: the session being replaced ended meanwhile, so this is a plain create.
    [TestMethod]
    public void ReplaceOfASessionThatAlreadyEndedJustCreates()
    {
        var f = new SessionFixture();
        var old = f.Create();
        f.Service.End(old.SessionId, BrowserA);

        var result = f.Service.Create(BrowserA, "New one", replaceSessionId: old.SessionId);

        Assert.AreEqual(CreateOutcome.Created, result.Outcome);
        Assert.AreEqual("New one", result.Session!.Name);
        Assert.AreEqual(result.Session.SessionId, f.Service.FindForHost(BrowserA)!.SessionId);
        var created = f.Activity.Named("RaffleSessionCreated");
        Assert.HasCount(2, created);
        Assert.IsFalse((bool)created[1].Properties["replacedPreviousSession"]!);
        Assert.HasCount(1, f.Activity.Named("RaffleSessionEnded"), "only the host end");
    }

    // AC-03-26, CAP-03-UC-01 5.alt.1
    [TestMethod]
    public void AC_03_26_CreateWhileHostingFromTheFormReturnsAlreadyHosting()
    {
        var f = new SessionFixture();
        var live = f.Create(name: null);

        var result = f.Service.Create(BrowserA, "Typed name", replaceSessionId: null);

        Assert.AreEqual(CreateOutcome.AlreadyHosting, result.Outcome);
        Assert.AreEqual(live.SessionId, result.HostedSessionId);
        Assert.IsNull(result.HostedSessionName);
        Assert.AreEqual(1, f.Service.LiveSessionCount);
        Assert.IsNull(f.Service.Find(live.SessionId)!.Name);
        Assert.HasCount(1, f.Activity.Events);
    }

    // AC-03-25, CAP-03-BR-01, CAP-03-BR-04
    [TestMethod]
    public void AC_03_25_ALongNameInReplaceModeEndsNothing()
    {
        var f = new SessionFixture();
        var live = f.Create();
        f.Enter(live.SessionId, "Ana");
        var ended = new List<SessionEnded>();
        var changed = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(live.SessionId, changed.Add, ended.Add);

        var result = f.Service.Create(BrowserA, Name61, replaceSessionId: live.SessionId);

        Assert.AreEqual(CreateOutcome.NameTooLong, result.Outcome);
        Assert.AreEqual(Warn01, result.ErrorMessage);
        var still = f.Service.Find(live.SessionId)!;
        Assert.AreEqual("Holiday Party 2026", still.Name);
        Assert.AreEqual(2L, still.Version, "one entrant added, nothing else");
        CollectionAssert.AreEqual(new[] { "Ana" }, still.EntrantNames.ToArray());
        Assert.IsEmpty(ended);
        Assert.IsEmpty(changed);
        Assert.AreEqual(1, f.Service.LiveSessionCount);
        // The create and Ana's entry (CAP-04-AE-01); nothing for the refused replace.
        CollectionAssert.AreEqual(new[] { "RaffleSessionCreated", "EntrantJoined" }, f.Activity.Events.Select(e => e.Action).ToArray());
    }

    // AC-03-13, CAP-03-BR-04, CAP-03-UC-01 2.alt.1.3
    [TestMethod]
    public void AC_03_13_ReplaceEndsTheOldSessionFirst()
    {
        var f = new SessionFixture();
        var old = f.Create();
        var ended = new List<SessionEnded>();
        f.Service.Subscribe(old.SessionId, _ => { }, ended.Add);

        var result = f.Service.Create(BrowserA, "Second drawing", replaceSessionId: old.SessionId);

        Assert.AreEqual(CreateOutcome.Created, result.Outcome);
        var next = result.Session!;
        Assert.AreNotEqual(old.SessionId, next.SessionId);
        Assert.AreEqual("Second drawing", next.Name);
        Assert.HasCount(1, ended);
        Assert.AreEqual(new SessionEnded(old.SessionId, EndReason.Replaced, 2), ended[0]);
        Assert.IsNull(f.Service.Find(old.SessionId));
        Assert.AreEqual(next.SessionId, f.Service.FindForHost(BrowserA)!.SessionId);
        Assert.AreEqual(1, f.Service.LiveSessionCount);

        // AE-01 (old), then AE-02 Replaced for the old one, then AE-01 for the new one.
        var events = f.Activity.Events;
        CollectionAssert.AreEqual(
            new[] { "RaffleSessionCreated", "RaffleSessionEnded", "RaffleSessionCreated" },
            events.Select(e => e.Action).ToArray());
        Assert.AreEqual(old.SessionId, events[1].Properties["sessionId"]);
        Assert.AreEqual("Replaced", events[1].Properties["endReason"]);
        Assert.AreEqual(next.SessionId, events[2].Properties["sessionId"]);
        Assert.IsTrue((bool)events[2].Properties["replacedPreviousSession"]!);
    }

    // CAP-03-BR-04: the check and the create share the store's lock.
    [TestMethod]
    public void TwoSimultaneousCreatesMakeOneSession()
    {
        for (var iteration = 0; iteration < 200; iteration++)
        {
            var f = new SessionFixture();
            using var start = new Barrier(4);
            var results = Enumerable.Range(0, 4)
                .Select(i => Task.Run(() =>
                {
                    start.SignalAndWait();
                    return f.Service.Create(BrowserA, "Tab " + i);
                }))
                .ToArray();
            Task.WaitAll(results);

            var created = results.Select(t => t.Result).Where(r => r.Success).ToList();
            Assert.HasCount(1, created, $"iteration {iteration}");
            var id = created[0].Session!.SessionId;
            foreach (var refused in results.Select(t => t.Result).Where(r => !r.Success))
            {
                Assert.AreEqual(CreateOutcome.AlreadyHosting, refused.Outcome);
                Assert.AreEqual(id, refused.HostedSessionId);
            }

            Assert.AreEqual((1, 1, 0, 1), f.StoreCounts());
            Assert.HasCount(1, f.Activity.Events);
        }
    }

    // Plan A1, CAP-03-BR-06
    [TestMethod]
    public void NoPerBrowserBookkeepingRemainsAfterASessionEnds()
    {
        // Host end, with a host tab attached.
        var ended = new SessionFixture();
        var a = ended.Create();
        ended.Service.HostAttached(a.SessionId, "circuit-1");
        ended.Service.End(a.SessionId, BrowserA);
        Assert.AreEqual((0, 0, 0, 0), ended.StoreCounts());

        // Replace: only the new session and its host entry remain; the old tab's circuit is gone.
        var replaced = new SessionFixture();
        var old = replaced.Create();
        replaced.Service.HostAttached(old.SessionId, "circuit-1");
        replaced.Create(name: "Next", replaceSessionId: old.SessionId);
        Assert.AreEqual((1, 1, 0, 1), replaced.StoreCounts());

        // Expiry, after the tab dropped.
        var expired = new SessionFixture();
        var e = expired.Create();
        expired.Service.HostAttached(e.SessionId, "circuit-1");
        expired.Service.HostDisconnected("circuit-1");
        expired.Time.Advance(TimeSpan.FromMinutes(30));
        Assert.AreEqual(1, expired.Service.ExpireAbsentSessions());
        Assert.AreEqual((0, 0, 0, 0), expired.StoreCounts());
    }

    // AC-03-17, AC-03-19, CAP-03-BR-07
    [TestMethod]
    [DataRow("k7Qm2xVt9LpR", DisplayName = "never existed")]
    [DataRow("k7Qm2xVt9LpRx", DisplayName = "13 characters")]
    [DataRow("k7Qm2x/t9LpR", DisplayName = "a slash")]
    [DataRow("k7Qm2x-t9LpR", DisplayName = "outside the alphabet")]
    [DataRow("", DisplayName = "empty")]
    [DataRow(null, DisplayName = "null")]
    public void AC_03_17_19_UnknownOrMalformedIdsAreNotFound(string? id)
    {
        var f = new SessionFixture();
        f.Create();

        Assert.IsNull(f.Service.Find(id));
        Assert.AreEqual(ViewerRole.Ended, f.Service.ResolveViewer(id, BrowserA));
        Assert.IsTrue(f.Service.Subscribe(id, _ => { }, _ => { }).IsEnded);
        Assert.AreEqual(EndOutcome.SessionNotFound, f.Service.End(id, BrowserA).Outcome);
        Assert.AreEqual(1, f.Service.LiveSessionCount);
    }

    // AC-03-17, CAP-03-BR-07: an ended session's id behaves as unknown.
    [TestMethod]
    public void AC_03_17_AnEndedIdIsNotFound()
    {
        var f = new SessionFixture();
        var created = f.Create();
        f.Service.End(created.SessionId, BrowserA);

        Assert.IsNull(f.Service.Find(created.SessionId));
        Assert.AreEqual(ViewerRole.Ended, f.Service.ResolveViewer(created.SessionId, BrowserA));
        Assert.IsTrue(f.Service.Subscribe(created.SessionId, _ => { }, _ => { }).IsEnded);
        Assert.AreEqual(HostAttachResult.SessionEnded, f.Service.HostAttached(created.SessionId, "circuit-1"));
        Assert.AreEqual((0, 0, 0, 0), f.StoreCounts());
    }

    // AC-03-21, CAP-03-BR-06
    [TestMethod]
    public void AC_03_21_AnEndedSessionLeavesNothingInTheStore()
    {
        var f = new SessionFixture();
        var created = f.Create();
        f.Enter(created.SessionId, "Ana");
        f.Enter(created.SessionId, "Ben");
        var changes = new List<RaffleSessionSnapshot>();
        var held = f.Service.Subscribe(created.SessionId, changes.Add, _ => { }).Snapshot!;

        f.Service.End(created.SessionId, BrowserA);

        // The last is the join-code index (CAP-03-BR-15).
        Assert.AreEqual((0, 0, 0, 0), f.StoreCounts());
        Assert.IsNull(f.Service.Find(created.SessionId));
        Assert.IsNull(f.Service.FindForHost(BrowserA));
        Assert.AreEqual(0, f.Service.LiveSessionCount);

        // Nothing can reach it any more: an entrant is refused and no snapshot is sent.
        var late = f.TryEnter(created.SessionId, "Cy");
        Assert.AreEqual(EntryOutcome.Ended, late.Outcome);
        Assert.AreEqual(0, f.EntrantCircuitCount(), "the entrants' circuits went with the session");
        Assert.IsEmpty(changes);
        CollectionAssert.AreEqual(new[] { "Ana", "Ben" }, held.EntrantNames.ToArray(), "a held snapshot doesn't change");
        Assert.AreEqual(3L, held.Version);
    }

    // CAP-03-BR-11, CAP-03-CFG-02
    [TestMethod]
    public void CAP_03_BR_11_The501stEntrantIsRefused()
    {
        var f = new SessionFixture();
        var created = f.Create();

        for (var i = 1; i <= 500; i++)
        {
            Assert.AreEqual(EntryOutcome.Entered, f.TryEnter(created.SessionId, "Entrant " + i).Outcome, $"entrant {i}");
        }

        var refused = f.TryEnter(created.SessionId, "Entrant 501");

        // CAP-04-WARN-04 is the text the entrant sees (CAP-04-BR-04).
        Assert.AreEqual(EntryOutcome.Full, refused.Outcome);
        Assert.AreEqual("This session is full, so no more entries can be accepted. You can try again later in case a place opens up.", refused.ErrorMessage);
        Assert.IsNull(refused.EntrantId);
        var read = f.Service.Find(created.SessionId)!;
        Assert.AreEqual(500, read.EntrantCount);
        Assert.AreEqual("Entrant 500", read.EntrantNames[^1]);
        // 1 at creation + 500 additions; the refusal changes nothing.
        Assert.AreEqual(501L, read.Version);
    }

    // CAP-03-BR-11: the limit is CAP-03-CFG-02's configured value.
    [TestMethod]
    public void TheEntrantLimitFollowsConfiguration()
    {
        var f = new SessionFixture(maxEntrants: 10);
        var created = f.Create();
        for (var i = 1; i <= 10; i++)
        {
            f.Enter(created.SessionId, "Entrant " + i);
        }

        Assert.AreEqual(EntryOutcome.Full, f.TryEnter(created.SessionId, "Entrant 11").Outcome);
        Assert.AreEqual(10, f.Service.Find(created.SessionId)!.EntrantCount);
    }

    // CAP-03-IF-03, CAP-03-BR-09, plan A7 (pre-build review m9)
    [TestMethod]
    public void AChangeSendsEverySubscriberAHigherVersion()
    {
        var f = new SessionFixture();
        var created = f.Create();
        var tab1 = new List<RaffleSessionSnapshot>();
        var tab2 = new List<RaffleSessionSnapshot>();
        var phoneEnded = new List<SessionEnded>();
        Assert.AreEqual(1L, f.Service.Subscribe(created.SessionId, tab1.Add, _ => { }).Snapshot!.Version);
        f.Service.Subscribe(created.SessionId, tab2.Add, _ => { });
        f.Service.SubscribeEnded(created.SessionId, phoneEnded.Add);

        var ana = f.Enter(created.SessionId, "  Ana ", circuitId: "ana-phone").EntrantId!;

        foreach (var tab in new[] { tab1, tab2 })
        {
            Assert.HasCount(1, tab);
            Assert.AreEqual(2L, tab[0].Version);
            Assert.AreEqual(new EntrantSnapshot(ana, "Ana", true, false), tab[0].Entrants.Single());
        }

        f.Service.EntrantCircuitDown(created.SessionId, ana, "ana-phone");

        foreach (var tab in new[] { tab1, tab2 })
        {
            Assert.HasCount(2, tab);
            Assert.AreEqual(3L, tab[1].Version);
            Assert.AreEqual(new EntrantSnapshot(ana, "Ana", false, false), tab[1].Entrants.Single());
        }

        // The same state again is no change, and an unknown circuit (or a known circuit named with
        // another entrant) changes nothing.
        f.Service.EntrantCircuitDown(created.SessionId, ana, "ana-phone");
        f.Service.EntrantCircuitUp(created.SessionId, ana, "no-such-circuit");
        f.Service.EntrantCircuitUp(created.SessionId, "no-such-entrant", "ana-phone");
        Assert.HasCount(2, tab1);
        Assert.AreEqual(3L, f.Service.Find(created.SessionId)!.Version);

        // The reconnect is a change too (CAP-03-IF-03).
        f.Service.EntrantCircuitUp(created.SessionId, ana, "ana-phone");
        foreach (var tab in new[] { tab1, tab2 })
        {
            Assert.HasCount(3, tab);
            Assert.AreEqual(4L, tab[2].Version);
            Assert.AreEqual(new EntrantSnapshot(ana, "Ana", true, false), tab[2].Entrants.Single());
        }

        Assert.IsEmpty(phoneEnded, "an ended-only subscription hears no changes");
    }

    // CAP-03-IF-02 (pre-build review m9): no entrant joins an ended or unknown session.
    [TestMethod]
    [DataRow(true, DisplayName = "ended")]
    [DataRow(false, DisplayName = "unknown")]
    public void AddingAnEntrantToAnEndedOrUnknownSessionIsRefused(bool ended)
    {
        var f = new SessionFixture();
        var created = f.Create();
        var id = created.SessionId;
        if (ended)
        {
            f.Service.End(id, BrowserA);
        }
        else
        {
            id = "k7Qm2xVt9LpR";
        }

        var result = f.TryEnter(id, "Ana");

        Assert.AreEqual(EntryOutcome.Ended, result.Outcome);
        Assert.AreEqual("This session has ended.", result.ErrorMessage);
        Assert.IsNull(result.EntrantId);
        Assert.IsNull(result.Subscription);
    }

    // CAP-03-IF-02, plan A10 (pre-build review m10)
    [TestMethod]
    public void SubscribeEndedHearsOnlyTheEnd()
    {
        var f = new SessionFixture();
        var created = f.Create();
        var ended = new List<SessionEnded>();

        var result = f.Service.SubscribeEnded(created.SessionId, ended.Add);
        f.Enter(created.SessionId, "Ana");
        f.Service.End(created.SessionId, BrowserA);

        Assert.AreEqual("Holiday Party 2026", result.Snapshot!.Name);
        Assert.HasCount(1, ended);
        Assert.AreEqual(new SessionEnded(created.SessionId, EndReason.HostEnded, 3), ended[0]);
    }

    // Plan A7: a disposed subscription hears nothing more.
    [TestMethod]
    public void ADisposedSubscriptionHearsNothing()
    {
        var f = new SessionFixture();
        var created = f.Create();
        var changes = new List<RaffleSessionSnapshot>();
        var ended = new List<SessionEnded>();
        var result = f.Service.Subscribe(created.SessionId, changes.Add, ended.Add);

        result.Subscription!.Dispose();
        f.Enter(created.SessionId, "Ana");
        f.Service.End(created.SessionId, BrowserA);

        Assert.IsEmpty(changes);
        Assert.IsEmpty(ended);
    }

    // Plan A7: a failing subscriber is logged and the others still hear the change.
    [TestMethod]
    public void AFailingSubscriberDoesNotStopTheOthers()
    {
        var f = new SessionFixture();
        var created = f.Create();
        var ended = new List<SessionEnded>();
        var changes = new List<RaffleSessionSnapshot>();
        f.Service.Subscribe(created.SessionId, _ => throw new InvalidOperationException("tab gone"),
            _ => throw new InvalidOperationException("tab gone"));
        f.Service.Subscribe(created.SessionId, changes.Add, ended.Add);

        f.Enter(created.SessionId, "Ana");
        var result = f.Service.End(created.SessionId, BrowserA);

        Assert.HasCount(1, changes);
        Assert.HasCount(1, ended);
        Assert.AreEqual(EndOutcome.Ended, result.Outcome);
        Assert.HasCount(1, f.Activity.Named("RaffleSessionEnded"));
    }
}
