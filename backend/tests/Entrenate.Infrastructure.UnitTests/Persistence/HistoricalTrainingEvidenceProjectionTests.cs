using Entrenate.Application.Coach.Longitudinal;
using Entrenate.Application.Coach.Progress.Analysis;
using Entrenate.Domain.Enums;
using Entrenate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Entrenate.Infrastructure.UnitTests.Persistence
{
    public sealed class HistoricalTrainingEvidenceProjectionTests
    {
        [Fact]
        public void ProgressExposureProjection_TranslatesToSingleSqlQueryWithPerSetPrescriptionSnapshotsAndUserScope()
        {
            var options = new DbContextOptionsBuilder<EntrenateDbContext>()
                .UseNpgsql("Host=localhost;Database=entrenate_translation_check;Username=test;Password=test")
                .Options;

            using var context = new EntrenateDbContext(options);
            var exerciseId = Guid.NewGuid();
            var userId = "user-iso-check";

            var recentSessionIds = context.SesionesEntrenamiento
                .AsNoTracking()
                .Where(x =>
                    x.UsuarioId == userId &&
                    x.Estado == EstadoSesionEntrenamiento.Completada &&
                    x.Ejercicios.Any(y =>
                        y.EjercicioId == exerciseId &&
                        y.Series.Any(z =>
                            z.Completada &&
                            z.Repeticiones >= 1 &&
                            z.Repeticiones <= 200 &&
                            z.Peso >= 0m &&
                            z.Peso <= 1000m &&
                            (!z.Rir.HasValue || (z.Rir.Value >= 0 && z.Rir.Value <= 5)) &&
                            z.FechaHoraRegistro != default)))
                .OrderByDescending(x => x.HoraInicio)
                .ThenByDescending(x => x.Id)
                .Select(x => x.Id)
                .Take(3);

            var query = context.EjerciciosSesion
                .AsNoTracking()
                .Where(x =>
                    recentSessionIds.Contains(x.SesionEntrenamientoId) &&
                    x.EjercicioId == exerciseId &&
                    x.Series.Any(y =>
                        y.Completada &&
                        y.Repeticiones >= 1 &&
                        y.Repeticiones <= 200 &&
                        y.Peso >= 0m &&
                        y.Peso <= 1000m &&
                        (!y.Rir.HasValue || (y.Rir.Value >= 0 && y.Rir.Value <= 5)) &&
                        y.FechaHoraRegistro != default))
                .OrderByDescending(x => x.SesionEntrenamiento.HoraInicio)
                .ThenByDescending(x => x.SesionEntrenamientoId)
                .ThenBy(x => x.Orden)
                .ThenBy(x => x.Id)
                .Select(x => new ProgressExposure(
                    x.Id,
                    x.SesionEntrenamientoId,
                    x.EjercicioId,
                    x.SesionEntrenamiento.HoraInicio,
                    new ProgressPrescriptionSnapshot(
                        x.SeriesObjetivo,
                        x.RepeticionesMinimasObjetivo,
                        x.RepeticionesMaximasObjetivo,
                        x.RirObjetivoMinimo,
                        x.RirObjetivoMaximo,
                        x.DescansoObjetivoSegundos),
                    x.Series
                        .Where(y =>
                            y.Completada &&
                            y.Repeticiones >= 1 &&
                            y.Repeticiones <= 200 &&
                            y.Peso >= 0m &&
                            y.Peso <= 1000m &&
                            (!y.Rir.HasValue || (y.Rir.Value >= 0 && y.Rir.Value <= 5)) &&
                            y.FechaHoraRegistro != default)
                        .OrderBy(y => y.NumeroSerie)
                        .ThenBy(y => y.Id)
                        .Select(y => new ProgressCompletedSet(
                            y.NumeroSerie,
                            y.Peso,
                            y.Repeticiones,
                            y.Rir,
                            y.RepeticionesObjetivoMinimas,
                            y.RepeticionesObjetivoMaximas,
                            y.RirObjetivoMinimo,
                            y.RirObjetivoMaximo))
                        .ToList()));

            var sql = query.ToQueryString();

            Assert.Contains("RepeticionesObjetivoMinimas", sql, StringComparison.Ordinal);
            Assert.Contains("RepeticionesObjetivoMaximas", sql, StringComparison.Ordinal);
            Assert.Contains("RirObjetivoMinimo", sql, StringComparison.Ordinal);
            Assert.Contains("RirObjetivoMaximo", sql, StringComparison.Ordinal);
            Assert.Contains("UsuarioId", sql, StringComparison.Ordinal);
            Assert.Contains("Completada", sql, StringComparison.Ordinal);
        }

        [Fact]
        public void LongitudinalExposureProjection_TranslatesToBoundedSingleSqlQueryWithWindowLimitAndSnapshots()
        {
            var options = new DbContextOptionsBuilder<EntrenateDbContext>()
                .UseNpgsql("Host=localhost;Database=entrenate_translation_check;Username=test;Password=test")
                .Options;

            using var context = new EntrenateDbContext(options);
            var exerciseId = Guid.NewGuid();
            var userId = "user-longitudinal-check";
            var toUtc = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
            var fromUtc = toUtc.AddDays(-56);
            var maxDistinctSessions = 8;

            var boundedSessionIds = context.SesionesEntrenamiento
                .AsNoTracking()
                .Where(x =>
                    x.UsuarioId == userId &&
                    x.Estado == EstadoSesionEntrenamiento.Completada &&
                    x.HoraInicio >= fromUtc &&
                    x.HoraInicio <= toUtc &&
                    x.Ejercicios.Any(y =>
                        y.EjercicioId == exerciseId &&
                        (y.Omitido || y.Series.Any(z =>
                            z.Completada &&
                            z.Repeticiones >= 1 &&
                            z.Repeticiones <= 200 &&
                            z.Peso >= 0m &&
                            z.Peso <= 1000m &&
                            (!z.Rir.HasValue || (z.Rir.Value >= 0 && z.Rir.Value <= 5)) &&
                            z.FechaHoraRegistro != default))))
                .OrderByDescending(x => x.HoraInicio)
                .ThenByDescending(x => x.Id)
                .Select(x => x.Id)
                .Take(maxDistinctSessions);

            var query = context.EjerciciosSesion
                .AsNoTracking()
                .Where(x =>
                    boundedSessionIds.Contains(x.SesionEntrenamientoId) &&
                    x.EjercicioId == exerciseId &&
                    (x.Omitido || x.Series.Any(y =>
                        y.Completada &&
                        y.Repeticiones >= 1 &&
                        y.Repeticiones <= 200 &&
                        y.Peso >= 0m &&
                        y.Peso <= 1000m &&
                        (!y.Rir.HasValue || (y.Rir.Value >= 0 && y.Rir.Value <= 5)) &&
                        y.FechaHoraRegistro != default)))
                .OrderByDescending(x => x.SesionEntrenamiento.HoraInicio)
                .ThenByDescending(x => x.SesionEntrenamientoId)
                .ThenBy(x => x.Orden)
                .ThenBy(x => x.Id)
                .Select(x => new LongitudinalHistoricalExposure(
                    x.Id,
                    x.SesionEntrenamientoId,
                    x.EjercicioId,
                    x.SesionEntrenamiento.HoraInicio,
                    x.SesionEntrenamiento.Estado,
                    x.Omitido,
                    new ProgressPrescriptionSnapshot(
                        x.SeriesObjetivo,
                        x.RepeticionesMinimasObjetivo,
                        x.RepeticionesMaximasObjetivo,
                        x.RirObjetivoMinimo,
                        x.RirObjetivoMaximo,
                        x.DescansoObjetivoSegundos),
                    x.Series
                        .Where(y =>
                            y.Completada &&
                            y.Repeticiones >= 1 &&
                            y.Repeticiones <= 200 &&
                            y.Peso >= 0m &&
                            y.Peso <= 1000m &&
                            (!y.Rir.HasValue || (y.Rir.Value >= 0 && y.Rir.Value <= 5)) &&
                            y.FechaHoraRegistro != default)
                        .OrderBy(y => y.NumeroSerie)
                        .ThenBy(y => y.Id)
                        .Select(y => new ProgressCompletedSet(
                            y.NumeroSerie,
                            y.Peso,
                            y.Repeticiones,
                            y.Rir,
                            y.RepeticionesObjetivoMinimas,
                            y.RepeticionesObjetivoMaximas,
                            y.RirObjetivoMinimo,
                            y.RirObjetivoMaximo))
                        .ToList()));

            var sql = query.ToQueryString();

            Assert.Contains("UsuarioId", sql, StringComparison.Ordinal);
            Assert.Contains("HoraInicio", sql, StringComparison.Ordinal);
            Assert.Contains("LIMIT", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Omitido", sql, StringComparison.Ordinal);
            Assert.Contains("RepeticionesObjetivoMinimas", sql, StringComparison.Ordinal);
            Assert.Contains("RirObjetivoMinimo", sql, StringComparison.Ordinal);
            Assert.Contains("ORDER BY", sql, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void TrainingPatternBoundedQueries_TranslateCleanlyToNpgsqlSqlWithoutCartesianExplosion()
        {
            var options = new DbContextOptionsBuilder<EntrenateDbContext>()
                .UseNpgsql("Host=localhost;Database=entrenate_translation_check;Username=test;Password=test")
                .Options;

            using var context = new EntrenateDbContext(options);
            var userId = "user-pattern-check";
            var toUtc = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
            var fromUtc = toUtc.AddDays(-56);
            var sessionIds = new[] { Guid.NewGuid(), Guid.NewGuid() };

            var probeSql = context.SesionesEntrenamiento
                .AsNoTracking()
                .Where(x =>
                    x.UsuarioId == userId &&
                    x.Estado == EstadoSesionEntrenamiento.Completada &&
                    x.HoraInicio >= fromUtc &&
                    x.HoraInicio <= toUtc)
                .OrderByDescending(x => x.HoraInicio)
                .ThenByDescending(x => x.Id)
                .Select(x => x.Id)
                .Take(25)
                .ToQueryString();

            var headersSql = context.SesionesEntrenamiento
                .AsNoTracking()
                .Where(x => sessionIds.Contains(x.Id))
                .OrderByDescending(x => x.HoraInicio)
                .ThenByDescending(x => x.Id)
                .Select(x => new
                {
                    x.Id,
                    x.HoraInicio,
                    x.HoraFin,
                    x.Estado,
                    PreSessionAdaptation = x.Adaptacion == null
                        ? null
                        : new HistoricalSessionAdaptationRecord(
                            x.Adaptacion.Id,
                            x.Adaptacion.AvailableMinutes,
                            x.Adaptacion.EffortPreference,
                            x.Adaptacion.FechaConfirmacionUtc,
                            x.Adaptacion.Cambios
                                .OrderBy(c => c.Orden)
                                .Select(c => new HistoricalPreSessionChangeRecord(
                                    c.TipoCambio,
                                    c.EjercicioOriginalId,
                                    c.EjercicioAdaptadoId,
                                    c.SeriesOriginal,
                                    c.SeriesAdaptada,
                                    c.Motivo))
                                .ToList())
                })
                .ToQueryString();

            var liveSql = context.AdaptacionesLiveCoachSesiones
                .AsNoTracking()
                .Where(x => sessionIds.Contains(x.SesionEntrenamientoId))
                .OrderBy(x => x.FechaAplicacionUtc)
                .ThenBy(x => x.Id)
                .ToQueryString();

            var exercisesSql = context.EjerciciosSesion
                .AsNoTracking()
                .Where(x => sessionIds.Contains(x.SesionEntrenamientoId))
                .OrderBy(x => x.Orden)
                .ThenBy(x => x.Id)
                .Select(x => new HistoricalSessionExerciseRecord(
                    x.Id,
                    x.EjercicioId,
                    x.Ejercicio.Nombre,
                    x.Ejercicio.GrupoMuscularPrincipal,
                    x.Ejercicio.GruposMuscularesSecundarios
                        .OrderBy(g => g.GrupoMuscular)
                        .Select(g => g.GrupoMuscular)
                        .ToList(),
                    x.Orden,
                    x.Omitido,
                    new ProgressPrescriptionSnapshot(
                        x.SeriesObjetivo,
                        x.RepeticionesMinimasObjetivo,
                        x.RepeticionesMaximasObjetivo,
                        x.RirObjetivoMinimo,
                        x.RirObjetivoMaximo,
                        x.DescansoObjetivoSegundos),
                    x.Series
                        .Where(y =>
                            y.Completada &&
                            y.Repeticiones >= 1 &&
                            y.Repeticiones <= 200 &&
                            y.Peso >= 0m &&
                            y.Peso <= 1000m &&
                            (!y.Rir.HasValue || (y.Rir.Value >= 0 && y.Rir.Value <= 5)) &&
                            y.FechaHoraRegistro != default)
                        .OrderBy(y => y.NumeroSerie)
                        .ThenBy(y => y.Id)
                        .Select(y => new ProgressCompletedSet(
                            y.NumeroSerie,
                            y.Peso,
                            y.Repeticiones,
                            y.Rir,
                            y.RepeticionesObjetivoMinimas,
                            y.RepeticionesObjetivoMaximas,
                            y.RirObjetivoMinimo,
                            y.RirObjetivoMaximo))
                        .ToList()))
                .ToQueryString();

            Assert.Contains("UsuarioId", probeSql, StringComparison.Ordinal);
            Assert.Contains("LIMIT", probeSql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("AvailableMinutes", headersSql, StringComparison.Ordinal);
            Assert.Contains("AdaptacionesLiveCoachSesion", liveSql, StringComparison.Ordinal);
            Assert.Contains("GrupoMuscularPrincipal", exercisesSql, StringComparison.Ordinal);
            Assert.Contains("RepeticionesObjetivoMinimas", exercisesSql, StringComparison.Ordinal);
        }
    }
}
