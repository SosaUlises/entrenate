using System.Reflection;
using Entrenate.Application.Coach.AdaptiveTraining.DTOs;
using Entrenate.Application.Coach.LiveCoach.Adaptation;
using Entrenate.Application.Coach.Progress.Analysis;
using Entrenate.Application.Common.Exceptions;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Application.Progress.DTOs;
using Entrenate.Application.TrainingSessions.DTOs;
using Entrenate.Application.TrainingSessions.Queries.GetTrainingSessionById;
using Entrenate.Domain.Entidades;
using Entrenate.Domain.Enums;
using MediatR;
using Xunit;

namespace Entrenate.Application.UnitTests.Coach.LiveCoach.Adaptation
{
    public sealed class ApplyLiveAdaptationCommandHandlerTests
    {
        [Fact]
        public async Task Handle_WhenProposalIsCurrent_OmitsAllChangesAndSavesOnce()
        {
            var session = CreateSession();
            session.Ejercicios.First().RegistrarOActualizarSerie(1, 100, 8, 1, DateTime.UtcNow);
            session.OmitirEjercicio(session.Ejercicios.ElementAt(1).Id);
            var proposal = CreateProposal(session) with { EstimatedMinutesAfter = 99 };
            var repository = new FakeRepository(session);
            var handler = new ApplyLiveAdaptationCommandHandler(
                new StubCurrentUser("user"),
                repository,
                new StubSender(() => ToDto(session)));

            var result = await handler.Handle(
                new ApplyLiveAdaptationCommand(proposal),
                CancellationToken.None);

            Assert.True(session.Ejercicios.Last().Omitido);
            Assert.False(session.Ejercicios.First().Omitido);
            Assert.Equal(1, repository.SaveCount);
            Assert.Equal(session.Id, result.UpdatedSession.Id);
            Assert.Contains("Omití Curl.", result.Text);
            Assert.DoesNotContain("Remo", result.Text);
            Assert.Contains("Quedan 2 series. Sigue Press, serie 2, 8 a 10 repeticiones y RIR 1 a 2.", result.Text);
            Assert.Contains("Tiempo pendiente estimado: 3 min.", result.Text);
            Assert.Equal(2, result.UpdatedSession.Ejercicios.Count(exercise => exercise.Omitido));
            Assert.Contains(result.UpdatedSession.Ejercicios,
                exercise => exercise.Id == session.Ejercicios.Last().Id && exercise.Omitido);
            Assert.Contains(result.UpdatedSession.Ejercicios, exercise => !exercise.Omitido);
            var audit = Assert.Single(session.AdaptacionesLiveCoach);
            Assert.Equal(TipoAdaptacionLiveCoach.Tiempo, audit.Tipo);
        }

        [Fact]
        public async Task Handle_WhenNoWorkRemains_LeavesFinalizationToTraining()
        {
            var session = CreateSession();
            foreach (var exercise in session.Ejercicios.Take(2))
                for (var number = 1; number <= 3; number++)
                    exercise.RegistrarOActualizarSerie(number, 100, 8, 1, DateTime.UtcNow);
            var repository = new FakeRepository(session);

            var result = await CreateHandler(repository, session).Handle(
                new ApplyLiveAdaptationCommand(CreateProposal(session)), CancellationToken.None);

            Assert.Contains("No quedan series pendientes. Podés finalizar el entrenamiento.", result.Text);
            Assert.Equal(EstadoSesionEntrenamiento.EnCurso, session.Estado);
        }

        [Fact]
        public async Task Handle_WhenAnotherSetWasCompleted_RejectsStaleProposalWithoutSaving()
        {
            var session = CreateSession();
            var proposal = CreateProposal(session);
            session.Ejercicios.First().RegistrarOActualizarSerie(1, 100, 8, 1, DateTime.UtcNow);
            var repository = new FakeRepository(session);
            var handler = CreateHandler(repository, session);

            await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
                new ApplyLiveAdaptationCommand(proposal),
                CancellationToken.None));

            Assert.Equal(0, repository.SaveCount);
            Assert.All(session.Ejercicios, exercise => Assert.False(exercise.Omitido));
            Assert.Empty(session.AdaptacionesLiveCoach);
        }

        [Fact]
        public async Task Handle_WhenOmissionChanged_RejectsStaleProposal()
        {
            var session = CreateSession();
            var proposal = CreateProposal(session);
            session.OmitirEjercicio(session.Ejercicios.ElementAt(1).Id);
            var repository = new FakeRepository(session);
            var handler = CreateHandler(repository, session);

            await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
                new ApplyLiveAdaptationCommand(proposal),
                CancellationToken.None));
        }

        [Fact]
        public async Task Handle_WhenProposalBelongsToAnotherUser_DoesNotExposeIt()
        {
            var session = CreateSession();
            var repository = new FakeRepository(session);
            var handler = new ApplyLiveAdaptationCommandHandler(
                new StubCurrentUser("other"),
                repository,
                new StubSender(ToDto(session)));

            await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
                new ApplyLiveAdaptationCommand(CreateProposal(session)),
                CancellationToken.None));
        }

        private static ApplyLiveAdaptationCommandHandler CreateHandler(
            FakeRepository repository,
            SesionEntrenamiento session)
            => new(new StubCurrentUser("user"), repository, new StubSender(ToDto(session)));

        private static LiveTimeConstraintProposal CreateProposal(SesionEntrenamiento session)
        {
            var change = new LiveAdaptationChange(
                LiveAdaptationChangeType.OmitExercise,
                session.Ejercicios.Last().Id,
                session.Ejercicios.Last().Ejercicio.Nombre);
            return new(
                Guid.NewGuid(),
                "user",
                session.Id,
                DateTime.UtcNow,
                DateTime.UtcNow.AddSeconds(45),
                8,
                12,
                6,
                LiveTimeConstraintFingerprint.Create(session),
                [change]);
        }

        private static SesionEntrenamiento CreateSession()
        {
            var exercises = new[] { "Press", "Remo", "Curl" }
                .Select((name, index) =>
                {
                    var exercise = new Ejercicio
                    {
                        Id = Guid.NewGuid(),
                        Nombre = name,
                        GrupoMuscularPrincipal = "General",
                        Activo = true
                    };
                    var sessionExercise = new EjercicioSesion(
                        exercise.Id, index + 1, 3, 8, 10, 1, 2, 90);
                    typeof(EjercicioSesion).GetProperty(
                        "Ejercicio",
                        BindingFlags.Public | BindingFlags.Instance)!.SetValue(sessionExercise, exercise);
                    return sessionExercise;
                });
            return new SesionEntrenamiento(
                "user",
                Guid.NewGuid(),
                DateTime.UtcNow.AddMinutes(-20),
                exercises);
        }

        private static TrainingSessionDto ToDto(SesionEntrenamiento session)
            => new(
                session.Id,
                session.DiaRutinaId,
                session.Fecha,
                session.HoraInicio,
                session.HoraFin,
                session.Estado,
                session.Ejercicios
                    .OrderBy(x => x.Orden)
                    .Select(x => new TrainingSessionExerciseDto(
                        x.Id,
                        x.EjercicioId,
                        x.Ejercicio.Nombre,
                        x.Orden,
                        x.SeriesObjetivo,
                        x.RepeticionesMinimasObjetivo,
                        x.RepeticionesMaximasObjetivo,
                        x.RirObjetivoMinimo,
                        x.RirObjetivoMaximo,
                        x.DescansoObjetivoSegundos,
                        x.Notas,
                        [],
                        x.Omitido))
                    .ToList());

        private sealed class StubCurrentUser(string userId) : ICurrentUserService
        {
            public string? UserId { get; } = userId;
        }

        private sealed class StubSender : ISender
        {
            private readonly Func<TrainingSessionDto> _responseFactory;

            public StubSender(TrainingSessionDto response)
            {
                _responseFactory = () => response;
            }

            public StubSender(Func<TrainingSessionDto> responseFactory)
            {
                _responseFactory = responseFactory;
            }

            public Task<TResponse> Send<TResponse>(
                IRequest<TResponse> request,
                CancellationToken cancellationToken = default)
            {
                Assert.IsType<GetTrainingSessionByIdQuery>(request);
                return Task.FromResult((TResponse)(object)_responseFactory());
            }

            public Task<object?> Send(object request, CancellationToken cancellationToken = default)
                => throw new NotSupportedException();

            public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default)
                where TRequest : IRequest
                => throw new NotSupportedException();

            public IAsyncEnumerable<TResponse> CreateStream<TResponse>(
                IStreamRequest<TResponse> request,
                CancellationToken cancellationToken = default)
                => throw new NotSupportedException();

            public IAsyncEnumerable<object?> CreateStream(
                object request,
                CancellationToken cancellationToken = default)
                => throw new NotSupportedException();
        }

        private sealed class FakeRepository(SesionEntrenamiento session) : ITrainingSessionRepository
        {
            public int SaveCount { get; private set; }

            public Task<SesionEntrenamiento?> GetByIdAndUserIdAsync(
                Guid sessionId,
                string userId,
                CancellationToken cancellationToken = default)
                => Task.FromResult<SesionEntrenamiento?>(
                    session.Id == sessionId && session.UsuarioId == userId ? session : null);

            public Task SaveChangesAsync(CancellationToken cancellationToken = default)
            {
                SaveCount++;
                return Task.CompletedTask;
            }

            public Task<bool> HasActiveSessionAsync(string userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<SesionEntrenamiento?> GetActiveByUserIdAsync(string userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<IReadOnlyCollection<TrainingSessionHistorySummaryDto>> GetHistoryByUserIdAsync(string userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<IReadOnlyCollection<DateTime>> GetCompletedSessionStartTimesByUserIdAsync(string userId, DateTime fromUtc, DateTime toUtcExclusive, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<SesionEntrenamiento?> GetByIdAndUserIdAsNoTrackingAsync(Guid sessionId, string userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<IReadOnlyCollection<ExerciseProgressEntryDto>> GetCompletedExerciseProgressByUserIdAsync(Guid exerciseId, string userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<IReadOnlyCollection<ExerciseProgressEntryDto>> GetCompletedExerciseProgressTrendByUserIdAsync(Guid exerciseId, string userId, DateTime? fromUtc, DateTime? toUtcExclusive, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<bool> HasCompletedExerciseProgressByUserIdAsync(Guid exerciseId, string userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<IReadOnlyCollection<ExerciseProgressHubSourceDto>> GetCompletedExerciseProgressHubByUserIdAsync(string userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<IReadOnlyCollection<ProgressExposure>> GetRecentCompletedExerciseExposuresByUserIdAsync(Guid exerciseId, string userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<IReadOnlyCollection<Entrenate.Application.Coach.Longitudinal.LongitudinalHistoricalExposure>> GetLongitudinalExerciseExposuresByUserIdAsync(Guid exerciseId, string userId, DateTime fromUtc, DateTime toUtcInclusive, int maxDistinctSessions, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<Entrenate.Application.Coach.Longitudinal.TrainingPatternHistoryQueryResult> GetCompletedSessionsForPatternAnalysisAsync(string userId, DateTime fromUtc, DateTime toUtcInclusive, int maxDistinctSessions, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task AddAsync(SesionEntrenamiento session, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<AdaptiveSessionPersistenceResult> ConfirmAdaptiveSessionAsync(SesionEntrenamiento session, SesionAdaptacion adaptation, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        }
    }
}
