using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Entrenate.Api.Configuration
{
    public static class AuthRateLimitingConfiguration
    {
        public const string Login = "auth-login";
        public const string Register = "auth-register";
        public const string ForgotPassword = "auth-forgot-password";
        public const string ResetPassword = "auth-reset-password";
        public const string ChangePassword = "auth-change-password";

        public static IServiceCollection AddAuthRateLimiting(
            this IServiceCollection services, IConfiguration configuration)
        {
            services.AddOptions<AuthRateLimitSettings>()
                .Bind(configuration.GetSection("AuthRateLimiting"))
                .Validate(settings =>
                    Valid(settings.Login) && Valid(settings.Register) &&
                    Valid(settings.ForgotPassword) && Valid(settings.ResetPassword) &&
                    Valid(settings.ChangePassword),
                    "Auth rate limits require 1–10000 permits and a window of 1–86400 seconds.")
                .Validate(settings => settings.ClientIpSigningKey is null ||
                    (!string.IsNullOrWhiteSpace(settings.ClientIpSigningKey) &&
                        System.Text.Encoding.UTF8.GetByteCount(settings.ClientIpSigningKey) >= 32),
                    "AuthRateLimiting:ClientIpSigningKey, if configured, must be at least 32 bytes.")
                .ValidateOnStart();

            services.AddSingleton<AuthClientIp>();
            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.OnRejected = WriteRejectionAsync;
            });
            services.AddOptions<RateLimiterOptions>().Configure<IOptions<AuthRateLimitSettings>, AuthClientIp>(
                (options, settings, clientIp) =>
                {
                    string IpPartition(HttpContext context) => clientIp.GetPartition(context);

                    AddPolicy(options, Login, settings.Value.Login, IpPartition);
                    AddPolicy(options, Register, settings.Value.Register, IpPartition);
                    AddPolicy(options, ForgotPassword, settings.Value.ForgotPassword, IpPartition);
                    AddPolicy(options, ResetPassword, settings.Value.ResetPassword, IpPartition);
                    AddPolicy(options, ChangePassword, settings.Value.ChangePassword,
                        context => context.User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } userId
                            ? $"user:{userId}"
                            : IpPartition(context));
                });

            return services;
        }

        private static bool Valid(AuthRateLimitWindow? window)
            => window is { PermitLimit: >= 1 and <= 10000, WindowSeconds: >= 1 and <= 86400 };

        private static void AddPolicy(RateLimiterOptions options, string name, AuthRateLimitWindow window,
            Func<HttpContext, string> partition)
        {
            options.AddPolicy(name, context => RateLimitPartition.GetFixedWindowLimiter(
                partition(context), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = window.PermitLimit,
                    Window = TimeSpan.FromSeconds(window.WindowSeconds),
                    QueueLimit = 0,
                    AutoReplenishment = true
                }));
        }

        private static async ValueTask WriteRejectionAsync(OnRejectedContext context, CancellationToken cancellationToken)
        {
            var response = context.HttpContext.Response;
            if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            {
                response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds))
                    .ToString(CultureInfo.InvariantCulture);
            }

            response.Headers.CacheControl = "no-store";
            await response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Demasiados intentos",
                Detail = "Demasiados intentos. Esperá unos minutos antes de volver a intentarlo."
            }, options: null, contentType: "application/problem+json", cancellationToken: cancellationToken);
        }
    }

    internal sealed class AuthRateLimitSettings
    {
        public AuthRateLimitWindow Login { get; init; } = new() { PermitLimit = 60, WindowSeconds = 60 };
        public AuthRateLimitWindow Register { get; init; } = new() { PermitLimit = 12, WindowSeconds = 600 };
        public AuthRateLimitWindow ForgotPassword { get; init; } = new() { PermitLimit = 10, WindowSeconds = 600 };
        public AuthRateLimitWindow ResetPassword { get; init; } = new() { PermitLimit = 20, WindowSeconds = 600 };
        public AuthRateLimitWindow ChangePassword { get; init; } = new() { PermitLimit = 5, WindowSeconds = 300 };
        public string? ClientIpSigningKey { get; init; }
    }

    internal sealed class AuthRateLimitWindow
    {
        public int PermitLimit { get; init; }
        public int WindowSeconds { get; init; }
    }
}
