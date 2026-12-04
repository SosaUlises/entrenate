using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Entrenate.Api.Configuration
{
    public sealed class GlobalCoachRateLimitSettings
    {
        public const string SectionName = "GlobalCoachRateLimiting";

        public int TurnsPermitLimit { get; set; } = 30;

        public int TurnsWindowSeconds { get; set; } = 300;
    }

    public static class GlobalCoachRateLimitingConfiguration
    {
        public const string GlobalCoachTurns = "coach-global-turns";

        public static IServiceCollection AddGlobalCoachRateLimiting(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            services.AddOptions<GlobalCoachRateLimitSettings>()
                .Bind(configuration.GetSection(GlobalCoachRateLimitSettings.SectionName))
                .Validate(
                    settings => settings.TurnsPermitLimit is >= 1 and <= 1000 &&
                                settings.TurnsWindowSeconds is >= 10 and <= 3600,
                    "GlobalCoachRateLimiting requiere TurnsPermitLimit (1..1000) y TurnsWindowSeconds (10..3600).")
                .ValidateOnStart();

            services.AddOptions<RateLimiterOptions>()
                .Configure<IOptions<GlobalCoachRateLimitSettings>, AuthClientIp>(
                    (options, settings, clientIp) =>
                    {
                        options.AddPolicy(GlobalCoachTurns, context =>
                        {
                            var partitionKey = context.User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } userId
                                ? $"global-coach-user:{userId}"
                                : $"global-coach-ip:{clientIp.GetPartition(context)}";

                            return RateLimitPartition.GetFixedWindowLimiter(
                                partitionKey,
                                _ => new FixedWindowRateLimiterOptions
                                {
                                    PermitLimit = settings.Value.TurnsPermitLimit,
                                    Window = TimeSpan.FromSeconds(settings.Value.TurnsWindowSeconds),
                                    QueueLimit = 0,
                                    AutoReplenishment = true
                                });
                        });
                    });

            return services;
        }
    }
}
