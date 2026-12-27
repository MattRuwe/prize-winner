using Microsoft.Extensions.Options;
using PickAName.Core.Sessions;
using PickAName.Core.Telemetry;

namespace PickAName.Core;

public static class CoreServiceCollectionExtensions
{
    /// <summary>
    /// The domain services the web app uses. Options bind from the host's configuration when first
    /// read (BindConfiguration), and ValidateOnStart stops startup on a bad value (CAP-03 plan A6, A15).
    /// </summary>
    public static IServiceCollection AddCoreServices(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);

        // CAP-03 plan A6: App:BaseUrl, trimmed, then validated.
        services.AddOptions<AppOptions>().BindConfiguration(AppOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IPostConfigureOptions<AppOptions>, AppOptionsPostConfigure>();
        services.AddSingleton<IValidateOptions<AppOptions>, AppOptionsValidator>();

        // CAP-03-CFG-01 to CFG-03 (plan A15).
        services.AddOptions<RaffleSessionOptions>()
            .BindConfiguration(RaffleSessionOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Activity events (plan A14, NF-ACT-07).
        services.AddOptions<UserActivityOptions>().BindConfiguration(UserActivityOptions.SectionName);
        services.AddSingleton<IActivityRecorder, UserActivityRecorder>();

        // The session engine (plan A1): singletons with no scoped dependency (PR-ARCH-10).
        services.AddSingleton<RaffleSessionStore>();

        // CAP-07-BR-14 (more-looks plan B2): the look in season.
        services.AddSingleton<LookCalendar>();

        // CAP-05-BR-03 (plan A9): the one production draw source.
        services.AddSingleton<IDrawRandom, CryptoDrawRandom>();
        services.AddSingleton<RaffleSessionService>();
        services.AddSingleton<ISessionExpirySweep>(sp => sp.GetRequiredService<RaffleSessionService>());
        services.AddHostedService<SessionExpiryService>();

        return services;
    }
}
