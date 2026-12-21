namespace TemplateApp.Shared.Constants;

/// <summary>Claim types this application adds to a signed-in person's identity.</summary>
public static class AppClaims
{
    /// <summary>The person's display name, shown in the top bar.</summary>
    public const string DisplayName = "app:display_name";

    // [opt:multitenancy]
    /// <summary>CAP-03-BR-02: the one tenant this sign-in belongs to.</summary>
    public const string TenantId = "app:tenant_id";
    // [/opt:multitenancy]
}
