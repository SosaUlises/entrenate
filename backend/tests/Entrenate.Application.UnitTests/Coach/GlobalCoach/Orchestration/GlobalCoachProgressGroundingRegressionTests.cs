using Entrenate.Application.Coach.GlobalCoach.Context;
using Entrenate.Application.Coach.GlobalCoach.Model;
using Entrenate.Application.Coach.GlobalCoach.Orchestration;
using Entrenate.Application.Coach.GlobalCoach.Persistence;
using Entrenate.Application.Coach.Progress.Analysis;
using Entrenate.Application.Coach.Progress.DTOs;
using Entrenate.Application.Coach.Progress.Queries.GetCoachProgress;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Domain.Entidades;
using Entrenate.Domain.Enums;
using MediatR;
using Microsoft.Extensions.Options;
using Xunit;

namespace Entrenate.Application.UnitTests.Coach.GlobalCoach.Orchestration
{
    public sealed class GlobalCoachProgressGroundingRegressionTests
    {
        private static readonly DateTime NowUtc = new(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

        [Fact]
        public void ZeroSessions_ProducesCoherentSubtitleHighlightsAndFallbackWithoutTrendClaims()
        {
            var progress = CreateProgressDto(
                validExposures: 0,
                distinctSessions: 0,
                comparableExposures: 0,
                loadChanged: false,
                prescriptionChanged: false,
                latest: null,
                decision: "InsufficientData",
                evidenceLevel: "Low",
                detection: "Todavía no hay suficientes exposiciones válidas para evaluar tu progreso.",
                recommendation: "Registrá más sesiones completas antes de ajustar la progresión.",
                rationale: "Sin historial válido.");

            var bundle = GlobalCoachProgressGrounding.Build("Press banca con barra", progress, null);

            Assert.False(bundle.Expectations.CanClaimImprovementTrend);
            Assert.Equal(0, bundle.Expectations.DistinctSessionCount);
            Assert.Contains("Todavía no tengo entrenamientos registrados", bundle.DeterministicProgressFallback);
            Assert.Contains("Todavía no hay entrenamientos registrados", bundle.StructuredSubtitle);
            Assert.DoesNotContain("exposiciones recientes", bundle.StructuredSubtitle, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("rendimiento comparable", bundle.StructuredSubtitle, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void SingleSessionWithZeroComparableExposures_PressBancaMixedLoad_NeverClaimsMultiExposureVariation()
        {
            var exerciseId = Guid.NewGuid();
            var sessionId = Guid.NewGuid();
            var latest = new CoachProgressLatestExposureDto(
                ExerciseSessionId: Guid.NewGuid(),
                SessionId: sessionId,
                StartedAt: NowUtc.AddDays(-1),
                IsComplete: true,
                CompletedPlannedSetCount: 3,
                MissingPlannedSetCount: 0,
                ExtraSetCount: 0,
                LoadClassification: nameof(LoadClassification.MixedLoad),
                ReferenceLoad: null,
                RirCoverage: 1m,
                IsTopMastery: false,
                IsOverloaded: false,
                Prescription: new CoachProgressPrescriptionDto(3, 8, 10, 2, 3, 120));

            // Mirrors the real ProgressExplanationGenerator output for MixedLoad on 1 session
            var progress = CreateProgressDto(
                validExposures: 1,
                distinctSessions: 1,
                comparableExposures: 0,
                loadChanged: false,
                prescriptionChanged: false,
                latest: latest,
                decision: "ReviewPerformance",
                evidenceLevel: "Low",
                detection: "Las cargas variaron dentro de las exposiciones recientes.",
                recommendation: "Revisá el rendimiento antes de modificar la carga o las repeticiones.",
                rationale: "Sin una carga estable de referencia, las exposiciones no son comparables para ajustar la carga.",
                exerciseId: exerciseId);

            var bundle = GlobalCoachProgressGrounding.Build("Press banca con barra", progress, null);

            Assert.False(bundle.Expectations.CanClaimImprovementTrend);
            Assert.Equal(1, bundle.Expectations.DistinctSessionCount);
            Assert.Equal(0, bundle.Expectations.ComparableExposureCount);

            // Neither subtitle, highlights, nor fallback may echo "exposiciones recientes"
            Assert.DoesNotContain("exposiciones recientes", bundle.StructuredSubtitle, StringComparison.OrdinalIgnoreCase);
            Assert.All(bundle.StructuredHighlights, h =>
                Assert.DoesNotContain("exposiciones recientes", h, StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain("exposiciones recientes", bundle.DeterministicProgressFallback, StringComparison.OrdinalIgnoreCase);

            // Explicitly explains intra-session load variation and lack of comparable exposures
            Assert.Contains("única sesión", bundle.StructuredSubtitle, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("cargas distintas entre series", bundle.StructuredSubtitle, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("dentro de esa misma sesión", bundle.DeterministicProgressFallback, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void SingleSessionWithRir0VsTarget3To4_RemoConBarra_NeverClaimsBelowComparablePerformance()
        {
            var exerciseId = Guid.NewGuid();
            var sessionId = Guid.NewGuid();
            var exerciseSessionId = Guid.NewGuid();
            var latest = new CoachProgressLatestExposureDto(
                ExerciseSessionId: exerciseSessionId,
                SessionId: sessionId,
                StartedAt: NowUtc.AddDays(-1),
                IsComplete: true,
                CompletedPlannedSetCount: 3,
                MissingPlannedSetCount: 0,
                ExtraSetCount: 0,
                LoadClassification: nameof(LoadClassification.StableLoad),
                ReferenceLoad: 60m,
                RirCoverage: 1m,
                IsTopMastery: false,
                IsOverloaded: true,
                Prescription: new CoachProgressPrescriptionDto(3, 8, 10, 3, 4, 120));

            var exposures = new GlobalCoachExerciseExposuresContext(
                exerciseId,
                "Remo con barra",
                [
                    new ProgressExposure(
                        exerciseSessionId,
                        sessionId,
                        exerciseId,
                        NowUtc.AddDays(-1),
                        new ProgressPrescriptionSnapshot(3, 8, 10, 3, 4, 120),
                        [
                            new ProgressCompletedSet(1, 60m, 8, 0),
                            new ProgressCompletedSet(2, 60m, 8, 0),
                            new ProgressCompletedSet(3, 60m, 8, 0)
                        ])
                ]);

            // Mirrors the real ProgressExplanationGenerator output for overloaded single session
            var progress = CreateProgressDto(
                validExposures: 1,
                distinctSessions: 1,
                comparableExposures: 1,
                loadChanged: false,
                prescriptionChanged: false,
                latest: latest,
                decision: "ReviewPerformance",
                evidenceLevel: "Low",
                detection: "La exposición más reciente quedó por debajo de tu rendimiento comparable.",
                recommendation: "Revisá el rendimiento antes de modificar la carga o las repeticiones.",
                rationale: "Una caída aislada no alcanza para reducir la carga automáticamente.",
                exerciseId: exerciseId);

            var bundle = GlobalCoachProgressGrounding.Build("Remo con barra", progress, exposures);

            Assert.False(bundle.Expectations.CanClaimImprovementTrend);
            Assert.Equal(GlobalCoachEffortVsTarget.HarderThanTarget, bundle.Rir.EffortVsTarget);
            Assert.True(bundle.Expectations.CanClaimNearFailure);

            // Must NEVER claim performance drop vs nonexistent comparable baseline
            Assert.DoesNotContain("por debajo de tu rendimiento comparable", bundle.StructuredSubtitle, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("caída aislada", bundle.StructuredSubtitle, StringComparison.OrdinalIgnoreCase);
            Assert.All(bundle.StructuredHighlights, h =>
            {
                Assert.DoesNotContain("por debajo de tu rendimiento comparable", h, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("caída aislada", h, StringComparison.OrdinalIgnoreCase);
            });
            Assert.DoesNotContain("por debajo de tu rendimiento comparable", bundle.DeterministicProgressFallback, StringComparison.OrdinalIgnoreCase);

            // Differentiates effort (RIR 0 vs target 3-4) from performance loss
            Assert.Contains("60 kg", bundle.DeterministicProgressFallback);
            Assert.Contains("RIR 0", bundle.DeterministicProgressFallback);
            Assert.Contains("RIR 3 a 4", bundle.DeterministicProgressFallback);
            Assert.Contains("no demuestra por sí solo una pérdida de rendimiento", bundle.DeterministicProgressFallback);
            Assert.Contains(bundle.StructuredHighlights, h => h.Contains("RIR 0") && h.Contains("sin que eso implique por sí solo una pérdida de rendimiento"));
        }

        [Fact]
        public void MultipleSessionsNotComparable_ExplainsChangeWithoutTrendClaims()
        {
            var latest = new CoachProgressLatestExposureDto(
                Guid.NewGuid(), Guid.NewGuid(), NowUtc.AddDays(-1),
                true, 3, 0, 0, nameof(LoadClassification.StableLoad), 70m, 1m, false, false,
                new CoachProgressPrescriptionDto(3, 8, 10, 1, 2, 120));

            var progress = CreateProgressDto(
                validExposures: 2,
                distinctSessions: 2,
                comparableExposures: 1,
                loadChanged: true,
                prescriptionChanged: false,
                latest: latest,
                decision: "Maintain",
                evidenceLevel: "Low",
                detection: "Tu rendimiento reciente no muestra una señal clara para cambiar la progresión.",
                recommendation: "Mantené la carga y la prescripción actuales en la próxima sesión.",
                rationale: "La carga cambió y todavía falta evidencia comparable en el nuevo contexto.");

            var bundle = GlobalCoachProgressGrounding.Build("Sentadilla con barra", progress, null);

            Assert.False(bundle.Expectations.CanClaimImprovementTrend);
            Assert.Equal(2, bundle.Expectations.DistinctSessionCount);
            Assert.Contains("carga cambió entre sesiones", bundle.StructuredSubtitle, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("carga cambió entre sesiones", bundle.DeterministicProgressFallback, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void TwoOrMoreComparableExposures_PreservesEngineExplanationAndAllowsTrend()
        {
            var latest = new CoachProgressLatestExposureDto(
                Guid.NewGuid(), Guid.NewGuid(), NowUtc.AddDays(-1),
                true, 3, 0, 0, nameof(LoadClassification.StableLoad), 80m, 1m, true, false,
                new CoachProgressPrescriptionDto(3, 8, 10, 1, 2, 120));

            var progress = CreateProgressDto(
                validExposures: 3,
                distinctSessions: 3,
                comparableExposures: 3,
                loadChanged: false,
                prescriptionChanged: false,
                latest: latest,
                decision: "IncreaseLoad",
                evidenceLevel: "High",
                detection: "Alcanzaste de forma consistente el extremo superior del rango de repeticiones.",
                recommendation: "En la próxima sesión, aumentá la carga de forma conservadora.",
                rationale: "El patrón se sostuvo en al menos tres sesiones comparables.");

            var bundle = GlobalCoachProgressGrounding.Build("Press banca con barra", progress, null);

            Assert.True(bundle.Expectations.CanClaimImprovementTrend);
            Assert.Equal(progress.Explanation.Detection, bundle.StructuredSubtitle);
            Assert.Contains(progress.Explanation.Recommendation, bundle.StructuredHighlights);
        }

        [Fact]
        public void MissingRirData_RejectsNearFailureAndOnTargetClaims()
        {
            var latest = new CoachProgressLatestExposureDto(
                Guid.NewGuid(), Guid.NewGuid(), NowUtc.AddDays(-1),
                true, 3, 0, 0, nameof(LoadClassification.StableLoad), 60m, 0m, false, false,
                new CoachProgressPrescriptionDto(3, 8, 10, 2, 3, 120));

            var progress = CreateProgressDto(
                validExposures: 1,
                distinctSessions: 1,
                comparableExposures: 1,
                loadChanged: false,
                prescriptionChanged: false,
                latest: latest,
                decision: "Maintain",
                evidenceLevel: "Low",
                detection: "Sin tendencia.",
                recommendation: "Mantener.",
                rationale: "Falta evidencia.");

            var bundle = GlobalCoachProgressGrounding.Build("Remo con barra", progress, null);

            Assert.Equal(GlobalCoachRirDataAvailability.None, bundle.Rir.DataAvailability);
            Assert.False(GlobalCoachProgressGrounding.IsCompatibleWithGrounding(
                "Entrenaste cerca del fallo en tu última sesión.", bundle.Expectations));
            Assert.False(GlobalCoachProgressGrounding.IsCompatibleWithGrounding(
                "Tu esfuerzo estuvo dentro del objetivo.", bundle.Expectations));
        }

        [Theory]
        [InlineData("La exposición más reciente quedó por debajo de tu rendimiento comparable.")]
        [InlineData("Las cargas variaron dentro de las exposiciones recientes.")]
        [InlineData("Tu rendimiento se mantiene estable en este ejercicio.")]
        [InlineData("Venís mejorando tu rendimiento en Remo con barra.")]
        [InlineData("Tuviste una caída de rendimiento en tu última sesión.")]
        public async Task ResponseComposer_WhenLlmContradictsInsufficientComparability_FallsBackToDeterministicAnswer(
            string contradictingLlmReply)
        {
            var exerciseId = Guid.NewGuid();
            var sessionId = Guid.NewGuid();
            var exerciseSessionId = Guid.NewGuid();
            var latest = new CoachProgressLatestExposureDto(
                exerciseSessionId, sessionId, NowUtc.AddDays(-1),
                true, 3, 0, 0, nameof(LoadClassification.StableLoad), 60m, 1m, false, true,
                new CoachProgressPrescriptionDto(3, 8, 10, 3, 4, 120));

            var exposures = new GlobalCoachExerciseExposuresContext(
                exerciseId,
                "Remo con barra",
                [
                    new ProgressExposure(
                        exerciseSessionId, sessionId, exerciseId, NowUtc.AddDays(-1),
                        new ProgressPrescriptionSnapshot(3, 8, 10, 3, 4, 120),
                        [
                            new ProgressCompletedSet(1, 60m, 8, 0),
                            new ProgressCompletedSet(2, 60m, 8, 0),
                            new ProgressCompletedSet(3, 60m, 8, 0)
                        ])
                ]);

            var progress = CreateProgressDto(
                validExposures: 1,
                distinctSessions: 1,
                comparableExposures: 1,
                loadChanged: false,
                prescriptionChanged: false,
                latest: latest,
                decision: "ReviewPerformance",
                evidenceLevel: "Low",
                detection: "La exposición más reciente quedó por debajo de tu rendimiento comparable.",
                recommendation: "Revisá el rendimiento antes de modificar la carga o las repeticiones.",
                rationale: "Una caída aislada no alcanza para reducir la carga automáticamente.",
                exerciseId: exerciseId);

            var bundle = GlobalCoachProgressGrounding.Build("Remo con barra", progress, exposures);
            var capabilityResult = new GlobalCoachCapabilityExecutionResult(
                DeterministicFallbackAnswer: bundle.DeterministicProgressFallback,
                SkipLlmComposer: false,
                GroundedFacts: bundle.GroundedFactsForModel,
                StructuredContent: null,
                Clarification: null,
                Handoff: null,
                UpdatedState: new GlobalCoachStructuredState(ActiveIntent: nameof(GlobalCoachIntent.ProgressQuery)),
                GroundingExpectations: bundle.Expectations);

            var composer = new GlobalCoachResponseComposer(
                new FixedReplyModelProvider(contradictingLlmReply),
                Options.Create(new GlobalCoachPersistenceOptions()));

            var finalAnswer = await composer.ComposeAsync(
                capabilityResult,
                "¿Cómo vengo en Remo con barra?",
                new GlobalCoachContextWindowDto(Guid.NewGuid(), [], null));

            Assert.Equal(bundle.DeterministicProgressFallback, finalAnswer);
            Assert.DoesNotContain("por debajo de tu rendimiento comparable", finalAnswer, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("exposiciones recientes", finalAnswer, StringComparison.OrdinalIgnoreCase);
        }

        private static CoachProgressDto CreateProgressDto(
            int validExposures,
            int distinctSessions,
            int comparableExposures,
            bool loadChanged,
            bool prescriptionChanged,
            CoachProgressLatestExposureDto? latest,
            string decision,
            string evidenceLevel,
            string detection,
            string recommendation,
            string rationale,
            Guid? exerciseId = null)
        {
            return new CoachProgressDto(
                exerciseId ?? Guid.NewGuid(),
                new CoachProgressAnalysisDto(
                    ValidExposureCount: validExposures,
                    DistinctSessionCount: distinctSessions,
                    ComparableExposureCount: comparableExposures,
                    PrescriptionChanged: prescriptionChanged,
                    LoadChanged: loadChanged,
                    LatestExposure: latest),
                new CoachProgressRecommendationDto(
                    Decision: decision,
                    EvidenceLevel: evidenceLevel,
                    ReasonCodes: []),
                new CoachProgressExplanationDto(
                    Detection: detection,
                    Recommendation: recommendation,
                    Rationale: rationale));
        }

        private sealed class FixedReplyModelProvider(string reply) : IGlobalCoachModelProvider
        {
            public Task<GlobalCoachClassificationResult> ClassifyAsync(
                GlobalCoachClassificationRequest request,
                CancellationToken cancellationToken = default)
                => Task.FromResult(new GlobalCoachClassificationResult(
                    GlobalCoachIntent.ProgressQuery, null, null, null, false, null, false));

            public Task<GlobalCoachReplyResult> GenerateReplyAsync(
                GlobalCoachReplyRequest request,
                CancellationToken cancellationToken = default)
                => Task.FromResult(new GlobalCoachReplyResult(reply));
        }
    }
}
