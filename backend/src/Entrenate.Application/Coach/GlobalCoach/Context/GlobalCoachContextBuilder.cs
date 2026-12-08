using System.Text.Json;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Domain.Enums;
using Microsoft.Extensions.Options;

namespace Entrenate.Application.Coach.GlobalCoach.Context
{
    public sealed class GlobalCoachContextBuilder : IGlobalCoachContextBuilder
    {
        private static readonly JsonSerializerOptions BudgetJsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        private readonly ICurrentUserService _currentUserService;
        private readonly IGlobalCoachContextReadStore _readStore;
        private readonly IRoutineRepository _routineRepository;
        private readonly ITrainingSessionRepository _trainingSessionRepository;
        private readonly IEquipmentRepository _equipmentRepository;
        private readonly IExerciseRepository _exerciseRepository;
        private readonly GlobalCoachContextOptions _options;

        public GlobalCoachContextBuilder(
            ICurrentUserService currentUserService,
            IGlobalCoachContextReadStore readStore,
            IRoutineRepository routineRepository,
            ITrainingSessionRepository trainingSessionRepository,
            IEquipmentRepository equipmentRepository,
            IExerciseRepository exerciseRepository,
            IOptions<GlobalCoachContextOptions> options)
        {
            _currentUserService = currentUserService;
            _readStore = readStore;
            _routineRepository = routineRepository;
            _trainingSessionRepository = trainingSessionRepository;
            _equipmentRepository = equipmentRepository;
            _exerciseRepository = exerciseRepository;
            _options = options.Value;
        }

        public async Task<GlobalCoachSnapshot> BuildBaseSnapshotAsync(
            CancellationToken cancellationToken = default)
        {
            var userId = RequireAuthenticatedUserId();

            // Sequential queries: a single scoped DbContext is not thread-safe for concurrent queries.
            var profile = await _readStore
                .GetProfileSummaryByUserIdAsync(userId, cancellationToken);

            var activeRoutine = await _readStore
                .GetActiveRoutineSummaryByUserIdAsync(
                    userId,
                    _options.MaxActiveRoutineDaysInBaseContext,
                    cancellationToken);

            var activeSession = await _readStore
                .GetActiveSessionSummaryByUserIdAsync(userId, cancellationToken);

            var recentCompleted = await _readStore
                .GetRecentCompletedSessionSummariesByUserIdAsync(
                    userId,
                    maxCount: 1,
                    cancellationToken);

            var lastCompleted = recentCompleted.Count > 0
                ? recentCompleted[0]
                : null;

            return new GlobalCoachSnapshot(
                RetrievedAtUtc: DateTime.UtcNow,
                Profile: profile,
                ActiveRoutine: activeRoutine,
                ActiveSession: activeSession,
                LastCompletedSession: lastCompleted,
                Availability: new GlobalCoachAvailabilityState(
                    HasProfile: profile is not null,
                    HasActiveRoutine: activeRoutine is not null,
                    HasActiveSession: activeSession is not null,
                    HasCompletedSession: lastCompleted is not null));
        }

        public GlobalCoachModelContext BuildModelContext(GlobalCoachSnapshot snapshot)
        {
            ArgumentNullException.ThrowIfNull(snapshot);

            var maxName = _options.MaxEntityNameChars;

            var modelProfile = snapshot.Profile is null
                ? null
                : new GlobalCoachModelProfile(
                    Goal: snapshot.Profile.Goal.ToString(),
                    ExperienceLevel: snapshot.Profile.ExperienceLevel.ToString(),
                    TrainingDaysPerWeek: snapshot.Profile.TrainingDaysPerWeek,
                    PreferredDays: snapshot.Profile.PreferredDays
                        .Select(day => day.ToString())
                        .ToArray(),
                    SessionDurationMinutes: snapshot.Profile.SessionDurationMinutes,
                    TrainingEnvironment: snapshot.Profile.TrainingEnvironment.ToString(),
                    ConfiguredEquipmentCount: snapshot.Profile.ConfiguredEquipmentCount);

            var modelRoutine = snapshot.ActiveRoutine is null
                ? null
                : new GlobalCoachModelActiveRoutine(
                    Name: TruncateUntrustedText(snapshot.ActiveRoutine.Name, maxName),
                    TotalDays: snapshot.ActiveRoutine.TotalDays,
                    Days: snapshot.ActiveRoutine.Days
                        .Select(day => new GlobalCoachModelRoutineDay(
                            Order: day.Order,
                            Name: TruncateUntrustedText(day.Name, maxName),
                            DayOfWeek: day.DayOfWeek?.ToString(),
                            ExerciseCount: day.ExerciseCount))
                        .ToArray(),
                    DaysTruncated: snapshot.ActiveRoutine.DaysTruncated,
                    HasScheduleAmbiguity: snapshot.ActiveRoutine.HasScheduleAmbiguity);

            var modelActiveSession = snapshot.ActiveSession is null
                ? null
                : new GlobalCoachModelActiveSession(
                    RoutineDayName: snapshot.ActiveSession.RoutineDayName is null
                        ? null
                        : TruncateUntrustedText(snapshot.ActiveSession.RoutineDayName, maxName),
                    StartedAtUtc: snapshot.ActiveSession.StartedAtUtc,
                    TotalExercises: snapshot.ActiveSession.TotalExercises,
                    CompletedSets: snapshot.ActiveSession.CompletedSets);

            var modelLastCompleted = snapshot.LastCompletedSession is null
                ? null
                : new GlobalCoachModelCompletedSession(
                    RoutineDayName: snapshot.LastCompletedSession.RoutineDayName is null
                        ? null
                        : TruncateUntrustedText(snapshot.LastCompletedSession.RoutineDayName, maxName),
                    CompletedAtUtc: snapshot.LastCompletedSession.CompletedAtUtc,
                    DurationMinutes: snapshot.LastCompletedSession.DurationMinutes,
                    TotalExercises: snapshot.LastCompletedSession.TotalExercises,
                    CompletedSets: snapshot.LastCompletedSession.CompletedSets);

            var candidate = new GlobalCoachModelContext(
                Profile: modelProfile,
                ActiveRoutine: modelRoutine,
                ActiveSession: modelActiveSession,
                LastCompletedSession: modelLastCompleted,
                TruncatedToCharBudget: false);

            return EnforceCharBudget(candidate, _options.MaxInputContextChars);
        }

        public async Task<GlobalCoachRoutineDetailContext?> GetRoutineDetailAsync(
            Guid routineId,
            CancellationToken cancellationToken = default)
        {
            var userId = RequireAuthenticatedUserId();
            if (routineId == Guid.Empty)
                return null;

            var routine = await _routineRepository.GetDetailByIdAndUserIdAsync(
                routineId,
                userId,
                cancellationToken);
            if (routine is null)
                return null;

            var maxExercises = _options.MaxRoutineExercisesOnDemand;
            var days = routine.Dias
                .OrderBy(day => day.Orden)
                .ThenBy(day => day.Id)
                .Select(day =>
                {
                    var orderedExercises = day.Ejercicios
                        .OrderBy(ex => ex.Orden)
                        .ThenBy(ex => ex.Id)
                        .ToArray();

                    var bounded = orderedExercises
                        .Take(maxExercises)
                        .Select(ex => new GlobalCoachRoutineExerciseRef(
                            ExerciseId: ex.EjercicioId,
                            Order: ex.Orden,
                            ExerciseName: ex.Ejercicio.Nombre,
                            TargetSets: ex.CantidadSeries,
                            MinReps: ex.RepeticionesMinimas,
                            MaxReps: ex.RepeticionesMaximas,
                            MinRir: ex.RirObjetivoMinimo,
                            MaxRir: ex.RirObjetivoMaximo,
                            RestSeconds: ex.DescansoSegundos))
                        .ToArray();

                    return new GlobalCoachRoutineDayDetailContext(
                        RoutineDayId: day.Id,
                        RoutineId: routine.Id,
                        Order: day.Orden,
                        Name: day.Nombre,
                        DayOfWeek: day.DiaSemana,
                        Exercises: bounded,
                        ExercisesTruncated: orderedExercises.Length > maxExercises);
                })
                .ToArray();

            return new GlobalCoachRoutineDetailContext(
                RoutineId: routine.Id,
                Name: routine.Nombre,
                IsActive: routine.Activa,
                Days: days);
        }

        public async Task<GlobalCoachRoutineDayDetailContext?> GetRoutineDayDetailAsync(
            Guid routineDayId,
            CancellationToken cancellationToken = default)
        {
            var userId = RequireAuthenticatedUserId();
            if (routineDayId == Guid.Empty)
                return null;

            var day = await _routineRepository.GetDayByIdAndUserIdAsync(
                routineDayId,
                userId,
                cancellationToken);
            if (day is null)
                return null;

            var maxExercises = _options.MaxRoutineExercisesOnDemand;
            var orderedExercises = day.Ejercicios
                .OrderBy(ex => ex.Orden)
                .ThenBy(ex => ex.Id)
                .ToArray();

            var bounded = orderedExercises
                .Take(maxExercises)
                .Select(ex => new GlobalCoachRoutineExerciseRef(
                    ExerciseId: ex.EjercicioId,
                    Order: ex.Orden,
                    ExerciseName: ex.Ejercicio.Nombre,
                    TargetSets: ex.CantidadSeries,
                    MinReps: ex.RepeticionesMinimas,
                    MaxReps: ex.RepeticionesMaximas,
                    MinRir: ex.RirObjetivoMinimo,
                    MaxRir: ex.RirObjetivoMaximo,
                    RestSeconds: ex.DescansoSegundos))
                .ToArray();

            return new GlobalCoachRoutineDayDetailContext(
                RoutineDayId: day.Id,
                RoutineId: day.RutinaId,
                Order: day.Orden,
                Name: day.Nombre,
                DayOfWeek: day.DiaSemana,
                Exercises: bounded,
                ExercisesTruncated: orderedExercises.Length > maxExercises);
        }

        public async Task<GlobalCoachEquipmentContext> GetUserEquipmentAsync(
            CancellationToken cancellationToken = default)
        {
            var userId = RequireAuthenticatedUserId();

            var configuredIds = await _readStore
                .GetConfiguredEquipmentIdsByUserIdAsync(userId, cancellationToken);

            if (configuredIds.Count == 0)
            {
                return new GlobalCoachEquipmentContext([], 0, false);
            }

            var equipment = await _equipmentRepository.GetByIdsAsync(
                configuredIds,
                cancellationToken);

            var orderedActive = equipment
                .Where(item => item.Activo)
                .OrderBy(item => item.Categoria)
                .ThenBy(item => item.Nombre, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Id)
                .ToArray();

            var maxItems = _options.MaxEquipmentItemsOnDemand;
            var bounded = orderedActive
                .Take(maxItems)
                .Select(item => new GlobalCoachEquipmentItem(
                    EquipmentId: item.Id,
                    Name: item.Nombre,
                    Category: item.Categoria))
                .ToArray();

            return new GlobalCoachEquipmentContext(
                Items: bounded,
                TotalConfiguredCount: orderedActive.Length,
                Truncated: orderedActive.Length > maxItems);
        }

        public async Task<GlobalCoachExerciseExposuresContext?> GetRecentExerciseExposuresAsync(
            Guid exerciseId,
            CancellationToken cancellationToken = default)
        {
            var userId = RequireAuthenticatedUserId();
            if (exerciseId == Guid.Empty)
                return null;

            var exercise = await _exerciseRepository.GetByIdAsync(
                exerciseId,
                cancellationToken);
            if (exercise is null)
                return null;

            var exposures = await _trainingSessionRepository
                .GetRecentCompletedExerciseExposuresByUserIdAsync(
                    exerciseId,
                    userId,
                    cancellationToken);

            return new GlobalCoachExerciseExposuresContext(
                ExerciseId: exercise.Id,
                ExerciseName: exercise.Nombre,
                RecentExposures: exposures.ToArray());
        }

        public async Task<GlobalCoachRecentHistoryContext> GetRecentCompletedSessionsAsync(
            int? maxSessions = null,
            CancellationToken cancellationToken = default)
        {
            var userId = RequireAuthenticatedUserId();
            var appliedLimit = maxSessions.HasValue
                ? Math.Clamp(maxSessions.Value, 1, _options.MaxHistorySessionsOnDemand)
                : _options.MaxHistorySessionsOnDemand;

            var sessions = await _readStore
                .GetRecentCompletedSessionSummariesByUserIdAsync(
                    userId,
                    appliedLimit,
                    cancellationToken);

            return new GlobalCoachRecentHistoryContext(
                Sessions: sessions,
                AppliedLimit: appliedLimit);
        }

        public async Task<GlobalCoachCompletedSessionContext?> GetCompletedSessionReferenceAsync(
            Guid sessionId,
            CancellationToken cancellationToken = default)
        {
            var userId = RequireAuthenticatedUserId();
            if (sessionId == Guid.Empty)
                return null;

            return await _readStore
                .GetCompletedSessionSummaryByIdAndUserIdAsync(
                    sessionId,
                    userId,
                    cancellationToken);
        }

        private string RequireAuthenticatedUserId()
        {
            var userId = _currentUserService.UserId;
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new UnauthorizedAccessException(
                    "Se requiere un usuario autenticado para construir el contexto del Coach.");
            }

            return userId;
        }

        private static string TruncateUntrustedText(string value, int maxChars)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            var normalized = string.Join(
                ' ',
                value.Replace('\r', ' ')
                    .Replace('\n', ' ')
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries));

            if (normalized.Length <= maxChars)
                return normalized;

            return string.Concat(normalized.AsSpan(0, maxChars - 3), "...");
        }

        private static GlobalCoachModelContext EnforceCharBudget(
            GlobalCoachModelContext context,
            int maxChars)
        {
            if (MeasureChars(context) <= maxChars)
                return context;

            // Deterministic truncation: trim routine day list first, keeping routine metadata intact.
            var trimmed = context;
            if (trimmed.ActiveRoutine is not null && trimmed.ActiveRoutine.Days.Count > 0)
            {
                var days = trimmed.ActiveRoutine.Days.ToList();
                while (days.Count > 0 && MeasureChars(trimmed) > maxChars)
                {
                    days.RemoveAt(days.Count - 1);
                    trimmed = trimmed with
                    {
                        ActiveRoutine = trimmed.ActiveRoutine with
                        {
                            Days = days.ToArray(),
                            DaysTruncated = true
                        },
                        TruncatedToCharBudget = true
                    };
                }
            }

            if (MeasureChars(trimmed) <= maxChars)
                return trimmed;

            // Last-resort deterministic trim of optional last completed session metadata.
            if (trimmed.LastCompletedSession is not null)
            {
                trimmed = trimmed with
                {
                    LastCompletedSession = null,
                    TruncatedToCharBudget = true
                };
            }

            return trimmed;
        }

        private static int MeasureChars(GlobalCoachModelContext context)
            => JsonSerializer.Serialize(context, BudgetJsonOptions).Length;
    }
}
