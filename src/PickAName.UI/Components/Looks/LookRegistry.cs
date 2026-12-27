using PickAName.Core.Sessions;

namespace PickAName.UI.Components.Looks;

/// <summary>
/// Every look's parts, by its <see cref="SessionLook"/> value (more-looks plan B1). A look is in here by having a
/// <see cref="LookParts"/> of its own; there is no list to add it to.
/// </summary>
public static class LookRegistry
{
    private static readonly Dictionary<SessionLook, LookParts> Parts =
        typeof(LookRegistry).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(LookParts)) && !t.IsAbstract)
            .Select(t => (LookParts)Activator.CreateInstance(t)!)
            .ToDictionary(p => p.Look);

    /// <summary>In the order of <see cref="SessionLook"/>.</summary>
    public static IReadOnlyList<LookParts> All { get; } = Parts.Values.OrderBy(p => p.Look).ToArray();

    public static LookParts Of(SessionLook look) => Parts.TryGetValue(look, out var parts)
        ? parts
        : throw new ArgumentOutOfRangeException(nameof(look), look, "This look has no LookParts in Components/Looks.");

    /// <summary>The page's <c>data-look</c> value.</summary>
    public static string Attribute(SessionLook look) => Of(look).Attribute;
}
