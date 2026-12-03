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
