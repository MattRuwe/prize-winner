using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace PickAName.Core;

/// <summary>
/// Settings from the <c>App</c> section. <see cref="BaseUrl"/> is the address people use, from
/// <c>App__BaseUrl</c> (the AppHost locally, <c>infra/modules/web-app.bicep</c> in Azure). Join links
/// are built from it (CAP-03 plan A6).
/// </summary>
public sealed class AppOptions
{
    public const string SectionName = "App";

    /// <summary>An absolute URL with no trailing slash, for example <c>https://www.picka.name</c>.</summary>
    public string BaseUrl { get; set; } = "";

    /// <summary>
    /// The address a person types to join with a code (CAP-03-BR-16; join-code plan A10):
    /// <see cref="BaseUrl"/> without its scheme or a leading "www.", for example <c>picka.name</c>.
    /// </summary>
    public string AddressToType
    {
        get
        {
            var scheme = BaseUrl.IndexOf("://", StringComparison.Ordinal);
            var address = scheme < 0 ? BaseUrl : BaseUrl[(scheme + 3)..];
            return address.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? address[4..] : address;
        }
    }
}

/// <summary>Trims the trailing slash, so a join link never has two (CAP-03 plan A6, pre-build review m7).</summary>
internal sealed class AppOptionsPostConfigure : IPostConfigureOptions<AppOptions>
{
    public void PostConfigure(string? name, AppOptions options)
    {
        options.BaseUrl = (options.BaseUrl ?? "").Trim().TrimEnd('/');
    }
}

/// <summary>
/// Validates <see cref="AppOptions.BaseUrl"/> at startup (CAP-03 plan A6): an absolute <c>https</c>
/// URL outside Development, any absolute <c>http</c> or <c>https</c> URL in Development. It only
/// validates; the trim is <see cref="AppOptionsPostConfigure"/>.
/// </summary>
internal sealed class AppOptionsValidator(IHostEnvironment environment) : IValidateOptions<AppOptions>
{
    public ValidateOptionsResult Validate(string? name, AppOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.BaseUrl))
        {
            return ValidateOptionsResult.Fail("App:BaseUrl is required (App__BaseUrl): the address join links are built from.");
        }

        if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return ValidateOptionsResult.Fail($"App:BaseUrl must be an absolute http or https URL; got '{options.BaseUrl}'.");
        }

        if (uri.Scheme != Uri.UriSchemeHttps && !environment.IsDevelopment())
        {
            return ValidateOptionsResult.Fail($"App:BaseUrl must use https outside Development; got '{options.BaseUrl}'.");
        }

        return ValidateOptionsResult.Success;
    }
}
