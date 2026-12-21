using System.Collections.Frozen;

namespace TemplateApp.Shared.Constants;

/// <summary>
/// CAP-02-BR-01: one permission names one thing a person may do. Every authorization decision names
/// a permission, never a role, so adding or reshaping a role never touches a page or endpoint.
///
/// <para>
/// <b>Names describe features, not code.</b> Whoever decides what a role may do should not need to
/// know which page or controller implements it. Keys are permanent once anything gates them
/// (CAP-02-BR-05): never rename or remove one that is in use.
/// </para>
///
/// <para>
/// <b>Start coarse.</b> Splitting a permission later is safe (everyone holding it gets both halves),
/// while merging two is a privilege escalation for anyone who held only one.
/// </para>
/// </summary>
public static class Permissions
{
    /// <summary>The signed-in home page.</summary>
    public const string Dashboard = "dashboard";

    /// <summary>Seeing who has an account, and their roles.</summary>
    public const string UsersView = "users.view";

    /// <summary>Changing accounts and the roles they hold.</summary>
    public const string UsersManage = "users.manage";

    // [opt:mcp]
    /// <summary>Connecting an AI agent to this application through its MCP endpoint (CAP-02-BR-11).</summary>
    public const string AgentAccess = "agents";
    // [/opt:mcp]

    /// <summary>Every permission. Policies are registered for all of them (CAP-02-BR-02).</summary>
    public static readonly FrozenSet<string> All = new[]
    {
        Dashboard,
        UsersView,
        UsersManage,
        // [opt:mcp]
        AgentAccess,
        // [/opt:mcp]
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>
    /// CAP-02-BR-03: what each built-in role grants. A role holds a set of permissions; a person
    /// holds roles; what a person may do is the union of their roles' permissions.
    /// </summary>
    public static readonly FrozenDictionary<string, FrozenSet<string>> BuiltInRoles =
        new Dictionary<string, FrozenSet<string>>(StringComparer.Ordinal)
        {
            [Roles.Administrator] = All,
            [Roles.Member] = new[] { Dashboard }.ToFrozenSet(StringComparer.Ordinal),
        }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>The union of what <paramref name="roles"/> grant. Unknown roles grant nothing (CAP-02-BR-04).</summary>
    public static IReadOnlySet<string> GrantedBy(IEnumerable<string> roles)
    {
        var granted = new HashSet<string>(StringComparer.Ordinal);
        foreach (var role in roles)
        {
            if (BuiltInRoles.TryGetValue(role, out var permissions))
            {
                granted.UnionWith(permissions);
            }
        }
        return granted;
    }
}
