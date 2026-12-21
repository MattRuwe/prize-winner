using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TemplateApp.Tests.Integration;

/// <summary>
/// The real web app, in process, on a real SQL Server database: migrations apply and the
/// Development seed runs exactly as they do in a local stack. No blob storage, so data protection
/// keys are in memory, which is fine for one test class.
/// </summary>
public sealed class AppFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
    }
}
