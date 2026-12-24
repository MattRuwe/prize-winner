using PickAName.Core.Sessions;

namespace PickAName.UI.Components.Sessions;

/// <summary>
/// The Manage people panel's list: its order (CAP-06 UI table: alphabetical, ignoring case) and its search
/// (CAP-06-CALC-01). Pure, so it is unit-tested without a component (manage-entrants plan A8). One per open
/// panel: a name's search key is worked out once, not on every keystroke.
/// </summary>
public sealed class PeopleList
{
    private Dictionary<string, string> _keys = new(StringComparer.Ordinal);
    private IReadOnlyList<EntrantSnapshot> _ordered = [];

    /// <summary>
    /// Takes the session's current entrants. The culture's order puts É with E; the entrant id breaks a tie,
    /// so two names that sort the same never swap places.
    /// </summary>
    public void Update(IReadOnlyList<EntrantSnapshot> entrants)
    {
        _keys = entrants.ToDictionary(
            e => e.EntrantId,
            e => _keys.GetValueOrDefault(e.EntrantId) ?? EntrantName.Key(e.Name),
            StringComparer.Ordinal);
        _ordered = entrants
            .OrderBy(e => e.Name, StringComparer.InvariantCultureIgnoreCase)
            .ThenBy(e => e.EntrantId, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>
    /// CAP-06-CALC-01: the entrants whose name contains the search text anywhere, both compared as
    /// CAP-04-CALC-01 step 6 compares names. An empty search matches everyone.
    /// </summary>
    public IReadOnlyList<EntrantSnapshot> Matching(string? search)
    {
        var key = EntrantName.Key(EntrantName.Prepare(search).Text);
        return key.Length == 0
            ? _ordered
            : _ordered.Where(e => _keys[e.EntrantId].Contains(key, StringComparison.Ordinal)).ToArray();
    }
}
