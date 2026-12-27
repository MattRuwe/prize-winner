using System.ComponentModel.DataAnnotations;

namespace PickAName.Core.Sessions;

/// <summary>
/// CAP-03-CFG-01 to CFG-03, CAP-04-CFG-01 to CFG-04, CAP-05-CFG-01 and CFG-02, and CAP-07-CFG-01 and CFG-02, from the <c>RaffleSessions</c> section. A value outside its range stops
/// startup (ValidateOnStart) instead of misbehaving (CAP-03 plan A15).
/// </summary>
public sealed class RaffleSessionOptions
{
    public const string SectionName = "RaffleSessions";

    /// <summary>CAP-03-CFG-01: how long a session waits with no host tab connected before it ends.</summary>
    [Range(5, 720)]
    public int HostAbsenceLimitMinutes { get; set; } = 30;

    /// <summary>CAP-03-CFG-02: the most entrants one session accepts (CAP-03-BR-11).</summary>
    [Range(10, 2000)]
    public int MaxEntrants { get; set; } = 500;

    /// <summary>CAP-03-CFG-03: the longest session name, in user-perceived characters after trimming.</summary>
    [Range(20, 200)]
    public int MaxNameLength { get; set; } = 60;

    /// <summary>
    /// CAP-04-CFG-01: how long an entrant's device may be disconnected without a break, in a session
    /// that doesn't keep disconnected entrants, before the entrant is removed (CAP-04-BR-06).
    /// </summary>
    [Range(30, 1800)]
    public int EntrantRemovalDelaySeconds { get; set; } = 120;

    /// <summary>CAP-04-CFG-02: the longest entrant name, in user-perceived characters after preparing (CAP-04-BR-01).</summary>
    [Range(10, 60)]
    public int MaxEntrantNameLength { get; set; } = 30;

    /// <summary>CAP-04-CFG-03: how many wrong join codes one connection may send within CFG-04 before it waits (CAP-04-BR-16).</summary>
    [Range(5, 1000)]
    public int MaxWrongCodes { get; set; } = 30;

    /// <summary>CAP-04-CFG-04: the time wrong join codes are counted over, and how long the wait lasts (CAP-04-BR-16).</summary>
    [Range(10, 3600)]
    public int WrongCodeWindowSeconds { get; set; } = 60;

    /// <summary>CAP-05-CFG-01: how long the names cycle before the winner lands (CAP-05-BR-07).</summary>
    [Range(1, 10)]
    public int RevealDurationSeconds { get; set; } = 3;

    /// <summary>
    /// CAP-05-CFG-02: how long Show Winner stays disabled after a winner lands (CAP-05-BR-13); 0 means no
    /// lockout. The default is pending the stakeholder's confirmation (CAP-05-DEC-16).
    /// </summary>
    [Range(0, 10)]
    public int PostLandingLockoutSeconds { get; set; } = 2;

    /// <summary>
    /// CAP-07-CFG-01: in the looks where names take turns, the longest time for every name to come around
    /// when they don't all fit (CAP-07-BR-06).
    /// </summary>
    [Range(20, 300)]
    public int NamesFullTurnSeconds { get; set; } = 60;

    /// <summary>CAP-07-CFG-02: the time zone whose calendar says what day it is for seasonal looks (CAP-07-BR-14).</summary>
    [Required, KnownTimeZone]
    public string SeasonTimeZone { get; set; } = "America/Chicago";
}

/// <summary>A time zone this machine knows by that name.</summary>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class KnownTimeZoneAttribute() : ValidationAttribute("{0} must be a known time zone, such as America/Chicago.")
{
    public override bool IsValid(object? value) =>
        value is null || (value is string id && TimeZoneInfo.TryFindSystemTimeZoneById(id, out _));
}
