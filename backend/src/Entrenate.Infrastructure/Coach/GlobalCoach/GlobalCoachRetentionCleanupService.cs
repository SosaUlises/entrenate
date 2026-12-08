using Entrenate.Application.Coach.GlobalCoach.Orchestration;
using Entrenate.Application.Coach.GlobalCoach.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entrenate.Infrastructure.Coach.GlobalCoach
{
    /// <summary>
    /// Scheduled background retention purge for expired Global Coach conversations.
    /// Deletes in bounded batches, preserves all sports tables, and defers conversations
    /// holding in-flight or uncertain proposals pending reconciliation.
    /// </summary>
    public sealed class GlobalCoachRetentionCleanupService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly GlobalCoachPersistenceOptions _options;
        private readonly ILogger<GlobalCoachRetentionCleanupService> _logger;
        private readonly TimeProvider _timeProvider;

        public GlobalCoachRetentionCleanupService(
            IServiceScopeFactory scopeFactory,
            IOptions<GlobalCoachPersistenceOptions> options,
            ILogger<GlobalCoachRetentionCleanupService> logger,
            TimeProvider? timeProvider = null)
        {
            _scopeFactory = scopeFactory;
            _options = options.Value;
            _logger = logger;
            _timeProvider = timeProvider ?? TimeProvider.System;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_options.EnableScheduledRetentionPurge)
            {
                _logger.LogInformation("GlobalCoachRetentionCleanupService disabled by configuration.");
                return;
            }

            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(_options.RetentionPurgeIntervalMinutes));
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await RunPurgeBatchAsync(stoppingToken);
            }
        }

        public async Task<PurgeExpiredConversationsResult> RunPurgeBatchAsync(
            CancellationToken cancellationToken = default)
        {
            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
            var cutoffUtc = nowUtc.AddDays(-_options.RetentionDays);

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var store = scope.ServiceProvider.GetRequiredService<IGlobalCoachConversationStore>();

                var result = await store.PurgeExpiredConversationsAsync(
                    cutoffUtc,
                    _options.RetentionPurgeBatchSize,
                    cancellationToken);

                if (result.DeletedConversationsCount > 0)
                {
                    GlobalCoachDiagnostics.RecordRetentionPurged(result.DeletedConversationsCount);
                    _logger.LogInformation(
                        "GlobalCoach retention purge deleted {DeletedCount} expired conversations (cutoff {CutoffUtc:O}).",
                        result.DeletedConversationsCount,
                        cutoffUtc);
                }

                if (result.DeferredForReconciliationCount > 0)
                {
                    GlobalCoachDiagnostics.RecordRetentionDeferred(result.DeferredForReconciliationCount);
                    _logger.LogWarning(
                        "GlobalCoach retention purge deferred {DeferredCount} expired conversations due to unresolved confirming/uncertain proposals.",
                        result.DeferredForReconciliationCount);
                }

                return result;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GlobalCoach retention purge batch failed.");
                return new PurgeExpiredConversationsResult(0, cutoffUtc, 0);
            }
        }
    }
}
