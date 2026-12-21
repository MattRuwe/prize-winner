namespace TemplateApp.Shared.Contracts;

/// <summary>CAP-01-UC-03: a non-browser client asks for a token with an email and password.</summary>
public sealed record TokenRequest(string Email, string Password);

/// <summary>CAP-01-UC-03: refreshing a token without asking for the password again.</summary>
public sealed record RefreshRequest(string RefreshToken);

/// <summary>Who the bearer of a token is, as the server sees them.</summary>
public sealed record CurrentUserResponse(string UserId, string Email, string DisplayName, IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions);
