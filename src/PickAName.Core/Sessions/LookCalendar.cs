using System.Reflection;
using Microsoft.Extensions.Options;

namespace PickAName.Core.Sessions;

/// <summary>
/// Which looks are on offer today, and which one is the default look (CAP-07-BR-01, BR-14; more-looks plan B2).
/// Today is the calendar day in the CAP-07-CFG-02 time zone, for every visitor. A page asks once and keeps the answer
/// (B3). Singleton.
/// </summary>
public sealed class LookCalendar(TimeProvider time, IOptions<RaffleSessionOptions> options)
{
    private static readonly IReadOnlyList<(SessionLook Look, Season? Season)> Looks =
        Enum.GetValues<SessionLook>()
            .Select(look => (look, typeof(SessionLook).GetField(look.ToString())!.GetCustomAttribute<SeasonAttribute>()?.Season))
            .ToArray();

    private readonly TimeZoneInfo _zone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.SeasonTimeZone);

    // A DateOnly's day number, so one write is atomic; NotPinned when the real day counts.
    private const int NotPinned = -1;
    private volatile int _pinnedDay = NotPinned;

    /// <summary>The day seasons go by.</summary>
    public DateOnly Today => _pinnedDay is var pinned and not NotPinned
        ? DateOnly.FromDayNumber(pinned)
        : DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), _zone).DateTime);

    /// <summary>The holiday look in season, or else the season's.</summary>
    public SessionLook DefaultLook() => DefaultOn(Today);

    /// <summary>The create form's looks, the ones in season first (CAP-07 UI table).</summary>
    public SessionLook[] OnOffer() => OnOfferOn(Today);

    /// <summary>
    /// For tests only (more-looks plan B4): the day seasons go by, or null for the real one. It moves no session
    /// timer. Only the Development-only test endpoint calls it (TestEndpoints.cs).
    /// </summary>
    public void PinDay(DateOnly? day) => _pinnedDay = day?.DayNumber ?? NotPinned;

    internal static SessionLook DefaultOn(DateOnly day) => OnOfferOn(day)[0];

    internal static SessionLook[] OnOfferOn(DateOnly day) =>
        Looks.Where(l => l.Season is { } season && season.Includes(day))
            .Concat(Looks.Where(l => l.Season is null))
            .Select(l => l.Look)
            .ToArray();
}
