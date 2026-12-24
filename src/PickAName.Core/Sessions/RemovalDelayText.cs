namespace PickAName.Core.Sessions;

/// <summary>
/// How CAP-04-WARN-05 names CAP-04-CFG-01 (plan A15), and WARN-09 names CFG-04: a whole number of minutes as "N minutes"
/// ("1 minute" for one), anything else as "N seconds".
/// </summary>
public static class RemovalDelayText
{
    public static string Format(int seconds) =>
        seconds % 60 == 0
            ? (seconds / 60 == 1 ? "1 minute" : $"{seconds / 60} minutes")
            : $"{seconds} seconds";
}
