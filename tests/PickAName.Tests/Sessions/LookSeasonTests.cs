using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using PickAName.Core.Sessions;

namespace PickAName.Tests.Sessions;

/// <summary>CAP-07-BR-01, BR-14: which days a seasonal look is on offer, and whose calendar says so (more-looks plan B2).</summary>
[TestClass]
public class LookSeasonTests
{
    // The seasons as CAP-07-BR-14 has them, whether or not their looks are built yet.
    private static readonly Season Halloween = new(10, 1, 10, 31);
    private static readonly Season WinterHolidays = new(12, 1, 1, 6);
    private static readonly Season Summer = new(6, 1, 8, 31);

    // AC-07-25: the day before, the first, the last and the day after, and for Winter holidays both sides of the new year.
    [TestMethod]
    [DataRow("Halloween", "2026-09-30", false)]
    [DataRow("Halloween", "2026-10-01", true)]
    [DataRow("Halloween", "2026-10-31", true)]
    [DataRow("Halloween", "2026-11-01", false)]
    [DataRow("Winter holidays", "2026-11-30", false)]
    [DataRow("Winter holidays", "2026-12-01", true)]
    [DataRow("Winter holidays", "2026-12-31", true)]
    [DataRow("Winter holidays", "2027-01-01", true)]
    [DataRow("Winter holidays", "2027-01-06", true)]
    [DataRow("Winter holidays", "2027-01-07", false)]
    [DataRow("Summer", "2026-05-31", false)]
    [DataRow("Summer", "2026-06-01", true)]
    [DataRow("Summer", "2026-08-31", true)]
    [DataRow("Summer", "2026-09-01", false)]
    // No season has February 29 or a clock-change day in it.
    [DataRow("Halloween", "2028-02-29", false)]
    [DataRow("Winter holidays", "2028-02-29", false)]
    [DataRow("Summer", "2028-02-29", false)]
    public void AC_07_25_ASeasonRunsFromItsFirstDayThroughItsLast(string season, string day, bool expected)
    {
        var rule = season switch { "Halloween" => Halloween, "Winter holidays" => WinterHolidays, _ => Summer };

        Assert.AreEqual(expected, rule.Includes(DateOnly.ParseExact(day, "yyyy-MM-dd")));
    }

    // AC-07-25, AC-07-24: in season it is first, which is the default look; the year-round looks keep the UI table's order.
    [TestMethod]
    [DataRow("2026-11-30", false)]
    [DataRow("2026-12-01", true)]
    [DataRow("2027-01-06", true)]
    [DataRow("2027-01-07", false)]
    [DataRow("2028-02-29", false)]
    [DataRow("2026-03-15", false)]
    public void AC_07_25_WinterHolidaysIsOfferedFirstInItsSeasonAndNeverOutsideIt(string day, bool inSeason)
    {
        var offered = LookCalendar.OnOfferOn(DateOnly.ParseExact(day, "yyyy-MM-dd"));

        Assert.AreEqual(inSeason, offered.Contains(SessionLook.WinterHolidays));
        Assert.AreEqual(inSeason ? SessionLook.WinterHolidays : SessionLook.NameStickers, offered[0]);
        var yearRound = offered.Skip(inSeason ? 1 : 0).ToArray();
        Assert.AreEqual(SessionLook.NameStickers, yearRound[0]);
        Assert.AreEqual(SessionLook.GameShow, yearRound[1]);
        Assert.AreEqual(SessionLook.PrizeBalls, yearRound[2]);
        Assert.AreEqual(SessionLook.Classic, yearRound[^1]);
        Assert.HasCount(offered.Length, offered.Distinct().ToArray());
    }

    // AC-07-25, AC-07-24: the same for the other two seasons, by the days in CAP-07-BR-14.
    [TestMethod]
    [DataRow(SessionLook.Halloween, "2026-09-30", false)]
    [DataRow(SessionLook.Halloween, "2026-10-01", true)]
    [DataRow(SessionLook.Halloween, "2026-10-31", true)]
    [DataRow(SessionLook.Halloween, "2026-11-01", false)]
    [DataRow(SessionLook.Summer, "2026-05-31", false)]
    [DataRow(SessionLook.Summer, "2026-06-01", true)]
    [DataRow(SessionLook.Summer, "2026-08-31", true)]
    [DataRow(SessionLook.Summer, "2026-09-01", false)]
    public void AC_07_25_HalloweenAndSummerAreOfferedFirstInTheirSeasonsAndNeverOutsideThem(SessionLook look, string day, bool inSeason)
    {
        var offered = LookCalendar.OnOfferOn(DateOnly.ParseExact(day, "yyyy-MM-dd"));

        Assert.AreEqual(inSeason, offered.Contains(look));
        Assert.AreEqual(inSeason ? look : SessionLook.NameStickers, offered[0]);
    }

    // AC-07-26 with the Central calendar day each instant is on: UTC-6 in winter, UTC-5 in summer, so the first two of
    // each pair are one day in UTC and two in Central. The clocks went forward on March 8, 2026 at 08:00 UTC.
    [TestMethod]
    [DataRow("2026-12-01T05:59:59Z", "2026-11-30")]
    [DataRow("2026-12-01T06:00:00Z", "2026-12-01")]
    [DataRow("2026-06-01T04:59:59Z", "2026-05-31")]
    [DataRow("2026-06-01T05:00:00Z", "2026-06-01")]
    [DataRow("2027-01-07T05:59:59Z", "2027-01-06")]
    [DataRow("2027-01-07T06:00:00Z", "2027-01-07")]
    [DataRow("2026-03-08T05:59:59Z", "2026-03-07")]
    [DataRow("2026-03-08T08:00:00Z", "2026-03-08")]
    [DataRow("2026-03-09T04:59:59Z", "2026-03-08")]
    [DataRow("2026-03-09T05:00:00Z", "2026-03-09")]
    public void AC_07_26_TheDayIsTheCentralCalendarDay(string utc, string expected) =>
        Assert.AreEqual(DateOnly.ParseExact(expected, "yyyy-MM-dd"), Calendar(utc).Today);

    // AC-07-26
    [TestMethod]
    public void AC_07_26_SeasonsStartAtMidnightCentral()
    {
        Assert.AreEqual(SessionLook.NameStickers, Calendar("2026-12-01T05:59:00Z").DefaultLook());
        CollectionAssert.DoesNotContain(Calendar("2026-12-01T05:59:00Z").OnOffer(), SessionLook.WinterHolidays);
        Assert.AreEqual(SessionLook.WinterHolidays, Calendar("2026-12-01T06:00:00Z").DefaultLook());
        Assert.AreEqual(SessionLook.WinterHolidays, Calendar("2026-12-01T06:00:00Z").OnOffer()[0]);

        Assert.IsFalse(Summer.Includes(Calendar("2026-06-01T04:59:00Z").Today));
        Assert.IsTrue(Summer.Includes(Calendar("2026-06-01T05:00:00Z").Today));
    }

    // CAP-07-CFG-02: another deployment's calendar. 05:00 UTC is 6 in the morning in Paris.
    [TestMethod]
    public void AnotherTimeZoneHasItsOwnDay() =>
        Assert.AreEqual(new DateOnly(2026, 12, 1), Calendar("2026-12-01T05:00:00Z", "Europe/Paris").Today);

    // more-looks plan B4
    [TestMethod]
    public void APinnedDayStandsUntilItIsCleared()
    {
        var calendar = Calendar("2026-12-26T18:00:00Z");

        calendar.PinDay(new DateOnly(2026, 3, 15));
        Assert.AreEqual(new DateOnly(2026, 3, 15), calendar.Today);
        Assert.AreEqual(SessionLook.NameStickers, calendar.DefaultLook());

        calendar.PinDay(null);
        Assert.AreEqual(new DateOnly(2026, 12, 26), calendar.Today);
        Assert.AreEqual(SessionLook.WinterHolidays, calendar.DefaultLook());
    }

    private static LookCalendar Calendar(string utc, string? zone = null) => new(
        new FakeTimeProvider(DateTimeOffset.Parse(utc, System.Globalization.CultureInfo.InvariantCulture)),
        Options.Create(zone is null ? new RaffleSessionOptions() : new RaffleSessionOptions { SeasonTimeZone = zone }));
}
