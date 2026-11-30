using System.Reflection;
using Entrenate.Application.Coach.Evidence;
using Entrenate.Application.Coach.LiveCoach.PostSession;
using Entrenate.Application.Coach.Progress.Analysis;
using Entrenate.Application.Coach.Progress.Queries.GetCoachProgress;
using Entrenate.Application.Coach.Progress.Recommendations;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Domain.Entidades;
using Xunit;

namespace Entrenate.Application.UnitTests.Coach.Progress.Analysis
{
    public sealed class ProgressHistoricalEvidenceRegressionTests
    {
        private static readonly DateTime NowUtc = new(2026, 11, 29, 15, 0, 0, DateTimeKind.Utc);

        [Fact]
        public void Scenario01_HomogeneousPersistedSnapshots_RemainsComparableAndPreservesRecommendations()
        {
            var exerciseId = Guid.NewGuid();
            var latestSession = CreateSession(exerciseId, "Press banca", 4, 8, 10, 1, 2, NowUtc);
            var previousSession = CreateSession(exerciseId, "Press banca", 4, 8, 10, 1, 2, NowUtc.AddDays(-4));

            foreach (var session in new[] { previousSession, latestSession })
            {
                var ex = session.Ejercicios.Single();
                for (var set = 1; set <= 4; set++)
                {
                    ex.RegistrarOActualizarSerie(set, 100m, 10, 2, session.HoraInicio.AddMinutes(set * 3));
                }
                session.Completar(session.HoraInicio.AddMinutes(25));
            }

            var exposures = new[] { Project(latestSession), Project(previousSession) };
            var analysis = ProgressAnalyzer.Analyze(exerciseId, exposures);
            var recommendation = ProgressRecommendationEngine.Recommend(analysis);

            Assert.True(analysis.LatestExposure!.HasUniformPrescription);
            Assert.False(analysis.LatestExposure.HasMixedTargetProvenance);
            Assert.All(analysis.LatestExposure.EvaluatedSets, s =>
                Assert.Equal(HistoricalTargetProvenance.PersistedSetSnapshot, s.HistoricalTarget!.Provenance));
            Assert.Equal(2, analysis.ComparableExposureCount);
            Assert.Equal(ProgressDecision.IncreaseLoad, recommendation.Decision);
        }

        [Fact]
        public void Scenario02_BenchPress_MidSessionRepAdaptation_EvaluatesEachSetAgainstHistoricalTargetAndBlocksFalseComparison()
        {
            var exerciseId = Guid.NewGuid();
            var adaptedSession = CreateSession(exerciseId, "Press banca", 4, 8, 10, 1, 2, NowUtc);
            var bench = adaptedSession.Ejercicios.Single();

            bench.RegistrarOActualizarSerie(1, 100m, 7, 1, NowUtc.AddMinutes(5));
            bench.RegistrarOActualizarSerie(2, 100m, 7, 1, NowUtc.AddMinutes(8));

            adaptedSession.AdaptarPrescripcionPendiente(
                bench.Id,
                effectiveFromSetNumber: 3,
                previousRepMin: 8,
                previousRepMax: 10,
                previousRirMin: 1,
                previousRirMax: 2,
                newRepMin: 6,
                newRepMax: 8,
                newRirMin: 1,
                newRirMax: 2);

            bench.RegistrarOActualizarSerie(3, 100m, 7, 1, NowUtc.AddMinutes(11));
            bench.RegistrarOActualizarSerie(4, 100m, 8, 1, NowUtc.AddMinutes(14));
            adaptedSession.Completar(NowUtc.AddMinutes(20));

            // Previous homogeneous session with the adapted 6-8 prescription (overloaded)
            var previous6To8 = CreateSession(exerciseId, "Press banca", 4, 6, 8, 1, 2, NowUtc.AddDays(-4));
            var prevBench = previous6To8.Ejercicios.Single();
            for (var set = 1; set <= 4; set++)
            {
                prevBench.RegistrarOActualizarSerie(set, 100m, 5, 1, previous6To8.HoraInicio.AddMinutes(set * 3));
            }
            previous6To8.Completar(previous6To8.HoraInicio.AddMinutes(20));

            // Post-Session detects exactly 2 repetition deviations (sets 1 and 2)
            var postSession = PostSessionCoachSummaryEngine.Create(adaptedSession);
            Assert.Equal(2, postSession.UnderperformanceEvents);
            Assert.Equal(0, postSession.ExcessiveEffortEvents);

            // Progress Coach evaluates each set against its own persisted snapshot
            var adaptedExposure = Project(adaptedSession);
            var analyzed = ProgressExposureAnalyzer.Analyze(adaptedExposure);
            var sets = analyzed.EvaluatedSets.OrderBy(s => s.SetNumber).ToList();

            Assert.Equal(RepClassification.BelowRange, sets[0].RepClassification);
            Assert.Equal(RepClassification.BelowRange, sets[1].RepClassification);
            Assert.Equal(RepClassification.InRange, sets[2].RepClassification);
            Assert.Equal(RepClassification.TopRange, sets[3].RepClassification);
            Assert.Equal(8, sets[0].HistoricalTarget!.MinReps);
            Assert.Equal(10, sets[0].HistoricalTarget!.MaxReps);
            Assert.Equal(6, sets[2].HistoricalTarget!.MinReps);
            Assert.Equal(8, sets[2].HistoricalTarget!.MaxReps);
            Assert.True(analyzed.HasRepetitionOverload);
            Assert.True(analyzed.IsOverloaded);
            Assert.False(analyzed.HasUniformPrescription);

            // Must NOT be treated as comparable to the 4x6-8 session or trigger ReduceLoad/IncreaseLoad
            var analysis = ProgressAnalyzer.Analyze(exerciseId, [adaptedExposure, Project(previous6To8)]);
            var recommendation = ProgressRecommendationEngine.Recommend(analysis);

            Assert.Equal(0, analysis.ComparableExposureCount);
            Assert.True(analysis.PrescriptionChanged);
            Assert.NotEqual(ProgressDecision.ReduceLoad, recommendation.Decision);
            Assert.NotEqual(ProgressDecision.IncreaseLoad, recommendation.Decision);
            Assert.Equal(ProgressDecision.ReviewPerformance, recommendation.Decision);
        }

        [Fact]
        public void Scenario03_MidSessionRirAdaptation_EvaluatesEachSetAgainstHistoricalRirAndBlocksFalseComparison()
        {
            var exerciseId = Guid.NewGuid();
            var session = CreateSession(exerciseId, "Press banca", 4, 8, 10, 1, 2, NowUtc);
            var bench = session.Ejercicios.Single();

            // Sets 1-2 recorded under RIR 1-2 with RIR 0 (excessive effort)
            bench.RegistrarOActualizarSerie(1, 100m, 8, 0, NowUtc.AddMinutes(4));
            bench.RegistrarOActualizarSerie(2, 100m, 8, 0, NowUtc.AddMinutes(8));

            // Live Coach adapts pending RIR to 2-3 from set 3
            session.AdaptarPrescripcionPendiente(
                bench.Id,
                effectiveFromSetNumber: 3,
                previousRepMin: 8,
                previousRepMax: 10,
                previousRirMin: 1,
                previousRirMax: 2,
                newRepMin: 8,
                newRepMax: 10,
                newRirMin: 2,
                newRirMax: 3);

            // Sets 3-4 recorded under RIR 2-3 with RIR 2 (on target)
            bench.RegistrarOActualizarSerie(3, 100m, 8, 2, NowUtc.AddMinutes(12));
            bench.RegistrarOActualizarSerie(4, 100m, 8, 2, NowUtc.AddMinutes(16));
            session.Completar(NowUtc.AddMinutes(20));

            var postSession = PostSessionCoachSummaryEngine.Create(session);
            Assert.Equal(0, postSession.UnderperformanceEvents);
            Assert.Equal(2, postSession.ExcessiveEffortEvents);

            var analyzed = ProgressExposureAnalyzer.Analyze(Project(session));
            var sets = analyzed.EvaluatedSets.OrderBy(s => s.SetNumber).ToList();

            Assert.Equal(RirClassification.HarderThanTarget, sets[0].RirClassification);
            Assert.Equal(RirClassification.HarderThanTarget, sets[1].RirClassification);
            Assert.Equal(RirClassification.OnTarget, sets[2].RirClassification);
            Assert.Equal(RirClassification.OnTarget, sets[3].RirClassification);
            Assert.True(analyzed.HasRirOverload);
            Assert.True(analyzed.IsOverloaded);
            Assert.False(analyzed.HasUniformPrescription);

            var analysis = ProgressAnalyzer.Analyze(exerciseId, [Project(session)]);
            Assert.Equal(0, analysis.ComparableExposureCount);
            Assert.True(analysis.PrescriptionChanged);
        }

        [Fact]
        public void Scenario04_MultipleHistoricalSnapshotsInSameExposure_EvaluatesEachIndividually()
        {
            var exerciseId = Guid.NewGuid();
            var exposure = new ProgressExposure(
                Guid.NewGuid(),
                Guid.NewGuid(),
                exerciseId,
                NowUtc,
                new ProgressPrescriptionSnapshot(3, 6, 8, 2, 3, 120),
                [
                    new ProgressCompletedSet(1, 90m, 9, 1, 10, 12, 1, 2), // BelowRange (9 < 10)
                    new ProgressCompletedSet(2, 90m, 9, 1, 8, 10, 1, 2),  // InRange (8 <= 9 < 10)
                    new ProgressCompletedSet(3, 90m, 8, 2, 6, 8, 2, 3)    // TopRange (8 >= 8)
                ]);

            var analyzed = ProgressExposureAnalyzer.Analyze(exposure);
            var sets = analyzed.EvaluatedSets.OrderBy(s => s.SetNumber).ToList();

            Assert.Equal(RepClassification.BelowRange, sets[0].RepClassification);
            Assert.Equal(RepClassification.InRange, sets[1].RepClassification);
            Assert.Equal(RepClassification.TopRange, sets[2].RepClassification);
            Assert.False(analyzed.HasUniformPrescription);
            Assert.False(analyzed.IsTopMastery);
        }

        [Fact]
        public void Scenario05_LegacySetsWithoutSnapshot_UsesExerciseSessionFallbackAndRemainsComparable()
        {
            var exerciseId = Guid.NewGuid();
            var latest = new ProgressExposure(
                Guid.NewGuid(),
                Guid.NewGuid(),
                exerciseId,
                NowUtc,
                new ProgressPrescriptionSnapshot(2, 8, 10, 1, 2, 120),
                [
                    new ProgressCompletedSet(1, 80m, 10, 2),
                    new ProgressCompletedSet(2, 80m, 10, 2)
                ]);
            var previous = new ProgressExposure(
                Guid.NewGuid(),
                Guid.NewGuid(),
                exerciseId,
                NowUtc.AddDays(-3),
                new ProgressPrescriptionSnapshot(2, 8, 10, 1, 2, 120),
                [
                    new ProgressCompletedSet(1, 80m, 10, 2),
                    new ProgressCompletedSet(2, 80m, 10, 2)
                ]);

            var analysis = ProgressAnalyzer.Analyze(exerciseId, [latest, previous]);

            Assert.True(analysis.LatestExposure!.HasUniformPrescription);
            Assert.False(analysis.LatestExposure.HasMixedTargetProvenance);
            Assert.All(analysis.LatestExposure.EvaluatedSets, s =>
                Assert.Equal(HistoricalTargetProvenance.ExerciseSessionFallback, s.HistoricalTarget!.Provenance));
            Assert.Equal(2, analysis.ComparableExposureCount);
        }

        [Fact]
        public void Scenario06_PartiallyAvailableSnapshots_FlagsMixedProvenanceAndBlocksLoadComparison()
        {
            var exerciseId = Guid.NewGuid();
            var mixedProvenance = new ProgressExposure(
                Guid.NewGuid(),
                Guid.NewGuid(),
                exerciseId,
                NowUtc,
                new ProgressPrescriptionSnapshot(2, 8, 10, 1, 2, 120),
                [
                    new ProgressCompletedSet(1, 80m, 10, 2, 8, 10, 1, 2), // PersistedSetSnapshot
                    new ProgressCompletedSet(2, 80m, 10, 2)               // ExerciseSessionFallback
                ]);
            var previous = new ProgressExposure(
                Guid.NewGuid(),
                Guid.NewGuid(),
                exerciseId,
                NowUtc.AddDays(-3),
                new ProgressPrescriptionSnapshot(2, 8, 10, 1, 2, 120),
                [
                    new ProgressCompletedSet(1, 80m, 10, 2, 8, 10, 1, 2),
                    new ProgressCompletedSet(2, 80m, 10, 2, 8, 10, 1, 2)
                ]);

            var analysis = ProgressAnalyzer.Analyze(exerciseId, [mixedProvenance, previous]);
            var recommendation = ProgressRecommendationEngine.Recommend(analysis);

            Assert.True(analysis.LatestExposure!.HasMixedTargetProvenance);
            Assert.False(analysis.LatestExposure.HasReliableComparablePrescription);
            Assert.Equal(0, analysis.ComparableExposureCount);
            Assert.NotEqual(ProgressDecision.IncreaseLoad, recommendation.Decision);
            Assert.NotEqual(ProgressDecision.ReduceLoad, recommendation.Decision);
        }

        [Fact]
        public void Scenario07_UnknownRir_IsNeverTreatedAsZeroOrHarderThanTarget()
        {
            var evidence = HistoricalSetEvidenceEvaluator.Evaluate(new HistoricalSetEvidenceInput(
                Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), NowUtc, Guid.NewGuid(),
                SetNumber: 1, Weight: 100m, Repetitions: 9, Rir: null,
                IsCompleted: true, RecordedAtUtc: NowUtc, PlannedSets: 3,
                SnapshotMinReps: 8, SnapshotMaxReps: 10, SnapshotMinRir: 1, SnapshotMaxRir: 2,
                ExerciseMinReps: 8, ExerciseMaxReps: 10, ExerciseMinRir: 1, ExerciseMaxRir: 2));

            Assert.True(evidence.IsValidSet);
            Assert.True(evidence.IsEvaluable);
            Assert.Equal(HistoricalRepetitionEvaluation.WithinTarget, evidence.RepetitionEvaluation);
            Assert.Equal(HistoricalEffortEvaluation.NotEvaluable, evidence.EffortEvaluation);
            Assert.Equal(0, evidence.RirShortfall);
            Assert.False(evidence.HasExcessiveEffort);
        }

        [Fact]
        public void Scenario08_ExtraSetWithoutRecordedSnapshot_HasUnavailableTargetAndIsNotEvaluable()
        {
            var evidence = HistoricalSetEvidenceEvaluator.Evaluate(new HistoricalSetEvidenceInput(
                Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), NowUtc, Guid.NewGuid(),
                SetNumber: 5, Weight: 80m, Repetitions: 5, Rir: 0,
                IsCompleted: true, RecordedAtUtc: NowUtc, PlannedSets: 4,
                SnapshotMinReps: null, SnapshotMaxReps: null, SnapshotMinRir: null, SnapshotMaxRir: null,
                ExerciseMinReps: 8, ExerciseMaxReps: 10, ExerciseMinRir: 1, ExerciseMaxRir: 2));

            Assert.False(evidence.IsPlannedSet);
            Assert.True(evidence.IsValidSet);
            Assert.Equal(HistoricalTargetProvenance.Unavailable, evidence.Target.Provenance);
            Assert.False(evidence.IsEvaluable);
            Assert.Equal(HistoricalRepetitionEvaluation.NotEvaluable, evidence.RepetitionEvaluation);
            Assert.Equal(HistoricalEffortEvaluation.NotEvaluable, evidence.EffortEvaluation);
        }

        [Fact]
        public void Scenario09_IncompleteOrInvalidSets_AreExcludedFromEvaluation()
        {
            var invalid = HistoricalSetEvidenceEvaluator.Evaluate(new HistoricalSetEvidenceInput(
                Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), NowUtc, Guid.NewGuid(),
                SetNumber: 1, Weight: 80m, Repetitions: 0, Rir: 1,
                IsCompleted: false, RecordedAtUtc: default(DateTime), PlannedSets: 3,
                SnapshotMinReps: 8, SnapshotMaxReps: 10, SnapshotMinRir: 1, SnapshotMaxRir: 2,
                ExerciseMinReps: 8, ExerciseMaxReps: 10, ExerciseMinRir: 1, ExerciseMaxRir: 2));

            Assert.False(invalid.IsValidSet);
            Assert.False(invalid.IsEvaluable);

            var exposure = new ProgressExposure(
                Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), NowUtc,
                new ProgressPrescriptionSnapshot(2, 8, 10, 1, 2, 120),
                [
                    new ProgressCompletedSet(1, 80m, 9, 2, 8, 10, 1, 2),
                    new ProgressCompletedSet(2, 80m, 0, 2, 8, 10, 1, 2) // invalid reps = 0
                ]);

            var analyzed = ProgressExposureAnalyzer.Analyze(exposure);
            Assert.Equal(1, analyzed.CompletedPlannedSets);
            Assert.Equal(ExposureCompleteness.Partial, analyzed.Completeness);
        }

        [Fact]
        public void Scenario10_OmittedExercise_PreservesCompletedWorkAndDoesNotCountOmissionAsFailure()
        {
            var exerciseId = Guid.NewGuid();
            var session = CreateSession(exerciseId, "Press banca", 3, 8, 10, 1, 2, NowUtc);
            var bench = session.Ejercicios.Single();
            bench.RegistrarOActualizarSerie(1, 80m, 9, 2, NowUtc.AddMinutes(5));
            session.OmitirEjercicio(bench.Id);
            session.Completar(NowUtc.AddMinutes(10));

            var postSession = PostSessionCoachSummaryEngine.Create(session);
            Assert.Equal(1, postSession.OmittedExercises);
            Assert.Equal(1, postSession.CompletedSets);
            Assert.Equal(0, postSession.UnderperformanceEvents);
            Assert.Equal(0, postSession.ExcessiveEffortEvents);

            // Work completed before omission remains in history as a partial exposure
            var analyzed = ProgressExposureAnalyzer.Analyze(Project(session));
            Assert.Equal(1, analyzed.CompletedPlannedSets);
            Assert.Equal(ExposureCompleteness.Partial, analyzed.Completeness);
            Assert.False(analyzed.IsOverloaded);
        }

        [Fact]
        public void Scenario11_ZeroLoadBodyweightExercise_NeverTriggersExternalLoadRecommendation()
        {
            var exerciseId = Guid.NewGuid();
            var latest = new ProgressExposure(
                Guid.NewGuid(), Guid.NewGuid(), exerciseId, NowUtc,
                new ProgressPrescriptionSnapshot(3, 10, 12, 1, 2, 90),
                [
                    new ProgressCompletedSet(1, 0m, 12, 2, 10, 12, 1, 2),
                    new ProgressCompletedSet(2, 0m, 12, 2, 10, 12, 1, 2),
                    new ProgressCompletedSet(3, 0m, 12, 2, 10, 12, 1, 2)
                ]);
            var previous = new ProgressExposure(
                Guid.NewGuid(), Guid.NewGuid(), exerciseId, NowUtc.AddDays(-2),
                new ProgressPrescriptionSnapshot(3, 10, 12, 1, 2, 90),
                [
                    new ProgressCompletedSet(1, 0m, 12, 2, 10, 12, 1, 2),
                    new ProgressCompletedSet(2, 0m, 12, 2, 10, 12, 1, 2),
                    new ProgressCompletedSet(3, 0m, 12, 2, 10, 12, 1, 2)
                ]);

            var analysis = ProgressAnalyzer.Analyze(exerciseId, [latest, previous]);
            var recommendation = ProgressRecommendationEngine.Recommend(analysis);

            Assert.Equal(LoadClassification.ZeroLoad, analysis.LatestExposure!.LoadClassification);
            Assert.Equal(0, analysis.ComparableExposureCount);
            Assert.NotEqual(ProgressDecision.IncreaseLoad, recommendation.Decision);
            Assert.NotEqual(ProgressDecision.ReduceLoad, recommendation.Decision);
        }

        [Fact]
        public void Scenario12_NonComparableHeterogeneousTopRangeExposure_NeverRecommendsIncreaseLoad()
        {
            var exerciseId = Guid.NewGuid();
            // Latest has adapted reps (set 1: 10 of 8-10, set 2: 8 of 6-8) -> both reached upper rep target,
            // but prescription is heterogeneous so must NOT be comparable or trigger IncreaseLoad
            var heterogeneous = new ProgressExposure(
                Guid.NewGuid(), Guid.NewGuid(), exerciseId, NowUtc,
                new ProgressPrescriptionSnapshot(2, 6, 8, 1, 2, 120),
                [
                    new ProgressCompletedSet(1, 100m, 10, 2, 8, 10, 1, 2),
                    new ProgressCompletedSet(2, 100m, 8, 2, 6, 8, 1, 2)
                ]);
            var previous = new ProgressExposure(
                Guid.NewGuid(), Guid.NewGuid(), exerciseId, NowUtc.AddDays(-3),
                new ProgressPrescriptionSnapshot(2, 6, 8, 1, 2, 120),
                [
                    new ProgressCompletedSet(1, 100m, 8, 2, 6, 8, 1, 2),
                    new ProgressCompletedSet(2, 100m, 8, 2, 6, 8, 1, 2)
                ]);

            var analysis = ProgressAnalyzer.Analyze(exerciseId, [heterogeneous, previous]);
            var recommendation = ProgressRecommendationEngine.Recommend(analysis);

            Assert.False(analysis.LatestExposure!.IsTopMastery);
            Assert.Equal(0, analysis.ComparableExposureCount);
            Assert.NotEqual(ProgressDecision.IncreaseLoad, recommendation.Decision);
            Assert.Equal(ProgressDecision.Maintain, recommendation.Decision);
        }

        [Fact]
        public void Scenario13_MultipleExposuresInSameSession_DoNotCountAsDistinctComparableSessions()
        {
            var exerciseId = Guid.NewGuid();
            var sharedSessionId = Guid.NewGuid();
            var first = new ProgressExposure(
                Guid.NewGuid(), sharedSessionId, exerciseId, NowUtc,
                new ProgressPrescriptionSnapshot(2, 8, 10, 1, 2, 120),
                [
                    new ProgressCompletedSet(1, 80m, 10, 2, 8, 10, 1, 2),
                    new ProgressCompletedSet(2, 80m, 10, 2, 8, 10, 1, 2)
                ]);
            var secondSameSession = new ProgressExposure(
                Guid.NewGuid(), sharedSessionId, exerciseId, NowUtc,
                new ProgressPrescriptionSnapshot(2, 8, 10, 1, 2, 120),
                [
                    new ProgressCompletedSet(1, 80m, 10, 2, 8, 10, 1, 2),
                    new ProgressCompletedSet(2, 80m, 10, 2, 8, 10, 1, 2)
                ]);

            var analysis = ProgressAnalyzer.Analyze(exerciseId, [first, secondSameSession]);
            var recommendation = ProgressRecommendationEngine.Recommend(analysis);

            Assert.Equal(2, analysis.ValidExposureCount);
            Assert.Equal(1, analysis.DistinctSessionCount);
            Assert.Equal(1, analysis.ComparableExposureCount);
            Assert.NotEqual(ProgressDecision.IncreaseLoad, recommendation.Decision);
        }

        [Fact]
        public void Scenario14_SubsequentRoutineEdit_DoesNotAlterHistoricalEvidence()
        {
            var exerciseId = Guid.NewGuid();
            var routine = new Rutina("user-1", "Upper/Lower", null);
            var day = routine.AgregarDia("Upper A", null, 1);
            var routineExercise = day.AgregarEjercicio(
                ejercicioId: exerciseId,
                cantidadSeries: 3,
                repeticionesMinimas: 8,
                repeticionesMaximas: 10,
                rirObjetivoMinimo: 1,
                rirObjetivoMaximo: 2,
                descansoSegundos: 120,
                orden: 1,
                notas: null);

            var session = new SesionEntrenamiento(
                "user-1",
                Guid.NewGuid(),
                NowUtc,
                [routineExercise]);

            var exerciseSession = session.Ejercicios.Single();
            AttachExercise(exerciseSession, exerciseId, "Press banca");
            exerciseSession.RegistrarOActualizarSerie(1, 100m, 9, 2, NowUtc.AddMinutes(3));
            exerciseSession.RegistrarOActualizarSerie(2, 100m, 9, 2, NowUtc.AddMinutes(6));
            exerciseSession.RegistrarOActualizarSerie(3, 100m, 9, 2, NowUtc.AddMinutes(9));
            session.Completar(NowUtc.AddMinutes(15));

            // Edit the routine AFTER the session was completed (e.g. changed to 12-15 reps)
            routineExercise.Actualizar(
                ejercicioId: exerciseId,
                cantidadSeries: 4,
                repeticionesMinimas: 12,
                repeticionesMaximas: 15,
                rirObjetivoMinimo: 2,
                rirObjetivoMaximo: 3,
                descansoSegundos: 90,
                orden: 1,
                notas: "Updated routine");

            var postSession = PostSessionCoachSummaryEngine.Create(session);
            var analyzed = ProgressExposureAnalyzer.Analyze(Project(session));

            Assert.Equal(0, postSession.UnderperformanceEvents);
            Assert.All(analyzed.EvaluatedSets, s =>
            {
                Assert.Equal(8, s.HistoricalTarget!.MinReps);
                Assert.Equal(10, s.HistoricalTarget!.MaxReps);
                Assert.Equal(RepClassification.InRange, s.RepClassification);
            });
        }

        [Fact]
        public void Scenario15_ProgressAndPostSession_InterpretDeviationsCoherently()
        {
            var exerciseId = Guid.NewGuid();
            var session = CreateSession(exerciseId, "Sentadilla", 3, 6, 8, 1, 2, NowUtc);
            var squat = session.Ejercicios.Single();

            squat.RegistrarOActualizarSerie(1, 120m, 5, 0, NowUtc.AddMinutes(5)); // below reps + harder RIR
            squat.RegistrarOActualizarSerie(2, 120m, 7, 1, NowUtc.AddMinutes(10)); // in range + on target
            squat.RegistrarOActualizarSerie(3, 120m, 9, 3, NowUtc.AddMinutes(15)); // above reps + easier RIR
            session.Completar(NowUtc.AddMinutes(20));

            var postSession = PostSessionCoachSummaryEngine.Create(session);
            var progress = ProgressExposureAnalyzer.Analyze(Project(session));

            Assert.Equal(1, postSession.UnderperformanceEvents);
            Assert.Equal(1, postSession.ExcessiveEffortEvents);
            Assert.Equal(1, progress.EvaluatedSets.Count(s => s.RepClassification == RepClassification.BelowRange));
            Assert.Equal(1, progress.EvaluatedSets.Count(s => s.RirClassification == RirClassification.HarderThanTarget));
            Assert.Equal(1, progress.EvaluatedSets.Count(s => s.RepClassification == RepClassification.TopRange));
        }

        [Fact]
        public async Task Scenario16_GetCoachProgressQueryHandler_ScopesExposuresStrictlyToAuthenticatedUser()
        {
            var exerciseId = Guid.NewGuid();
            var userA = "user-a";
            var userB = "user-b";

            var exposureA = new ProgressExposure(
                Guid.NewGuid(), Guid.NewGuid(), exerciseId, NowUtc,
                new ProgressPrescriptionSnapshot(2, 8, 10, 1, 2, 120),
                [
                    new ProgressCompletedSet(1, 80m, 9, 2, 8, 10, 1, 2),
                    new ProgressCompletedSet(2, 80m, 9, 2, 8, 10, 1, 2)
                ]);

            var exposureB = new ProgressExposure(
                Guid.NewGuid(), Guid.NewGuid(), exerciseId, NowUtc,
                new ProgressPrescriptionSnapshot(2, 8, 10, 1, 2, 120),
                [
                    new ProgressCompletedSet(1, 140m, 6, 0, 8, 10, 1, 2),
                    new ProgressCompletedSet(2, 140m, 6, 0, 8, 10, 1, 2)
                ]);

            var handler = new GetCoachProgressQueryHandler(
                new StubCurrentUserService(userA),
                new StubExerciseRepository(new Ejercicio { Id = exerciseId, Nombre = "Press banca", GrupoMuscularPrincipal = "Pecho", Activo = true }),
                new StubTrainingSessionRepository(new Dictionary<string, IReadOnlyCollection<ProgressExposure>>
                {
                    [userA] = [exposureA],
                    [userB] = [exposureB]
                }));

            var result = await handler.Handle(new GetCoachProgressQuery(exerciseId), CancellationToken.None);

            Assert.Equal(1, result.Analysis.ValidExposureCount);
            Assert.Equal(80m, result.Analysis.LatestExposure!.ReferenceLoad);
            Assert.False(result.Analysis.LatestExposure.IsOverloaded);
        }

        private static SesionEntrenamiento CreateSession(
            Guid exerciseId,
            string exerciseName,
            int plannedSets,
            int minReps,
            int maxReps,
            int minRir,
            int maxRir,
            DateTime startedAtUtc)
        {
            var exerciseSession = new EjercicioSesion(
                exerciseId,
                orden: 1,
                seriesObjetivo: plannedSets,
                repeticionesMinimasObjetivo: minReps,
                repeticionesMaximasObjetivo: maxReps,
                rirObjetivoMinimo: minRir,
                rirObjetivoMaximo: maxRir,
                descansoObjetivoSegundos: 120);

            AttachExercise(exerciseSession, exerciseId, exerciseName);

            return new SesionEntrenamiento(
                "user-1",
                Guid.NewGuid(),
                startedAtUtc,
                [exerciseSession]);
        }

        private static void AttachExercise(EjercicioSesion exerciseSession, Guid exerciseId, string name)
        {
            var ejercicio = new Ejercicio
            {
                Id = exerciseId,
                Nombre = name,
                GrupoMuscularPrincipal = "Pecho",
                Activo = true
            };

            typeof(EjercicioSesion)
                .GetProperty(nameof(EjercicioSesion.Ejercicio), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
                .SetValue(exerciseSession, ejercicio);
        }

        private static ProgressExposure Project(SesionEntrenamiento session)
        {
            var ex = session.Ejercicios.Single();
            return new ProgressExposure(
                ex.Id,
                session.Id,
                ex.EjercicioId,
                session.HoraInicio,
                new ProgressPrescriptionSnapshot(
                    ex.SeriesObjetivo,
                    ex.RepeticionesMinimasObjetivo,
                    ex.RepeticionesMaximasObjetivo,
                    ex.RirObjetivoMinimo,
                    ex.RirObjetivoMaximo,
                    ex.DescansoObjetivoSegundos),
                ex.Series
                    .Where(s => s.EstaRealmenteCompletada())
                    .OrderBy(s => s.NumeroSerie)
                    .Select(s => new ProgressCompletedSet(
                        s.NumeroSerie,
                        s.Peso,
                        s.Repeticiones,
                        s.Rir,
                        s.RepeticionesObjetivoMinimas,
                        s.RepeticionesObjetivoMaximas,
                        s.RirObjetivoMinimo,
                        s.RirObjetivoMaximo))
                    .ToList());
        }

        private sealed class StubCurrentUserService(string userId) : ICurrentUserService
        {
            public string? UserId => userId;
        }

        private sealed class StubExerciseRepository(Ejercicio exercise) : IExerciseRepository
        {
            public Task<IReadOnlyCollection<Ejercicio>> GetActiveAsync(CancellationToken cancellationToken = default)
                => Task.FromResult<IReadOnlyCollection<Ejercicio>>([exercise]);

            public Task<Ejercicio?> GetActiveByIdAsync(Guid id, CancellationToken cancellationToken = default)
                => Task.FromResult<Ejercicio?>(id == exercise.Id ? exercise : null);

            public Task<Ejercicio?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
                => Task.FromResult<Ejercicio?>(id == exercise.Id ? exercise : null);

            public Task<IReadOnlyCollection<Guid>> GetValidActiveIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
                => Task.FromResult<IReadOnlyCollection<Guid>>(ids.Contains(exercise.Id) ? [exercise.Id] : []);
        }

        private sealed class StubTrainingSessionRepository(
            IReadOnlyDictionary<string, IReadOnlyCollection<ProgressExposure>> exposuresByUser)
            : ITrainingSessionRepository
        {
            public Task<IReadOnlyCollection<ProgressExposure>> GetRecentCompletedExerciseExposuresByUserIdAsync(
                Guid exerciseId,
                string userId,
                CancellationToken cancellationToken = default)
                => Task.FromResult(exposuresByUser.TryGetValue(userId, out var items)
                    ? items
                    : (IReadOnlyCollection<ProgressExposure>)[]);

            public Task<IReadOnlyCollection<Entrenate.Application.Coach.Longitudinal.LongitudinalHistoricalExposure>> GetLongitudinalExerciseExposuresByUserIdAsync(Guid exerciseId, string userId, DateTime fromUtc, DateTime toUtcInclusive, int maxDistinctSessions, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<Entrenate.Application.Coach.Longitudinal.TrainingPatternHistoryQueryResult> GetCompletedSessionsForPatternAnalysisAsync(string userId, DateTime fromUtc, DateTime toUtcInclusive, int maxDistinctSessions, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<bool> HasActiveSessionAsync(string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<SesionEntrenamiento?> GetActiveByUserIdAsync(string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<SesionEntrenamiento?> GetByIdAndUserIdAsync(Guid sessionId, string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<IReadOnlyCollection<Entrenate.Application.TrainingSessions.DTOs.TrainingSessionHistorySummaryDto>> GetHistoryByUserIdAsync(string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<IReadOnlyCollection<DateTime>> GetCompletedSessionStartTimesByUserIdAsync(string userId, DateTime fromUtc, DateTime toUtcExclusive, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<SesionEntrenamiento?> GetByIdAndUserIdAsNoTrackingAsync(Guid sessionId, string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<IReadOnlyCollection<Entrenate.Application.Progress.DTOs.ExerciseProgressEntryDto>> GetCompletedExerciseProgressByUserIdAsync(Guid exerciseId, string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<IReadOnlyCollection<Entrenate.Application.Progress.DTOs.ExerciseProgressEntryDto>> GetCompletedExerciseProgressTrendByUserIdAsync(Guid exerciseId, string userId, DateTime? fromUtc, DateTime? toUtcExclusive, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<bool> HasCompletedExerciseProgressByUserIdAsync(Guid exerciseId, string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<IReadOnlyCollection<Entrenate.Application.Progress.DTOs.ExerciseProgressHubSourceDto>> GetCompletedExerciseProgressHubByUserIdAsync(string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task AddAsync(SesionEntrenamiento session, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<Entrenate.Application.Coach.AdaptiveTraining.DTOs.AdaptiveSessionPersistenceResult> ConfirmAdaptiveSessionAsync(SesionEntrenamiento session, SesionAdaptacion adaptation, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task SaveChangesAsync(CancellationToken cancellationToken = default) => throw new NotImplementedException();
        }
    }
}
