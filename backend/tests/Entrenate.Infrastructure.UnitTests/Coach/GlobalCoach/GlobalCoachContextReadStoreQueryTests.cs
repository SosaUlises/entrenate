using Entrenate.Application.Coach.GlobalCoach.Context;
using Entrenate.Domain.Enums;
using Entrenate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Entrenate.Infrastructure.UnitTests.Coach.GlobalCoach
{
    public sealed class GlobalCoachContextReadStoreQueryTests
    {
        [Fact]
        public void RecentCompletedSessionsQuery_TranslatesToBoundedDeterministicPostgreSql()
        {
            using var context = CreateContext();
            var userId = "user-a";
            var maxCount = 5;

            var sql = context.SesionesEntrenamiento
                .AsNoTracking()
                .Where(x =>
                    x.UsuarioId == userId &&
                    x.Estado == EstadoSesionEntrenamiento.Completada)
                .OrderByDescending(x => x.HoraFin ?? x.HoraInicio)
                .ThenByDescending(x => x.HoraInicio)
                .ThenByDescending(x => x.Id)
                .Take(maxCount)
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
                .ToQueryString();

            Assert.Contains("UsuarioId", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("ORDER BY", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("LIMIT", sql, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void ProfileSummaryQuery_TranslatesWithoutPersonalAttributes()
        {
            using var context = CreateContext();
            var userId = "user-a";

            var sql = context.PerfilesEntrenamiento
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
                .ToQueryString();

            Assert.Contains("UsuarioId", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Edad", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Sexo", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("PesoKg", sql, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void ActiveRoutineSummaryQuery_TranslatesWithActiveFilterAndDayLimit()
        {
            using var context = CreateContext();
            var userId = "user-a";
            var boundedDays = 7;

            var sql = context.Rutinas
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
                .ToQueryString();

            Assert.Contains("UsuarioId", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Activa", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("@boundedDays", sql, StringComparison.OrdinalIgnoreCase);
            Assert.True(
                sql.Contains("LIMIT", StringComparison.OrdinalIgnoreCase) ||
                sql.Contains("ROW_NUMBER()", StringComparison.OrdinalIgnoreCase),
                $"Expected SQL day bound via LIMIT or ROW_NUMBER(), got:\n{sql}");
        }

        [Fact]
        public void GlobalCoachContextOptions_StartupValidation_RejectsInvalidConfiguration()
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["GlobalCoachContext:MaxHistorySessionsOnDemand"] = "999"
                })
                .Build();

            var services = new ServiceCollection();
            services
                .AddOptions<GlobalCoachContextOptions>()
                .Bind(configuration.GetSection(GlobalCoachContextOptions.SectionName))
                .Validate(
                    settings => GlobalCoachContextOptions.Validate(settings).Count == 0,
                    "Configuración inválida.")
                .ValidateOnStart();

            using var provider = services.BuildServiceProvider();

            Assert.Throws<OptionsValidationException>(
                () => provider.GetRequiredService<IOptions<GlobalCoachContextOptions>>().Value);
        }

        private static EntrenateDbContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<EntrenateDbContext>()
                .UseNpgsql()
                .Options;
            return new EntrenateDbContext(options);
        }
    }
}
