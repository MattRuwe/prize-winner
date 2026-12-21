namespace TemplateApp.Shared.Constants;

/// <summary>
/// The built-in roles (CAP-02-BR-03). Code never authorizes against these names; it names a
/// permission, and <see cref="Permissions.BuiltInRoles"/> says which roles grant it.
/// </summary>
public static class Roles
{
    public const string Administrator = "Administrator";
    public const string Member = "Member";

    public static readonly IReadOnlyList<string> All = [Administrator, Member];
}
