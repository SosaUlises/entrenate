using Entrenate.Application;
using Entrenate.Application.Coach.AdaptiveTraining.Commands.ConfirmSessionAdaptationProposal;
using Entrenate.Application.Coach.AdaptiveTraining.DTOs;
using Entrenate.Application.Coach.AdaptiveTraining.Explanations;
using Entrenate.Application.Coach.AdaptiveTraining.Personalization;
using Entrenate.Application.Coach.AdaptiveTraining.Proposal;
using Entrenate.Application.Coach.AdaptiveTraining.Substitution;
using Entrenate.Application.Coach.AdaptiveTraining.TimeAdaptation;
using Entrenate.Application.Coach.Longitudinal;
using Entrenate.Application.Coach.Progress.Analysis;
using Entrenate.Application.Coach.Progress.Recommendations;
using Entrenate.Application.Coach.RoutinePlanner.Confirmation;
using Entrenate.Application.Coach.RoutinePlanner.Proposal;
using Entrenate.Application.Common.Exceptions;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Domain.Entidades;
using Entrenate.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Entrenate.Application.UnitTests.Coach.AdaptiveTraining
{
    public sealed class HistoryAwareAdaptiveTrainingTests
    {
        private static readonly DateTime NowUtc = new(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);
        private static readonly Guid BarbellId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        private static readonly Guid DumbbellId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        private static readonly Guid CableId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        private static readonly Guid MachineId = Guid.Parse("44444444-4444-4444-4444-444444444444");

        private static readonly Guid BenchId = Guid.Parse("aaaa0001-0000-0000-0000-000000000001");
        private static readonly Guid RowId = Guid.Parse("aaaa0002-0000-0000-0000-000000000002");
        private static readonly Guid CurlAId = Guid.Parse("aaaa0003-0000-0000-0000-000000000003");
        private static readonly Guid TricepsBId = Guid.Parse("aaaa0004-0000-0000-0000-000000000004");
        private static readonly Guid SubAlphaBenchId = Guid.Parse("bbbb0001-0000-0000-0000-000000000001");
        private static readonly Guid SubBetaBenchId = Guid.Parse("bbbb0002-0000-0000-0000-000000000002");
        private static readonly Guid SubGammaMachineBenchId = Guid.Parse("bbbb0003-0000-0000-0000-000000000003");

        private static readonly Guid RoutineDayId = Guid.Parse("dddd0001-0000-0000-0000-000000000001");
        private static readonly Guid SourceBenchId = Guid.Parse("eeee0001-0000-0000-0000-000000000001");
        private static readonly Guid SourceRowId = Guid.Parse("eeee0002-0000-0000-0000-000000000002");
        private static readonly Guid SourceCurlAId = Guid.Parse("eeee0003-0000-0000-0000-000000000003");
        private static readonly Guid SourceTricepsBId = Guid.Parse("eeee0004-0000-0000-0000-000000000004");

        // =====================================================================
        // BASELINE & DETERMINISM
        // =====================================================================

        [Fact]
        public void Baseline_NoHistoryOrLowEvidence_ProducesIdenticalProposalHashAndExplanation()
        {
            var session = BuildStandardUpperSession();
            var request = new SessionAdaptationRequest(
                RoutineDayId,
                AvailableMinutes: 25,
                AvailableEquipmentIds: [BarbellId, DumbbellId, CableId]);
            var catalog = BuildStandardCatalog();

            var baseline = SessionAdaptationProposalEngine.Adapt(session, request, catalog, historicalContext: null);
            var baselineRepeat = SessionAdaptationProposalEngine.Adapt(session, request, catalog, historicalContext: null);

            var lowEvidenceContext = CreateContext(
                trends:
                [
                    CreateTrend(CurlAId, "Curl con mancuernas", LongitudinalPerformanceClassification.ImprovingLoad, EvidenceLevel.Low),
                    CreateTrend(SubBetaBenchId, "Press plano con mancuernas", LongitudinalPerformanceClassification.ImprovingRepetitions, EvidenceLevel.Low)
                ],
                exercisePatterns:
                [
                    CreateExercisePattern(CurlAId, "Curl con mancuernas", TrainingPatternType.RecurringExerciseOmission, EvidenceLevel.Low, 2, 3)
                ]);

            var withLow = SessionAdaptationProposalEngine.Adapt(session, request, catalog, lowEvidenceContext);

            Assert.Equal(baseline.ProposalHash, baselineRepeat.ProposalHash);
            Assert.Equal(baseline.AdaptationProposalId, baselineRepeat.AdaptationProposalId);
            Assert.Equal(baseline.ProposalHash, withLow.ProposalHash);
            Assert.Equal(baseline.AdaptationProposalId, withLow.AdaptationProposalId);
            Assert.Equal(
                baseline.AdaptedSession.Exercises.Select(e => (e.ExerciseId, e.Prescription.Sets)),
                withLow.AdaptedSession.Exercises.Select(e => (e.ExerciseId, e.Prescription.Sets)));

            var baselineExp = SessionAdaptationExplanationGenerator.Generate(baseline);
            var lowExp = SessionAdaptationExplanationGenerator.Generate(withLow);
            Assert.Equal(baselineExp.Summary, lowExp.Summary);
            Assert.Equal(baselineExp.Rationale, lowExp.Rationale);
            Assert.DoesNotContain(
                withLow.HistoricalInfluences ?? [],
                i => i.Disposition == AdaptiveInfluenceDisposition.Applied);
        }

        // =====================================================================
        // CASO C — SESIÓN NORMAL (NO UNNECESSARY CUTS)
        // =====================================================================

        [Fact]
        public void NormalSession_WithHighOmissionsAndTimeConstraintsInHistory_IntroducesZeroAdditionalCuts()
        {
            var session = BuildStandardUpperSession();
            // Original duration: 300 + 3*60 + 2*(4*45 + 3*120) + 2*(3*45 + 2*60) = 480 + 1080 + 510 = 2070s (34.5 min)
            var requestWithEnoughTime = new SessionAdaptationRequest(
                RoutineDayId,
                AvailableMinutes: 40,
                AvailableEquipmentIds: [BarbellId, DumbbellId, CableId]);
            var requestNoTimeLimit = new SessionAdaptationRequest(
                RoutineDayId,
                AvailableMinutes: null,
                AvailableEquipmentIds: [BarbellId, DumbbellId, CableId]);

            var history = CreateContext(
                exercisePatterns:
                [
                    CreateExercisePattern(CurlAId, "Curl con mancuernas", TrainingPatternType.RecurringExerciseOmission, EvidenceLevel.High, 4, 4)
                ],
                sessionPatterns:
                [
                    new AdaptiveHistoricalSessionPattern(TrainingPatternType.RecurringTimeConstraints, EvidenceLevel.High, 4, 5, 0.8m)
                ]);

            var baselineTimed = SessionAdaptationProposalEngine.Adapt(session, requestWithEnoughTime, BuildStandardCatalog(), null);
            var historyTimed = SessionAdaptationProposalEngine.Adapt(session, requestWithEnoughTime, BuildStandardCatalog(), history);
            var historyUntimed = SessionAdaptationProposalEngine.Adapt(session, requestNoTimeLimit, BuildStandardCatalog(), history);

            Assert.Equal(SessionAdaptationFeasibility.Feasible, historyTimed.Feasibility);
            Assert.Empty(historyTimed.Changes);
            Assert.Equal(baselineTimed.ProposalHash, historyTimed.ProposalHash);
            Assert.Equal(4, historyTimed.AdaptedSession.Exercises.Count);

            Assert.Equal(SessionAdaptationFeasibility.Feasible, historyUntimed.Feasibility);
            Assert.Empty(historyUntimed.Changes);
            Assert.Equal(4, historyUntimed.AdaptedSession.Exercises.Count);
        }

        [Fact]
        public void TimeConstraint_DoesNotApplyExtra95PercentBudgetCut()
        {
            var session = BuildStandardUpperSession(); // 2070s = 34.5 min
            // 35 min = 2100s; 95% would be 1995s (< 2070s), which MUST NOT be applied in Adaptive Training
            var request = new SessionAdaptationRequest(
                RoutineDayId,
                AvailableMinutes: 35,
                AvailableEquipmentIds: [BarbellId, DumbbellId, CableId]);

            var history = CreateContext(
                sessionPatterns:
                [
                    new AdaptiveHistoricalSessionPattern(TrainingPatternType.RecurringTimeConstraints, EvidenceLevel.High, 4, 4, 1.0m)
                ]);

            var result = SessionAdaptationProposalEngine.Adapt(session, request, BuildStandardCatalog(), history);

            Assert.Equal(SessionAdaptationFeasibility.Feasible, result.Feasibility);
            Assert.Empty(result.Changes);
            Assert.Equal(4, result.AdaptedSession.Exercises.Count);
        }

        // =====================================================================
        // CASO A — RECORTES POR TIEMPO + OMISIONES RECURRENTES
        // =====================================================================

        [Fact]
        public void TimeTrim_HighOmissionOnLowerOrderOptionalAccessory_TrimsOmittedAccessoryFirst()
        {
            var session = BuildStandardUpperSession(); // 2070s; removing 1 optional accessory (255+60=315s) -> 1755s (29.25 min)
            var request = new SessionAdaptationRequest(
                RoutineDayId,
                AvailableMinutes: 30, // 1800s -> needs to remove 1 optional accessory
                AvailableEquipmentIds: [BarbellId, DumbbellId, CableId]);

            var baseline = SessionAdaptationProposalEngine.Adapt(session, request, BuildStandardCatalog(), null);

            // Baseline trims order 4 (TricepsBId) first
            Assert.DoesNotContain(baseline.AdaptedSession.Exercises, e => e.ExerciseId == TricepsBId);
            Assert.Contains(baseline.AdaptedSession.Exercises, e => e.ExerciseId == CurlAId);

            // History shows High RecurringExerciseOmission on order 3 (CurlAId)
            var history = CreateContext(
                exercisePatterns:
                [
                    CreateExercisePattern(CurlAId, "Curl con mancuernas", TrainingPatternType.RecurringExerciseOmission, EvidenceLevel.High, 4, 4)
                ]);

            var personalized = SessionAdaptationProposalEngine.Adapt(session, request, BuildStandardCatalog(), history);

            // Personalized trims CurlAId instead of TricepsBId, preserving duration and required compounds
            Assert.Equal(SessionAdaptationFeasibility.FeasibleWithChanges, personalized.Feasibility);
            Assert.True(personalized.AdaptedSession.EstimatedDurationSeconds <= 30 * 60);
            Assert.DoesNotContain(personalized.AdaptedSession.Exercises, e => e.ExerciseId == CurlAId);
            Assert.Contains(personalized.AdaptedSession.Exercises, e => e.ExerciseId == TricepsBId);
            Assert.Contains(personalized.AdaptedSession.Exercises, e => e.ExerciseId == BenchId);
            Assert.Contains(personalized.AdaptedSession.Exercises, e => e.ExerciseId == RowId);
            Assert.NotEqual(baseline.ProposalHash, personalized.ProposalHash);

            var applied = Assert.Single(
                personalized.HistoricalInfluences!,
                i => i.Disposition == AdaptiveInfluenceDisposition.Applied);
            Assert.Equal(AdaptiveHistoricalInfluenceType.PrioritizeOptionalAccessoryTrim, applied.InfluenceType);
            Assert.Equal(CurlAId, applied.ExerciseId);
            Assert.Equal("CurrentTimeConstraint", applied.PrimaryAdaptationReason);

            var explanation = SessionAdaptationExplanationGenerator.Generate(personalized);
            Assert.Contains("30 minutos disponibles", explanation.Rationale, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("criterio secundario", explanation.Rationale, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void TimeTrim_MediumOmissionOnOptionalAccessory_DoesNotAlterBaselineTrimOrder()
        {
            var session = BuildStandardUpperSession();
            var request = new SessionAdaptationRequest(
                RoutineDayId,
                AvailableMinutes: 30,
                AvailableEquipmentIds: [BarbellId, DumbbellId, CableId]);

            var baseline = SessionAdaptationProposalEngine.Adapt(session, request, BuildStandardCatalog(), null);
            var historyMedium = CreateContext(
                exercisePatterns:
                [
                    CreateExercisePattern(CurlAId, "Curl con mancuernas", TrainingPatternType.RecurringExerciseOmission, EvidenceLevel.Medium, 2, 3)
                ]);

            var result = SessionAdaptationProposalEngine.Adapt(session, request, BuildStandardCatalog(), historyMedium);

            Assert.Equal(baseline.ProposalHash, result.ProposalHash);
            Assert.DoesNotContain(result.AdaptedSession.Exercises, e => e.ExerciseId == TricepsBId);
            Assert.Contains(result.AdaptedSession.Exercises, e => e.ExerciseId == CurlAId);
            Assert.DoesNotContain(result.HistoricalInfluences!, i => i.Disposition == AdaptiveInfluenceDisposition.Applied);
        }

        [Fact]
        public void TimeTrim_HighOmissionOnFundamentalCompound_IsStrictlyProtected()
        {
            var session = BuildStandardUpperSession();
            var request = new SessionAdaptationRequest(
                RoutineDayId,
                AvailableMinutes: 30,
                AvailableEquipmentIds: [BarbellId, DumbbellId, CableId]);

            var history = CreateContext(
                exercisePatterns:
                [
                    CreateExercisePattern(BenchId, "Press banca", TrainingPatternType.RecurringExerciseOmission, EvidenceLevel.High, 4, 4)
                ]);

            var result = SessionAdaptationProposalEngine.Adapt(session, request, BuildStandardCatalog(), history);

            var bench = Assert.Single(result.AdaptedSession.Exercises, e => e.ExerciseId == BenchId);
            Assert.Equal(4, bench.Prescription.Sets);
            Assert.Contains(
                result.HistoricalInfluences!,
                i => i.ExerciseId == BenchId &&
                     i.Disposition == AdaptiveInfluenceDisposition.Discarded &&
                     i.DiscardReason == "FundamentalExerciseProtected");
        }

        // =====================================================================
        // CONTINUIDAD POR PROGRESO EN RECORTES POR TIEMPO
        // =====================================================================

        [Theory]
        [InlineData(LongitudinalPerformanceClassification.ImprovingLoad)]
        [InlineData(LongitudinalPerformanceClassification.ImprovingRepetitions)]
        [InlineData(LongitudinalPerformanceClassification.ImprovingEfficiency)]
        public void TimeTrim_ContinuityOnHigherOrderOptionalAccessory_PreservesItOverNeutralAccessory(
            LongitudinalPerformanceClassification classification)
        {
            var session = BuildStandardUpperSession();
            var request = new SessionAdaptationRequest(
                RoutineDayId,
                AvailableMinutes: 30,
                AvailableEquipmentIds: [BarbellId, DumbbellId, CableId]);

            var baseline = SessionAdaptationProposalEngine.Adapt(session, request, BuildStandardCatalog(), null);
            Assert.DoesNotContain(baseline.AdaptedSession.Exercises, e => e.ExerciseId == TricepsBId);

            // TricepsBId (order 4) has Medium progress -> should be preserved over neutral CurlAId (order 3)
            var history = CreateContext(
                trends:
                [
                    CreateTrend(TricepsBId, "Extensión de tríceps", classification, EvidenceLevel.Medium)
                ]);

            var personalized = SessionAdaptationProposalEngine.Adapt(session, request, BuildStandardCatalog(), history);

            Assert.Contains(personalized.AdaptedSession.Exercises, e => e.ExerciseId == TricepsBId);
            Assert.DoesNotContain(personalized.AdaptedSession.Exercises, e => e.ExerciseId == CurlAId);
            Assert.Contains(
                personalized.HistoricalInfluences!,
                i => i.InfluenceType == AdaptiveHistoricalInfluenceType.PreferExerciseContinuity &&
                     i.Disposition == AdaptiveInfluenceDisposition.Applied &&
                     i.ExerciseId == TricepsBId);
        }

        // =====================================================================
        // CASO B — SUSTITUCIONES CON CONTINUIDAD HISTÓRICA
        // =====================================================================

        [Theory]
        [InlineData(LongitudinalPerformanceClassification.ImprovingLoad)]
        [InlineData(LongitudinalPerformanceClassification.ImprovingRepetitions)]
        [InlineData(LongitudinalPerformanceClassification.ImprovingEfficiency)]
        public void Substitution_TiedValidCandidates_SelectsHistoricallyImprovingSubstitute(
            LongitudinalPerformanceClassification classification)
        {
            var session = BuildStandardUpperSession();
            // Barbell unavailable -> BenchId must be substituted; DumbbellId available -> both SubAlphaBenchId ("bench-alpha") and SubBetaBenchId ("bench-beta") are tied
            var request = new SessionAdaptationRequest(
                RoutineDayId,
                AvailableMinutes: null,
                AvailableEquipmentIds: [DumbbellId, CableId]);
            var catalog = BuildStandardCatalog();

            var baseline = SessionAdaptationProposalEngine.Adapt(session, request, catalog, null);
            Assert.Contains(baseline.AdaptedSession.Exercises, e => e.ExerciseId == SubAlphaBenchId);
            Assert.DoesNotContain(baseline.AdaptedSession.Exercises, e => e.ExerciseId == SubBetaBenchId);

            var history = CreateContext(
                trends:
                [
                    CreateTrend(SubBetaBenchId, "Press plano con mancuernas", classification, EvidenceLevel.Medium)
                ]);

            var personalized = SessionAdaptationProposalEngine.Adapt(session, request, catalog, history);

            Assert.Contains(personalized.AdaptedSession.Exercises, e => e.ExerciseId == SubBetaBenchId);
            Assert.DoesNotContain(personalized.AdaptedSession.Exercises, e => e.ExerciseId == SubAlphaBenchId);
            Assert.NotEqual(baseline.ProposalHash, personalized.ProposalHash);

            var subChange = Assert.Single(
                personalized.Changes,
                c => c.ChangeType == SessionAdaptationChangeType.ExerciseSubstituted && c.ExerciseId == BenchId);
            Assert.Equal(SubBetaBenchId, subChange.SubstitutedExerciseId);
            Assert.Equal(AdaptiveSubstitutionReason.EquipmentUnavailable, subChange.SubstitutionReason);

            var applied = Assert.Single(
                personalized.HistoricalInfluences!,
                i => i.Disposition == AdaptiveInfluenceDisposition.Applied);
            Assert.Equal(AdaptiveHistoricalInfluenceType.PreferHistoricallySuccessfulSubstitute, applied.InfluenceType);
            Assert.Equal(SubBetaBenchId, applied.ExerciseId);
            Assert.Equal(BenchId, applied.RelatedExerciseId);
        }

        [Fact]
        public void Substitution_HistoricallyImprovingCandidateWithUnavailableEquipment_IsDiscarded()
        {
            var session = BuildStandardUpperSession();
            // Barbell and Machine unavailable -> only Dumbbell substitutes allowed
            var request = new SessionAdaptationRequest(
                RoutineDayId,
                AvailableMinutes: null,
                AvailableEquipmentIds: [DumbbellId, CableId]);

            var history = CreateContext(
                trends:
                [
                    CreateTrend(SubGammaMachineBenchId, "Press en máquina", LongitudinalPerformanceClassification.ImprovingLoad, EvidenceLevel.High)
                ]);

            var result = SessionAdaptationProposalEngine.Adapt(session, request, BuildStandardCatalog(), history);

            Assert.Contains(result.AdaptedSession.Exercises, e => e.ExerciseId == SubAlphaBenchId);
            Assert.DoesNotContain(result.AdaptedSession.Exercises, e => e.ExerciseId == SubGammaMachineBenchId);
            Assert.Contains(
                result.HistoricalInfluences!,
                i => i.ExerciseId == SubGammaMachineBenchId &&
                     i.Disposition == AdaptiveInfluenceDisposition.Discarded &&
                     i.DiscardReason == "EquipmentUnavailableToday");
        }

        [Fact]
        public void Substitution_WhenBaselineAlreadySelectsPreferredSubstitute_DoesNotReportApplied()
        {
            var session = BuildStandardUpperSession();
            var request = new SessionAdaptationRequest(
                RoutineDayId,
                AvailableMinutes: null,
                AvailableEquipmentIds: [DumbbellId, CableId]);

            // SubAlphaBenchId already wins baseline tie-break alphabetically
            var history = CreateContext(
                trends:
                [
                    CreateTrend(SubAlphaBenchId, "Press inclinado con mancuernas", LongitudinalPerformanceClassification.ImprovingLoad, EvidenceLevel.High)
                ]);

            var baseline = SessionAdaptationProposalEngine.Adapt(session, request, BuildStandardCatalog(), null);
            var result = SessionAdaptationProposalEngine.Adapt(session, request, BuildStandardCatalog(), history);

            Assert.Equal(baseline.ProposalHash, result.ProposalHash);
            Assert.DoesNotContain(
                result.HistoricalInfluences ?? [],
                i => i.Disposition == AdaptiveInfluenceDisposition.Applied);
        }

        // =====================================================================
        // CASO D — NO ACUMULACIÓN DE RIR Y FATIGA INFORMADA
        // =====================================================================

        [Fact]
        public void Effort_RoutineAlreadyPersonalizedWithHigherRir_DoesNotAccumulateSecondHistoricalRirIncrement()
        {
            // Suppose Routine Planner LTI 1.3 already raised BenchId RIR from 2-3 to 3-4
            var session = BuildStandardUpperSession(benchMinRir: 3, benchMaxRir: 4);
            var requestNormal = new SessionAdaptationRequest(
                RoutineDayId,
                AvailableMinutes: null,
                AvailableEquipmentIds: [BarbellId, DumbbellId, CableId],
                EffortPreference: SessionEffortPreference.Normal);

            var history = CreateContext(
                exercisePatterns:
                [
                    CreateExercisePattern(BenchId, "Press banca", TrainingPatternType.RecurringExcessiveEffort, EvidenceLevel.High, 4, 4)
                ]);

            var normalResult = SessionAdaptationProposalEngine.Adapt(session, requestNormal, BuildStandardCatalog(), history);
            var benchNormal = Assert.Single(normalResult.AdaptedSession.Exercises, e => e.ExerciseId == BenchId);

            // Must stay 3-4 (ZERO second historical RIR increment!)
            Assert.Equal(3, benchNormal.Prescription.MinRir);
            Assert.Equal(4, benchNormal.Prescription.MaxRir);
            Assert.Empty(normalResult.Changes);
            Assert.Contains(
                normalResult.HistoricalInfluences!,
                i => i.InfluenceType == AdaptiveHistoricalInfluenceType.ObserveRecurringExcessiveEffort &&
                     i.Disposition == AdaptiveInfluenceDisposition.ObservedOnly &&
                     i.ExerciseId == BenchId);

            // When user explicitly asks for Lighter today, ONLY Lighter's +1 applies (3-4 -> 4-5, capped at 5)
            var requestLighter = requestNormal with { EffortPreference = SessionEffortPreference.Lighter };
            var lighterResult = SessionAdaptationProposalEngine.Adapt(session, requestLighter, BuildStandardCatalog(), history);
            var benchLighter = Assert.Single(lighterResult.AdaptedSession.Exercises, e => e.ExerciseId == BenchId);

            Assert.Equal(4, benchLighter.Prescription.MinRir);
            Assert.Equal(5, benchLighter.Prescription.MaxRir);
        }

        [Fact]
        public void ReportedFatigue_InHistoryWithoutLighterToday_NeverActivatesLighterModeOrCutsVolume()
        {
            var session = BuildStandardUpperSession();
            var request = new SessionAdaptationRequest(
                RoutineDayId,
                AvailableMinutes: null,
                AvailableEquipmentIds: [BarbellId, DumbbellId, CableId],
                EffortPreference: SessionEffortPreference.Normal);

            var history = CreateContext(
                sessionPatterns:
                [
                    new AdaptiveHistoricalSessionPattern(TrainingPatternType.RecurringReportedFatigue, EvidenceLevel.High, 4, 5, 0.8m)
                ]);

            var baseline = SessionAdaptationProposalEngine.Adapt(session, request, BuildStandardCatalog(), null);
            var result = SessionAdaptationProposalEngine.Adapt(session, request, BuildStandardCatalog(), history);

            Assert.Equal(baseline.ProposalHash, result.ProposalHash);
            Assert.Empty(result.Changes);
            Assert.Contains(
                result.HistoricalInfluences!,
                i => i.InfluenceType == AdaptiveHistoricalInfluenceType.ObserveReportedFatigue &&
                     i.Disposition == AdaptiveInfluenceDisposition.ObservedOnly);
        }

        // =====================================================================
        // CONFLICTOS Y HISTORIAL TRUNCADO
        // =====================================================================

        [Fact]
        public void ConflictsAndTruncatedHistory_PreserveConservativeBaselineBehavior()
        {
            var session = BuildStandardUpperSession();
            var request = new SessionAdaptationRequest(
                RoutineDayId,
                AvailableMinutes: 30,
                AvailableEquipmentIds: [BarbellId, DumbbellId, CableId]);
            var baseline = SessionAdaptationProposalEngine.Adapt(session, request, BuildStandardCatalog(), null);

            // 1. Conflicting signals on CurlAId (both ImprovingLoad AND High RecurringExerciseOmission) -> keeps baseline
            var conflictingHistory = CreateContext(
                trends:
                [
                    CreateTrend(CurlAId, "Curl con mancuernas", LongitudinalPerformanceClassification.ImprovingLoad, EvidenceLevel.High)
                ],
                exercisePatterns:
                [
                    CreateExercisePattern(CurlAId, "Curl con mancuernas", TrainingPatternType.RecurringExerciseOmission, EvidenceLevel.High, 4, 4)
                ]);

            var conflictResult = SessionAdaptationProposalEngine.Adapt(session, request, BuildStandardCatalog(), conflictingHistory);
            Assert.Equal(baseline.ProposalHash, conflictResult.ProposalHash);
            Assert.Contains(
                conflictResult.HistoricalInfluences!,
                i => i.ExerciseId == CurlAId &&
                     i.Disposition == AdaptiveInfluenceDisposition.Discarded &&
                     i.DiscardReason == "ConflictingProgressAndOmission");

            // 2. Truncated history blocks High omission trim priority -> keeps baseline
            var truncatedHistory = CreateContext(
                exercisePatterns:
                [
                    CreateExercisePattern(CurlAId, "Curl con mancuernas", TrainingPatternType.RecurringExerciseOmission, EvidenceLevel.High, 4, 4)
                ],
                isHistoryTruncated: true);

            var truncatedResult = SessionAdaptationProposalEngine.Adapt(session, request, BuildStandardCatalog(), truncatedHistory);
            Assert.Equal(baseline.ProposalHash, truncatedResult.ProposalHash);
            Assert.Contains(
                truncatedResult.HistoricalInfluences!,
                i => i.ReasonCode == "HistoryTruncated");
        }

        // =====================================================================
        // DI COMPOSITION, SINGLE GROUPED QUERY, USER ISOLATION & CONFIRMATION
        // =====================================================================

        [Fact]
        public void DependencyInjection_RegistersGeneratorsWithSessionRepositoryConstructorInjection()
        {
            var services = new ServiceCollection();
            services.AddApplication();

            Assert.Contains(services, d =>
                d.ServiceType == typeof(SessionAdaptationProposalGenerator) &&
                d.Lifetime == ServiceLifetime.Scoped);
            Assert.Contains(services, d =>
                d.ServiceType == typeof(RoutinePlannerProposalGenerator) &&
                d.Lifetime == ServiceLifetime.Scoped);

            var adaptiveCtors = typeof(SessionAdaptationProposalGenerator).GetConstructors();
            Assert.Single(adaptiveCtors);
            Assert.Contains(
                adaptiveCtors[0].GetParameters(),
                p => p.ParameterType == typeof(ITrainingSessionRepository));

            var plannerCtors = typeof(RoutinePlannerProposalGenerator).GetConstructors();
            Assert.Single(plannerCtors);
            Assert.Contains(
                plannerCtors[0].GetParameters(),
                p => p.ParameterType == typeof(ITrainingSessionRepository));
        }

        [Fact]
        public async Task ConfirmationFlow_PersonalizedProposal_SupportsConfirmIdempotencyStalenessAndObservationalStability()
        {
            const string userId = "user-confirm";
            var routineDay = BuildDomainRoutineDay(userId);
            var omissionSessions = BuildOmissionHistorySessions(CurlAId, "Curl con mancuernas", count: 4);

            var sessionRepo = new FakePatternSessionRepository(userId, omissionSessions);
            var timeProvider = new FixedTimeProvider(NowUtc);
            var generator = new SessionAdaptationProposalGenerator(
                new FakeRoutineRepository(userId, routineDay),
                new FakeProfileRepository(userId),
                new FakeExerciseRepository(BuildDomainExercises()),
                sessionRepo,
                timeProvider);

            var proposal = await generator.GenerateForUserAsync(
                userId,
                routineDay.Id,
                availableMinutes: 30,
                availableEquipmentIds: [BarbellId, DumbbellId, CableId],
                excludedExerciseIds: null,
                effortPreference: SessionEffortPreference.Normal);

            Assert.Equal(1, sessionRepo.PatternQueryCalls);
            Assert.DoesNotContain(proposal.AdaptedSession.Exercises, e => e.ExerciseId == CurlAId);
            Assert.Contains(proposal.AdaptedSession.Exercises, e => e.ExerciseId == TricepsBId);

            var handler = new ConfirmSessionAdaptationProposalCommandHandler(
                new FakeCurrentUserService(userId),
                generator,
                sessionRepo);

            var confirmCommand = new ConfirmSessionAdaptationProposalCommand(
                proposal.AdaptationProposalId.ToString(),
                proposal.ProposalHash,
                routineDay.Id,
                AvailableMinutes: 30,
                AvailableEquipmentIds: [BarbellId, DumbbellId, CableId],
                ExcludedExerciseIds: null,
                EffortPreference: SessionEffortPreference.Normal);

            // 1. First confirmation persists exact adapted session & primary adaptation audit
            var first = await handler.Handle(confirmCommand, CancellationToken.None);
            Assert.True(first.CreatedNow);
            Assert.Equal(proposal.AdaptationProposalId.ToString(), first.ProposalId);
            Assert.NotNull(sessionRepo.ConfirmedSession);
            Assert.DoesNotContain(sessionRepo.ConfirmedSession!.Ejercicios, e => e.EjercicioId == CurlAId);
            Assert.Contains(sessionRepo.ConfirmedSession.Ejercicios, e => e.EjercicioId == TricepsBId);
            Assert.Contains(
                sessionRepo.ConfirmedAdaptation!.Cambios,
                c => c.TipoCambio == TipoCambioAdaptacionSesion.AccesorioEliminadoPorTiempo &&
                     c.EjercicioOriginalId == CurlAId);

            // 2. Idempotent repeat returns same session with CreatedNow = false
            var second = await handler.Handle(confirmCommand, CancellationToken.None);
            Assert.False(second.CreatedNow);
            Assert.Equal(first.SessionId, second.SessionId);

            // 3. Observational-only history change (e.g. fatigue reported, does not change adapted session) does NOT invalidate proposal
            sessionRepo.SetSessions(
                BuildOmissionHistorySessions(CurlAId, "Curl con mancuernas", count: 4, includeFatigueLiveAdaptation: true));
            var third = await handler.Handle(confirmCommand, CancellationToken.None);
            Assert.Equal(first.SessionId, third.SessionId);

            // 4. Relevant history change that alters adapted proposal (omission history cleared) -> ConflictException (stale!)
            sessionRepo.SetSessions([]);
            await Assert.ThrowsAsync<ConflictException>(() =>
                handler.Handle(confirmCommand, CancellationToken.None));
        }

        // =====================================================================
        // HELPERS
        // =====================================================================

        private static PlannedAdaptiveSession BuildStandardUpperSession(int benchMinRir = 2, int benchMaxRir = 3)
        {
            return new PlannedAdaptiveSession(
                RoutineDayId,
                [
                    new PlannedAdaptiveExercise(
                        SourceBenchId, BenchId, "barbell-bench-press", "Press banca", 1,
                        PatronMovimiento.EmpujeHorizontal, TipoEjercicio.Compuesto, "Pecho",
                        ["Triceps", "Hombros"], [BarbellId], true,
                        new AdaptiveTrainingPrescription(4, 6, 10, benchMinRir, benchMaxRir, 120, null)),
                    new PlannedAdaptiveExercise(
                        SourceRowId, RowId, "barbell-row", "Remo con barra", 2,
                        PatronMovimiento.TraccionHorizontal, TipoEjercicio.Compuesto, "Espalda",
                        ["Biceps"], [BarbellId], true,
                        new AdaptiveTrainingPrescription(4, 8, 12, 2, 3, 120, null)),
                    new PlannedAdaptiveExercise(
                        SourceCurlAId, CurlAId, "dumbbell-curl", "Curl con mancuernas", 3,
                        PatronMovimiento.FlexionCodo, TipoEjercicio.Aislamiento, "Biceps",
                        [], [DumbbellId], false,
                        new AdaptiveTrainingPrescription(3, 10, 15, 2, 3, 60, null)),
                    new PlannedAdaptiveExercise(
                        SourceTricepsBId, TricepsBId, "cable-triceps", "Extensión de tríceps", 4,
                        PatronMovimiento.ExtensionCodo, TipoEjercicio.Aislamiento, "Triceps",
                        [], [CableId], false,
                        new AdaptiveTrainingPrescription(3, 10, 15, 2, 3, 60, null))
                ],
                Guid.Parse("cccc0001-0000-0000-0000-000000000001"),
                NowUtc.AddDays(-10));
        }

        private static IReadOnlyCollection<AdaptiveSubstitutionCandidate> BuildStandardCatalog()
        {
            return
            [
                new AdaptiveSubstitutionCandidate(
                    BenchId, "barbell-bench-press", "Press banca",
                    PatronMovimiento.EmpujeHorizontal, TipoEjercicio.Compuesto, "Pecho",
                    ["Triceps", "Hombros"], true, [BarbellId]),
                new AdaptiveSubstitutionCandidate(
                    SubAlphaBenchId, "bench-alpha", "Press inclinado con mancuernas",
                    PatronMovimiento.EmpujeHorizontal, TipoEjercicio.Compuesto, "Pecho",
                    ["Triceps", "Hombros"], true, [DumbbellId]),
                new AdaptiveSubstitutionCandidate(
                    SubBetaBenchId, "bench-beta", "Press plano con mancuernas",
                    PatronMovimiento.EmpujeHorizontal, TipoEjercicio.Compuesto, "Pecho",
                    ["Triceps", "Hombros"], true, [DumbbellId]),
                new AdaptiveSubstitutionCandidate(
                    SubGammaMachineBenchId, "bench-gamma", "Press en máquina",
                    PatronMovimiento.EmpujeHorizontal, TipoEjercicio.Compuesto, "Pecho",
                    ["Triceps", "Hombros"], true, [MachineId]),
                new AdaptiveSubstitutionCandidate(
                    RowId, "barbell-row", "Remo con barra",
                    PatronMovimiento.TraccionHorizontal, TipoEjercicio.Compuesto, "Espalda",
                    ["Biceps"], true, [BarbellId]),
                new AdaptiveSubstitutionCandidate(
                    CurlAId, "dumbbell-curl", "Curl con mancuernas",
                    PatronMovimiento.FlexionCodo, TipoEjercicio.Aislamiento, "Biceps",
                    [], true, [DumbbellId]),
                new AdaptiveSubstitutionCandidate(
                    TricepsBId, "cable-triceps", "Extensión de tríceps",
                    PatronMovimiento.ExtensionCodo, TipoEjercicio.Aislamiento, "Triceps",
                    [], true, [CableId])
            ];
        }

        private static AdaptiveTrainingHistoricalContext CreateContext(
            IReadOnlyList<AdaptiveHistoricalExerciseTrend>? trends = null,
            IReadOnlyList<AdaptiveHistoricalExercisePattern>? exercisePatterns = null,
            IReadOnlyList<AdaptiveHistoricalSessionPattern>? sessionPatterns = null,
            bool isHistoryTruncated = false)
        {
            var trendsDict = (trends ?? []).ToDictionary(t => t.ExerciseId);
            var patternsDict = (exercisePatterns ?? [])
                .GroupBy(p => p.ExerciseId)
                .ToDictionary(g => g.Key, g => (IReadOnlyList<AdaptiveHistoricalExercisePattern>)g.ToArray());

            return new AdaptiveTrainingHistoricalContext(
                NowUtc,
                TrainingPatternPolicy.Default.PolicyVersion,
                NowUtc.AddDays(-56),
                NowUtc,
                SessionsConsidered: 5,
                IsHistoryTruncated: isHistoryTruncated,
                ExerciseTrendsById: trendsDict,
                ExercisePatternsById: patternsDict,
                SessionPatterns: sessionPatterns ?? [],
                HistoricalAvailableMinutesMedian: null,
                Limitations: []);
        }

        private static AdaptiveHistoricalExerciseTrend CreateTrend(
            Guid exerciseId,
            string name,
            LongitudinalPerformanceClassification classification,
            EvidenceLevel evidence)
        {
            return new AdaptiveHistoricalExerciseTrend(
                exerciseId,
                name,
                classification,
                [],
                evidence,
                ComparableSessionCount: 4,
                InterpretationLimitations: []);
        }

        private static AdaptiveHistoricalExercisePattern CreateExercisePattern(
            Guid exerciseId,
            string name,
            TrainingPatternType type,
            EvidenceLevel evidence,
            int occurrences,
            int opportunities)
        {
            return new AdaptiveHistoricalExercisePattern(
                exerciseId,
                name,
                type,
                evidence,
                occurrences,
                opportunities,
                opportunities > 0 ? (decimal)occurrences / opportunities : 0m);
        }

        private static IReadOnlyList<HistoricalSessionPatternSnapshot> BuildOmissionHistorySessions(
            Guid exerciseId,
            string exerciseName,
            int count,
            bool includeFatigueLiveAdaptation = false)
        {
            var list = new List<HistoricalSessionPatternSnapshot>();
            for (var i = 0; i < count; i++)
            {
                var sessionId = Guid.NewGuid();
                var startedAt = NowUtc.AddDays(-(count - i) * 7);
                var liveAdaptations = includeFatigueLiveAdaptation
                    ? new[]
                    {
                        new HistoricalLiveCoachAdaptationRecord(
                            Guid.NewGuid(),
                            TipoAdaptacionLiveCoach.Fatiga,
                            startedAt.AddMinutes(15),
                            null, null, null, null, null, null, null, null, null, null)
                    }
                    : Array.Empty<HistoricalLiveCoachAdaptationRecord>();

                list.Add(new HistoricalSessionPatternSnapshot(
                    sessionId,
                    startedAt,
                    startedAt.AddMinutes(40),
                    EstadoSesionEntrenamiento.Completada,
                    PreSessionAdaptation: null,
                    LiveCoachAdaptations: liveAdaptations,
                    Exercises:
                    [
                        new HistoricalSessionExerciseRecord(
                            Guid.NewGuid(),
                            exerciseId,
                            exerciseName,
                            "Biceps",
                            [],
                            Order: 3,
                            IsOmitted: true,
                            new ProgressPrescriptionSnapshot(3, 10, 15, 2, 3, 60),
                            CompletedSets: [])
                    ]));
            }

            return list;
        }

        private static IReadOnlyList<Ejercicio> BuildDomainExercises()
        {
            var list = new List<Ejercicio>();
            foreach (var c in BuildStandardCatalog())
            {
                var ex = new Ejercicio
                {
                    Id = c.ExerciseId,
                    Nombre = c.Name,
                    GrupoMuscularPrincipal = c.PrimaryMuscleGroup,
                    Activo = true
                };
                ex.ConfigurarMetadataPlanificacion(
                    c.Code!,
                    c.MovementPattern!.Value,
                    c.ExerciseType!.Value,
                    c.SecondaryMuscleGroups);
                ex.DefinirEquipamientos(c.RequiredEquipmentIds);
                list.Add(ex);
            }

            return list;
        }

        private static DiaRutina BuildDomainRoutineDay(string userId)
        {
            var rutina = new Rutina(userId, "Upper Lower", "Test");
            var dia = rutina.AgregarDia("Upper A", "Upper", 1, DiaSemana.Lunes);
            SetId(dia, RoutineDayId);
            typeof(DiaRutina).GetProperty(nameof(DiaRutina.Rutina))!.SetValue(dia, rutina);

            var e1 = dia.AgregarEjercicio(BenchId, 4, 6, 10, 2, 3, 120, 1, null, isRequiredForAdaptation: true);
            SetId(e1, SourceBenchId);
            var e2 = dia.AgregarEjercicio(RowId, 4, 8, 12, 2, 3, 120, 2, null, isRequiredForAdaptation: true);
            SetId(e2, SourceRowId);
            var e3 = dia.AgregarEjercicio(CurlAId, 3, 10, 15, 2, 3, 60, 3, null, isRequiredForAdaptation: false);
            SetId(e3, SourceCurlAId);
            var e4 = dia.AgregarEjercicio(TricepsBId, 3, 10, 15, 2, 3, 60, 4, null, isRequiredForAdaptation: false);
            SetId(e4, SourceTricepsBId);

            return dia;
        }

        private static void SetId<T>(T entity, Guid id) where T : class
        {
            var prop = typeof(T).GetProperty("Id")!;
            prop.SetValue(entity, id);
        }

        private sealed class FixedTimeProvider(DateTime utcNow) : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => new(utcNow, TimeSpan.Zero);
        }

        private sealed class FakeCurrentUserService(string userId) : ICurrentUserService
        {
            public string? UserId => userId;
        }

        private sealed class FakeProfileRepository(string userId) : ITrainingProfileRepository
        {
            public Task<PerfilEntrenamiento?> GetByUserIdAsync(string id, CancellationToken cancellationToken = default)
            {
                if (id != userId) return Task.FromResult<PerfilEntrenamiento?>(null);
                var profile = new PerfilEntrenamiento(
                    userId,
                    ObjetivoEntrenamiento.GanarMasaMuscular,
                    NivelExperiencia.Intermedio,
                    28,
                    Sexo.Masculino,
                    80m,
                    4,
                    45,
                    EntornoEntrenamiento.GimnasioComercial);
                profile.DefinirEquipamientos([BarbellId, DumbbellId, CableId]);
                return Task.FromResult<PerfilEntrenamiento?>(profile);
            }

            public Task AddAsync(PerfilEntrenamiento perfil, CancellationToken cancellationToken = default) => Task.CompletedTask;
            public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        }

        private sealed class FakeExerciseRepository(IReadOnlyCollection<Ejercicio> exercises) : IExerciseRepository
        {
            public Task<IReadOnlyCollection<Ejercicio>> GetActiveAsync(CancellationToken cancellationToken = default) =>
                Task.FromResult(exercises);

            public Task<Ejercicio?> GetActiveByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
                Task.FromResult(exercises.FirstOrDefault(e => e.Id == id));

            public Task<Ejercicio?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
                Task.FromResult(exercises.FirstOrDefault(e => e.Id == id));

            public Task<IReadOnlyCollection<Guid>> GetValidActiveIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
            {
                var set = ids.ToHashSet();
                return Task.FromResult<IReadOnlyCollection<Guid>>(exercises.Where(e => set.Contains(e.Id)).Select(e => e.Id).ToArray());
            }
        }

        private sealed class FakeEquipmentRepository : IEquipmentRepository
        {
            public Task<IReadOnlyCollection<Equipamiento>> GetActiveAsync(CancellationToken cancellationToken = default) =>
                GetByIdsAsync([BarbellId, DumbbellId, CableId, MachineId], cancellationToken);

            public Task<IReadOnlyCollection<Equipamiento>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
            {
                var all = new[]
                {
                    CreateEquipment(BarbellId, "Barra", CategoriaEquipamiento.Barras),
                    CreateEquipment(DumbbellId, "Mancuernas", CategoriaEquipamiento.PesasLibres),
                    CreateEquipment(CableId, "Polea", CategoriaEquipamiento.Poleas),
                    CreateEquipment(MachineId, "Máquina", CategoriaEquipamiento.Maquinas)
                };
                var set = ids.ToHashSet();
                return Task.FromResult<IReadOnlyCollection<Equipamiento>>(all.Where(e => set.Contains(e.Id)).ToArray());
            }

            public Task<IReadOnlyCollection<Guid>> GetValidActiveIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default) =>
                Task.FromResult<IReadOnlyCollection<Guid>>(ids.Distinct().ToArray());

            private static Equipamiento CreateEquipment(Guid id, string name, CategoriaEquipamiento category)
            {
                var eq = new Equipamiento(name, category);
                SetId(eq, id);
                return eq;
            }
        }

        private sealed class FakeRoutineRepository(string userId, DiaRutina day) : IRoutineRepository
        {
            public Task<IReadOnlyCollection<Rutina>> GetByUserIdAsync(string id, CancellationToken cancellationToken = default) =>
                Task.FromResult<IReadOnlyCollection<Rutina>>(id == userId ? [day.Rutina] : []);
            public Task<Rutina?> GetDetailByIdAndUserIdAsync(Guid id, string uId, CancellationToken cancellationToken = default) =>
                Task.FromResult<Rutina?>(uId == userId && day.RutinaId == id ? day.Rutina : null);
            public Task<Rutina?> GetForUpdateByIdAndUserIdAsync(Guid id, string uId, CancellationToken cancellationToken = default) =>
                Task.FromResult<Rutina?>(uId == userId && day.RutinaId == id ? day.Rutina : null);
            public Task<DiaRutina?> GetDayByIdAndUserIdAsync(Guid id, string uId, CancellationToken cancellationToken = default) =>
                Task.FromResult<DiaRutina?>(uId == userId && day.Id == id ? day : null);
            public Task<bool> HasActiveSessionAsync(Guid routineId, string uId, CancellationToken cancellationToken = default) =>
                Task.FromResult(false);
            public Task<RoutineProposalPersistenceResult> ConfirmPlannerProposalAsync(Rutina routine, CancellationToken cancellationToken = default) =>
                throw new NotImplementedException();
            public Task AddAsync(Rutina rutina, CancellationToken cancellationToken = default) => Task.CompletedTask;
            public void Remove(Rutina rutina) { }
            public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        }

        private sealed class FakePatternSessionRepository(
            string userId,
            IReadOnlyList<HistoricalSessionPatternSnapshot> sessions) : ITrainingSessionRepository
        {
            private IReadOnlyList<HistoricalSessionPatternSnapshot> _sessions = sessions;
            private readonly Dictionary<string, (Guid SessionId, SesionEntrenamiento Session, SesionAdaptacion Adaptation)> _confirmedByProposal = new(StringComparer.OrdinalIgnoreCase);

            public int PatternQueryCalls { get; private set; }
            public string? LastQueriedUserId { get; private set; }
            public SesionEntrenamiento? ConfirmedSession { get; private set; }
            public SesionAdaptacion? ConfirmedAdaptation { get; private set; }

            public void SetSessions(IReadOnlyList<HistoricalSessionPatternSnapshot> nextSessions) =>
                _sessions = nextSessions;

            public Task<TrainingPatternHistoryQueryResult> GetCompletedSessionsForPatternAnalysisAsync(
                string queriedUserId,
                DateTime windowStartUtc,
                DateTime windowEndUtc,
                int maxDistinctSessions,
                CancellationToken cancellationToken = default)
            {
                PatternQueryCalls++;
                LastQueriedUserId = queriedUserId;
                var result = queriedUserId == userId ? _sessions : [];
                return Task.FromResult(new TrainingPatternHistoryQueryResult(result, HasMoreSessionsInWindow: false));
            }

            public Task<AdaptiveSessionPersistenceResult> ConfirmAdaptiveSessionAsync(
                SesionEntrenamiento session,
                SesionAdaptacion adaptation,
                CancellationToken cancellationToken = default)
            {
                if (_confirmedByProposal.TryGetValue(adaptation.AdaptationProposalId, out var existing))
                {
                    return Task.FromResult(new AdaptiveSessionPersistenceResult(
                        existing.SessionId,
                        adaptation.AdaptationProposalId,
                        CreatedNow: false));
                }

                ConfirmedSession = session;
                ConfirmedAdaptation = adaptation;
                _confirmedByProposal[adaptation.AdaptationProposalId] = (session.Id, session, adaptation);

                return Task.FromResult(new AdaptiveSessionPersistenceResult(
                    session.Id,
                    adaptation.AdaptationProposalId,
                    CreatedNow: true));
            }

            public Task<bool> HasActiveSessionAsync(string uId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<SesionEntrenamiento?> GetActiveByUserIdAsync(string uId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<SesionEntrenamiento?> GetByIdAndUserIdAsync(Guid sessionId, string uId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<IReadOnlyCollection<Entrenate.Application.TrainingSessions.DTOs.TrainingSessionHistorySummaryDto>> GetHistoryByUserIdAsync(string uId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<IReadOnlyCollection<DateTime>> GetCompletedSessionStartTimesByUserIdAsync(string uId, DateTime fromUtc, DateTime toUtcExclusive, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<SesionEntrenamiento?> GetByIdAndUserIdAsNoTrackingAsync(Guid sessionId, string uId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<IReadOnlyCollection<Entrenate.Application.Progress.DTOs.ExerciseProgressEntryDto>> GetCompletedExerciseProgressByUserIdAsync(Guid exerciseId, string uId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<IReadOnlyCollection<Entrenate.Application.Progress.DTOs.ExerciseProgressEntryDto>> GetCompletedExerciseProgressTrendByUserIdAsync(Guid exerciseId, string uId, DateTime? fromUtc, DateTime? toUtcExclusive, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<bool> HasCompletedExerciseProgressByUserIdAsync(Guid exerciseId, string uId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<IReadOnlyCollection<Entrenate.Application.Progress.DTOs.ExerciseProgressHubSourceDto>> GetCompletedExerciseProgressHubByUserIdAsync(string uId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<IReadOnlyCollection<ProgressExposure>> GetRecentCompletedExerciseExposuresByUserIdAsync(Guid exerciseId, string uId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<IReadOnlyCollection<LongitudinalHistoricalExposure>> GetLongitudinalExerciseExposuresByUserIdAsync(Guid exerciseId, string uId, DateTime fromUtc, DateTime toUtcInclusive, int maxDistinctSessions, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task AddAsync(SesionEntrenamiento sesion, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task SaveChangesAsync(CancellationToken cancellationToken = default) => throw new NotImplementedException();
        }
    }
}
