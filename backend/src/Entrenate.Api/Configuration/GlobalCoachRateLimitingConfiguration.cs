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

        public int ManagementPermitLimit { get; set; } = 60;

        public int ManagementWindowSeconds { get; set; } = 300;

        public int VoiceSttPermitLimit { get; set; } = 20;

        public int VoiceSttWindowSeconds { get; set; } = 300;

        public int VoiceTtsPermitLimit { get; set; } = 20;

        public int VoiceTtsWindowSeconds { get; set; } = 300;
    }

    public static class GlobalCoachRateLimitingConfiguration
    {
        public const string GlobalCoachTurns = "coach-global-turns";
        public const string GlobalCoachManagement = "coach-global-management";
        public const string GlobalCoachVoiceStt = "coach-global-voice-stt";
        public const string GlobalCoachVoiceTts = "coach-global-voice-tts";

        public static IServiceCollection AddGlobalCoachRateLimiting(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            services.AddOptions<GlobalCoachRateLimitSettings>()
                .Bind(configuration.GetSection(GlobalCoachRateLimitSettings.SectionName))
                .Validate(
                    settings => settings.TurnsPermitLimit is >= 1 and <= 1000 &&
                                settings.TurnsWindowSeconds is >= 2 and <= 3600 &&
                                settings.ManagementPermitLimit is >= 1 and <= 2000 &&
                                settings.ManagementWindowSeconds is >= 2 and <= 3600 &&
                                settings.VoiceSttPermitLimit is >= 1 and <= 1000 &&
                                settings.VoiceSttWindowSeconds is >= 2 and <= 3600 &&
                                settings.VoiceTtsPermitLimit is >= 1 and <= 1000 &&
                                settings.VoiceTtsWindowSeconds is >= 2 and <= 3600,
                    "GlobalCoachRateLimiting requiere límites y ventanas válidas.")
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

                        options.AddPolicy(GlobalCoachManagement, context =>
                        {
                            var partitionKey = context.User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } userId
                                ? $"global-coach-mgmt-user:{userId}"
                                : $"global-coach-mgmt-ip:{clientIp.GetPartition(context)}";

                            return RateLimitPartition.GetFixedWindowLimiter(
                                partitionKey,
                                _ => new FixedWindowRateLimiterOptions
                                {
                                    PermitLimit = settings.Value.ManagementPermitLimit,
                                    Window = TimeSpan.FromSeconds(settings.Value.ManagementWindowSeconds),
                                    QueueLimit = 0,
                                    AutoReplenishment = true
                                });
                        });

                        options.AddPolicy(GlobalCoachVoiceStt, context =>
                        {
                            var partitionKey = context.User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } userId
                                ? $"global-coach-voice-stt-user:{userId}"
                                : $"global-coach-voice-stt-ip:{clientIp.GetPartition(context)}";

                            return RateLimitPartition.GetFixedWindowLimiter(
                                partitionKey,
                                _ => new FixedWindowRateLimiterOptions
                                {
                                    PermitLimit = settings.Value.VoiceSttPermitLimit,
                                    Window = TimeSpan.FromSeconds(settings.Value.VoiceSttWindowSeconds),
                                    QueueLimit = 0,
                                    AutoReplenishment = true
                                });
                        });

                        options.AddPolicy(GlobalCoachVoiceTts, context =>
                        {
                            var partitionKey = context.User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } userId
                                ? $"global-coach-voice-tts-user:{userId}"
                                : $"global-coach-voice-tts-ip:{clientIp.GetPartition(context)}";

                            return RateLimitPartition.GetFixedWindowLimiter(
                                partitionKey,
                                _ => new FixedWindowRateLimiterOptions
                                {
                                    PermitLimit = settings.Value.VoiceTtsPermitLimit,
                                    Window = TimeSpan.FromSeconds(settings.Value.VoiceTtsWindowSeconds),
                                    QueueLimit = 0,
                                    AutoReplenishment = true
                                });
                        });
                    });

            return services;
        }
    }
}
