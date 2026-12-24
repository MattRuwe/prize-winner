using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;
using static PickAName.Tests.TestHelpers.SessionFixture;

namespace PickAName.Tests.Sessions;

/// <summary>
/// Joining with a typed code (CAP-04-UC-04, BR-14 to BR-16; CAP-03-BR-15). Sessions get scripted codes, so a
/// wrong code is known to be wrong.
/// </summary>
[TestClass]
public class JoinByCodeTests
{
    private const string Venue = "203.0.113.7";
    private const string Elsewhere = "198.51.100.20";

    private const string Right = "482913";
    private const string Wrong = "111111";

    private const string Warn07 = "Enter the 6-digit code shown on the host's screen.";
    private const string Warn08 = "No session is using that code. Check the code and try again.";
    private const string Warn09 =
        "Too many wrong codes from this network. Scan the QR code instead, or try again in 1 minute.";

    /// <summary>A source that gives these codes in order, then fails: no test may draw more than it scripted.</summary>
    private static Func<string> Codes(params string[] codes)
    {
        var next = 0;
        return () => codes[next++];
    }

    private static SessionFixture WithSession(out string sessionId, int? windowSeconds = null)
    {
        var f = new SessionFixture(joinCodes: Codes(Right), wrongCodeWindowSeconds: windowSeconds);
        sessionId = f.Create().SessionId;
        return f;
    }

    private static void Expect(SessionFixture f, string? typed, JoinByCodeOutcome outcome, string? message,
        string? sessionId = null, string connection = Venue, string? because = null) =>
        Assert.AreEqual(new JoinByCodeResult(outcome, message, sessionId), f.Service.JoinByCode(typed, connection), because);

    private static void ExpectFound(SessionFixture f, string sessionId, string connection = Venue, string typed = Right) =>
        Expect(f, typed, JoinByCodeOutcome.Found, null, sessionId, connection);

    private static void ExpectWaiting(SessionFixture f, string typed) =>
        Expect(f, typed, JoinByCodeOutcome.Waiting, Warn09);

    private static void SendWrong(SessionFixture f, int count, string connection = Venue)
    {
        for (var i = 1; i <= count; i++)
        {
            Expect(f, Wrong, JoinByCodeOutcome.NotFound, Warn08, connection: connection, because: $"wrong code {i}");
        }
    }

    [TestMethod]
    public void AC_03_36_ATakenCodeIsDrawnAgain()
    {
        var f = new SessionFixture(joinCodes: Codes("482913", "482913", "482913", "004271"));

        var first = f.Create();
        var second = f.Create(BrowserB);

        Assert.AreEqual("482913", first.JoinCode);
        Assert.AreEqual("004271", second.JoinCode);
        ExpectFound(f, first.SessionId, typed: "482913");
        ExpectFound(f, second.SessionId, typed: "004271");
    }

    [TestMethod]
    public void AC_04_32_ARightCodeFindsItsSession()
    {
        var f = new SessionFixture(joinCodes: Codes("482913", "004271"));
        var holiday = f.Create();
        var other = f.Create(BrowserB, "Team Lunch");

        foreach (var typed in new[] { "482913", "482 913", "482-913" })
        {
            ExpectFound(f, holiday.SessionId, typed: typed);
        }

        ExpectFound(f, other.SessionId, typed: "004271");
        // AC-03-38: the code stays the same.
        Assert.AreEqual("482913", f.Service.Find(holiday.SessionId)!.JoinCode);
        Assert.AreEqual(0, f.WrongCodeConnections(), "a right code counts nothing");
    }

    [TestMethod]
    public void AC_04_35_36_UnknownAndEndedCodesGetTheSameAnswer()
    {
        // Never used.
        var f = new SessionFixture(joinCodes: Codes("100001", "100002", "100003"));
        Expect(f, Wrong, JoinByCodeOutcome.NotFound, Warn08);

        // Ended by the host.
        var ended = f.Create();
        ExpectFound(f, ended.SessionId, typed: "100001");
        f.Service.End(ended.SessionId, BrowserA);
        Expect(f, "100001", JoinByCodeOutcome.NotFound, Warn08);

        // Replaced: the old code stops and the new one works.
        var replaced = f.Create();
        ExpectFound(f, replaced.SessionId, typed: "100002");
        var replacement = f.Create(replaceSessionId: replaced.SessionId);
        Expect(f, "100002", JoinByCodeOutcome.NotFound, Warn08);
        ExpectFound(f, replacement.SessionId, typed: "100003");

        // Expired: 30 minutes with no host tab (CAP-03-CFG-01).
        f.Time.Advance(TimeSpan.FromMinutes(30));
        Assert.AreEqual(1, f.Service.ExpireAbsentSessions());
        Expect(f, "100003", JoinByCodeOutcome.NotFound, Warn08);
    }

    [TestMethod]
    public void AC_04_34_AnInvalidCodeIsNotCounted()
    {
        var f = WithSession(out var id);
        var invalid = new[] { null, "", "48291", "4829134", "48291O" };
        for (var i = 0; i < 100; i++)
        {
            Expect(f, invalid[i % invalid.Length], JoinByCodeOutcome.Invalid, Warn07);
        }

        SendWrong(f, 29);
        ExpectFound(f, id);

        // CAP-04-BR-14: during a wait a badly formed code still gets WARN-07.
        SendWrong(f, 1);
        ExpectWaiting(f, Right);
        Expect(f, "48291", JoinByCodeOutcome.Invalid, Warn07);
    }

    [TestMethod]
    public void AC_04_38_TheThirtiethWrongCodeStartsTheWait()
    {
        var f = WithSession(out var id);
        SendWrong(f, 29);
        ExpectFound(f, id);

        // The 30th wrong code gets WARN-08; the next, right or wrong, WARN-09.
        SendWrong(f, 1);
        ExpectWaiting(f, Right);
        ExpectWaiting(f, Wrong);
    }

    [TestMethod]
    public void AC_04_39_TheWaitEndsAfterAMinuteAndTriesDontLengthenIt()
    {
        var f = WithSession(out var id);
        SendWrong(f, 30);

        f.Time.Advance(TimeSpan.FromSeconds(30));
        ExpectWaiting(f, Wrong);
        f.Time.Advance(TimeSpan.FromSeconds(29));
        ExpectWaiting(f, Right);

        // 30 + 29 + 1 = 60 seconds since the 30th wrong code.
        f.Time.Advance(TimeSpan.FromSeconds(1));
        ExpectFound(f, id);

        // The count starts from zero: 29 more don't start a wait, the 30th does.
        SendWrong(f, 29);
        ExpectFound(f, id);
        SendWrong(f, 1);
        ExpectWaiting(f, Right);
    }

    [TestMethod]
    public void AC_04_40_OtherConnectionsAreNotAffected()
    {
        var f = WithSession(out var id);
        SendWrong(f, 30);
        ExpectWaiting(f, Right);

        ExpectFound(f, id, Elsewhere);
        // The other connection has its own count.
        SendWrong(f, 29, Elsewhere);
        ExpectFound(f, id, Elsewhere);
    }

    [TestMethod]
    public void AC_04_41_FiveHundredRightCodesInAMinuteAllWork()
    {
        var f = WithSession(out var id);
        for (var i = 0; i < 500; i++)
        {
            ExpectFound(f, id);
            // 500 x 0.1 s = 50 s, inside the minute.
            f.Time.Advance(TimeSpan.FromMilliseconds(100));
        }
    }

    // 30 codes over 2 minutes is one every 4 seconds, so no more than 15 are ever inside a minute.
    [TestMethod]
    public void AC_04_42_WrongCodesSpreadOverTwoMinutesNeverWait()
    {
        var f = WithSession(out var id);
        for (var i = 0; i < 30; i++)
        {
            SendWrong(f, 1);
            ExpectFound(f, id);
            f.Time.Advance(TimeSpan.FromSeconds(4));
        }
    }

    // CAP-04-BR-16, plan A4: a wrong code exactly one minute old no longer counts; a moment younger, it does.
    [TestMethod]
    [DataRow(60_000, false)]
    [DataRow(59_999, true)]
    public void AWrongCodeOneWindowOldNoLongerCounts(int laterMs, bool waits)
    {
        var f = WithSession(out var id);
        SendWrong(f, 1);
        f.Time.Advance(TimeSpan.FromMilliseconds(laterMs));
        SendWrong(f, 29);

        if (waits)
        {
            ExpectWaiting(f, Right);
        }
        else
        {
            ExpectFound(f, id);
        }
    }

    // CAP-04-BR-16, plan A3: the check and the count are one step.
    [TestMethod]
    public void ParallelGuessesCannotPassTheLimit()
    {
        for (var round = 0; round < 50; round++)
        {
            var f = WithSession(out _);
            var results = new JoinByCodeResult[200];

            Parallel.For(0, 200, new ParallelOptions { MaxDegreeOfParallelism = 16 },
                i => results[i] = f.Service.JoinByCode(Wrong, Venue));

            Assert.AreEqual(30, results.Count(r => r.ErrorMessage == Warn08), $"round {round}");
            Assert.AreEqual(170, results.Count(r => r.ErrorMessage == Warn09), $"round {round}");
        }
    }

    // Plan A4: an address is forgotten once it stops mattering, though nobody types another code.
    [TestMethod]
    public void TheSweepDropsOldCountsWithNoFurtherCodes()
    {
        var f = WithSession(out _);
        SendWrong(f, 1, Elsewhere);
        f.Time.Advance(TimeSpan.FromSeconds(30));
        SendWrong(f, 30);
        Assert.AreEqual(2, f.WrongCodeConnections());

        // 59 seconds after the first: both still matter.
        f.Time.Advance(TimeSpan.FromSeconds(29));
        f.Service.ExpireAbsentSessions();
        Assert.AreEqual(2, f.WrongCodeConnections());

        // 60 seconds: the single wrong code is out of date; the waiting connection still waits.
        f.Time.Advance(TimeSpan.FromSeconds(1));
        f.Service.ExpireAbsentSessions();
        Assert.AreEqual(1, f.WrongCodeConnections());
        ExpectWaiting(f, Right);

        // 90 seconds: 60 after the wait began.
        f.Time.Advance(TimeSpan.FromSeconds(30));
        f.Service.ExpireAbsentSessions();
        Assert.AreEqual(0, f.WrongCodeConnections());
    }

    [TestMethod]
    public void AC_04_45_NoCodeRecordsAnEvent()
    {
        var f = WithSession(out var id);
        // Creating records its own event; nothing below may add to it.
        var before = f.Activity.Events.Count;

        ExpectFound(f, id);
        Expect(f, "48291", JoinByCodeOutcome.Invalid, Warn07);
        SendWrong(f, 30);
        ExpectWaiting(f, Right);
        Assert.HasCount(before, f.Activity.Events);

        // An entry that follows records its one CAP-04-AE-01, and the wait doesn't stop it (AC-04-40).
        f.Enter(id, "Sam");
        Assert.HasCount(before + 1, f.Activity.Events);
        Assert.AreEqual("EntrantJoined", f.Activity.Events[^1].Action);
    }

    // CAP-04-CFG-04: the time in WARN-09 is the configured one, and so is the wait.
    [TestMethod]
    [DataRow(10, "10 seconds")]
    [DataRow(90, "90 seconds")]
    [DataRow(300, "5 minutes")]
    public void TheWaitMessageNamesTheConfiguredTime(int seconds, string named)
    {
        var f = WithSession(out var id, seconds);
        SendWrong(f, 30);

        f.Time.Advance(TimeSpan.FromSeconds(seconds - 1));
        Expect(f, Right, JoinByCodeOutcome.Waiting,
            $"Too many wrong codes from this network. Scan the QR code instead, or try again in {named}.");
        f.Time.Advance(TimeSpan.FromSeconds(1));
        ExpectFound(f, id);
    }

    [TestMethod]
    public void ResetClearsAWaitingConnection()
    {
        var f = new SessionFixture(joinCodes: Codes(Right, Right));
        f.Create();
        SendWrong(f, 30);
        ExpectWaiting(f, Right);

        f.Service.ResetAll();

        Assert.AreEqual(0, f.WrongCodeConnections());
        Assert.AreEqual((0, 0, 0, 0), f.StoreCounts());
        // The same code can be given out again, and it works at once.
        ExpectFound(f, f.Create().SessionId);
    }
}
