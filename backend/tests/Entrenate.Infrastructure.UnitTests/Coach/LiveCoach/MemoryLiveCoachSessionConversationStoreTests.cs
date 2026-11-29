using Entrenate.Application.Coach.LiveCoach.Conversation;
using Entrenate.Application.Coach.LiveCoach.Routing;
using Entrenate.Infrastructure.Coach.LiveCoach;
using Xunit;

namespace Entrenate.Infrastructure.UnitTests.Coach.LiveCoach
{
    public sealed class MemoryLiveCoachSessionConversationStoreTests
    {
        [Fact]
        public void Store_IsScopedByUserAndSession()
        {
            var store = new MemoryLiveCoachSessionConversationStore(TimeSpan.FromMinutes(15));
            var now = DateTime.UtcNow;
            var firstSession = Guid.NewGuid();
            var secondSession = Guid.NewGuid();
            store.Set(new("user-a", firstSession, LiveCoachIntentKind.RemainingSets), now);

            Assert.NotNull(store.Get("user-a", firstSession, now));
            Assert.Null(store.Get("user-b", firstSession, now));
            Assert.Null(store.Get("user-a", secondSession, now));
        }

        [Fact]
        public void Store_ExpiresAndRenewsContextUsingSlidingTtl()
        {
            var store = new MemoryLiveCoachSessionConversationStore(TimeSpan.FromMinutes(10));
            var sessionId = Guid.NewGuid();
            var createdAt = DateTime.UtcNow;
            store.Set(new("user", sessionId, LiveCoachIntentKind.RemainingSets), createdAt);

            var renewed = store.Get("user", sessionId, createdAt.AddMinutes(9));
            var stillActive = store.Get("user", sessionId, createdAt.AddMinutes(18));
            var expired = store.Get("user", sessionId, createdAt.AddMinutes(29));

            Assert.NotNull(renewed);
            Assert.NotNull(stillActive);
            Assert.Null(expired);
        }

        [Fact]
        public void PruneExpired_ReleasesAbandonedContextAndResponsesWithoutTouchingActiveEntries()
        {
            var responses = new MemoryLiveCoachResponseCache();
            var conversations = new MemoryLiveCoachSessionConversationStore(TimeSpan.FromMinutes(15));
            var sweep = new LiveCoachExpiredEntryCleanup(responses, new(), new(), conversations);
            var now = DateTimeOffset.UtcNow;
            var expiredSession = Guid.NewGuid();
            var activeSession = Guid.NewGuid();
            var expiredResponse = Guid.NewGuid();
            var activeResponse = Guid.NewGuid();
            conversations.Set(new("owner", expiredSession), now.AddMinutes(-16).UtcDateTime);
            conversations.Set(new("owner", activeSession), now.UtcDateTime);
            responses.Set("owner", expiredResponse, "Expired response", TimeSpan.FromSeconds(60));
            responses.Set("owner", activeResponse, "Active response", TimeSpan.FromMinutes(2));

            sweep.PruneExpired(now.AddSeconds(90));

            // Look back before expiration to prove removal, rather than only a logical expiry check.
            Assert.Null(conversations.Get("owner", expiredSession, now.AddMinutes(-16).UtcDateTime));
            Assert.NotNull(conversations.Get("owner", activeSession, now.UtcDateTime));
            Assert.False(responses.TryGet("owner", expiredResponse, out _));
            Assert.True(responses.TryGet("owner", activeResponse, out _));
            Assert.False(responses.TryGet("other", activeResponse, out _));
        }

        [Fact]
        public void Clear_RemovesOnlyRequestedSessionContext()
        {
            var store = new MemoryLiveCoachSessionConversationStore();
            var now = DateTime.UtcNow;
            var firstSession = Guid.NewGuid();
            var secondSession = Guid.NewGuid();
            store.Set(new("user", firstSession), now);
            store.Set(new("user", secondSession), now);

            store.Clear("user", firstSession);

            Assert.Null(store.Get("user", firstSession, now));
            Assert.NotNull(store.Get("user", secondSession, now));
        }
    }
}
