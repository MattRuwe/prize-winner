using Microsoft.Extensions.Options;
using PickAName.Core;

namespace PickAName.UI.Security;

/// <summary>
/// One hostname (plan A24): the host cookie is host-only and the join link is built from
/// <c>App:BaseUrl</c>, so a request for any other host (the apex domain, the Azure hostname) is answered
/// with a 301 to the same path and query on the <c>App:BaseUrl</c> host. <c>/health</c> is exempt,
/// because probes and the deploy check call the app by other names. First in the pipeline; not added in
/// Development (Program.cs).
/// </summary>
public sealed class CanonicalHostMiddleware(RequestDelegate next, IOptions<AppOptions> options)
{
    private readonly Uri _canonical = new(options.Value.BaseUrl);

    public Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        if (request.Path.StartsWithSegments("/health") || IsCanonical(request.Host))
        {
            return next(context);
        }

        var location = $"{_canonical.Scheme}://{_canonical.Authority}{request.PathBase}{request.Path}{request.QueryString}";
        context.Response.StatusCode = StatusCodes.Status301MovedPermanently;
        context.Response.Headers.Location = location;
        return Task.CompletedTask;
    }

    private bool IsCanonical(HostString host) =>
        string.Equals(host.Host, _canonical.Host, StringComparison.OrdinalIgnoreCase)
        && (host.Port is null || host.Port == _canonical.Port);
}
