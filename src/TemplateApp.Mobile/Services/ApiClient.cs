using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using TemplateApp.Shared.Contracts;

namespace TemplateApp.Mobile.Services;

/// <summary>
/// The app's one way to reach the server. Signs in for a bearer token (CAP-01-UC-03), keeps it in
/// the platform's secure storage, refreshes it when it expires, and sends it on every call.
/// </summary>
public sealed class ApiClient(HttpClient http)
{
    private const string AccessTokenKey = "access_token";
    private const string RefreshTokenKey = "refresh_token";

    /// <summary>Set at build time from tools/project.conf, or -p:ApiBaseUrl (TemplateApp.Mobile.csproj).</summary>
    public static Uri BaseAddress { get; } = new(
        typeof(ApiClient).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "ApiBaseUrl")?.Value
        ?? throw new InvalidOperationException("The build did not set ApiBaseUrl; see TemplateApp.Mobile.csproj."));

    public async Task<bool> SignInAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var response = await http.PostAsJsonAsync("/api/auth/token", new TokenRequest(email, password), cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return false;
        }

        await StoreAsync(await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken));
        return true;
    }

    public void SignOut()
    {
        SecureStorage.Default.Remove(AccessTokenKey);
        SecureStorage.Default.Remove(RefreshTokenKey);
    }

    public async Task<bool> IsSignedInAsync() => await SecureStorage.Default.GetAsync(AccessTokenKey) is not null;

    /// <summary>Who the server says this token belongs to, or null when the session has ended.</summary>
    public Task<CurrentUserResponse?> GetMeAsync(CancellationToken cancellationToken = default) =>
        GetAsync<CurrentUserResponse>("/api/mobile/me", cancellationToken);

    private async Task<T?> GetAsync<T>(string path, CancellationToken cancellationToken) where T : class
    {
        var response = await SendAsync(HttpMethod.Get, path, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized && await RefreshAsync(cancellationToken))
        {
            response = await SendAsync(HttpMethod.Get, path, cancellationToken);
        }

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            SignOut();
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path);
        if (await SecureStorage.Default.GetAsync(AccessTokenKey) is { } token)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        return await http.SendAsync(request, cancellationToken);
    }

    private async Task<bool> RefreshAsync(CancellationToken cancellationToken)
    {
        if (await SecureStorage.Default.GetAsync(RefreshTokenKey) is not { } refresh)
        {
            return false;
        }

        var response = await http.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(refresh), cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return false;
        }

        await StoreAsync(await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken));
        return true;
    }

    private static async Task StoreAsync(TokenResponse? tokens)
    {
        if (tokens is null)
        {
            return;
        }
        await SecureStorage.Default.SetAsync(AccessTokenKey, tokens.AccessToken);
        await SecureStorage.Default.SetAsync(RefreshTokenKey, tokens.RefreshToken);
    }

    /// <summary>ASP.NET Core's bearer token response.</summary>
    private sealed record TokenResponse(string TokenType, string AccessToken, long ExpiresIn, string RefreshToken);
}
