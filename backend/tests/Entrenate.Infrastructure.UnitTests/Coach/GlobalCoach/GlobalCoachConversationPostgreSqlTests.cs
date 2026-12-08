using System.Diagnostics;
using System.Text.Json;
using Entrenate.Application.Coach.GlobalCoach.Persistence;
using Entrenate.Domain.Entidades;
using Entrenate.Domain.Enums;
using Entrenate.Infrastructure.Coach.GlobalCoach;
using Entrenate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Entrenate.Infrastructure.UnitTests.Coach.GlobalCoach
{
    /// <summary>
    /// Real PostgreSQL relational integration tests against an isolated, disposable
    /// database created per test fixture (migrated via EF Core and dropped on dispose).
    /// Never connects to production or modifies development data.
    /// </summary>
    public sealed class GlobalCoachConversationPostgreSqlTests : IAsyncLifetime
    {
        private string? _adminConnectionString;
        private string? _testDbName;
        private string? _testConnectionString;

        public async Task InitializeAsync()
        {
            var baseConnectionString = ResolveLocalBaseConnectionString();
            Assert.False(
                string.IsNullOrWhiteSpace(baseConnectionString),
                "No se encontró PostgreConnectionString local para crear la base de pruebas desechable.");

            var builder = new NpgsqlConnectionStringBuilder(baseConnectionString);
            Assert.True(
                IsLocalHost(builder.Host),
                $"Las pruebas relacionales solo pueden ejecutarse contra localhost (actual: {builder.Host}).");

            _testDbName = $"entrenate_test_03b2_{Guid.NewGuid():N}";

            var adminBuilder = new NpgsqlConnectionStringBuilder(baseConnectionString)
            {
                Database = "postgres",
                Pooling = false
            };
            _adminConnectionString = adminBuilder.ConnectionString;

            var testBuilder = new NpgsqlConnectionStringBuilder(baseConnectionString)
            {
                Database = _testDbName,
                Pooling = false
            };
            _testConnectionString = testBuilder.ConnectionString;

            await using (var conn = new NpgsqlConnection(_adminConnectionString))
            {
                await conn.OpenAsync();
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = $"CREATE DATABASE \"{_testDbName}\"";
                await cmd.ExecuteNonQueryAsync();
            }

            await using var context = CreateContext();
            await context.Database.MigrateAsync();
        }

        public async Task DisposeAsync()
        {
            if (string.IsNullOrWhiteSpace(_adminConnectionString) ||
                string.IsNullOrWhiteSpace(_testDbName))
            {
                return;
            }

            await using var conn = new NpgsqlConnection(_adminConnectionString);
            await conn.OpenAsync();
            await using (var termCmd = conn.CreateCommand())
            {
                termCmd.CommandText = $"""
                    SELECT pg_terminate_backend(pid)
                    FROM pg_stat_activity
                    WHERE datname = '{_testDbName}' AND pid <> pg_backend_pid();
                    """;
                await termCmd.ExecuteNonQueryAsync();
            }
            await using (var dropCmd = conn.CreateCommand())
            {
                dropCmd.CommandText = $"DROP DATABASE IF EXISTS \"{_testDbName}\";";
                await dropCmd.ExecuteNonQueryAsync();
            }
        }

        [Fact]
        public async Task Persistence_PaginationAndSixTurnContextWindow_WorkEndToEndOnPostgreSql()
        {
            var now = new DateTime(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc);
            await using var ctx = CreateContext();
            var store = new GlobalCoachConversationStore(ctx);

            var conv = await store.CreateConversationAsync("user-a", now);

            // Create 8 completed turns + 1 failed turn
            for (var i = 1; i <= 8; i++)
            {
                var turnTime = now.AddMinutes(i);
                var begin = await store.BeginTurnAsync(
                    conv.ConversationId,
                    "user-a",
                    $"client-{i}",
                    $"Pregunta {i}",
                    turnTime,
                    TimeSpan.FromSeconds(60));

                Assert.Equal(BeginGlobalCoachTurnOutcome.Reserved, begin.Outcome);
                Assert.Equal(i, begin.Turn!.Sequence);

                var stateJson = i == 8
                    ? GlobalCoachStructuredState.SerializeAndValidate(
                        new GlobalCoachStructuredState(ActiveIntent: "ProgressQuery"),
                        4000)
                    : null;

                var done = await store.CompleteTurnAsync(
                    conv.ConversationId,
                    "user-a",
                    begin.Turn.TurnId,
                    begin.AttemptId!.Value,
                    $"Respuesta {i}",
                    stateJson,
                    stateJson is null ? 0 : 1,
                    updateStructuredState: stateJson is not null,
                    turnTime.AddSeconds(2));

                Assert.Equal(CompleteGlobalCoachTurnOutcome.Completed, done.Outcome);
            }

            // Add a 9th failed turn (must be excluded from context window)
            var failedBegin = await store.BeginTurnAsync(
                conv.ConversationId, "user-a", "client-9", "Pregunta 9", now.AddMinutes(9), TimeSpan.FromSeconds(60));
            var failed = await store.FailTurnAsync(
                conv.ConversationId, "user-a", failedBegin.Turn!.TurnId, failedBegin.AttemptId!.Value,
                "ProviderTimeout", "No pudimos responder ahora.", now.AddMinutes(9).AddSeconds(5));
            Assert.Equal(FailGlobalCoachTurnOutcome.Failed, failed.Outcome);

            // Paginated history (page size 4)
            var page1 = await store.GetTurnsPageAsync(conv.ConversationId, "user-a", 4, null);
            Assert.NotNull(page1);
            Assert.True(page1!.HasMore);
            Assert.Equal([6, 7, 8, 9], page1.Turns.Select(t => t.Sequence).ToArray());
            Assert.Equal(6, page1.NextBeforeSequence);

            var page2 = await store.GetTurnsPageAsync(conv.ConversationId, "user-a", 4, page1.NextBeforeSequence);
            Assert.NotNull(page2);
            Assert.True(page2!.HasMore);
            Assert.Equal([2, 3, 4, 5], page2.Turns.Select(t => t.Sequence).ToArray());

            // 6-turn context window: chronological order [3..8], excludes failed turn 9
            var window = await store.GetRecentContextWindowAsync(conv.ConversationId, "user-a", 6);
            Assert.NotNull(window);
            Assert.Equal([3, 4, 5, 6, 7, 8], window!.Turns.Select(t => t.Sequence).ToArray());
            Assert.Equal("ProgressQuery", window.StructuredState!.ActiveIntent);
        }

        [Fact]
        public async Task Ownership_UserACannotAccessMutateOrDeleteUserBConversation()
        {
            var now = new DateTime(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc);
            await using var ctx = CreateContext();
            var store = new GlobalCoachConversationStore(ctx);

            var convB = await store.CreateConversationAsync("user-b", now);
            var turnB = await store.BeginTurnAsync(convB.ConversationId, "user-b", "t1", "Hola B", now, TimeSpan.FromSeconds(60));

            Assert.Null(await store.GetConversationAsync(convB.ConversationId, "user-a"));
            Assert.Null(await store.GetTurnsPageAsync(convB.ConversationId, "user-a", 10, null));
            Assert.Null(await store.GetRecentContextWindowAsync(convB.ConversationId, "user-a", 6));

            var beginByA = await store.BeginTurnAsync(convB.ConversationId, "user-a", "t2", "Intruso", now, TimeSpan.FromSeconds(60));
            Assert.Equal(BeginGlobalCoachTurnOutcome.ConversationNotFound, beginByA.Outcome);

            var completeByA = await store.CompleteTurnAsync(
                convB.ConversationId, "user-a", turnB.Turn!.TurnId, turnB.AttemptId!.Value,
                "Hack", null, 0, false, now.AddSeconds(1));
            Assert.Equal(CompleteGlobalCoachTurnOutcome.ConversationNotFound, completeByA.Outcome);

            Assert.False(await store.DeleteConversationAsync(convB.ConversationId, "user-a"));
            Assert.NotNull(await store.GetConversationAsync(convB.ConversationId, "user-b"));
        }

        [Fact]
        public async Task Idempotency_HandlesDuplicateConflictReplayRetryAndConcurrentRace()
        {
            var now = new DateTime(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc);
            await using var ctx = CreateContext();
            var store = new GlobalCoachConversationStore(ctx);
            var conv = await store.CreateConversationAsync("user-a", now);

            // Concurrent identical ClientTurnId across 2 independent DbContexts
            var t1 = Task.Run(async () =>
            {
                await using var c1 = CreateContext();
                return await new GlobalCoachConversationStore(c1).BeginTurnAsync(
                    conv.ConversationId, "user-a", "dup-1", "Mismo mensaje", now, TimeSpan.FromSeconds(60));
            });
            var t2 = Task.Run(async () =>
            {
                await using var c2 = CreateContext();
                return await new GlobalCoachConversationStore(c2).BeginTurnAsync(
                    conv.ConversationId, "user-a", "dup-1", "Mismo mensaje", now, TimeSpan.FromSeconds(60));
            });

            var results = await Task.WhenAll(t1, t2);
            Assert.Single(results, r => r.Outcome == BeginGlobalCoachTurnOutcome.Reserved);
            Assert.Single(results, r => r.Outcome == BeginGlobalCoachTurnOutcome.AlreadyProcessing);

            var reserved = results.Single(r => r.Outcome == BeginGlobalCoachTurnOutcome.Reserved);

            // Reusing same ClientTurnId with different content -> IdempotencyConflict
            var conflict = await store.BeginTurnAsync(
                conv.ConversationId, "user-a", "dup-1", "Mensaje distinto", now.AddSeconds(1), TimeSpan.FromSeconds(60));
            Assert.Equal(BeginGlobalCoachTurnOutcome.IdempotencyConflict, conflict.Outcome);

            // Fail then retry same ClientTurnId -> reuses same turn & sequence with new AttemptId
            await store.FailTurnAsync(
                conv.ConversationId, "user-a", reserved.Turn!.TurnId, reserved.AttemptId!.Value,
                "ProviderUnavailable", "Error temporal", now.AddSeconds(2));

            var retry = await store.BeginTurnAsync(
                conv.ConversationId, "user-a", "dup-1", "Mismo mensaje", now.AddSeconds(3), TimeSpan.FromSeconds(60));
            Assert.Equal(BeginGlobalCoachTurnOutcome.Reserved, retry.Outcome);
            Assert.Equal(reserved.Turn.TurnId, retry.Turn!.TurnId);
            Assert.Equal(1, retry.Turn.Sequence);
            Assert.NotEqual(reserved.AttemptId, retry.AttemptId);

            // Complete and replay -> ReplayedCompleted
            await store.CompleteTurnAsync(
                conv.ConversationId, "user-a", retry.Turn.TurnId, retry.AttemptId!.Value,
                "Respuesta final", null, 0, false, now.AddSeconds(4));

            // Replay completed -> ReplayedCompleted
            var replay = await store.BeginTurnAsync(
                conv.ConversationId, "user-a", "dup-1", "Mismo mensaje", now.AddSeconds(5), TimeSpan.FromSeconds(60));
            Assert.Equal(BeginGlobalCoachTurnOutcome.ReplayedCompleted, replay.Outcome);
            Assert.Equal("Respuesta final", replay.Turn!.CoachResponse);

            // Superseded failed turn cannot be retried after a newer turn is created
            var failTurn = await store.BeginTurnAsync(
                conv.ConversationId, "user-a", "turn-2-fail", "Pregunta 2", now.AddSeconds(10), TimeSpan.FromSeconds(60));
            await store.FailTurnAsync(
                conv.ConversationId, "user-a", failTurn.Turn!.TurnId, failTurn.AttemptId!.Value,
                "ProviderTimeout", "Timeout", now.AddSeconds(11));

            var turn3 = await store.BeginTurnAsync(
                conv.ConversationId, "user-a", "turn-3-ok", "Pregunta 3", now.AddSeconds(12), TimeSpan.FromSeconds(60));
            await store.CompleteTurnAsync(
                conv.ConversationId, "user-a", turn3.Turn!.TurnId, turn3.AttemptId!.Value,
                "Respuesta 3", null, 0, false, now.AddSeconds(13));

            var supersededRetry = await store.BeginTurnAsync(
                conv.ConversationId, "user-a", "turn-2-fail", "Pregunta 2", now.AddSeconds(14), TimeSpan.FromSeconds(60));
            Assert.Equal(BeginGlobalCoachTurnOutcome.SupersededTurn, supersededRetry.Outcome);
        }

        [Fact]
        public async Task Concurrency_EnforcesSingleProcessingPerConversationRecoversAbandonedBlocksStaleAttemptAndHandlesDelete()
        {
            var now = new DateTime(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc);
            await using var ctx = CreateContext();
            var store = new GlobalCoachConversationStore(ctx);
            var conv1 = await store.CreateConversationAsync("user-a", now);
            var conv2 = await store.CreateConversationAsync("user-a", now);

            // Simultaneous different turns on SAME conversation -> 1 Reserved, 1 ConversationBusy
            var r1 = Task.Run(async () =>
            {
                await using var c1 = CreateContext();
                return await new GlobalCoachConversationStore(c1).BeginTurnAsync(
                    conv1.ConversationId, "user-a", "turn-a", "Pregunta A", now, TimeSpan.FromSeconds(30));
            });
            var r2 = Task.Run(async () =>
            {
                await using var c2 = CreateContext();
                return await new GlobalCoachConversationStore(c2).BeginTurnAsync(
                    conv1.ConversationId, "user-a", "turn-b", "Pregunta B", now, TimeSpan.FromSeconds(30));
            });
            var sameConvResults = await Task.WhenAll(r1, r2);
            Assert.Single(sameConvResults, r => r.Outcome == BeginGlobalCoachTurnOutcome.Reserved);
            Assert.Single(sameConvResults, r => r.Outcome == BeginGlobalCoachTurnOutcome.ConversationBusy);

            // Different conversation proceeds independently
            var conv2Begin = await store.BeginTurnAsync(
                conv2.ConversationId, "user-a", "turn-c", "Pregunta C", now, TimeSpan.FromSeconds(30));
            Assert.Equal(BeginGlobalCoachTurnOutcome.Reserved, conv2Begin.Outcome);

            // Abandoned lease expires -> takeover succeeds with new AttemptId; stale attempt rejected
            var firstAttempt = sameConvResults.Single(r => r.Outcome == BeginGlobalCoachTurnOutcome.Reserved);
            var afterExpiry = now.AddSeconds(31);
            var takeover = await store.BeginTurnAsync(
                conv1.ConversationId, "user-a", firstAttempt.Turn!.ClientTurnId, firstAttempt.Turn.UserMessage,
                afterExpiry, TimeSpan.FromSeconds(30));
            Assert.Equal(BeginGlobalCoachTurnOutcome.Reserved, takeover.Outcome);
            Assert.NotEqual(firstAttempt.AttemptId, takeover.AttemptId);

            var staleComplete = await store.CompleteTurnAsync(
                conv1.ConversationId, "user-a", firstAttempt.Turn.TurnId, firstAttempt.AttemptId!.Value,
                "Respuesta tardía", null, 0, false, afterExpiry.AddSeconds(1));
            Assert.Equal(CompleteGlobalCoachTurnOutcome.StaleAttempt, staleComplete.Outcome);

            // Delete conversation while turn is processing -> late completion does NOT recreate conversation
            Assert.True(await store.DeleteConversationAsync(conv1.ConversationId, "user-a"));
            var afterDeleteComplete = await store.CompleteTurnAsync(
                conv1.ConversationId, "user-a", takeover.Turn!.TurnId, takeover.AttemptId!.Value,
                "Respuesta tras borrado", null, 0, false, afterExpiry.AddSeconds(2));
            Assert.Equal(CompleteGlobalCoachTurnOutcome.ConversationNotFound, afterDeleteComplete.Outcome);
            Assert.Null(await store.GetConversationAsync(conv1.ConversationId, "user-a"));
        }

        [Fact]
        public async Task RetentionAndDeletion_PurgesExpiredCascadeDeletesTurnsAndPreservesSportsRecords()
        {
            var referenceUtc = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);
            var cutoffUtc = referenceUtc.AddDays(-90);

            await using var ctx = CreateContext();
            var store = new GlobalCoachConversationStore(ctx);

            // Seed a real sports record (Rutina) for user-a
            var rutina = new Rutina("user-a", "Fuerza Base", null);
            rutina.AgregarDia("Día 1", null, 1, DiaSemana.Lunes);
            ctx.Rutinas.Add(rutina);
            await ctx.SaveChangesAsync();

            // 1. Expired (1 second before cutoff)
            var expired = await store.CreateConversationAsync("user-a", cutoffUtc.AddSeconds(-1));
            await store.BeginTurnAsync(expired.ConversationId, "user-a", "t-exp", "Viejo", cutoffUtc.AddSeconds(-1), TimeSpan.FromSeconds(60));

            // 2. Exact boundary (equal to cutoff -> NOT expired, strict < cutoff)
            var boundary = await store.CreateConversationAsync("user-a", cutoffUtc);

            // 3. Active (recent)
            var active = await store.CreateConversationAsync("user-a", referenceUtc.AddDays(-1));

            var purge = await store.PurgeExpiredConversationsAsync(cutoffUtc);

            Assert.Equal(1, purge.DeletedConversationsCount);
            Assert.Null(await store.GetConversationAsync(expired.ConversationId, "user-a"));
            Assert.NotNull(await store.GetConversationAsync(boundary.ConversationId, "user-a"));
            Assert.NotNull(await store.GetConversationAsync(active.ConversationId, "user-a"));

            // Cascade deleted expired turns
            var orphanTurns = await ctx.TurnosConversacionalesCoach
                .CountAsync(x => x.ConversacionId == expired.ConversationId);
            Assert.Equal(0, orphanTurns);

            // Sports records completely preserved
            var preservedRoutine = await ctx.Rutinas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == rutina.Id);
            Assert.NotNull(preservedRoutine);

            // Also validate 03.B.1 GlobalCoachContextReadStore against real PostgreSQL!
            var readStore = new GlobalCoachContextReadStore(ctx);
            var activeRoutineA = await readStore.GetActiveRoutineSummaryByUserIdAsync("user-a", 7);
            var activeRoutineB = await readStore.GetActiveRoutineSummaryByUserIdAsync("user-b", 7);
            Assert.NotNull(activeRoutineA);
            Assert.Equal("Fuerza Base", activeRoutineA!.Name);
            Assert.Null(activeRoutineB);
        }

        [Fact]
        public async Task ConcurrencyMatrix_SynchronizedRaces_ClassifyConflictsDeterministicallyAndPreserveInvariants()
        {
            var now = new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);
            await using var setupCtx = CreateContext();
            var setupStore = new GlobalCoachConversationStore(setupCtx);

            // 1. Synchronized race: 4 simultaneous callers with SAME ClientTurnId & SAME message
            var convSame = await setupStore.CreateConversationAsync("user-a", now);
            var gateSame = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var sameTasks = Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
            {
                await using var c = CreateContext();
                var s = new GlobalCoachConversationStore(c);
                await gateSame.Task;
                return await s.BeginTurnAsync(
                    convSame.ConversationId, "user-a", "race-same-1", "Mensaje idéntico", now, TimeSpan.FromSeconds(60));
            })).ToArray();
            gateSame.SetResult();
            var sameResults = await Task.WhenAll(sameTasks);

            Assert.Single(sameResults, r => r.Outcome == BeginGlobalCoachTurnOutcome.Reserved);
            Assert.Equal(3, sameResults.Count(r => r.Outcome == BeginGlobalCoachTurnOutcome.AlreadyProcessing));
            Assert.DoesNotContain(sameResults, r => r.Outcome == BeginGlobalCoachTurnOutcome.ConversationBusy);

            var winnerSame = sameResults.Single(r => r.Outcome == BeginGlobalCoachTurnOutcome.Reserved);
            Assert.All(sameResults, r =>
            {
                Assert.NotNull(r.Turn);
                Assert.Equal(winnerSame.Turn!.TurnId, r.Turn!.TurnId);
                Assert.Equal(1, r.Turn.Sequence);
            });
            Assert.Equal(1, await setupCtx.TurnosConversacionalesCoach.CountAsync(t => t.ConversacionId == convSame.ConversationId));

            // 2. Synchronized race: 2 simultaneous callers with SAME ClientTurnId & DIFFERENT message
            var convDiffMsg = await setupStore.CreateConversationAsync("user-a", now);
            var gateDiffMsg = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var dm1 = Task.Run(async () =>
            {
                await using var c = CreateContext();
                await gateDiffMsg.Task;
                return await new GlobalCoachConversationStore(c).BeginTurnAsync(
                    convDiffMsg.ConversationId, "user-a", "race-diff-msg", "Mensaje original A", now, TimeSpan.FromSeconds(60));
            });
            var dm2 = Task.Run(async () =>
            {
                await using var c = CreateContext();
                await gateDiffMsg.Task;
                return await new GlobalCoachConversationStore(c).BeginTurnAsync(
                    convDiffMsg.ConversationId, "user-a", "race-diff-msg", "Mensaje alterado B", now, TimeSpan.FromSeconds(60));
            });
            gateDiffMsg.SetResult();
            var diffMsgResults = await Task.WhenAll(dm1, dm2);

            Assert.Single(diffMsgResults, r => r.Outcome == BeginGlobalCoachTurnOutcome.Reserved);
            Assert.Single(diffMsgResults, r => r.Outcome == BeginGlobalCoachTurnOutcome.IdempotencyConflict);
            Assert.DoesNotContain(diffMsgResults, r => r.Outcome == BeginGlobalCoachTurnOutcome.ConversationBusy);
            var persistedDiffMsg = await setupCtx.TurnosConversacionalesCoach
                .AsNoTracking()
                .SingleAsync(t => t.ConversacionId == convDiffMsg.ConversationId);
            var winnerDiffMsg = diffMsgResults.Single(r => r.Outcome == BeginGlobalCoachTurnOutcome.Reserved);
            Assert.Equal(winnerDiffMsg.Turn!.UserMessage, persistedDiffMsg.MensajeUsuario);

            // 3. Synchronized race: 2 simultaneous callers with DIFFERENT ClientTurnId -> 1 Reserved, 1 ConversationBusy
            var convDiffId = await setupStore.CreateConversationAsync("user-a", now);
            var gateDiffId = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var di1 = Task.Run(async () =>
            {
                await using var c = CreateContext();
                await gateDiffId.Task;
                return await new GlobalCoachConversationStore(c).BeginTurnAsync(
                    convDiffId.ConversationId, "user-a", "client-x", "Consulta X", now, TimeSpan.FromSeconds(60));
            });
            var di2 = Task.Run(async () =>
            {
                await using var c = CreateContext();
                await gateDiffId.Task;
                return await new GlobalCoachConversationStore(c).BeginTurnAsync(
                    convDiffId.ConversationId, "user-a", "client-y", "Consulta Y", now, TimeSpan.FromSeconds(60));
            });
            gateDiffId.SetResult();
            var diffIdResults = await Task.WhenAll(di1, di2);

            Assert.Single(diffIdResults, r => r.Outcome == BeginGlobalCoachTurnOutcome.Reserved);
            Assert.Single(diffIdResults, r => r.Outcome == BeginGlobalCoachTurnOutcome.ConversationBusy);
            Assert.Equal(1, await setupCtx.TurnosConversacionalesCoach.CountAsync(t => t.ConversacionId == convDiffId.ConversationId));

            // 8 & 9. Late FailTurnAsync AND late CompleteTurnAsync from obsolete AttemptId are both rejected (StaleAttempt)
            var staleWinner = diffIdResults.Single(r => r.Outcome == BeginGlobalCoachTurnOutcome.Reserved);
            var afterLease = now.AddSeconds(61);
            var takeover = await setupStore.BeginTurnAsync(
                convDiffId.ConversationId, "user-a", staleWinner.Turn!.ClientTurnId, staleWinner.Turn.UserMessage,
                afterLease, TimeSpan.FromSeconds(60));
            Assert.Equal(BeginGlobalCoachTurnOutcome.Reserved, takeover.Outcome);
            Assert.NotEqual(staleWinner.AttemptId, takeover.AttemptId);

            var staleFail = await setupStore.FailTurnAsync(
                convDiffId.ConversationId, "user-a", staleWinner.Turn.TurnId, staleWinner.AttemptId!.Value,
                "LateFailure", "Fallo tardío", afterLease.AddSeconds(1));
            Assert.Equal(FailGlobalCoachTurnOutcome.StaleAttempt, staleFail.Outcome);

            var staleComplete = await setupStore.CompleteTurnAsync(
                convDiffId.ConversationId, "user-a", staleWinner.Turn.TurnId, staleWinner.AttemptId!.Value,
                "Respuesta tardía", null, 0, false, afterLease.AddSeconds(2));
            Assert.Equal(CompleteGlobalCoachTurnOutcome.StaleAttempt, staleComplete.Outcome);

            // Newer attempt still completes cleanly
            var validComplete = await setupStore.CompleteTurnAsync(
                convDiffId.ConversationId, "user-a", takeover.Turn!.TurnId, takeover.AttemptId!.Value,
                "Respuesta vigente", null, 0, false, afterLease.AddSeconds(3));
            Assert.Equal(CompleteGlobalCoachTurnOutcome.Completed, validComplete.Outcome);
            Assert.Equal("Respuesta vigente", validComplete.Turn!.CoachResponse);

            // 10. Late FailTurnAsync after conversation deletion -> ConversationNotFound
            var convDel = await setupStore.CreateConversationAsync("user-a", now);
            var delBegin = await setupStore.BeginTurnAsync(
                convDel.ConversationId, "user-a", "del-1", "Pregunta", now, TimeSpan.FromSeconds(60));
            Assert.True(await setupStore.DeleteConversationAsync(convDel.ConversationId, "user-a"));
            var failAfterDel = await setupStore.FailTurnAsync(
                convDel.ConversationId, "user-a", delBegin.Turn!.TurnId, delBegin.AttemptId!.Value,
                "ClientCancelled", "Cancelado", now.AddSeconds(1));
            Assert.Equal(FailGlobalCoachTurnOutcome.ConversationNotFound, failAfterDel.Outcome);

            // 11 & 12. Concurrent requests across DIFFERENT users and DIFFERENT conversations succeed in parallel
            var convUserB = await setupStore.CreateConversationAsync("user-b", now);
            var convUserA2 = await setupStore.CreateConversationAsync("user-a", now);
            var gateParallel = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var pUserB = Task.Run(async () =>
            {
                await using var c = CreateContext();
                await gateParallel.Task;
                return await new GlobalCoachConversationStore(c).BeginTurnAsync(
                    convUserB.ConversationId, "user-b", "p-1", "Hola B", now, TimeSpan.FromSeconds(60));
            });
            var pUserA2 = Task.Run(async () =>
            {
                await using var c = CreateContext();
                await gateParallel.Task;
                return await new GlobalCoachConversationStore(c).BeginTurnAsync(
                    convUserA2.ConversationId, "user-a", "p-1", "Hola A2", now, TimeSpan.FromSeconds(60));
            });
            gateParallel.SetResult();
            var parallelResults = await Task.WhenAll(pUserB, pUserA2);
            Assert.All(parallelResults, r => Assert.Equal(BeginGlobalCoachTurnOutcome.Reserved, r.Outcome));

            // 13. Concurrent duplicate turn generating a proposal -> single turn + single proposal + replay
            var convProp = await setupStore.CreateConversationAsync("user-a", now);
            var gateProp = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var propTasks = Enumerable.Range(0, 3).Select(_ => Task.Run(async () =>
            {
                await using var c = CreateContext();
                var s = new GlobalCoachConversationStore(c);
                await gateProp.Task;
                return await s.BeginTurnAsync(
                    convProp.ConversationId, "user-a", "prop-turn-1", "Preparame una rutina", now, TimeSpan.FromSeconds(60));
            })).ToArray();
            gateProp.SetResult();
            var propBeginResults = await Task.WhenAll(propTasks);

            Assert.Single(propBeginResults, r => r.Outcome == BeginGlobalCoachTurnOutcome.Reserved);
            Assert.Equal(2, propBeginResults.Count(r => r.Outcome == BeginGlobalCoachTurnOutcome.AlreadyProcessing));

            var propWinner = propBeginResults.Single(r => r.Outcome == BeginGlobalCoachTurnOutcome.Reserved);
            var proposalId = Guid.NewGuid();
            var propCommit = new GlobalCoachPendingProposalCommit(
                ProposalId: proposalId,
                Type: TipoPropuestaConversacionCoach.PlanificacionRutina,
                ExternalProposalId: "ext-prop-1",
                ProposalHash: "hash-prop-1",
                SchemaVersion: 1,
                RequestSnapshotJson: "{}",
                ReviewablePayloadJson: "{}",
                IsFeasible: true,
                ExpiresAtUtc: now.AddMinutes(30));

            var propDone = await setupStore.CompleteTurnAsync(
                convProp.ConversationId, "user-a", propWinner.Turn!.TurnId, propWinner.AttemptId!.Value,
                "Propuesta lista", null, 0, false, now.AddSeconds(2),
                structuredPayloadJson: null, pendingProposal: propCommit);
            Assert.Equal(CompleteGlobalCoachTurnOutcome.Completed, propDone.Outcome);

            var propReplay = await setupStore.BeginTurnAsync(
                convProp.ConversationId, "user-a", "prop-turn-1", "Preparame una rutina", now.AddSeconds(3), TimeSpan.FromSeconds(60));
            Assert.Equal(BeginGlobalCoachTurnOutcome.ReplayedCompleted, propReplay.Outcome);
            Assert.Equal(1, await setupCtx.TurnosConversacionalesCoach.CountAsync(t => t.ConversacionId == convProp.ConversationId));
            Assert.Equal(1, await setupCtx.PropuestasConversacionCoach.CountAsync(p => p.ConversacionId == convProp.ConversationId));

            // 14. Concurrent CompleteTurnAsync vs BeginTurnAsync on same conversation -> zero AB-BA deadlocks
            var convDeadlock = await setupStore.CreateConversationAsync("user-a", now);
            var dlBegin = await setupStore.BeginTurnAsync(
                convDeadlock.ConversationId, "user-a", "dl-1", "Pregunta 1", now, TimeSpan.FromSeconds(60));
            var gateDl = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var completeRace = Task.Run(async () =>
            {
                await using var c = CreateContext();
                await gateDl.Task;
                return await new GlobalCoachConversationStore(c).CompleteTurnAsync(
                    convDeadlock.ConversationId, "user-a", dlBegin.Turn!.TurnId, dlBegin.AttemptId!.Value,
                    "Listo", null, 0, false, now.AddSeconds(1));
            });
            var beginSameRace = Task.Run(async () =>
            {
                await using var c = CreateContext();
                await gateDl.Task;
                return await new GlobalCoachConversationStore(c).BeginTurnAsync(
                    convDeadlock.ConversationId, "user-a", "dl-1", "Pregunta 1", now.AddSeconds(1), TimeSpan.FromSeconds(60));
            });
            gateDl.SetResult();
            var completeRes = await completeRace;
            var beginSameRes = await beginSameRace;

            Assert.Equal(CompleteGlobalCoachTurnOutcome.Completed, completeRes.Outcome);
            Assert.Contains(beginSameRes.Outcome, new[]
            {
                BeginGlobalCoachTurnOutcome.AlreadyProcessing,
                BeginGlobalCoachTurnOutcome.ReplayedCompleted
            });
        }

        [Fact]
        public async Task ListConversationsPageAsync_ProjectsFirstUserMessageAndPaginatesDeterministicallyWithTieBreaking()
        {
            await using var ctx = CreateContext();
            var store = new GlobalCoachConversationStore(ctx);

            var userA = $"hist-a-{Guid.NewGuid():N}";
            var userB = $"hist-b-{Guid.NewGuid():N}";
            var baseUtc = new DateTime(2026, 12, 7, 15, 0, 0, DateTimeKind.Utc);

            // Empty conversation (newest)
            var cEmpty = await store.CreateConversationAsync(userA, baseUtc.AddMinutes(5));

            // Two conversations sharing the EXACT same LastActivityAtUtc (tie-breaking by Id DESC)
            var sharedUtc = baseUtc.AddMinutes(4);
            var cTie1 = await store.CreateConversationAsync(userA, sharedUtc);
            var bTie1 = await store.BeginTurnAsync(cTie1.ConversationId, userA, "t-tie1-1", "¿Cómo vengo en press banca? 💪", sharedUtc, TimeSpan.FromSeconds(60));
            await store.CompleteTurnAsync(cTie1.ConversationId, userA, bTie1.Turn!.TurnId, bTie1.AttemptId!.Value, "Bien.", null, 0, false, sharedUtc);
            // Second turn changes topic -> FirstUserMessage MUST remain the first turn's message!
            var bTie1Turn2 = await store.BeginTurnAsync(cTie1.ConversationId, userA, "t-tie1-2", "Ahora cambiamos a sentadilla", sharedUtc, TimeSpan.FromSeconds(60));
            await store.CompleteTurnAsync(cTie1.ConversationId, userA, bTie1Turn2.Turn!.TurnId, bTie1Turn2.AttemptId!.Value, "Dale.", null, 0, false, sharedUtc);

            var cTie2 = await store.CreateConversationAsync(userA, sharedUtc);
            var longMsg = "Quiero armar un plan súper detallado con muchos ejercicios y detalles " + new string('á', 90);
            var bTie2 = await store.BeginTurnAsync(cTie2.ConversationId, userA, "t-tie2-1", longMsg, sharedUtc, TimeSpan.FromSeconds(60));
            await store.CompleteTurnAsync(cTie2.ConversationId, userA, bTie2.Turn!.TurnId, bTie2.AttemptId!.Value, "Listo.", null, 0, false, sharedUtc);

            // Older conversation
            var cOld = await store.CreateConversationAsync(userA, baseUtc.AddMinutes(1));
            var bOld = await store.BeginTurnAsync(cOld.ConversationId, userA, "t-old-1", "Rutina anterior", baseUtc.AddMinutes(1), TimeSpan.FromSeconds(60));
            await store.CompleteTurnAsync(cOld.ConversationId, userA, bOld.Turn!.TurnId, bOld.AttemptId!.Value, "Ok.", null, 0, false, baseUtc.AddMinutes(1));

            // Another user's conversation (must NEVER appear)
            var cOther = await store.CreateConversationAsync(userB, baseUtc.AddMinutes(10));
            var bOther = await store.BeginTurnAsync(cOther.ConversationId, userB, "t-other-1", "Privado de otro usuario", baseUtc.AddMinutes(10), TimeSpan.FromSeconds(60));
            await store.CompleteTurnAsync(cOther.ConversationId, userB, bOther.Turn!.TurnId, bOther.AttemptId!.Value, "Ok.", null, 0, false, baseUtc.AddMinutes(10));

            // Page 1 (size 2)
            var page1 = await store.ListConversationsPageAsync(userA, pageSize: 2, null, null);
            Assert.Equal(2, page1.Items.Count);
            Assert.True(page1.HasMore);
            Assert.NotNull(page1.NextCursor);
            Assert.Equal(cEmpty.ConversationId, page1.Items[0].ConversationId);
            Assert.Null(page1.Items[0].FirstUserMessage);

            // Page 2 (size 2) using cursor
            Assert.True(GlobalCoachConversationCursor.TryDecode(page1.NextCursor, out var cUtc1, out var cId1));
            var page2 = await store.ListConversationsPageAsync(userA, pageSize: 2, cUtc1, cId1);
            Assert.Equal(2, page2.Items.Count);
            Assert.False(page2.HasMore);
            Assert.Null(page2.NextCursor);

            // Verify all 4 userA conversations retrieved with ZERO duplicates and ZERO userB leaks
            var allIds = page1.Items.Concat(page2.Items).Select(x => x.ConversationId).ToArray();
            Assert.Equal(4, allIds.Distinct().Count());
            Assert.DoesNotContain(cOther.ConversationId, allIds);
            Assert.Equal(cOld.ConversationId, allIds[^1]);

            // Verify tie-breaking order (higher Guid first among identical LastActivityAtUtc)
            var tieExpectedFirst = cTie1.ConversationId.CompareTo(cTie2.ConversationId) > 0
                ? cTie1.ConversationId
                : cTie2.ConversationId;
            Assert.Equal(tieExpectedFirst, allIds[1]);

            // Verify stable firstUserMessage & Unicode truncation
            var tie1Item = page1.Items.Concat(page2.Items).Single(x => x.ConversationId == cTie1.ConversationId);
            Assert.Equal("¿Cómo vengo en press banca? 💪", tie1Item.FirstUserMessage);

            var tie2Item = page1.Items.Concat(page2.Items).Single(x => x.ConversationId == cTie2.ConversationId);
            Assert.NotNull(tie2Item.FirstUserMessage);
            Assert.EndsWith("…", tie2Item.FirstUserMessage);
            Assert.Equal(GlobalCoachConversationCursor.MaxFirstUserMessageChars,
                new System.Globalization.StringInfo(tie2Item.FirstUserMessage).LengthInTextElements);

            // Backwards-compatible ListConversationsAsync still works and includes FirstUserMessage
            var legacyList = await store.ListConversationsAsync(userA, maxCount: 10);
            Assert.Equal(4, legacyList.Count);
            Assert.Equal(allIds, legacyList.Select(x => x.ConversationId).ToArray());
        }

        [Fact]
        public async Task ListConversationsPageAsync_ConcurrentActivityShift_RecoversOrderOnRefreshWithoutDuplicates()
        {
            await using var ctx = CreateContext();
            var store = new GlobalCoachConversationStore(ctx);

            var user = $"conc-page-{Guid.NewGuid():N}";
            var t0 = new DateTime(2026, 12, 7, 16, 0, 0, DateTimeKind.Utc);

            var c1 = await store.CreateConversationAsync(user, t0.AddMinutes(1));
            var c2 = await store.CreateConversationAsync(user, t0.AddMinutes(2));
            var c3 = await store.CreateConversationAsync(user, t0.AddMinutes(3));
            var c4 = await store.CreateConversationAsync(user, t0.AddMinutes(4));

            // Fetch page 1 (size 2): expects [c4, c3]
            var page1 = await store.ListConversationsPageAsync(user, pageSize: 2, null, null);
            Assert.Equal([c4.ConversationId, c3.ConversationId], page1.Items.Select(x => x.ConversationId).ToArray());
            Assert.True(page1.HasMore);
            Assert.NotNull(page1.NextCursor);

            // Concurrent activity: oldest conversation c1 receives a new turn at t0+10m (moves to top!)
            var b1 = await store.BeginTurnAsync(c1.ConversationId, user, "shift-1", "Retomando hilo viejo", t0.AddMinutes(10), TimeSpan.FromSeconds(60));
            await store.CompleteTurnAsync(c1.ConversationId, user, b1.Turn!.TurnId, b1.AttemptId!.Value, "Listo.", null, 0, false, t0.AddMinutes(10));

            // Fetch page 2 using the cursor from before the shift: returns remaining older item [c2] without duplicates
            Assert.True(GlobalCoachConversationCursor.TryDecode(page1.NextCursor, out var cUtc, out var cId));
            var page2 = await store.ListConversationsPageAsync(user, pageSize: 2, cUtc, cId);
            Assert.Single(page2.Items);
            Assert.Equal(c2.ConversationId, page2.Items[0].ConversationId);
            Assert.False(page2.HasMore);

            // Refreshing page 1 recovers the updated order with c1 now at the top
            var refreshed = await store.ListConversationsPageAsync(user, pageSize: 4, null, null);
            Assert.Equal(
                [c1.ConversationId, c4.ConversationId, c3.ConversationId, c2.ConversationId],
                refreshed.Items.Select(x => x.ConversationId).ToArray());
            Assert.Equal("Retomando hilo viejo", refreshed.Items[0].FirstUserMessage);
        }

        [Fact]
        public async Task GetTurnForSpeechAsync_EnforcesOwnershipConversationMatchAndCompletedState()
        {
            await using var ctx = CreateContext();
            var store = new GlobalCoachConversationStore(ctx);
            var owner = $"pg-voice-owner-{Guid.NewGuid():N}";
            var otherUser = $"pg-voice-other-{Guid.NewGuid():N}";
            var now = DateTime.UtcNow;

            var conv1 = await store.CreateConversationAsync(owner, now);
            var conv2 = await store.CreateConversationAsync(owner, now.AddSeconds(1));

            var begin1 = await store.BeginTurnAsync(
                conv1.ConversationId, owner, "voice-turn-1", "¿Cuánto descansamos?", now.AddSeconds(2), TimeSpan.FromSeconds(60));
            Assert.Equal(BeginGlobalCoachTurnOutcome.Reserved, begin1.Outcome);

            // While Procesando, returns turn with Estado == Procesando and null RespuestaCoach
            var whileProcessing = await store.GetTurnForSpeechAsync(conv1.ConversationId, begin1.Turn!.TurnId, owner);
            Assert.NotNull(whileProcessing);
            Assert.Equal(EstadoTurnoConversacionalCoach.Procesando, whileProcessing!.Estado);
            Assert.Null(whileProcessing.RespuestaCoach);

            // Complete the turn
            var completed = await store.CompleteTurnAsync(
                conv1.ConversationId, owner, begin1.Turn.TurnId, begin1.AttemptId!.Value,
                "Descansá 90 segundos entre series.", null, 1, false, now.AddSeconds(3));
            Assert.Equal(CompleteGlobalCoachTurnOutcome.Completed, completed.Outcome);

            // Owner + matching conversation -> returns completed text
            var speakable = await store.GetTurnForSpeechAsync(conv1.ConversationId, begin1.Turn.TurnId, owner);
            Assert.NotNull(speakable);
            Assert.Equal(EstadoTurnoConversacionalCoach.Completado, speakable!.Estado);
            Assert.Equal("Descansá 90 segundos entre series.", speakable.RespuestaCoach);

            // Other user -> null
            Assert.Null(await store.GetTurnForSpeechAsync(conv1.ConversationId, begin1.Turn.TurnId, otherUser));

            // Wrong conversation -> null
            Assert.Null(await store.GetTurnForSpeechAsync(conv2.ConversationId, begin1.Turn.TurnId, owner));
        }

        private EntrenateDbContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<EntrenateDbContext>()
                .UseNpgsql(_testConnectionString)
                .Options;
            return new EntrenateDbContext(options);
        }

        private static string? ResolveLocalBaseConnectionString()
        {
            var env = Environment.GetEnvironmentVariable("ConnectionStrings__PostgreConnectionString");
            if (!string.IsNullOrWhiteSpace(env))
                return env;

            var repoRoot = FindRepoRoot();
            if (repoRoot is null)
                return null;

            foreach (var rel in new[]
            {
                "backend/src/Entrenate.Api/appsettings.Development.json",
                "backend/src/Entrenate.Api/appsettings.json"
            })
            {
                var fullPath = Path.Combine(repoRoot, rel);
                if (!File.Exists(fullPath)) continue;
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(fullPath));
                    if (doc.RootElement.TryGetProperty("ConnectionStrings", out var cs) &&
                        cs.TryGetProperty("PostgreConnectionString", out var pg) &&
                        !string.IsNullOrWhiteSpace(pg.GetString()))
                    {
                        return pg.GetString();
                    }
                }
                catch
                {
                    // ignore
                }
            }

            // Fallback to dotnet user-secrets for Entrenate.Api
            try
            {
                var apiProj = Path.Combine(repoRoot, "backend/src/Entrenate.Api/Entrenate.Api.csproj");
                using var process = Process.Start(new ProcessStartInfo
                {
                    FileName = "dotnet",
                    Arguments = $"user-secrets list --project \"{apiProj}\"",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                var output = process?.StandardOutput.ReadToEnd() ?? string.Empty;
                process?.WaitForExit(5000);
                foreach (var line in output.Split('\n'))
                {
                    var trimmed = line.Trim();
                    if (trimmed.StartsWith("ConnectionStrings:PostgreConnectionString", StringComparison.OrdinalIgnoreCase))
                    {
                        var idx = trimmed.IndexOf('=');
                        if (idx > 0) return trimmed[(idx + 1)..].Trim();
                    }
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }

        private static bool IsLocalHost(string? host)
            => string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(host, "127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(host, "::1", StringComparison.OrdinalIgnoreCase);

        private static string? FindRepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "backend", "Entrenate.sln")))
                    return dir.FullName;
                dir = dir.Parent;
            }
            return null;
        }
    }
}
