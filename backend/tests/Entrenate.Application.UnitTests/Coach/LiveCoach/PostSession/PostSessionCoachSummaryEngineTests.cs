using System.Reflection;
using Entrenate.Application.Coach.LiveCoach.PostSession;
using Entrenate.Domain.Entidades;
using Entrenate.Domain.Enums;
using Xunit;

namespace Entrenate.Application.UnitTests.Coach.LiveCoach.PostSession
{
    public sealed class PostSessionCoachSummaryEngineTests
    {
        private static readonly DateTime NowUtc = new(2026, 11, 21, 18, 0, 0, DateTimeKind.Utc);

        [Fact]
        public void Create_AllCompletedWithinTargets_ReportsNoIncidentsAndPositiveWork()
        {
            var session = CreateSession(("Press", 2), ("Remo", 2));
            foreach (var exercise in session.Ejercicios)
            {
                Register(exercise, 1, 80, 9, 2);
                Register(exercise, 2, 80, 8, 1);
            }
            Complete(session);

            var summary = PostSessionCoachSummaryEngine.Create(session);

            Assert.Equal(2, summary.CompletedExercises);
            Assert.Equal(4, summary.CompletedSets);
            Assert.Equal(0, summary.UnderperformanceEvents);
            Assert.Equal(0, summary.ExcessiveEffortEvents);
            Assert.Contains(summary.NotableObservations, item => item.Contains("No hubo desvíos"));
            Assert.Contains("Press", PostSessionCoachAnswerResolver.Resolve(summary, "¿Qué salió bien?"));
        }

        [Fact]
        public void Create_OmittedExercise_IsReportedSeparatelyNotAsFailure()
        {
            var session = CreateSession(("Press", 2), ("Remo", 2));
            Register(session.Ejercicios.First(), 1, 80, 9, 2);
            Register(session.Ejercicios.First(), 2, 80, 9, 2);
            Register(session.Ejercicios.Last(), 1, 80, 4, 0);
            session.OmitirEjercicio(session.Ejercicios.Last().Id);
            Complete(session);

            var summary = PostSessionCoachSummaryEngine.Create(session);

            Assert.Equal(1, summary.CompletedExercises);
            Assert.Equal(1, summary.OmittedExercises);
            Assert.Equal(0, summary.UnderperformanceEvents);
            Assert.Equal(0, summary.ExcessiveEffortEvents);
            Assert.Equal(3, summary.CompletedSets);
            Assert.DoesNotContain("Remo", PostSessionCoachAnswerResolver.Resolve(summary, "¿Dónde rendí peor?"));
        }

        [Fact]
        public void Create_UsesHistoricalTargetsForMissesEffortWorstAndNextTime()
        {
            var session = CreateSession(("Press", 3), ("Remo", 2));
            var press = session.Ejercicios.First();
            Register(press, 1, 100, 6, 0);
            Register(press, 2, 100, 7, 0);
            session.AdaptarPrescripcionPendiente(press.Id, 3, 8, 10, 1, 2, 6, 8, 1, 2);
            Register(press, 3, 90, 6, 1);
            var remo = session.Ejercicios.Last();
            Register(remo, 1, 70, 10, 2);
            Register(remo, 2, 70, 9, 2);
            Complete(session);

            var summary = PostSessionCoachSummaryEngine.Create(session);

            Assert.Equal(2, summary.UnderperformanceEvents);
            Assert.Equal(2, summary.ExcessiveEffortEvents);
            Assert.Equal(2, summary.Exercises.First().AffectedSets);
            Assert.Equal(2, summary.Exercises.First().MaxRepetitionShortfall);
            Assert.Contains("desvíos repetidos en un ejercicio", Assert.Single(summary.NotableObservations));
            Assert.Contains("Press", PostSessionCoachAnswerResolver.Resolve(summary, "¿Dónde rendí peor?"));
            Assert.Contains("próxima", PostSessionCoachAnswerResolver.Resolve(summary, "¿Qué debería mirar la próxima vez?"));
        }

        [Fact]
        public void Create_IsolatedMissWithMissingRir_DoesNotInferEffort()
        {
            var session = CreateSession(("Press", 1));
            Register(session.Ejercicios.Single(), 1, 100, 7, null);
            Complete(session);

            var summary = PostSessionCoachSummaryEngine.Create(session);

            Assert.Contains("desvío aislado", Assert.Single(summary.NotableObservations));
            Assert.Equal(1, summary.UnderperformanceEvents);
            Assert.Equal(0, summary.ExcessiveEffortEvents);
            Assert.DoesNotContain("RIR", PostSessionCoachAnswerResolver.Resolve(summary, "¿Dónde rendí peor?"));
        }

        [Fact]
        public void Create_AcrossExercises_HighlightsUpToThreeByProportionMagnitudeAndName()
        {
            var session = CreateSession(("Press", 3), ("Remo", 2), ("Jalón", 2), ("Curl", 2), ("Prensa", 1));
            var exercises = session.Ejercicios.ToArray();
            foreach (var exercise in exercises.Take(4))
            {
                var reps = exercise == exercises[1] ? 4 : 7;
                Register(exercise, 1, 80, reps, null);
                Register(exercise, 2, 80, reps, null);
            }
            Register(exercises[0], 3, 80, 8, null);
            Register(exercises[4], 1, 80, 9, null);
            Complete(session);

            var summary = PostSessionCoachSummaryEngine.Create(session);
            var overview = PostSessionCoachAnswerResolver.Resolve(summary, "¿Cómo me fue hoy?");
            var positive = PostSessionCoachAnswerResolver.Resolve(summary, "¿Qué salió bien?");
            var worst = PostSessionCoachAnswerResolver.Resolve(summary, "¿Dónde rendí peor?");
            var next = PostSessionCoachAnswerResolver.Resolve(summary, "¿Qué debería mirar la próxima vez?");

            var observation = Assert.Single(summary.NotableObservations);
            Assert.Contains("desvíos en 4 ejercicios", observation);
            Assert.Contains("Remo, Curl, Jalón", observation);
            Assert.DoesNotContain("Press", observation);
            Assert.Contains("8 de 10 evaluadas", overview);
            Assert.Contains("Prensa (1)", positive);
            Assert.Contains("faltante máximo de 4", worst);
            Assert.Contains("2 de 2 series afectadas", worst);
            Assert.Contains("vuelven a aparecer en varios ejercicios", next);
        }

        [Fact]
        public void Create_EqualRepsAndProportion_RanksByRecordedRirShortfall()
        {
            var session = CreateSession(("Curl", 1), ("Jalón", 1));
            var curl = session.Ejercicios.First();
            var jalon = session.Ejercicios.Last();
            curl.RegistrarOActualizarSerie(1, 80, 8, 0, NowUtc);
            // Create a historical target of RIR 2 for the second exercise.
            session.AdaptarPrescripcionPendiente(jalon.Id, 1, 8, 10, 1, 2, 8, 10, 2, 3);
            jalon.RegistrarOActualizarSerie(1, 80, 8, 0, NowUtc);
            Complete(session);

            var summary = PostSessionCoachSummaryEngine.Create(session);

            Assert.Equal(0, summary.UnderperformanceEvents);
            Assert.Equal(2, summary.ExcessiveEffortEvents);
            Assert.Contains("Jalón, Curl", Assert.Single(summary.NotableObservations));
        }

        [Fact]
        public void Create_ExtraSetWithSnapshot_IsEvaluatedWithoutChangingExerciseCompletion()
        {
            var session = CreateSession(("Press", 1));
            Register(session.Ejercicios.Single(), 2, 80, 7, null);
            Complete(session);

            var summary = PostSessionCoachSummaryEngine.Create(session);

            Assert.Equal(0, summary.CompletedExercises);
            var exercise = Assert.Single(summary.Exercises);
            Assert.Equal(1, exercise.AssessedSets);
            Assert.Equal(1, exercise.AffectedSets);
        }

        [Fact]
        public void Create_ReturnsBestSetsByVolumeWeightAndRepetitions()
        {
            var session = CreateSession(("Press", 2));
            Register(session.Ejercicios.Single(), 1, 100, 8, 1);
            Register(session.Ejercicios.Single(), 2, 80, 12, 2);
            Complete(session);

            var summary = PostSessionCoachSummaryEngine.Create(session);

            Assert.Equal(3, summary.BestSets.Count);
            Assert.Equal(960, summary.BestSets.Single(item => item.Criterion == "Volume").Volume);
            Assert.Contains("80 kg por 12", PostSessionCoachAnswerResolver.Resolve(summary, "¿Cuál fue mi mejor serie?"));
        }

        [Fact]
        public void Create_OnlyCountsAppliedAdaptationsAndDescribesPrescriptionAudit()
        {
            var session = CreateSession(("Hip Thrust", 4));
            Register(session.Ejercicios.Single(), 1, 100, 6, 0);
            Register(session.Ejercicios.Single(), 2, 100, 6, 0);
            session.RegistrarAdaptacionLiveCoach(TipoAdaptacionLiveCoach.Prescripcion, NowUtc,
                session.Ejercicios.Single().Id, 3, 8, 10, 6, 8, 1, 2, 1, 2);
            Complete(session);

            var summary = PostSessionCoachSummaryEngine.Create(session);

            var adaptation = Assert.Single(summary.AdaptationsApplied);
            Assert.Equal("PrescriptionAdaptation", adaptation.Type);
            Assert.Contains("desde la serie 3", adaptation.Detail);
            Assert.Contains("Se aplicó 1 ajuste", PostSessionCoachAnswerResolver.Resolve(summary, "¿Qué adaptaciones hicimos?"));
        }

        [Fact]
        public void Create_NoAuditMeansCancelledProposalDoesNotCount()
        {
            var session = CreateSession(("Press", 1));
            Register(session.Ejercicios.Single(), 1, 80, 8, 1);
            Complete(session);

            var summary = PostSessionCoachSummaryEngine.Create(session);

            Assert.Empty(summary.AdaptationsApplied);
            Assert.Equal("No se aplicaron adaptaciones durante esta sesión.",
                PostSessionCoachAnswerResolver.Resolve(summary, "¿Qué adaptaciones hicimos?"));
        }

        [Fact]
        public void Resolve_RepsMetWithRirZeroBelowTarget_DistinguishesEffortFromPoorPerformance()
        {
            var session = CreateCustomSession(("Press banca", 2, 6, 12, 3, 4));
            var press = session.Ejercicios.Single();
            Register(press, 1, 100, 8, 0);
            Register(press, 2, 90, 10, 0);
            Complete(session);

            var summary = PostSessionCoachSummaryEngine.Create(session);
            var overview = PostSessionCoachAnswerResolver.Resolve(summary, "¿Cómo me fue hoy?");
            var positive = PostSessionCoachAnswerResolver.Resolve(summary, "¿Qué salió bien?");
            var worst = PostSessionCoachAnswerResolver.Resolve(summary, "¿Dónde rendí peor?");
            var next = PostSessionCoachAnswerResolver.Resolve(summary, "¿Qué debería mirar la próxima vez?");

            Assert.Equal(0, summary.UnderperformanceEvents);
            Assert.Equal(2, summary.ExcessiveEffortEvents);
            Assert.Equal(2, summary.Exercises.Single().RepetitionTargetMetSets);
            Assert.Contains("Todas las series evaluadas cumplieron las repeticiones previstas", overview);
            Assert.Contains("mayor esfuerzo del previsto", overview);
            Assert.Contains("Press banca (2)", positive);
            Assert.Contains("No hubo repeticiones por debajo del objetivo", worst);
            Assert.Contains("no equivale necesariamente a bajo rendimiento", worst);
            Assert.Contains("Press banca: RIR por debajo del objetivo en 2 series", worst);
            Assert.Contains("No hubo repeticiones por debajo del objetivo", next);
            Assert.Contains("proximidad al fallo", next);
        }

        [Fact]
        public void Create_RepsBelowTargetWithRirInRange_ReportsOnlyRepetitionMiss()
        {
            var session = CreateCustomSession(("Sentadilla", 2, 6, 10, 2, 3));
            var squat = session.Ejercicios.Single();
            Register(squat, 1, 120, 5, 2);
            Register(squat, 2, 120, 8, 3);
            Complete(session);

            var summary = PostSessionCoachSummaryEngine.Create(session);
            var overview = PostSessionCoachAnswerResolver.Resolve(summary, "¿Cómo me fue hoy?");
            var worst = PostSessionCoachAnswerResolver.Resolve(summary, "¿Dónde rendí peor?");

            Assert.Equal(1, summary.UnderperformanceEvents);
            Assert.Equal(0, summary.ExcessiveEffortEvents);
            Assert.Contains("Repeticiones por debajo del objetivo en 1 de 2 evaluadas", overview);
            Assert.Contains("repeticiones por debajo del objetivo en 1", worst);
            Assert.DoesNotContain("RIR", worst);
        }

        [Fact]
        public void Create_RirAboveTarget_IsNotCountedAsExcessiveEffort()
        {
            var session = CreateCustomSession(("Remo", 2, 8, 12, 2, 3));
            var row = session.Ejercicios.Single();
            Register(row, 1, 70, 10, 5);
            Register(row, 2, 70, 9, 4);
            Complete(session);

            var summary = PostSessionCoachSummaryEngine.Create(session);
            var worst = PostSessionCoachAnswerResolver.Resolve(summary, "¿Dónde rendí peor?");

            Assert.Equal(0, summary.UnderperformanceEvents);
            Assert.Equal(0, summary.ExcessiveEffortEvents);
            Assert.Equal(0, summary.Exercises.Single().AffectedSets);
            Assert.Contains("No hubo repeticiones por debajo del objetivo", worst);
        }

        [Fact]
        public void Create_MissingRir_DoesNotInterpretNullAsZero()
        {
            var session = CreateCustomSession(("Press militar", 2, 6, 10, 2, 3));
            var ohp = session.Ejercicios.Single();
            Register(ohp, 1, 50, 8, null);
            Register(ohp, 2, 50, 7, null);
            Complete(session);

            var summary = PostSessionCoachSummaryEngine.Create(session);
            var overview = PostSessionCoachAnswerResolver.Resolve(summary, "¿Cómo me fue hoy?");

            Assert.Equal(0, summary.UnderperformanceEvents);
            Assert.Equal(0, summary.ExcessiveEffortEvents);
            Assert.Equal(2, summary.Exercises.Single().RepetitionTargetMetSets);
            Assert.DoesNotContain("mayor esfuerzo del previsto", overview);
        }

        [Fact]
        public void Create_ExtraSetWithoutRirTarget_DoesNotCountEffortDeviationWhenRirIsZero()
        {
            var session = CreateCustomSession(("Curl bíceps", 1, 8, 12, 2, 3));
            var curl = session.Ejercicios.Single();
            Register(curl, 1, 20, 10, 2);
            // Extra set (numeroSerie 2 > seriesObjetivo 1) without RIR target snapshot.
            curl.RegistrarOActualizarSerie(2, 20, 10, 0, NowUtc.AddMinutes(2));
            var extraSet = curl.Series.Single(item => item.NumeroSerie == 2);
            typeof(SerieEntrenamiento).GetProperty("RirObjetivoMinimo", BindingFlags.Public | BindingFlags.Instance)!
                .SetValue(extraSet, null);
            typeof(SerieEntrenamiento).GetProperty("RirObjetivoMaximo", BindingFlags.Public | BindingFlags.Instance)!
                .SetValue(extraSet, null);
            Complete(session);

            var summary = PostSessionCoachSummaryEngine.Create(session);

            Assert.Equal(0, summary.UnderperformanceEvents);
            Assert.Equal(0, summary.ExcessiveEffortEvents);
        }

        [Fact]
        public void Create_SameSetWithBothRepMissAndRirZero_SeparatesBothSignalsInAnswers()
        {
            var session = CreateCustomSession(("Press inclinado", 1, 8, 12, 2, 3));
            Register(session.Ejercicios.Single(), 1, 80, 6, 0);
            Complete(session);

            var summary = PostSessionCoachSummaryEngine.Create(session);
            var overview = PostSessionCoachAnswerResolver.Resolve(summary, "¿Cómo me fue hoy?");
            var worst = PostSessionCoachAnswerResolver.Resolve(summary, "¿Dónde rendí peor?");

            Assert.Equal(1, summary.UnderperformanceEvents);
            Assert.Equal(1, summary.ExcessiveEffortEvents);
            Assert.Equal(1, summary.Exercises.Single().AffectedSets);
            Assert.Contains("repeticiones por debajo del objetivo en 1 serie", overview);
            Assert.Contains("mayor esfuerzo del previsto (RIR por debajo del objetivo) en 1 serie", overview);
            Assert.Contains("repeticiones por debajo del objetivo en 1", worst);
            Assert.Contains("mayor esfuerzo del previsto (RIR por debajo del objetivo en 1)", worst);
        }

        [Fact]
        public void Resolve_AllRepsMetWithMultipleEffortDeviationsAcrossExercises_RecognizesRepComplianceFirst()
        {
            var session = CreateCustomSession(("Press banca", 2, 6, 12, 3, 4), ("Remo con barra", 2, 8, 12, 2, 3));
            var press = session.Ejercicios.First();
            var row = session.Ejercicios.Last();
            Register(press, 1, 100, 8, 0);
            Register(press, 2, 90, 10, 0);
            Register(row, 1, 80, 10, 0);
            Register(row, 2, 80, 9, 1);
            Complete(session);

            var summary = PostSessionCoachSummaryEngine.Create(session);
            var overview = PostSessionCoachAnswerResolver.Resolve(summary, "¿Cómo me fue hoy?");
            var worst = PostSessionCoachAnswerResolver.Resolve(summary, "¿Dónde rendí peor?");
            var next = PostSessionCoachAnswerResolver.Resolve(summary, "¿Qué debería mirar la próxima vez?");

            Assert.Equal(0, summary.UnderperformanceEvents);
            Assert.Equal(4, summary.ExcessiveEffortEvents);
            Assert.Contains("Todas las series evaluadas cumplieron las repeticiones previstas", overview);
            Assert.Contains("En 4 series entrenaste con mayor esfuerzo del previsto", overview);
            Assert.Contains("no equivale necesariamente a bajo rendimiento", worst);
            Assert.Contains("Press banca", worst);
            Assert.Contains("Remo con barra", worst);
            Assert.Contains("ejercicios con mayor esfuerzo del previsto", next);
        }

        private static SesionEntrenamiento CreateSession(params (string Name, int Sets)[] values)
            => CreateCustomSession(values.Select(item => (item.Name, item.Sets, 8, 10, 1, 2)).ToArray());

        private static SesionEntrenamiento CreateCustomSession(
            params (string Name, int Sets, int RepMin, int RepMax, int RirMin, int RirMax)[] values)
        {
            var exercises = values.Select((value, index) =>
            {
                var definition = new Ejercicio
                {
                    Id = Guid.NewGuid(), Nombre = value.Name,
                    GrupoMuscularPrincipal = "General", Activo = true
                };
                var exercise = new EjercicioSesion(
                    definition.Id,
                    index + 1,
                    value.Sets,
                    value.RepMin,
                    value.RepMax,
                    value.RirMin,
                    value.RirMax,
                    90);
                typeof(EjercicioSesion).GetProperty("Ejercicio", BindingFlags.Public | BindingFlags.Instance)!
                    .SetValue(exercise, definition);
                return exercise;
            });
            return new SesionEntrenamiento("user", Guid.NewGuid(), NowUtc.AddHours(-1), exercises);
        }

        private static void Register(EjercicioSesion exercise, int number, decimal weight, int reps, int? rir)
            => exercise.RegistrarOActualizarSerie(number, weight, reps, rir, NowUtc.AddMinutes(number));

        private static void Complete(SesionEntrenamiento session) => session.Completar(NowUtc);
    }
}
