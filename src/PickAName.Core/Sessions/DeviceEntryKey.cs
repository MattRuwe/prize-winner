using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace PickAName.Core.Sessions;

/// <summary>
/// Data entity Entrant.deviceEntryKey (CAP-04-BR-03, plan A2): the browser's credential, hashed with
/// the session id, so a key can't be matched across sessions and the store never holds the
/// credential. Never logged, shown or put in a web address (NF-SEC-06, PR-SEC-12).
/// </summary>
public static class DeviceEntryKey
{
    /// <summary>SHA-256 of "{sessionId}:{credential}", base64url without padding.</summary>
    public static string For(string sessionId, string credential)
    {
        ArgumentException.ThrowIfNullOrEmpty(sessionId);
        ArgumentException.ThrowIfNullOrEmpty(credential);
        return Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes($"{sessionId}:{credential}")));
    }
}
