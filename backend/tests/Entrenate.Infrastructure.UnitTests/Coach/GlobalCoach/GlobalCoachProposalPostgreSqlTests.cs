using System.Diagnostics;
using Entrenate.Application.Coach.GlobalCoach.Proposals;
using Entrenate.Application.Common.Exceptions;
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
    /// Real PostgreSQL 19 relational integration tests for GlobalCoachProposalStore:
    /// migrations, partial unique indexes, replacement, concurrent confirmations,
    /// reconciliation against real Rutinas / SesionesAdaptacion tables, and
    /// delete protection for conversations with in-flight/uncertain proposals.
    /// </summary>
    public sealed class GlobalCoachProposalPostgreSqlTests : IAsyncLifetime
    {
        private string? _adminConnectionString;
        private string? _testDbName;
        private string? _testConnectionString;

        public async Task InitializeAsync()
        {
            var baseConnectionString = ResolveLocalBaseConnectionString();
            Assert.False(string.IsNullOrWhiteSpace(baseConnectionString));

            var builder = new NpgsqlConnectionStringBuilder(baseConnectionString);
            Assert.True(IsLocalHost(builder.Host));

            _testDbName = $"entrenate_test_03b4_{Guid.NewGuid():N}";
            _adminConnectionString = new NpgsqlConnectionStringBuilder(baseConnectionString) { Database = "postgres", Pooling = false }.ConnectionString;
            _testConnectionString = new NpgsqlConnectionStringBuilder(baseConnectionString) { Database = _testDbName, Pooling = false }.ConnectionString;

            await using (var conn = new NpgsqlConnection(_adminConnectionString))
            {
                await conn.OpenAsync();
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = $"CREATE DATABASE \"{_testDbName}\";";
                await cmd.ExecuteNonQueryAsync();
            }

            await using var ctx = CreateContext();
            await ctx.Database.MigrateAsync();
        }

        public async Task DisposeAsync()
        {
            if (string.IsNullOrWhiteSpace(_adminConnectionString) || string.IsNullOrWhiteSpace(_testDbName))
                return;

            await using var conn = new NpgsqlConnection(_adminConnectionString);
            await conn.OpenAsync();
            await using (var termCmd = conn.CreateCommand())
            {
                termCmd.CommandText = $"SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '{_testDbName}' AND pid <> pg_backend_pid();";
                await termCmd.ExecuteNonQueryAsync();
            }
            await using (var dropCmd = conn.CreateCommand())
            {
                dropCmd.CommandText = $"DROP DATABASE IF EXISTS \"{_testDbName}\";";
                await dropCmd.ExecuteNonQueryAsync();
            }
        }

        [Fact]
        public async Task CreateReplaceOwnershipAndConcurrentConfirmation_EnforcedByPostgreSql()
        {
            var now = new DateTime(2026, 12, 3, 21, 0, 0, DateTimeKind.Utc);
            var (convId, turn1Id) = await SeedConversationAndTurnAsync("user-a", "t-1", now);

            Guid p1Id;
            Guid p2Id;
            await using (var ctx = CreateContext())
            {
                var store = new GlobalCoachProposalStore(ctx);
                var p1 = await store.CreatePendingProposalAsync(
                    "user-a", convId, turn1Id, TipoPropuestaConversacionCoach.PlanificacionRutina,
                    Guid.NewGuid().ToString(), "hash-1", 1, "{}", "{}", true, now, now.AddMinutes(30));
                p1Id = p1.ProposalId;

                // Creating a second proposal atomically marks p1 as Reemplazada
                var p2 = await store.CreatePendingProposalAsync(
                    "user-a", convId, turn1Id, TipoPropuestaConversacionCoach.PlanificacionRutina,
                    Guid.NewGuid().ToString(), "hash-2", 1, "{}", "{}", true, now.AddSeconds(5), now.AddMinutes(30));
                p2Id = p2.ProposalId;

                var p1Reload = await store.GetByIdAsync("user-a", convId, p1Id);
                Assert.Equal(EstadoPropuestaConversacionCoach.Reemplazada, p1Reload!.Status);

                // Cross-user isolation
                Assert.Null(await store.GetByIdAsync("user-b", convId, p2Id));
            }

            // Concurrent confirmation race across two separate DbContexts -> exactly ONE Reserved, ONE AlreadyConfirming
            var task1 = Task.Run(async () =>
            {
                await using var c1 = CreateContext();
                return await new GlobalCoachProposalStore(c1).BeginConfirmationAsync(
                    "user-a", convId, p2Id, now.AddSeconds(10), now.AddSeconds(70));
            });
            var task2 = Task.Run(async () =>
            {
                await using var c2 = CreateContext();
                return await new GlobalCoachProposalStore(c2).BeginConfirmationAsync(
                    "user-a", convId, p2Id, now.AddSeconds(10), now.AddSeconds(70));
            });

            var results = await Task.WhenAll(task1, task2);
            Assert.Single(results, r => r.Outcome == ReserveProposalConfirmationOutcome.Reserved);
            Assert.Single(results, r => r.Outcome == ReserveProposalConfirmationOutcome.AlreadyConfirming);

            // Cannot cancel OR replace OR delete conversation while proposal is Confirmando
            await using (var ctx = CreateContext())
            {
                var propStore = new GlobalCoachProposalStore(ctx);
                var convStore = new GlobalCoachConversationStore(ctx);

                Assert.Null(await propStore.CancelPendingAsync("user-a", convId, p2Id, now.AddSeconds(15)));

                await Assert.ThrowsAsync<ConflictException>(() =>
                    propStore.CreatePendingProposalAsync(
                        "user-a", convId, turn1Id, TipoPropuestaConversacionCoach.PlanificacionRutina,
                        Guid.NewGuid().ToString(), "hash-3", 1, "{}", "{}", true, now.AddSeconds(15), now.AddMinutes(30)));

                await Assert.ThrowsAsync<ConflictException>(() =>
                    convStore.DeleteConversationAsync(convId, "user-a"));
            }
        }

        [Fact]
        public async Task FindReconciledResourceAsync_FindsCommittedRoutineAndPreservesRoutineOnConversationDelete()
        {
            var now = new DateTime(2026, 12, 3, 21, 0, 0, DateTimeKind.Utc);
            var (convId, turnId) = await SeedConversationAndTurnAsync("user-rec", "t-rec", now);
            var extPropId = Guid.NewGuid();
            var hash = new string('a', 64);

            // Seed a real Rutina committed by Routine Planner with matching PlannerProposalId + PlannerProposalHash
            Guid routineId;
            await using (var ctx = CreateContext())
            {
                var routine = new Rutina("user-rec", "Rutina Entrenate Coach", null, extPropId, hash);
                routine.Activar();
                ctx.Rutinas.Add(routine);
                await ctx.SaveChangesAsync();
                routineId = routine.Id;

                var propStore = new GlobalCoachProposalStore(ctx);
                var prop = await propStore.CreatePendingProposalAsync(
                    "user-rec", convId, turnId, TipoPropuestaConversacionCoach.PlanificacionRutina,
                    extPropId.ToString(), hash, 1, "{}", "{}", true, now, now.AddMinutes(30));

                var res = await propStore.BeginConfirmationAsync("user-rec", convId, prop.ProposalId, now.AddSeconds(1), now.AddSeconds(61));
                await propStore.MarkUncertainAsync("user-rec", convId, prop.ProposalId, res.AttemptId!.Value, "Crash", "Simulated", now.AddSeconds(2));

                // Reconcile against real Rutinas table
                var found = await propStore.FindReconciledResourceAsync(
                    "user-rec", TipoPropuestaConversacionCoach.PlanificacionRutina, extPropId.ToString(), hash);
                Assert.NotNull(found);
                Assert.Equal(routineId, found!.ResourceId);
                Assert.Equal("routine", found.ResourceKind);

                // Mark executed, then delete conversation -> Rutina MUST remain intact!
                await propStore.MarkExecutedAsync("user-rec", convId, prop.ProposalId, null, routineId, "{}", now.AddSeconds(3));
                var deleted = await new GlobalCoachConversationStore(ctx).DeleteConversationAsync(convId, "user-rec");
                Assert.True(deleted);
                Assert.True(await ctx.Rutinas.AnyAsync(r => r.Id == routineId));
            }
        }

        [Fact]
        public async Task AtomicTurnProposalPublication_StaleAttemptLeavesZeroOrphanProposals()
        {
            var now = new DateTime(2026, 12, 3, 21, 0, 0, DateTimeKind.Utc);
            var (convId, turnId) = await SeedConversationAndTurnAsync("user-atomic", "t-atomic", now);

            await using var ctx = CreateContext();
            var convStore = new GlobalCoachConversationStore(ctx);
            var propStore = new GlobalCoachProposalStore(ctx);
            var proposalId = Guid.NewGuid();
            var commit = new Entrenate.Application.Coach.GlobalCoach.Persistence.GlobalCoachPendingProposalCommit(
                proposalId,
                TipoPropuestaConversacionCoach.PlanificacionRutina,
                Guid.NewGuid().ToString(),
                new string('b', 64),
                1,
                "{}",
                "{}",
                true,
                now.AddMinutes(30));

            // Attempt with WRONG AttemptId -> must fail with StaleAttempt and leave ZERO proposals in DB!
            var staleResult = await convStore.CompleteTurnAsync(
                convId, "user-atomic", turnId, Guid.NewGuid(), "Respuesta", null, 0, false, now.AddSeconds(2), null, commit);

            Assert.Equal(Entrenate.Application.Coach.GlobalCoach.Persistence.CompleteGlobalCoachTurnOutcome.StaleAttempt, staleResult.Outcome);
            Assert.Null(await propStore.GetByIdAsync("user-atomic", convId, proposalId));
        }

        [Fact]
        public async Task FindReconciledResourceAsync_FindsCommittedAdaptiveSessionEvenAfterExpirationAndLeaseExpiry()
        {
            var now = new DateTime(2026, 12, 3, 21, 0, 0, DateTimeKind.Utc);
            var (convId, turnId) = await SeedConversationAndTurnAsync("user-adapt-rec", "t-adapt-rec", now);
            var extPropId = Guid.NewGuid().ToString();
            var hash = new string('c', 64);

            Guid sessionId;
            await using (var ctx = CreateContext())
            {
                var rutina = new Rutina("user-adapt-rec", "Rutina Adapt", null);
                var dia = rutina.AgregarDia("Empuje A", null, 1, DiaSemana.Lunes);
                ctx.Rutinas.Add(rutina);
                await ctx.SaveChangesAsync();

                var session = new SesionEntrenamiento("user-adapt-rec", dia.Id, now, Array.Empty<EjercicioSesion>());
                ctx.SesionesEntrenamiento.Add(session);
                var adaptation = new SesionAdaptacion(
                    session.Id, "user-adapt-rec", extPropId, hash, "v1",
                    FactibilidadAdaptacionSesion.FactibleConCambios, PreferenciaEsfuerzoSesion.Liviana,
                    40, now, [], []);
                ctx.SesionesAdaptacion.Add(adaptation);
                await ctx.SaveChangesAsync();
                sessionId = session.Id;

                var propStore = new GlobalCoachProposalStore(ctx);
                var prop = await propStore.CreatePendingProposalAsync(
                    "user-adapt-rec", convId, turnId, TipoPropuestaConversacionCoach.AdaptacionSesion,
                    extPropId, hash, 1, "{}", "{}", true, now, now.AddMinutes(30));

                // Reserve confirmation, let BOTH lease AND proposal expire (> 30 min later)
                await propStore.BeginConfirmationAsync("user-adapt-rec", convId, prop.ProposalId, now.AddSeconds(1), now.AddSeconds(61));
                var afterExpiry = await propStore.BeginConfirmationAsync("user-adapt-rec", convId, prop.ProposalId, now.AddMinutes(45), now.AddMinutes(46));
                Assert.Equal(ReserveProposalConfirmationOutcome.NeedsReconciliation, afterExpiry.Outcome);

                var found = await propStore.FindReconciledResourceAsync(
                    "user-adapt-rec", TipoPropuestaConversacionCoach.AdaptacionSesion, extPropId, hash);
                Assert.NotNull(found);
                Assert.Equal(sessionId, found!.ResourceId);
                Assert.Equal("training_session", found.ResourceKind);
                Assert.Equal("/training", found.Route);
            }
        }

        [Fact]
        public async Task SameUserCrossConversationProposalAccess_ReturnsNullAndRetentionDefersUncertainProposals()
        {
            var oldUtc = new DateTime(2026, 8, 1, 12, 0, 0, DateTimeKind.Utc);
            var cutoffUtc = new DateTime(2026, 9, 4, 12, 0, 0, DateTimeKind.Utc);

            var (conv1, turn1) = await SeedConversationAndTurnAsync("user-iso", "t-1", oldUtc);
            var (conv2, turn2) = await SeedConversationAndTurnAsync("user-iso", "t-2", oldUtc);

            await using var ctx = CreateContext();
            var propStore = new GlobalCoachProposalStore(ctx);
            var convStore = new GlobalCoachConversationStore(ctx);

            var prop1 = await propStore.CreatePendingProposalAsync(
                "user-iso", conv1, turn1, TipoPropuestaConversacionCoach.PlanificacionRutina,
                Guid.NewGuid().ToString(), new string('d', 64), 1, "{}", "{}", true, oldUtc, oldUtc.AddMinutes(30));

            // Same user trying to access prop1 via conv2 MUST get null (404)!
            Assert.Null(await propStore.GetByIdAsync("user-iso", conv2, prop1.ProposalId));
            var wrongConvConfirm = await propStore.BeginConfirmationAsync("user-iso", conv2, prop1.ProposalId, oldUtc.AddMinutes(1), oldUtc.AddMinutes(2));
            Assert.Equal(ReserveProposalConfirmationOutcome.NotFound, wrongConvConfirm.Outcome);

            // Put conv1's proposal into ResultadoIncierto; leave conv2 eligible for retention purge
            var res = await propStore.BeginConfirmationAsync("user-iso", conv1, prop1.ProposalId, oldUtc.AddMinutes(1), oldUtc.AddMinutes(2));
            await propStore.MarkUncertainAsync("user-iso", conv1, prop1.ProposalId, res.AttemptId!.Value, "Crash", "Uncertain", oldUtc.AddMinutes(2));

            var purge = await convStore.PurgeExpiredConversationsAsync(cutoffUtc, batchSize: 10);
            Assert.Equal(1, purge.DeletedConversationsCount);
            Assert.Equal(1, purge.DeferredForReconciliationCount);

            // conv1 MUST still exist for reconciliation; conv2 MUST be purged
            Assert.NotNull(await convStore.GetConversationAsync(conv1, "user-iso"));
            Assert.Null(await convStore.GetConversationAsync(conv2, "user-iso"));
        }

        [Fact]
        public async Task ResultadoIncierto_ExplicitReconciliationTakeover_AllowsSingleAtomicRetryAndRejectsConcurrentSecond()
        {
            var now = new DateTime(2026, 12, 7, 19, 0, 0, DateTimeKind.Utc);
            var (convId, turnId) = await SeedConversationAndTurnAsync("user-uncertain", "t-unc-1", now);

            await using var ctx = CreateContext();
            var propStore = new GlobalCoachProposalStore(ctx);

            var prop = await propStore.CreatePendingProposalAsync(
                "user-uncertain", convId, turnId, TipoPropuestaConversacionCoach.PlanificacionRutina,
                Guid.NewGuid().ToString(), new string('e', 64), 1, "{}", "{}", true, now, now.AddMinutes(30));

            // Simulate failed confirmation leaving proposal in ResultadoIncierto
            var initial = await propStore.BeginConfirmationAsync("user-uncertain", convId, prop.ProposalId, now.AddSeconds(10), now.AddSeconds(70));
            Assert.Equal(ReserveProposalConfirmationOutcome.Reserved, initial.Outcome);
            await propStore.MarkUncertainAsync("user-uncertain", convId, prop.ProposalId, initial.AttemptId!.Value, "Crash", "Uncertain", now.AddSeconds(15));

            // 1. Default BeginConfirmationAsync MUST return NeedsReconciliation first (so service checks FindReconciledResourceAsync!)
            var firstCheck = await propStore.BeginConfirmationAsync("user-uncertain", convId, prop.ProposalId, now.AddMinutes(1), now.AddMinutes(2));
            Assert.Equal(ReserveProposalConfirmationOutcome.NeedsReconciliation, firstCheck.Outcome);

            // 2. Explicit takeover after confirming FindReconciledResourceAsync == null MUST reserve atomically
            var takeover = await propStore.BeginConfirmationAsync(
                "user-uncertain", convId, prop.ProposalId, now.AddMinutes(1), now.AddMinutes(2), allowTakeoverFromReconciliation: true);
            Assert.Equal(ReserveProposalConfirmationOutcome.Reserved, takeover.Outcome);
            Assert.NotNull(takeover.AttemptId);
            Assert.NotEqual(initial.AttemptId, takeover.AttemptId);

            // 3. Concurrent second caller while lease is active MUST get AlreadyConfirming (never double execute!)
            var concurrent = await propStore.BeginConfirmationAsync(
                "user-uncertain", convId, prop.ProposalId, now.AddMinutes(1).AddSeconds(5), now.AddMinutes(2), allowTakeoverFromReconciliation: true);
            Assert.Equal(ReserveProposalConfirmationOutcome.AlreadyConfirming, concurrent.Outcome);

            // 4. Obsolete attempt (initial.AttemptId) MUST NOT overwrite state to Executed, Uncertain, or Stale!
            var staleExec = await propStore.MarkExecutedAsync(
                "user-uncertain", convId, prop.ProposalId, initial.AttemptId!.Value, Guid.NewGuid(), "{}", now.AddMinutes(1).AddSeconds(10));
            Assert.Null(staleExec);
            var staleFail = await propStore.MarkUncertainAsync(
                "user-uncertain", convId, prop.ProposalId, initial.AttemptId!.Value, "LateFail", "Stale", now.AddMinutes(1).AddSeconds(11));
            Assert.Null(staleFail);
            var staleStale = await propStore.MarkStaleAsync(
                "user-uncertain", convId, prop.ProposalId, initial.AttemptId!.Value, "Stale", now.AddMinutes(1).AddSeconds(12));
            Assert.Null(staleStale);

            // 5. Authorized takeover attempt succeeds cleanly
            var authorizedExec = await propStore.MarkExecutedAsync(
                "user-uncertain", convId, prop.ProposalId, takeover.AttemptId!.Value, Guid.NewGuid(), "{}", now.AddMinutes(1).AddSeconds(15));
            Assert.NotNull(authorizedExec);
            Assert.Equal(EstadoPropuestaConversacionCoach.Ejecutada, authorizedExec!.Status);
        }

        private async Task<(Guid ConvId, Guid TurnId)> SeedConversationAndTurnAsync(string userId, string clientTurnId, DateTime now)
        {
            await using var ctx = CreateContext();
            var convStore = new GlobalCoachConversationStore(ctx);
            var conv = await convStore.CreateConversationAsync(userId, now);
            var turn = await convStore.BeginTurnAsync(conv.ConversationId, userId, clientTurnId, "Preparame una rutina", now, TimeSpan.FromSeconds(60));
            return (conv.ConversationId, turn.Turn!.TurnId);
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

            var apiProject = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Entrenate.Api", "Entrenate.Api.csproj"));
            if (!File.Exists(apiProject))
                return null;

            using var process = Process.Start(new ProcessStartInfo("dotnet", $"user-secrets list --project \"{apiProject}\"")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            });
            if (process is null)
                return null;

            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit(10000);
            var line = output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault(l => l.StartsWith("ConnectionStrings:PostgreConnectionString", StringComparison.OrdinalIgnoreCase));
            return line is null ? null : line[(line.IndexOf('=') + 1)..].Trim();
        }

        private static bool IsLocalHost(string? host)
            => string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(host, "127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(host, "::1", StringComparison.OrdinalIgnoreCase);
    }
}
