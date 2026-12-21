using Microsoft.AspNetCore.Identity;

namespace PickAName.Core.Entities;

/// <summary>CAP-01: a person who can sign in.</summary>
public class AppUser : IdentityUser
{
    /// <summary>CAP-01-BR-08: the name shown to other people. Never the email address.</summary>
    public string DisplayName { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; set; }

}
