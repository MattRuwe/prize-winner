using System.Globalization;
using System.Security.Cryptography;

namespace PickAName.Core.Sessions;

/// <summary>
/// Join codes (CAP-03-BR-15, BR-16; CAP-04-CALC-02; join-code plan A2): the 6 digits a person types on
/// the home page instead of scanning the QR code. Short on purpose, so guessing is limited by
/// CAP-04-BR-16 (<see cref="WrongCodeCounter"/>), not by the code.
/// </summary>
public static class JoinCodes
{
    public const int Length = 6;

    /// <summary>How many codes there are: 000000 to 999999.</summary>
    internal const int Total = 1_000_000;

    /// <summary>CAP-03-BR-15: from the cryptographic generator, so no code says anything about another (PR-SEC-12).</summary>
    public static string NewCode() => RandomNumberGenerator.GetInt32(Total).ToString("D6", CultureInfo.InvariantCulture);

    /// <summary>
    /// CAP-04-CALC-02: the typed text without white space, hyphens and dashes; null when what is left isn't
    /// exactly 6 digits 0 to 9 (CAP-04-BR-14).
    /// </summary>
    public static string? Prepare(string? typed)
    {
        if (typed is null)
        {
            return null;
        }

        var prepared = string.Concat(typed.Where(c =>
            !char.IsWhiteSpace(c) && char.GetUnicodeCategory(c) != UnicodeCategory.DashPunctuation));
        return prepared.Length == Length && prepared.All(char.IsAsciiDigit) ? prepared : null;
    }

    /// <summary>CAP-03-BR-16: two groups of three digits, "482 913".</summary>
    public static string Display(string code) => $"{code[..3]} {code[3..]}";
}
