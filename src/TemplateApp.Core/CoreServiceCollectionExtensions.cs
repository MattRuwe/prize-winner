using TemplateApp.Core.Data;
using TemplateApp.Core.Services;
using TemplateApp.Core.Services.Email;

namespace TemplateApp.Core;

public static class CoreServiceCollectionExtensions
{
    /// <summary>
    /// The domain services both hosts use. The DbContext factory is registered by each host,
    /// because the web app and the worker get their connection from different places.
    /// </summary>
    public static IServiceCollection AddCoreServices(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<UserDirectoryService>();
        services.AddScoped<Seeder>();
        // Swapped for a real provider in production by configuration; see docs/dev/local-dev.md.
        services.AddSingleton<DevelopmentEmailSender>();
        services.AddSingleton<IEmailSender>(sp => sp.GetRequiredService<DevelopmentEmailSender>());
        // [opt:multitenancy]
        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
        // [/opt:multitenancy]
        return services;
    }
}
