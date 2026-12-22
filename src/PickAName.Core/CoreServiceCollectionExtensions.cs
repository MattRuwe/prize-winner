namespace PickAName.Core;

public static class CoreServiceCollectionExtensions
{
    /// <summary>The domain services the web app uses.</summary>
    public static IServiceCollection AddCoreServices(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        return services;
    }
}
