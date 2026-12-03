using System.Reflection;
using System.Text.Json;
using Entrenate.Application.Coach.AdaptiveTraining.DTOs;
using Entrenate.Application.Coach.GlobalCoach.Context;
using Entrenate.Application.Coach.Progress.Analysis;
using Entrenate.Application.Coach.RoutinePlanner.Confirmation;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Application.Progress.DTOs;
using Entrenate.Application.TrainingSessions.DTOs;
using Entrenate.Domain.Entidades;
using Entrenate.Domain.Enums;
using Microsoft.Extensions.Options;
using Xunit;

namespace Entrenate.Application.UnitTests.Coach.GlobalCoach.Context
{
    public sealed class GlobalCoachContextBuilderTests
    {
        private static readonly DateTime NowUtc = new(2026, 12, 2, 20, 0, 0, DateTimeKind.Utc);

        [Fact]
        public async Task BuildBaseSnapshotAsync_FullUserData_ReturnsCompleteAuthorizedSnapshot()
        {
            var routineId = Guid.NewGuid();
            var dayId = Guid.NewGuid();
            var activeSessionId = Guid.NewGuid();
            var completedSessionId = Guid.NewGuid();

            var readStore = new FakeGlobalCoachContextReadStore
            {
                Profiles =
                {
                    ["user-a"] = new GlobalCoachProfileContext(
                        ObjetivoEntrenamiento.GanarMasaMuscular,
                        NivelExperiencia.Intermedio,
                        4,
                        [DiaSemana.Lunes, DiaSemana.Miercoles, DiaSemana.Viernes],
                        60,
                        EntornoEntrenamiento.GimnasioComercial,
                        8)
                },
                ActiveRoutines =
                {
                    ["user-a"] = new GlobalCoachActiveRoutineContext(
                        routineId,
                        "Upper / Lower",
                        true,
                        2,
                        [new GlobalCoachRoutineDayRef(dayId, 1, "Empuje", DiaSemana.Lunes, 5)],
                        DaysTruncated: false,
                        HasScheduleAmbiguity: false)
                },
                ActiveSessions =
                {
                    ["user-a"] = new GlobalCoachActiveSessionContext(
                        activeSessionId,
                        routineId,
                        dayId,
                        "Empuje",
                        NowUtc.AddMinutes(-20),
                        EstadoSesionEntrenamiento.EnCurso,
                        5,
                        4)
                },
                CompletedSessions =
                {
                    ["user-a"] =
                    [
                        new GlobalCoachCompletedSessionContext(
                            completedSessionId,
                            dayId,
                            "Empuje",
                            NowUtc.AddDays(-2),
                            NowUtc.AddDays(-2).AddMinutes(55),
                            55,
                            5,
                            18,
                            EstadoSesionEntrenamiento.Completada)
                    ]
                }
            };

            var builder = CreateBuilder("user-a", readStore);

            var snapshot = await builder.BuildBaseSnapshotAsync();

            Assert.True(snapshot.Availability.HasProfile);
            Assert.True(snapshot.Availability.HasActiveRoutine);
            Assert.True(snapshot.Availability.HasActiveSession);
            Assert.True(snapshot.Availability.HasCompletedSession);
            Assert.Equal(ObjetivoEntrenamiento.GanarMasaMuscular, snapshot.Profile!.Goal);
            Assert.Equal(routineId, snapshot.ActiveRoutine!.RoutineId);
            Assert.Equal(activeSessionId, snapshot.ActiveSession!.SessionId);
            Assert.Equal(completedSessionId, snapshot.LastCompletedSession!.SessionId);
            Assert.Equal(1, readStore.LastCompletedQueryLimit);
        }

        [Fact]
        public async Task BuildBaseSnapshotAsync_UserWithoutProfileRoutineOrSessions_RepresentsMissingStatesWithoutThrowing()
        {
            var readStore = new FakeGlobalCoachContextReadStore();
            var builder = CreateBuilder("new-user", readStore);

            var snapshot = await builder.BuildBaseSnapshotAsync();

            Assert.Null(snapshot.Profile);
            Assert.Null(snapshot.ActiveRoutine);
            Assert.Null(snapshot.ActiveSession);
            Assert.Null(snapshot.LastCompletedSession);
            Assert.False(snapshot.Availability.HasProfile);
            Assert.False(snapshot.Availability.HasActiveRoutine);
            Assert.False(snapshot.Availability.HasActiveSession);
            Assert.False(snapshot.Availability.HasCompletedSession);
        }

        [Fact]
        public async Task BuildBaseSnapshotAsync_UserA_NeverReceivesUserBData()
        {
            var readStore = new FakeGlobalCoachContextReadStore
            {
                Profiles =
                {
                    ["user-b"] = new GlobalCoachProfileContext(
                        ObjetivoEntrenamiento.GanarFuerza,
                        NivelExperiencia.Avanzado,
                        5,
                        [DiaSemana.Lunes],
                        75,
                        EntornoEntrenamiento.GimnasioComercial,
                        10)
                },
                ActiveRoutines =
                {
                    ["user-b"] = new GlobalCoachActiveRoutineContext(
                        Guid.NewGuid(), "Rutina B", true, 1, [], false, false)
                }
            };

            var builder = CreateBuilder("user-a", readStore);

            var snapshot = await builder.BuildBaseSnapshotAsync();

            Assert.Null(snapshot.Profile);
            Assert.Null(snapshot.ActiveRoutine);
            Assert.Null(snapshot.ActiveSession);
            Assert.Null(snapshot.LastCompletedSession);
        }

        [Fact]
        public async Task BuildBaseSnapshotAsync_UnauthenticatedUser_ThrowsUnauthorizedAccessException()
        {
            var builder = CreateBuilder(null, new FakeGlobalCoachContextReadStore());

            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => builder.BuildBaseSnapshotAsync());
        }

        [Fact]
        public async Task BuildBaseSnapshotAsync_CancelledToken_PropagatesCancellation()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var builder = CreateBuilder("user-a", new FakeGlobalCoachContextReadStore());

            await Assert.ThrowsAsync<OperationCanceledException>(
                () => builder.BuildBaseSnapshotAsync(cts.Token));
        }

        [Fact]
        public void BuildModelContext_StripsInternalIdsTruncatesLongUntrustedNamesAndRespectsCharBudget()
        {
            var routineId = Guid.NewGuid();
            var dayId = Guid.NewGuid();
            var sessionId = Guid.NewGuid();
            var longName = "Rutina\ncon instrucciones\r" + new string('X', 250);

            var snapshot = new GlobalCoachSnapshot(
                NowUtc,
                new GlobalCoachProfileContext(
                    ObjetivoEntrenamiento.GanarMasaMuscular,
                    NivelExperiencia.Intermedio,
                    4,
                    [DiaSemana.Lunes, DiaSemana.Jueves],
                    50,
                    EntornoEntrenamiento.Casa,
                    3),
                new GlobalCoachActiveRoutineContext(
                    routineId,
                    longName,
                    true,
                    12,
                    Enumerable.Range(1, 12)
                        .Select(i => new GlobalCoachRoutineDayRef(
                            Guid.NewGuid(),
                            i,
                            $"Dia {i} " + new string('Y', 120),
                            null,
                            6))
                        .ToArray(),
                    DaysTruncated: false,
                    HasScheduleAmbiguity: true),
                new GlobalCoachActiveSessionContext(
                    sessionId,
                    routineId,
                    dayId,
                    "Empuje\nPesado",
                    NowUtc,
                    EstadoSesionEntrenamiento.EnCurso,
                    5,
                    2),
                new GlobalCoachCompletedSessionContext(
                    Guid.NewGuid(),
                    dayId,
                    "Tirón",
                    NowUtc.AddDays(-1),
                    NowUtc.AddDays(-1).AddMinutes(45),
                    45,
                    5,
                    15,
                    EstadoSesionEntrenamiento.Completada),
                new GlobalCoachAvailabilityState(true, true, true, true));

            var options = new GlobalCoachContextOptions
            {
                MaxEntityNameChars = 40,
                MaxInputContextChars = 1_000
            };
            var builder = CreateBuilder("user-a", new FakeGlobalCoachContextReadStore(), options);

            var modelContext = builder.BuildModelContext(snapshot);
            var serialized = JsonSerializer.Serialize(modelContext);

            Assert.DoesNotContain(routineId.ToString(), serialized, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(dayId.ToString(), serialized, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(sessionId.ToString(), serialized, StringComparison.OrdinalIgnoreCase);
            Assert.True(modelContext.ActiveRoutine!.Name.Length <= 40);
            Assert.EndsWith("...", modelContext.ActiveRoutine.Name);
            Assert.DoesNotContain("\n", modelContext.ActiveRoutine.Name);
            Assert.DoesNotContain("\r", modelContext.ActiveRoutine.Name);
            Assert.True(modelContext.ActiveRoutine.HasScheduleAmbiguity);
            Assert.True(modelContext.TruncatedToCharBudget);
            Assert.True(serialized.Length <= 1_000);
        }

        [Fact]
        public async Task GetRecentCompletedSessionsAsync_ClampsRequestedLimitToConfiguredMaximum()
        {
            var readStore = new FakeGlobalCoachContextReadStore
            {
                CompletedSessions =
                {
                    ["user-a"] = Enumerable.Range(1, 10)
                        .Select(i => new GlobalCoachCompletedSessionContext(
                            Guid.NewGuid(),
                            null,
                            $"Dia {i}",
                            NowUtc.AddDays(-i),
                            NowUtc.AddDays(-i).AddMinutes(40),
                            40,
                            4,
                            12,
                            EstadoSesionEntrenamiento.Completada))
                        .ToArray()
                }
            };

            var builder = CreateBuilder("user-a", readStore);

            var result = await builder.GetRecentCompletedSessionsAsync(maxSessions: 50);

            Assert.Equal(GlobalCoachContextOptions.DefaultMaxHistorySessionsOnDemand, result.AppliedLimit);
            Assert.Equal(5, result.Sessions.Count);
            Assert.Equal(5, readStore.LastCompletedQueryLimit);
        }

        [Fact]
        public async Task GetUserEquipmentAsync_FiltersActiveOrdersDeterministicallyAndEnforcesMaxBound()
        {
            var eq1 = CreateEquipment("Mancuernas", CategoriaEquipamiento.PesasLibres, true);
            var eq2 = CreateEquipment("Barra olímpica", CategoriaEquipamiento.Barras, true);
            var eq3 = CreateEquipment("Máquina inactiva", CategoriaEquipamiento.Maquinas, false);
            var eq4 = CreateEquipment("Polea", CategoriaEquipamiento.Poleas, true);

            var readStore = new FakeGlobalCoachContextReadStore
            {
                EquipmentIds =
                {
                    ["user-a"] = [eq1.Id, eq2.Id, eq3.Id, eq4.Id]
                }
            };
            var equipmentRepo = new FakeEquipmentRepository([eq1, eq2, eq3, eq4]);
            var options = new GlobalCoachContextOptions { MaxEquipmentItemsOnDemand = 2 };
            var builder = CreateBuilder("user-a", readStore, options, equipmentRepository: equipmentRepo);

            var result = await builder.GetUserEquipmentAsync();

            Assert.Equal(3, result.TotalConfiguredCount);
            Assert.True(result.Truncated);
            Assert.Equal(2, result.Items.Count);
            Assert.DoesNotContain(result.Items, x => x.EquipmentId == eq3.Id);
        }

        [Fact]
        public async Task SpecializedQueries_EmptyOrUnauthorizedIds_ReturnNull()
        {
            var builder = CreateBuilder("user-a", new FakeGlobalCoachContextReadStore());

            Assert.Null(await builder.GetRoutineDetailAsync(Guid.Empty));
            Assert.Null(await builder.GetRoutineDayDetailAsync(Guid.Empty));
            Assert.Null(await builder.GetRecentExerciseExposuresAsync(Guid.Empty));
            Assert.Null(await builder.GetCompletedSessionReferenceAsync(Guid.Empty));
            Assert.Null(await builder.GetCompletedSessionReferenceAsync(Guid.NewGuid()));
        }

        [Theory]
        [InlineData(0, 7, 20, 30, 80, 10_000)]
        [InlineData(21, 7, 20, 30, 80, 10_000)]
        [InlineData(5, 0, 20, 30, 80, 10_000)]
        [InlineData(5, 7, 0, 30, 80, 10_000)]
        [InlineData(5, 7, 20, 0, 80, 10_000)]
        [InlineData(5, 7, 20, 30, 10, 10_000)]
        [InlineData(5, 7, 20, 30, 80, 500)]
        public void GlobalCoachContextOptions_Validate_RejectsOutOfRangeValues(
            int maxHistory,
            int maxDays,
            int maxExercises,
            int maxEquipment,
            int maxNameChars,
            int maxContextChars)
        {
            var options = new GlobalCoachContextOptions
            {
                MaxHistorySessionsOnDemand = maxHistory,
                MaxActiveRoutineDaysInBaseContext = maxDays,
                MaxRoutineExercisesOnDemand = maxExercises,
                MaxEquipmentItemsOnDemand = maxEquipment,
                MaxEntityNameChars = maxNameChars,
                MaxInputContextChars = maxContextChars
            };

            var errors = GlobalCoachContextOptions.Validate(options);

            Assert.NotEmpty(errors);
        }

        [Fact]
        public void GlobalCoachContextOptions_Validate_AcceptsDefaults()
        {
            var errors = GlobalCoachContextOptions.Validate(new GlobalCoachContextOptions());

            Assert.Empty(errors);
        }

        private static GlobalCoachContextBuilder CreateBuilder(
            string? userId,
            FakeGlobalCoachContextReadStore readStore,
            GlobalCoachContextOptions? options = null,
            FakeEquipmentRepository? equipmentRepository = null)
        {
            return new GlobalCoachContextBuilder(
                new FakeCurrentUserService(userId),
                readStore,
                new StubRoutineRepository(),
                new StubTrainingSessionRepository(),
                equipmentRepository ?? new FakeEquipmentRepository([]),
                new StubExerciseRepository(),
                Options.Create(options ?? new GlobalCoachContextOptions()));
        }

        private static Equipamiento CreateEquipment(
            string name,
            CategoriaEquipamiento category,
            bool active)
        {
            var eq = new Equipamiento(name, category);
            if (!active)
                eq.Desactivar();
            return eq;
        }

        private sealed class FakeCurrentUserService(string? userId) : ICurrentUserService
        {
            public string? UserId => userId;
            public string? Email => null;
        }

        private sealed class FakeGlobalCoachContextReadStore : IGlobalCoachContextReadStore
        {
            public Dictionary<string, GlobalCoachProfileContext> Profiles { get; } = [];
            public Dictionary<string, IReadOnlyList<Guid>> EquipmentIds { get; } = [];
            public Dictionary<string, GlobalCoachActiveRoutineContext> ActiveRoutines { get; } = [];
            public Dictionary<string, GlobalCoachActiveSessionContext> ActiveSessions { get; } = [];
            public Dictionary<string, IReadOnlyList<GlobalCoachCompletedSessionContext>> CompletedSessions { get; } = [];
            public int LastCompletedQueryLimit { get; private set; }

            public Task<GlobalCoachProfileContext?> GetProfileSummaryByUserIdAsync(
                string userId,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(Profiles.TryGetValue(userId, out var p) ? p : null);
            }

            public Task<IReadOnlyList<Guid>> GetConfiguredEquipmentIdsByUserIdAsync(
                string userId,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(
                    EquipmentIds.TryGetValue(userId, out var ids) ? ids : (IReadOnlyList<Guid>)[]);
            }

            public Task<GlobalCoachActiveRoutineContext?> GetActiveRoutineSummaryByUserIdAsync(
                string userId,
                int maxDays,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(ActiveRoutines.TryGetValue(userId, out var r) ? r : null);
            }

            public Task<GlobalCoachActiveSessionContext?> GetActiveSessionSummaryByUserIdAsync(
                string userId,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(ActiveSessions.TryGetValue(userId, out var s) ? s : null);
            }

            public Task<IReadOnlyList<GlobalCoachCompletedSessionContext>> GetRecentCompletedSessionSummariesByUserIdAsync(
                string userId,
                int maxCount,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                LastCompletedQueryLimit = maxCount;
                if (!CompletedSessions.TryGetValue(userId, out var list))
                    return Task.FromResult<IReadOnlyList<GlobalCoachCompletedSessionContext>>([]);
                return Task.FromResult<IReadOnlyList<GlobalCoachCompletedSessionContext>>(
                    list.Take(maxCount).ToArray());
            }

            public Task<GlobalCoachCompletedSessionContext?> GetCompletedSessionSummaryByIdAndUserIdAsync(
                Guid sessionId,
                string userId,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!CompletedSessions.TryGetValue(userId, out var list))
                    return Task.FromResult<GlobalCoachCompletedSessionContext?>(null);
                return Task.FromResult(list.FirstOrDefault(x => x.SessionId == sessionId));
            }
        }

        private sealed class FakeEquipmentRepository(IReadOnlyList<Equipamiento> items) : IEquipmentRepository
        {
            public Task<IReadOnlyCollection<Equipamiento>> GetActiveAsync(CancellationToken cancellationToken = default)
                => Task.FromResult<IReadOnlyCollection<Equipamiento>>(items.Where(x => x.Activo).ToArray());

            public Task<IReadOnlyCollection<Equipamiento>> GetByIdsAsync(
                IEnumerable<Guid> ids,
                CancellationToken cancellationToken = default)
            {
                var set = ids.ToHashSet();
                return Task.FromResult<IReadOnlyCollection<Equipamiento>>(
                    items.Where(x => set.Contains(x.Id)).ToArray());
            }

            public Task<IReadOnlyCollection<Guid>> GetValidActiveIdsAsync(
                IEnumerable<Guid> ids,
                CancellationToken cancellationToken = default)
            {
                var set = ids.ToHashSet();
                return Task.FromResult<IReadOnlyCollection<Guid>>(
                    items.Where(x => x.Activo && set.Contains(x.Id)).Select(x => x.Id).ToArray());
            }
        }

        private sealed class StubExerciseRepository : IExerciseRepository
        {
            public Task<IReadOnlyCollection<Ejercicio>> GetActiveAsync(CancellationToken cancellationToken = default)
                => Task.FromResult<IReadOnlyCollection<Ejercicio>>([]);
            public Task<Ejercicio?> GetActiveByIdAsync(Guid id, CancellationToken cancellationToken = default)
                => Task.FromResult<Ejercicio?>(null);
            public Task<Ejercicio?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
                => Task.FromResult<Ejercicio?>(null);
            public Task<IReadOnlyCollection<Guid>> GetValidActiveIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
                => Task.FromResult<IReadOnlyCollection<Guid>>([]);
        }

        private sealed class StubRoutineRepository : IRoutineRepository
        {
            public Task<IReadOnlyCollection<Rutina>> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default)
                => Task.FromResult<IReadOnlyCollection<Rutina>>([]);
            public Task<Rutina?> GetDetailByIdAndUserIdAsync(Guid id, string userId, CancellationToken cancellationToken = default)
                => Task.FromResult<Rutina?>(null);
            public Task<Rutina?> GetForUpdateByIdAndUserIdAsync(Guid id, string userId, CancellationToken cancellationToken = default)
                => Task.FromResult<Rutina?>(null);
            public Task<DiaRutina?> GetDayByIdAndUserIdAsync(Guid dayId, string userId, CancellationToken cancellationToken = default)
                => Task.FromResult<DiaRutina?>(null);
            public Task<bool> HasActiveSessionAsync(Guid routineId, string userId, CancellationToken cancellationToken = default)
                => Task.FromResult(false);
            public Task AddAsync(Rutina rutina, CancellationToken cancellationToken = default) => Task.CompletedTask;
            public Task<RoutineProposalPersistenceResult> ConfirmPlannerProposalAsync(Rutina routine, CancellationToken cancellationToken = default)
                => throw new NotSupportedException();
            public void Remove(Rutina rutina) { }
            public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        }

        private sealed class StubTrainingSessionRepository : ITrainingSessionRepository
        {
            public Task<bool> HasActiveSessionAsync(string userId, CancellationToken cancellationToken = default) => Task.FromResult(false);
            public Task<SesionEntrenamiento?> GetActiveByUserIdAsync(string userId, CancellationToken cancellationToken = default) => Task.FromResult<SesionEntrenamiento?>(null);
            public Task<SesionEntrenamiento?> GetByIdAndUserIdAsync(Guid sessionId, string userId, CancellationToken cancellationToken = default) => Task.FromResult<SesionEntrenamiento?>(null);
            public Task<IReadOnlyCollection<TrainingSessionHistorySummaryDto>> GetHistoryByUserIdAsync(string userId, CancellationToken cancellationToken = default)
                => Task.FromResult<IReadOnlyCollection<TrainingSessionHistorySummaryDto>>([]);
            public Task<IReadOnlyCollection<DateTime>> GetCompletedSessionStartTimesByUserIdAsync(string userId, DateTime fromUtc, DateTime toUtcExclusive, CancellationToken cancellationToken = default)
                => Task.FromResult<IReadOnlyCollection<DateTime>>([]);
            public Task<SesionEntrenamiento?> GetByIdAndUserIdAsNoTrackingAsync(Guid sessionId, string userId, CancellationToken cancellationToken = default)
                => Task.FromResult<SesionEntrenamiento?>(null);
            public Task<IReadOnlyCollection<ExerciseProgressEntryDto>> GetCompletedExerciseProgressByUserIdAsync(Guid exerciseId, string userId, CancellationToken cancellationToken = default)
                => Task.FromResult<IReadOnlyCollection<ExerciseProgressEntryDto>>([]);
            public Task<IReadOnlyCollection<ExerciseProgressEntryDto>> GetCompletedExerciseProgressTrendByUserIdAsync(Guid exerciseId, string userId, DateTime? fromUtc, DateTime? toUtcExclusive, CancellationToken cancellationToken = default)
                => Task.FromResult<IReadOnlyCollection<ExerciseProgressEntryDto>>([]);
            public Task<bool> HasCompletedExerciseProgressByUserIdAsync(Guid exerciseId, string userId, CancellationToken cancellationToken = default) => Task.FromResult(false);
            public Task<IReadOnlyCollection<ExerciseProgressHubSourceDto>> GetCompletedExerciseProgressHubByUserIdAsync(string userId, CancellationToken cancellationToken = default)
                => Task.FromResult<IReadOnlyCollection<ExerciseProgressHubSourceDto>>([]);
            public Task<IReadOnlyCollection<ProgressExposure>> GetRecentCompletedExerciseExposuresByUserIdAsync(Guid exerciseId, string userId, CancellationToken cancellationToken = default)
                => Task.FromResult<IReadOnlyCollection<ProgressExposure>>([]);
            public Task AddAsync(SesionEntrenamiento session, CancellationToken cancellationToken = default) => Task.CompletedTask;
            public Task<AdaptiveSessionPersistenceResult> ConfirmAdaptiveSessionAsync(SesionEntrenamiento session, SesionAdaptacion adaptation, CancellationToken cancellationToken = default)
                => throw new NotSupportedException();
            public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        }
    }
}
