using Entrenate.Application.Coach.GlobalCoach.Persistence;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Domain.Enums;
using Microsoft.Extensions.Options;
using Xunit;

namespace Entrenate.Application.UnitTests.Coach.GlobalCoach.Persistence
{
    public sealed class GlobalCoachConversationServiceTests
    {
        [Fact]
        public async Task BeginTurnAsync_EmptyOrWhitespaceMessage_ThrowsArgumentException()
        {
            var service = CreateService("user-a", new SpyConversationStore());
            var convId = Guid.NewGuid();

            await Assert.ThrowsAsync<ArgumentException>(() => service.BeginTurnAsync(convId, "turn-1", ""));
            await Assert.ThrowsAsync<ArgumentException>(() => service.BeginTurnAsync(convId, "turn-1", "   \t\r\n  "));
        }

        [Fact]
        public async Task BeginTurnAsync_Exact500CharsAndUnicode_Succeeds()
        {
            var store = new SpyConversationStore();
            var service = CreateService("user-a", store);
            var convId = Guid.NewGuid();
            var exact500 = new string('á', 498) + "💪"; // 498 + 2 UTF-16 code units = 500 chars

            var result = await service.BeginTurnAsync(convId, "turn-500", exact500);

            Assert.Equal(BeginGlobalCoachTurnOutcome.Reserved, result.Outcome);
            Assert.Equal(500, store.LastMessage!.Length);
        }

        [Fact]
        public async Task BeginTurnAsync_Over500Chars_ThrowsArgumentException()
        {
            var service = CreateService("user-a", new SpyConversationStore());
            var over500 = new string('a', 501);

            await Assert.ThrowsAsync<ArgumentException>(() => service.BeginTurnAsync(Guid.NewGuid(), "turn-501", over500));
        }

        [Fact]
        public async Task BeginTurnAsync_InvalidClientTurnIdOrEmptyConversation_HandledSafely()
        {
            var service = CreateService("user-a", new SpyConversationStore());

            var missing = await service.BeginTurnAsync(Guid.Empty, "turn-1", "Hola");
            Assert.Equal(BeginGlobalCoachTurnOutcome.ConversationNotFound, missing.Outcome);

            await Assert.ThrowsAsync<ArgumentException>(() => service.BeginTurnAsync(Guid.NewGuid(), "   ", "Hola"));
            await Assert.ThrowsAsync<ArgumentException>(() => service.BeginTurnAsync(Guid.NewGuid(), new string('x', 129), "Hola"));
        }

        [Fact]
        public async Task UnauthenticatedUser_ThrowsUnauthorizedAccessException()
        {
            var service = CreateService(null, new SpyConversationStore());

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CreateConversationAsync());
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetConversationAsync(Guid.NewGuid()));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.DeleteConversationAsync(Guid.NewGuid()));
        }

        [Fact]
        public void StructuredState_RejectsInvalidSchemaVersionOutOfRangeConstraintsOrOversizedPayload()
        {
            Assert.Throws<ArgumentException>(() =>
                GlobalCoachStructuredState.SerializeAndValidate(
                    new GlobalCoachStructuredState(SchemaVersion: 99),
                    4000));

            Assert.Throws<ArgumentException>(() =>
                GlobalCoachStructuredState.SerializeAndValidate(
                    new GlobalCoachStructuredState(
                        UserConstraints: new GlobalCoachStructuredConstraints(AvailableMinutes: 5)),
                    4000));

            Assert.Throws<ArgumentException>(() =>
                GlobalCoachStructuredState.SerializeAndValidate(
                    new GlobalCoachStructuredState(ActiveIntent: new string('a', 65)),
                    4000));

            Assert.Throws<ArgumentException>(() =>
                GlobalCoachStructuredState.SerializeAndValidate(
                    new GlobalCoachStructuredState(
                        ActiveIntent: "ProgressQuery",
                        SelectedExerciseId: Guid.NewGuid()),
                    maxChars: 20));
        }

        [Fact]
        public void StructuredState_ValidRoundTrip_PreservesFields()
        {
            var exerciseId = Guid.NewGuid();
            var original = new GlobalCoachStructuredState(
                SchemaVersion: GlobalCoachStructuredState.CurrentSchemaVersion,
                ActiveIntent: "ProgressQuery",
                SelectedExerciseId: exerciseId,
                UserConstraints: new GlobalCoachStructuredConstraints(AvailableMinutes: 45, EffortPreference: "Lighter"));

            var json = GlobalCoachStructuredState.SerializeAndValidate(original, 4000);
            var restored = GlobalCoachStructuredState.DeserializeSafe(json);

            Assert.NotNull(restored);
            Assert.Equal("ProgressQuery", restored!.ActiveIntent);
            Assert.Equal(exerciseId, restored.SelectedExerciseId);
            Assert.Equal(45, restored.UserConstraints!.AvailableMinutes);
        }

        [Fact]
        public async Task PurgeExpiredConversationsAsync_ComputesExactRetentionCutoff()
        {
            var store = new SpyConversationStore();
            var options = new GlobalCoachPersistenceOptions { RetentionDays = 90 };
            var service = CreateService("user-a", store, options);
            var asOf = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);

            var result = await service.PurgeExpiredConversationsAsync(asOf);

            Assert.Equal(asOf.AddDays(-90), result.CutoffUtc);
        }

        [Theory]
        [InlineData(0, 8000, 4000, 6, 50, 60, 90)]
        [InlineData(501, 8000, 4000, 6, 50, 60, 90)]
        [InlineData(500, 100, 4000, 6, 50, 60, 90)]
        [InlineData(500, 8000, 100, 6, 50, 60, 90)]
        [InlineData(500, 8000, 4000, 0, 50, 60, 90)]
        [InlineData(500, 8000, 4000, 6, 0, 60, 90)]
        [InlineData(500, 8000, 4000, 6, 50, 1, 90)]
        [InlineData(500, 8000, 4000, 6, 50, 60, 0)]
        public void GlobalCoachPersistenceOptions_Validate_RejectsInvalidValues(
            int maxUser,
            int maxCoach,
            int maxState,
            int maxRecent,
            int maxPage,
            int leaseSec,
            int retentionDays)
        {
            var options = new GlobalCoachPersistenceOptions
            {
                MaxUserMessageChars = maxUser,
                MaxCoachResponseChars = maxCoach,
                MaxStructuredStateChars = maxState,
                MaxRecentTurnsInPrompt = maxRecent,
                MaxHistoryPageSize = maxPage,
                ProcessingLeaseSeconds = leaseSec,
                RetentionDays = retentionDays
            };

            Assert.NotEmpty(GlobalCoachPersistenceOptions.Validate(options));
        }

        private static GlobalCoachConversationService CreateService(
            string? userId,
            IGlobalCoachConversationStore store,
            GlobalCoachPersistenceOptions? options = null)
        {
            return new GlobalCoachConversationService(
                new FakeCurrentUserService(userId),
                store,
                Options.Create(options ?? new GlobalCoachPersistenceOptions()));
        }

        private sealed class FakeCurrentUserService(string? userId) : ICurrentUserService
        {
            public string? UserId => userId;
            public string? Email => null;
        }

        private sealed class SpyConversationStore : IGlobalCoachConversationStore
        {
            public string? LastMessage { get; private set; }

            public Task<GlobalCoachConversationSummaryDto> CreateConversationAsync(string userId, DateTime nowUtc, CancellationToken cancellationToken = default)
                => Task.FromResult(new GlobalCoachConversationSummaryDto(Guid.NewGuid(), nowUtc, nowUtc, 0, null));

            public Task<GlobalCoachConversationSummaryDto?> GetConversationAsync(Guid conversationId, string userId, CancellationToken cancellationToken = default)
                => Task.FromResult<GlobalCoachConversationSummaryDto?>(null);

            public Task<IReadOnlyList<GlobalCoachConversationSummaryDto>> ListConversationsAsync(string userId, int maxCount, CancellationToken cancellationToken = default)
                => Task.FromResult<IReadOnlyList<GlobalCoachConversationSummaryDto>>([]);

            public Task<GlobalCoachTurnPageDto?> GetTurnsPageAsync(Guid conversationId, string userId, int pageSize, int? beforeSequence, CancellationToken cancellationToken = default)
                => Task.FromResult<GlobalCoachTurnPageDto?>(null);

            public Task<GlobalCoachContextWindowDto?> GetRecentContextWindowAsync(Guid conversationId, string userId, int maxTurns, CancellationToken cancellationToken = default)
                => Task.FromResult<GlobalCoachContextWindowDto?>(null);

            public Task<BeginGlobalCoachTurnResult> BeginTurnAsync(
                Guid conversationId, string userId, string clientTurnId, string normalizedUserMessage, DateTime nowUtc, TimeSpan processingLease, CancellationToken cancellationToken = default)
            {
                LastMessage = normalizedUserMessage;
                var attemptId = Guid.NewGuid();
                return Task.FromResult(new BeginGlobalCoachTurnResult(
                    BeginGlobalCoachTurnOutcome.Reserved,
                    new GlobalCoachTurnDto(Guid.NewGuid(), conversationId, clientTurnId, 1, normalizedUserMessage, null, EstadoTurnoConversacionalCoach.Procesando, attemptId, null, null, nowUtc, null),
                    attemptId));
            }

            public Task<CompleteGlobalCoachTurnResult> CompleteTurnAsync(Guid conversationId, string userId, Guid turnId, Guid attemptId, string coachResponse, string? structuredStateJson, int structuredStateVersion, bool updateStructuredState, DateTime nowUtc, string? structuredPayloadJson = null, GlobalCoachPendingProposalCommit? pendingProposal = null, CancellationToken cancellationToken = default)
                => Task.FromResult(new CompleteGlobalCoachTurnResult(CompleteGlobalCoachTurnOutcome.Completed, null));

            public Task<FailGlobalCoachTurnResult> FailTurnAsync(Guid conversationId, string userId, Guid turnId, Guid attemptId, string safeErrorCode, string safeErrorMessage, DateTime nowUtc, CancellationToken cancellationToken = default)
                => Task.FromResult(new FailGlobalCoachTurnResult(FailGlobalCoachTurnOutcome.Failed, null));

            public Task<bool> DeleteConversationAsync(Guid conversationId, string userId, CancellationToken cancellationToken = default)
                => Task.FromResult(true);

            public Task<PurgeExpiredConversationsResult> PurgeExpiredConversationsAsync(DateTime cutoffUtc, int batchSize = 100, CancellationToken cancellationToken = default)
                => Task.FromResult(new PurgeExpiredConversationsResult(0, cutoffUtc));
        }
    }
}
