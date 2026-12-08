using Entrenate.Application.Coach.GlobalCoach.Context;
using Entrenate.Domain.Enums;
using Entrenate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Entrenate.Infrastructure.Coach.GlobalCoach
{
    public sealed class GlobalCoachContextReadStore : IGlobalCoachContextReadStore
    {
        private readonly EntrenateDbContext _context;

        public GlobalCoachContextReadStore(EntrenateDbContext context)
        {
            _context = context;
        }

        public async Task<GlobalCoachProfileContext?> GetProfileSummaryByUserIdAsync(
            string userId,
            CancellationToken cancellationToken = default)
        {
            var row = await _context
                .PerfilesEntrenamiento
                .AsNoTracking()
                .Where(x => x.UsuarioId == userId)
                .Select(x => new
                {
                    x.Objetivo,
                    x.NivelExperiencia,
                    x.DiasEntrenamientoPorSemana,
                    PreferredDays = x.DiasPreferidos
                        .OrderBy(d => d.Dia)
                        .Select(d => d.Dia)
                        .ToList(),
                    x.DuracionSesionMinutos,
                    x.EntornoEntrenamiento,
                    ConfiguredEquipmentCount = x.Equipamientos.Count
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (row is null)
                return null;

            return new GlobalCoachProfileContext(
                Goal: row.Objetivo,
                ExperienceLevel: row.NivelExperiencia,
                TrainingDaysPerWeek: row.DiasEntrenamientoPorSemana,
                PreferredDays: row.PreferredDays,
                SessionDurationMinutes: row.DuracionSesionMinutos,
                TrainingEnvironment: row.EntornoEntrenamiento,
                ConfiguredEquipmentCount: row.ConfiguredEquipmentCount);
        }

        public async Task<IReadOnlyList<Guid>> GetConfiguredEquipmentIdsByUserIdAsync(
            string userId,
            CancellationToken cancellationToken = default)
        {
            return await _context
                .PerfilesEntrenamiento
                .AsNoTracking()
                .Where(x => x.UsuarioId == userId)
                .SelectMany(x => x.Equipamientos)
                .OrderBy(x => x.EquipamientoId)
                .Select(x => x.EquipamientoId)
                .ToListAsync(cancellationToken);
        }

        public async Task<GlobalCoachActiveRoutineContext?> GetActiveRoutineSummaryByUserIdAsync(
            string userId,
            int maxDays,
            CancellationToken cancellationToken = default)
        {
            var boundedDays = Math.Max(1, maxDays);

            var row = await _context
                .Rutinas
                .AsNoTracking()
                .Where(x => x.UsuarioId == userId && x.Activa)
                .OrderByDescending(x => x.FechaUltimaModificacion)
                .ThenByDescending(x => x.FechaCreacion)
                .ThenByDescending(x => x.Id)
                .Select(x => new
                {
                    x.Id,
                    x.Nombre,
                    x.Activa,
                    TotalDays = x.Dias.Count,
                    HasUnscheduledDays = x.Dias.Any(d => d.DiaSemana == null),
                    DistinctScheduledDays = x.Dias
                        .Where(d => d.DiaSemana != null)
                        .Select(d => d.DiaSemana)
                        .Distinct()
                        .Count(),
                    Days = x.Dias
                        .OrderBy(d => d.Orden)
                        .ThenBy(d => d.Id)
                        .Take(boundedDays)
                        .Select(d => new GlobalCoachRoutineDayRef(
                            d.Id,
                            d.Orden,
                            d.Nombre,
                            d.DiaSemana,
                            d.Ejercicios.Count))
                        .ToList()
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (row is null)
                return null;

            var hasScheduleAmbiguity = row.TotalDays > 0 &&
                (row.HasUnscheduledDays || row.DistinctScheduledDays < row.TotalDays);

            return new GlobalCoachActiveRoutineContext(
                RoutineId: row.Id,
                Name: row.Nombre,
                IsActive: row.Activa,
                TotalDays: row.TotalDays,
                Days: row.Days,
                DaysTruncated: row.TotalDays > row.Days.Count,
                HasScheduleAmbiguity: hasScheduleAmbiguity);
        }

        public Task<GlobalCoachActiveSessionContext?> GetActiveSessionSummaryByUserIdAsync(
            string userId,
            CancellationToken cancellationToken = default)
        {
            return _context.SesionesEntrenamiento
                .AsNoTracking()
                .Where(x =>
                    x.UsuarioId == userId &&
                    x.Estado == EstadoSesionEntrenamiento.EnCurso)
                .OrderByDescending(x => x.HoraInicio)
                .ThenByDescending(x => x.Id)
                .Select(x => new GlobalCoachActiveSessionContext(
                    x.Id,
                    x.DiaRutina != null ? x.DiaRutina.RutinaId : null,
                    x.DiaRutinaId,
                    x.DiaRutina != null ? x.DiaRutina.Nombre : null,
                    x.HoraInicio,
                    x.Estado,
                    x.Ejercicios.Count,
                    x.Ejercicios
                        .SelectMany(y => y.Series)
                        .Count(y => y.Completada)))
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<GlobalCoachCompletedSessionContext>>
            GetRecentCompletedSessionSummariesByUserIdAsync(
                string userId,
                int maxCount,
                CancellationToken cancellationToken = default)
        {
            var boundedCount = Math.Max(1, maxCount);

            var rows = await _context.SesionesEntrenamiento
                .AsNoTracking()
                .Where(x =>
                    x.UsuarioId == userId &&
                    x.Estado == EstadoSesionEntrenamiento.Completada)
                .OrderByDescending(x => x.HoraFin ?? x.HoraInicio)
                .ThenByDescending(x => x.HoraInicio)
                .ThenByDescending(x => x.Id)
                .Take(boundedCount)
                .Select(x => new
                {
                    x.Id,
                    x.DiaRutinaId,
                    RoutineDayName = x.DiaRutina != null ? x.DiaRutina.Nombre : null,
                    x.HoraInicio,
                    x.HoraFin,
                    TotalExercises = x.Ejercicios.Count,
                    CompletedSets = x.Ejercicios
                        .SelectMany(y => y.Series)
                        .Count(y => y.Completada),
                    x.Estado
                })
                .ToListAsync(cancellationToken);

            return rows
                .Select(row => new GlobalCoachCompletedSessionContext(
                    SessionId: row.Id,
                    RoutineDayId: row.DiaRutinaId,
                    RoutineDayName: row.RoutineDayName,
                    StartedAtUtc: row.HoraInicio,
                    CompletedAtUtc: row.HoraFin,
                    DurationMinutes: CalculateDurationMinutes(row.HoraInicio, row.HoraFin),
                    TotalExercises: row.TotalExercises,
                    CompletedSets: row.CompletedSets,
                    Status: row.Estado))
                .ToArray();
        }

        public async Task<GlobalCoachCompletedSessionContext?>
            GetCompletedSessionSummaryByIdAndUserIdAsync(
                Guid sessionId,
                string userId,
                CancellationToken cancellationToken = default)
        {
            var row = await _context.SesionesEntrenamiento
                .AsNoTracking()
                .Where(x =>
                    x.Id == sessionId &&
                    x.UsuarioId == userId &&
                    x.Estado == EstadoSesionEntrenamiento.Completada)
                .Select(x => new
                {
                    x.Id,
                    x.DiaRutinaId,
                    RoutineDayName = x.DiaRutina != null ? x.DiaRutina.Nombre : null,
                    x.HoraInicio,
                    x.HoraFin,
                    TotalExercises = x.Ejercicios.Count,
                    CompletedSets = x.Ejercicios
                        .SelectMany(y => y.Series)
                        .Count(y => y.Completada),
                    x.Estado
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (row is null)
                return null;

            return new GlobalCoachCompletedSessionContext(
                SessionId: row.Id,
                RoutineDayId: row.DiaRutinaId,
                RoutineDayName: row.RoutineDayName,
                StartedAtUtc: row.HoraInicio,
                CompletedAtUtc: row.HoraFin,
                DurationMinutes: CalculateDurationMinutes(row.HoraInicio, row.HoraFin),
                TotalExercises: row.TotalExercises,
                CompletedSets: row.CompletedSets,
                Status: row.Estado);
        }

        private static int? CalculateDurationMinutes(
            DateTime startedAtUtc,
            DateTime? completedAtUtc)
        {
            if (!completedAtUtc.HasValue || completedAtUtc.Value < startedAtUtc)
                return null;

            return (int)Math.Floor((completedAtUtc.Value - startedAtUtc).TotalMinutes);
        }
    }
}
