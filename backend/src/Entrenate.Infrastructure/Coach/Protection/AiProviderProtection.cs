using System.Diagnostics;
using System.Net;
using System.Threading.RateLimiting;
using Entrenate.Application.Common.Exceptions;
using Entrenate.Application.Common.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entrenate.Infrastructure.Coach.Protection;

public enum AiProviderOperation { Conversation, SpeechToText, TextToSpeech }

public static class AiProviderProtectionRegistration
{
    public static IServiceCollection AddAiProviderProtection(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AiProviderProtectionSettings>()
            .Bind(configuration.GetSection("AiProviderProtection"))
            .Validate(settings => Valid(settings.Conversation) && Valid(settings.SpeechToText) && Valid(settings.TextToSpeech),
                "AI provider limits require positive ordered limits and a window between 1 and 3600 seconds.")
            .ValidateOnStart();
        return services.AddSingleton<AiProviderProtection>();
    }

    public static IHttpClientBuilder ProtectAiProvider(this IHttpClientBuilder builder, AiProviderOperation operation)
        => builder
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false })
            .RedactLoggedHeaders(_ => true)
            .AddHttpMessageHandler(services => new AiProviderHttpHandler(
                operation, services.GetRequiredService<AiProviderProtection>(),
                services.GetRequiredService<ICurrentUserService>(),
                services.GetRequiredService<ILogger<AiProviderHttpHandler>>()));

    private static bool Valid(AiProviderLimits? limits)
        => limits is { UserAttempts: >= 1, GlobalAttempts: >= 1 and <= 100000,
                UserConcurrency: >= 1, GlobalConcurrency: >= 1 and <= 1000, WindowSeconds: >= 1 and <= 3600 } &&
            limits.UserAttempts <= limits.GlobalAttempts && limits.UserConcurrency <= limits.GlobalConcurrency;
}

internal sealed class AiProviderProtectionSettings
{
    public AiProviderLimits Conversation { get; init; } = new(24, 240, 2, 8);
    public AiProviderLimits SpeechToText { get; init; } = new(30, 180, 1, 4);
    public AiProviderLimits TextToSpeech { get; init; } = new(45, 240, 2, 8);
}

internal sealed record AiProviderLimits(int UserAttempts, int GlobalAttempts, int UserConcurrency, int GlobalConcurrency)
{
    public AiProviderLimits() : this(0, 0, 0, 0) { }
    public int WindowSeconds { get; init; } = 300;
}

internal sealed class AiProviderProtection(IOptions<AiProviderProtectionSettings> options) : IDisposable
{
    private readonly Dictionary<AiProviderOperation, AiProviderBudget> _budgets = new()
    {
        [AiProviderOperation.Conversation] = new(options.Value.Conversation),
        [AiProviderOperation.SpeechToText] = new(options.Value.SpeechToText),
        [AiProviderOperation.TextToSpeech] = new(options.Value.TextToSpeech)
    };

    public AiProviderBudget For(AiProviderOperation operation) => _budgets[operation];

    public void Dispose()
    {
        foreach (var budget in _budgets.Values)
            budget.Dispose();
    }
}

internal sealed class AiProviderBudget(AiProviderLimits limits) : IDisposable
{
    public readonly PartitionedRateLimiter<string> UserConcurrency = PartitionedRateLimiter.Create<string, string>(
        userId => RateLimitPartition.GetConcurrencyLimiter(userId, _ => Concurrency(limits.UserConcurrency)));
    public readonly ConcurrencyLimiter GlobalConcurrency = new(Concurrency(limits.GlobalConcurrency));
    public readonly PartitionedRateLimiter<string> UserAttempts = PartitionedRateLimiter.Create<string, string>(
        userId => RateLimitPartition.GetFixedWindowLimiter(userId, _ => Window(limits.UserAttempts, limits.WindowSeconds)));
    public readonly FixedWindowRateLimiter GlobalAttempts = new(Window(limits.GlobalAttempts, limits.WindowSeconds));

    private static ConcurrencyLimiterOptions Concurrency(int limit) => new() { PermitLimit = limit, QueueLimit = 0 };
    private static FixedWindowRateLimiterOptions Window(int limit, int seconds) => new()
    {
        PermitLimit = limit, Window = TimeSpan.FromSeconds(seconds), QueueLimit = 0, AutoReplenishment = true
    };

    public void Dispose()
    {
        UserConcurrency.Dispose();
        GlobalConcurrency.Dispose();
        UserAttempts.Dispose();
        GlobalAttempts.Dispose();
    }
}

internal sealed class AiProviderHttpHandler(
    AiProviderOperation operation,
    AiProviderProtection protection,
    ICurrentUserService currentUser,
    ILogger<AiProviderHttpHandler> logger) : DelegatingHandler
{
    internal static readonly HttpRequestOptionsKey<bool> IsRetry = new("CoachProviderRetry");

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new UnauthorizedAccessException("Usuario no autenticado.");
        cancellationToken.ThrowIfCancellationRequested();

        var budget = protection.For(operation);
        var retry = request.Options.TryGetValue(IsRetry, out var isRetry) && isRetry;
        using var userSlot = budget.UserConcurrency.AttemptAcquire(userId);
        RequirePermit(userSlot, "user-concurrency", retry);
        using var globalSlot = budget.GlobalConcurrency.AttemptAcquire();
        RequirePermit(globalSlot, "global-concurrency", retry);
        using var userPermit = budget.UserAttempts.AttemptAcquire(userId);
        RequirePermit(userPermit, "user-window", retry);
        using var globalPermit = budget.GlobalAttempts.AttemptAcquire();
        RequirePermit(globalPermit, "global-window", retry);

        var startedAt = Stopwatch.GetTimestamp();
        var outcome = "TransportFailure";
        int? status = null;
        try
        {
            var response = await base.SendAsync(request, cancellationToken);
            status = (int)response.StatusCode;
            try
            {
                var failure = response.StatusCode switch
                {
                    HttpStatusCode.TooManyRequests => AiProviderFailure.ProviderRateLimited,
                    HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => AiProviderFailure.ProviderAuthorizationFailed,
                    HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout => AiProviderFailure.Timeout,
                    >= HttpStatusCode.InternalServerError => AiProviderFailure.ProviderUnavailable,
                    _ => (AiProviderFailure?)null
                };
                if (failure.HasValue)
                    throw new AiProviderException(failure.Value);

                if (response.IsSuccessStatusCode)
                    await response.Content.LoadIntoBufferAsync(cancellationToken);

                outcome = response.IsSuccessStatusCode ? "Received" : "ProviderHttpError";
                return response;
            }
            catch
            {
                response.Dispose();
                throw;
            }
        }
        catch (AiProviderException error)
        {
            outcome = error.Failure.ToString();
            throw;
        }
        catch (OperationCanceledException)
        {
            outcome = "CanceledOrTimedOut";
            throw;
        }
        catch (HttpRequestException)
        {
            throw new AiProviderException(AiProviderFailure.ProviderUnavailable);
        }
        finally
        {
            logger.LogInformation("AI provider attempt. Operation: {Operation}, Outcome: {Outcome}, HTTP: {ProviderStatus}, ElapsedMs: {ElapsedMs}, Calls: {Calls}, Retry: {Retry}",
                operation, outcome, status, Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds, 1, retry);
        }
    }

    private void RequirePermit(RateLimitLease lease, string limit, bool retry)
    {
        if (lease.IsAcquired)
            return;

        logger.LogInformation("AI provider attempt rejected. Operation: {Operation}, Limit: {Limit}, Calls: {Calls}, Retry: {Retry}",
            operation, limit, 0, retry);
        throw new AiProviderException(AiProviderFailure.LocalLimit,
            lease.TryGetMetadata(MetadataName.RetryAfter, out var delay) ? delay : null);
    }
}
