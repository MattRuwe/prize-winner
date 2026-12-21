using Microsoft.AspNetCore.Identity;

namespace TemplateApp.Core.Entities;

/// <summary>CAP-01: a person who can sign in.</summary>
public class AppUser : IdentityUser
{
    /// <summary>CAP-01-BR-08: the name shown to other people. Never the email address.</summary>
    public string DisplayName { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; set; }

    // [opt:multitenancy]
    /// <summary>
    /// CAP-03-BR-02: the one tenant this person belongs to.
    ///
    /// <para>
    /// <b>Not <see cref="Data.ITenantScoped"/>, on purpose.</b> The identity store must find a login
    /// before anyone knows which tenant is asking, so a query filter here would make every sign-in
    /// fail. Services that list or change people filter by tenant explicitly (CAP-03-BR-06), and
    /// <c>TenantEntityRegistrationTests</c> holds this as the one listed exception.
    /// </para>
    /// </summary>
    public int TenantId { get; set; }

    public Tenant? Tenant { get; set; }
    // [/opt:multitenancy]
}
