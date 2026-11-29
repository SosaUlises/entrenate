using Microsoft.Extensions.Hosting;

namespace Entrenate.Infrastructure.Coach.LiveCoach;

public sealed class LiveCoachExpiredEntryCleanup(
    MemoryLiveCoachResponseCache responses,
    MemoryLiveCoachPendingActionStore actions,
    MemoryLiveCoachClarificationStore clarifications,
    MemoryLiveCoachSessionConversationStore conversations) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
            PruneExpired(DateTimeOffset.UtcNow);
    }

    public void PruneExpired(DateTimeOffset nowUtc)
    {
        responses.PruneExpired(nowUtc);
        actions.PruneExpired(nowUtc.UtcDateTime);
        clarifications.PruneExpired(nowUtc.UtcDateTime);
        conversations.PruneExpired(nowUtc.UtcDateTime);
    }
}
