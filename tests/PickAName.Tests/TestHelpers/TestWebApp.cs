using Microsoft.AspNetCore.Mvc.Testing;

namespace PickAName.Tests.TestHelpers;

/// <summary>
/// The real web app in process, with the configuration it validates at startup set here rather than
/// read from a file the app also reads (docs/dev/unit-tests.md, "The Web Host In Process").
/// </summary>
public static class TestWebApp
{
    public const string BaseUrl = "http://localhost:5100";

    public static WebApplicationFactory<Program> Create() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseSetting("App:BaseUrl", BaseUrl));
}
