using System;
using System.Threading;
using System.Threading.Tasks;
using Entrenate.Application.Coach.LiveCoach.Commands.SynthesizeLiveSpeech;
using Entrenate.Application.Coach.LiveCoach.Models;
using Entrenate.Application.Common.Exceptions;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Infrastructure.Coach.LiveCoach;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Entrenate.Infrastructure.UnitTests.Coach.LiveCoach
{
    public sealed class MemoryLiveCoachResponseCacheTests
    {
        [Fact]
        public async Task SynthesisRejectsForeignAndExpiredEntriesWithoutInvokingProvider()
        {
            var clock = new TestTimeProvider();
            var cache = new MemoryLiveCoachResponseCache(clock);
            var responseId = Guid.NewGuid();
            cache.Set("owner", responseId, "Respuesta autorizada.", TimeSpan.FromSeconds(60));
            Assert.True(cache.TryGet("owner", responseId, out var text));
            Assert.Equal("Respuesta autorizada.", text);

            var provider = new UnusedTextToSpeech();
            var command = new SynthesizeLiveSpeechCommand(responseId);
            var foreignError = await Assert.ThrowsAsync<NotFoundException>(() =>
                CreateHandler("other-user", cache, provider).Handle(command, CancellationToken.None));

            clock.UtcNow = clock.UtcNow.AddSeconds(61);
            var expiredError = await Assert.ThrowsAsync<NotFoundException>(() =>
                CreateHandler("owner", cache, provider).Handle(command, CancellationToken.None));

            Assert.Equal(foreignError.Message, expiredError.Message);
        }

        private static SynthesizeLiveSpeechCommandHandler CreateHandler(
            string userId,
            MemoryLiveCoachResponseCache cache,
            ILiveCoachTextToSpeech provider)
            => new(new TestCurrentUser(userId), cache, provider,
                NullLogger<SynthesizeLiveSpeechCommandHandler>.Instance);

        private sealed record TestCurrentUser(string UserId) : ICurrentUserService;

        private sealed class TestTimeProvider : TimeProvider
        {
            public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UnixEpoch;

            public override DateTimeOffset GetUtcNow() => UtcNow;
        }

        private sealed class UnusedTextToSpeech : ILiveCoachTextToSpeech
        {
            public Task<LiveCoachSpeechAudio> SynthesizeAsync(
                string text,
                CancellationToken cancellationToken = default)
                => throw new InvalidOperationException("Rejected responses must not reach the provider.");
        }
    }
}
