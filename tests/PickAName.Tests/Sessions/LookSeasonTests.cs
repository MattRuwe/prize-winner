using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using PickAName.Core.Sessions;

namespace PickAName.Tests.Sessions;

/// <summary>CAP-07-BR-01, BR-14: which days a seasonal look is on offer, and whose calendar says so (more-looks plan B2; four-seasons plan C1).</summary>
[TestClass]
public class LookSeasonTests
{
    // AC-07-25: the day before, the first, the last and the day after, and for the two winter ones both sides of the new year.
    [TestMethod]
    [DataRow(SessionLook.Halloween, "2026-09-30", false)]
    [DataRow(SessionLook.Halloween, "2026-10-01", true)]
    [DataRow(SessionLook.Halloween, "2026-10-31", true)]
    [DataRow(SessionLook.Halloween, "2026-11-01", false)]
    [DataRow(SessionLook.WinterHolidays, "2026-11-30", false)]
    [DataRow(SessionLook.WinterHolidays, "2026-12-01", true)]
    [DataRow(SessionLook.WinterHolidays, "2026-12-31", true)]
    [DataRow(SessionLook.WinterHolidays, "2027-01-01", true)]
    [DataRow(SessionLook.WinterHolidays, "2027-01-06", true)]
    [DataRow(SessionLook.WinterHolidays, "2027-01-07", false)]
    [DataRow(SessionLook.Spring, "2027-02-28", false)]
    [DataRow(SessionLook.Spring, "2028-02-29", false)]
    [DataRow(SessionLook.Spring, "2027-03-01", true)]
    [DataRow(SessionLook.Spring, "2027-05-31", true)]
    [DataRow(SessionLook.Spring, "2027-06-01", false)]
    [DataRow(SessionLook.Summer, "2026-05-31", false)]
    [DataRow(SessionLook.Summer, "2026-06-01", true)]
    [DataRow(SessionLook.Summer, "2026-08-31", true)]
    [DataRow(SessionLook.Summer, "2026-09-01", false)]
    [DataRow(SessionLook.Fall, "2026-08-31", false)]
    [DataRow(SessionLook.Fall, "2026-09-01", true)]
    [DataRow(SessionLook.Fall, "2026-10-15", true)]
    [DataRow(SessionLook.Fall, "2026-11-30", true)]
    [DataRow(SessionLook.Fall, "2026-12-01", false)]
    [DataRow(SessionLook.Winter, "2026-11-30", false)]
    [DataRow(SessionLook.Winter, "2026-12-01", true)]
    [DataRow(SessionLook.Winter, "2026-12-31", true)]
    [DataRow(SessionLook.Winter, "2027-01-01", true)]
    [DataRow(SessionLook.Winter, "2027-02-28", true)]
    [DataRow(SessionLook.Winter, "2028-02-29", true)]
    [DataRow(SessionLook.Winter, "2027-03-01", false)]
    [DataRow(SessionLook.Winter, "2028-03-01", false)]
    public void AC_07_25_ALookIsOnOfferFromItsFirstDayThroughItsLast(SessionLook look, string day, bool inSeason) =>
        Assert.AreEqual(inSeason, LookCalendar.OnOfferOn(Day(day)).Contains(look));

    // AC-07-30, AC-07-31, CAP-07-BR-14: every day of a leap year and an ordinary one.
    [TestMethod]
    public void AC_07_30_EveryDayHasOneSeasonAndAHolidayGoesAheadOfIt()
    {
        SessionLook[] seasons = [SessionLook.Spring, SessionLook.Summer, SessionLook.Fall, SessionLook.Winter];
        var yearRound = Enum.GetValues<SessionLook>()
            .Except(seasons).Except([SessionLook.Halloween, SessionLook.WinterHolidays]).ToArray();

        for (var day = new DateOnly(2027, 1, 1); day.Year < 2029; day = day.AddDays(1))
        {
            var season = day.Month switch
            {
                >= 3 and <= 5 => SessionLook.Spring,
                >= 6 and <= 8 => SessionLook.Summer,
                >= 9 and <= 11 => SessionLook.Fall,
                _ => SessionLook.Winter,
            };
            SessionLook[] holiday = day.Month == 10 ? [SessionLook.Halloween]
                : day.Month == 12 || (day.Month == 1 && day.Day <= 6) ? [SessionLook.WinterHolidays] : [];

            CollectionAssert.AreEqual(holiday.Append(season).Concat(yearRound).ToArray(), LookCalendar.OnOfferOn(day), $"{day:yyyy-MM-dd}");
            Assert.AreEqual(holiday.Append(season).First(), LookCalendar.DefaultOn(day), $"{day:yyyy-MM-dd}");
        }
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
        Assert.AreEqual(SessionLook.Fall, Calendar("2026-12-01T05:59:00Z").DefaultLook());
        CollectionAssert.DoesNotContain(Calendar("2026-12-01T05:59:00Z").OnOffer(), SessionLook.WinterHolidays);
        Assert.AreEqual(SessionLook.WinterHolidays, Calendar("2026-12-01T06:00:00Z").DefaultLook());
        Assert.AreEqual(SessionLook.WinterHolidays, Calendar("2026-12-01T06:00:00Z").OnOffer()[0]);

        CollectionAssert.DoesNotContain(Calendar("2026-06-01T04:59:00Z").OnOffer(), SessionLook.Summer);
        Assert.AreEqual(SessionLook.Summer, Calendar("2026-06-01T05:00:00Z").DefaultLook());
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
        Assert.AreEqual(SessionLook.Spring, calendar.DefaultLook());

        calendar.PinDay(null);
        Assert.AreEqual(new DateOnly(2026, 12, 26), calendar.Today);
        Assert.AreEqual(SessionLook.WinterHolidays, calendar.DefaultLook());
    }

    private static DateOnly Day(string day) => DateOnly.ParseExact(day, "yyyy-MM-dd");

    private static LookCalendar Calendar(string utc, string? zone = null) => new(
        new FakeTimeProvider(DateTimeOffset.Parse(utc, System.Globalization.CultureInfo.InvariantCulture)),
        Options.Create(zone is null ? new RaffleSessionOptions() : new RaffleSessionOptions { SeasonTimeZone = zone }));
}
