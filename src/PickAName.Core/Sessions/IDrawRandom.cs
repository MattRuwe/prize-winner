namespace PickAName.Core.Sessions;

/// <summary>
/// The draw's random source (plan A9; CAP-05-BR-03). One production implementation,
/// <see cref="CryptoDrawRandom"/>; tests script the picks.
/// </summary>
public interface IDrawRandom
{
    /// <summary>A uniformly chosen index in [0, <paramref name="count"/>).</summary>
    int NextIndex(int count);
}
