using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using PickAName.Core.Sessions;

namespace PickAName.Tests.TestHelpers;

/// <summary>
/// The real web app in process, with the configuration it validates at startup set here rather than
/// read from a file the app also reads (docs/dev/unit-tests.md, "The Web Host In Process").
/// </summary>
public static class TestWebApp
{
    public const string BaseUrl = "http://localhost:5100";

    /// <summary>
    /// The app on March 15 as far as seasons go, unless a test names a day (more-looks plan B4). The day is pinned
    /// until something posts to <c>/api/test/reset-sessions</c>.
    /// </summary>
    public static WebApplicationFactory<Program> Create(DateOnly? seasonDay = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("App:BaseUrl", BaseUrl);
            builder.ConfigureTestServices(services => services.AddSingleton(provider =>
            {
                var looks = ActivatorUtilities.CreateInstance<LookCalendar>(provider);
                looks.PinDay(seasonDay ?? SessionFixture.OutOfSeason);
                return looks;
            }));
        });
}
