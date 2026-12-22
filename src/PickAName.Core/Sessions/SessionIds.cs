using System.Security.Cryptography;
using System.Text;

namespace PickAName.Core.Sessions;

/// <summary>
/// Session ids (CAP-03-BR-07, plan A6): 12 characters from a 62-character alphabet, drawn from a
/// cryptographic generator, so about 71 bits and no id says anything about another. An id is shown to
/// the room on purpose; it is an address, not a secret.
/// </summary>
public static class SessionIds
{
    public const int Length = 12;

    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";

    public static string NewSessionId() => RandomNumberGenerator.GetString(Alphabet, Length);

    /// <summary>True when the text could be a session id: exactly 12 characters, all from the alphabet.</summary>
    public static bool IsWellFormed(string? sessionId) =>
        sessionId is { Length: Length } && sessionId.All(c => Alphabet.Contains(c));
}

/// <summary>
/// The host browser's credential is kept only as its SHA-256 (PR-SEC-10, plan A4). The credential
/// itself never reaches the store, a log or an activity event.
/// </summary>
public static class HostCredential
{
    public static string Hash(string credential)
    {
        ArgumentException.ThrowIfNullOrEmpty(credential);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(credential)));
    }
}
