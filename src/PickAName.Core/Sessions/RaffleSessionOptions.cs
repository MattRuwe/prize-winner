using System.ComponentModel.DataAnnotations;

namespace PickAName.Core.Sessions;

/// <summary>
/// CAP-03-CFG-01 to CFG-03, from the <c>RaffleSessions</c> section. A value outside its range stops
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
}
