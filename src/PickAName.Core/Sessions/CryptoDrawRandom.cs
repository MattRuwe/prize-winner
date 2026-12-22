using System.Security.Cryptography;

namespace PickAName.Core.Sessions;

/// <summary>
/// CAP-05-BR-03, CALC-01 step 4: a cryptographically strong source that neither the host nor an entrant
/// can predict or steer. <see cref="RandomNumberGenerator.GetInt32(int)"/> discards and retries rather
/// than taking a modulo, so every index is equally likely (plan A9). Thread-safe; a singleton.
/// </summary>
public sealed class CryptoDrawRandom : IDrawRandom
{
    public int NextIndex(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        return RandomNumberGenerator.GetInt32(count);
    }
}
