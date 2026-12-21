namespace TemplateApp.E2ETests.Fixtures;

/// <summary>
/// The Development seed's accounts (TemplateApp.Core.Data.Seeder.DevAccounts). Restated rather than
/// referenced: the E2E suite talks to a running app and must not compile against its internals.
/// </summary>
public static class TestUsers
{
    public const string Password = "Password1!";
    public const string AdminEmail = "admin@example.com";
    public const string AdminName = "Dev Administrator";
    public const string MemberEmail = "member@example.com";
    public const string MemberName = "Dev Member";
    // [opt:multitenancy]
    public const string SecondTenantAdminEmail = "admin@second.example.com";
    // [/opt:multitenancy]
}
