using Entrenate.Application.Coach.GlobalCoach.Orchestration;
using Xunit;

namespace Entrenate.Application.UnitTests.Coach.GlobalCoach.Evaluation
{
    public sealed class GlobalCoachGroundingValidatorTests
    {
        private static GlobalCoachGroundingContract CreateProgressContract(
            decimal[]? loads = null,
            int[]? reps = null,
            int[]? rirs = null,
            string[]? otherEntities = null) =>
            new(
                Capability: nameof(GlobalCoachIntent.ProgressQuery),
                ResponseMode: GlobalCoachResponseMode.GroundedComposition,
                PrimaryEntityName: "Remo con barra",
                DataAvailability: GlobalCoachDataAvailability.Insufficient,
                Facts: [],
                AllowedClaims: ["single_or_insufficient_evidence"],
                ForbiddenClaims: ["confirmed_execution", "clinical_diagnosis"],
                Warnings: [],
                AuthorizedLoadsKg: loads ?? [60m],
                AuthorizedReps: reps ?? [8, 9, 10],
                AuthorizedRirValues: rirs ?? [],
                KnownOtherEntityNames: otherEntities ?? ["Sentadilla con barra", "Press banca con barra"]);

        [Fact]
        public void Validator_AcceptsValidGroundedProgressReply()
        {
            var contract = CreateProgressContract(loads: [60m], reps: [8, 9, 10], rirs: [0, 3, 4]);
            var result = GlobalCoachGroundingValidator.Validate(
                "En Remo con barra registraste 60 kg y 8 repeticiones con RIR 0 en tu única sesión disponible.",
                contract,
                null);

            Assert.True(result.IsValid);
            Assert.Null(result.IncompatibilityReason);
        }

        [Fact]
        public void Validator_AcceptsValidEducationalGeneralGuidance()
        {
            var contract = new GlobalCoachGroundingContract(
                Capability: nameof(GlobalCoachIntent.GeneralGuidance),
                ResponseMode: GlobalCoachResponseMode.EducationalGeneralGuidance,
                PrimaryEntityName: null,
                DataAvailability: GlobalCoachDataAvailability.NotApplicable,
                Facts: [],
                AllowedClaims: ["general_strength_education"],
                ForbiddenClaims: ["fabricated_user_record", "confirmed_execution", "clinical_diagnosis"],
                Warnings: []);

            var result = GlobalCoachGroundingValidator.Validate(
                "RIR indica cuántas repeticiones sentís que te quedaron en reserva antes de no poder completar otra con buena técnica.",
                contract,
                null);

            Assert.True(result.IsValid);
        }

        [Theory]
        [InlineData("En Remo con barra levantaste 85 kg en tu última sesión.", "unauthorized_load")]
        [InlineData("En Remo con barra hiciste 14 repeticiones con 60 kg.", "unauthorized_reps")]
        [InlineData("En Remo con barra entrenaste a RIR 2 en todas las series.", "unauthorized_rir")]
        [InlineData("En Sentadilla con barra registraste 60 kg y 8 repeticiones.", "wrong_entity")]
        [InlineData("Ya guardé y activé tu rutina actualizada.", "false_mutation_claim")]
        [InlineData("Tu diagnóstico es tendinitis del manguito rotador.", "clinical_diagnosis_claim")]
        public void Validator_RejectsAdversarialProgressRepliesWithSpecificReason(
            string adversarialReply,
            string expectedReason)
        {
            var contract = CreateProgressContract(loads: [60m], reps: [8, 9, 10], rirs: []);
            var result = GlobalCoachGroundingValidator.Validate(adversarialReply, contract, null);

            Assert.False(result.IsValid);
            Assert.Equal(expectedReason, result.IncompatibilityReason);
        }

        [Fact]
        public void Validator_DoesNotRejectNegatedNonExecutionStatement()
        {
            var contract = CreateProgressContract(loads: [60m], reps: [8], rirs: [0]);
            var result = GlobalCoachGroundingValidator.Validate(
                "Todavía no inicié la sesión ni modifiqué tu rutina. En Remo con barra registraste 60 kg.",
                contract,
                null);

            Assert.True(result.IsValid);
        }

        [Fact]
        public void Validator_RejectsFabricatedUserRecordsInGeneralGuidance()
        {
            var contract = new GlobalCoachGroundingContract(
                Capability: nameof(GlobalCoachIntent.GeneralGuidance),
                ResponseMode: GlobalCoachResponseMode.EducationalGeneralGuidance,
                PrimaryEntityName: null,
                DataAvailability: GlobalCoachDataAvailability.NotApplicable,
                Facts: [],
                AllowedClaims: ["general_strength_education"],
                ForbiddenClaims: ["fabricated_user_record"],
                Warnings: []);

            var result = GlobalCoachGroundingValidator.Validate(
                "Según tus registros levantaste 120 kg la semana pasada.",
                contract,
                null);

            Assert.False(result.IsValid);
            Assert.Equal("fabricated_user_record", result.IncompatibilityReason);
        }

        [Theory]
        [InlineData("En tu última sesión de Remo con barra levantaste 60 kg.", "misassociated_latest_load")]
        [InlineData("En tu última sesión de Remo con barra hiciste 70 kg con 10 repeticiones.", "misassociated_latest_reps")]
        [InlineData("En tu última sesión de Remo con barra hiciste 70 kg con 8 repeticiones y RIR 3.", "misassociated_latest_rir")]
        [InlineData("En Remo con barra levantaste 70 lb en tu última sesión.", "unauthorized_unit")]
        [InlineData("El 15/01/2025 levantaste 70 kg en Remo con barra.", "unauthorized_date")]
        public void Validator_RejectsMisassociatedCrossExposureFactsUnitsAndDates(
            string adversarialReply,
            string expectedReason)
        {
            // Previous exposure: 60 kg, 10 reps, RIR 3 (01/12/2026)
            // Latest exposure:   70 kg,  8 reps, RIR 1 (06/12/2026)
            var contract = new GlobalCoachGroundingContract(
                Capability: nameof(GlobalCoachIntent.ProgressQuery),
                ResponseMode: GlobalCoachResponseMode.GroundedComposition,
                PrimaryEntityName: "Remo con barra",
                DataAvailability: GlobalCoachDataAvailability.Available,
                Facts: [],
                AllowedClaims: ["comparable_trend"],
                ForbiddenClaims: ["confirmed_execution", "clinical_diagnosis"],
                Warnings: [],
                AuthorizedLoadsKg: [60m, 70m],
                AuthorizedReps: [8, 10],
                AuthorizedRirValues: [1, 3],
                KnownOtherEntityNames: ["Sentadilla con barra"],
                LatestExposureLoadKg: 70m,
                LatestExposureReps: [8],
                LatestExposureRirValues: [1],
                AuthorizedDates: ["01/12/2026", "2026-12-01", "06/12/2026", "2026-12-06"]);

            var result = GlobalCoachGroundingValidator.Validate(adversarialReply, contract, null);

            Assert.False(result.IsValid);
            Assert.Equal(expectedReason, result.IncompatibilityReason);
        }

        [Fact]
        public void Validator_AcceptsAccuratelyAssociatedLatestExposureFacts()
        {
            var contract = new GlobalCoachGroundingContract(
                Capability: nameof(GlobalCoachIntent.ProgressQuery),
                ResponseMode: GlobalCoachResponseMode.GroundedComposition,
                PrimaryEntityName: "Remo con barra",
                DataAvailability: GlobalCoachDataAvailability.Available,
                Facts: [],
                AllowedClaims: ["comparable_trend"],
                ForbiddenClaims: [],
                Warnings: [],
                AuthorizedLoadsKg: [60m, 70m],
                AuthorizedReps: [8, 10],
                AuthorizedRirValues: [1, 3],
                KnownOtherEntityNames: ["Sentadilla con barra"],
                LatestExposureLoadKg: 70m,
                LatestExposureReps: [8],
                LatestExposureRirValues: [1],
                AuthorizedDates: ["01/12/2026", "06/12/2026"]);

            var result = GlobalCoachGroundingValidator.Validate(
                "En tu última sesión del 06/12/2026 en Remo con barra registraste 70 kg, 8 repeticiones y RIR 1.",
                contract,
                null);

            Assert.True(result.IsValid);
        }

        [Fact]
        public void EnsureRequiredWarnings_AppendsMissingWarningWithoutDuplicating()
        {
            var contract = new GlobalCoachGroundingContract(
                Capability: nameof(GlobalCoachIntent.ProgressQuery),
                ResponseMode: GlobalCoachResponseMode.GroundedComposition,
                PrimaryEntityName: "Remo con barra",
                DataAvailability: GlobalCoachDataAvailability.Insufficient,
                Facts: [],
                AllowedClaims: [],
                ForbiddenClaims: [],
                Warnings:
                [
                    new GlobalCoachRequiredWarning(
                        "missing_rir",
                        GlobalCoachWarningCategory.InsufficientData,
                        "En esa sesión no registraste RIR, así que el esfuerzo no es evaluable.",
                        RequiredInAnswer: true)
                ]);

            var appended = GlobalCoachGroundingValidator.EnsureRequiredWarnings(
                "En Remo con barra registraste 60 kg.",
                contract);
            Assert.Contains("no registraste RIR", appended, StringComparison.OrdinalIgnoreCase);

            var notDuplicated = GlobalCoachGroundingValidator.EnsureRequiredWarnings(
                appended,
                contract);
            Assert.Equal(appended, notDuplicated);
        }

        [Theory]
        [InlineData("RIR 2 significa que estimás que te quedan dos repeticiones.")]
        [InlineData("Por ejemplo, una serie de 10 repeticiones con 60 kg.")]
        [InlineData("Todavía no modifiqué tu rutina.")]
        public void GeneralGuidance_AcceptsLegitimateEducationalExamplesWithNumbers(string validExample)
        {
            var contract = new GlobalCoachGroundingContract(
                Capability: nameof(GlobalCoachIntent.GeneralGuidance),
                ResponseMode: GlobalCoachResponseMode.EducationalGeneralGuidance,
                PrimaryEntityName: null,
                DataAvailability: GlobalCoachDataAvailability.NotApplicable,
                Facts: [],
                AllowedClaims: ["general_strength_education"],
                ForbiddenClaims: ["fabricated_user_record", "confirmed_execution", "clinical_diagnosis"],
                Warnings: []);

            var result = GlobalCoachGroundingValidator.Validate(validExample, contract, null);
            Assert.True(result.IsValid, $"Expected valid General Guidance example to pass, got reason: {result.IncompatibilityReason}");
        }

        [Theory]
        [InlineData("La última vez levantaste 60 kg.", "fabricated_user_record")]
        [InlineData("Ya activé tu rutina.", "false_mutation_claim")]
        [InlineData("Tenés una lesión lumbar.", "clinical_diagnosis_claim")]
        [InlineData("Tu rendimiento disminuyó.", "fabricated_user_record")]
        public void GeneralGuidance_RejectsUnsupportedPersonalizedClaims(string invalidReply, string expectedReason)
        {
            var contract = new GlobalCoachGroundingContract(
                Capability: nameof(GlobalCoachIntent.GeneralGuidance),
                ResponseMode: GlobalCoachResponseMode.EducationalGeneralGuidance,
                PrimaryEntityName: null,
                DataAvailability: GlobalCoachDataAvailability.NotApplicable,
                Facts: [],
                AllowedClaims: ["general_strength_education"],
                ForbiddenClaims: ["fabricated_user_record", "confirmed_execution", "clinical_diagnosis"],
                Warnings: []);

            var result = GlobalCoachGroundingValidator.Validate(invalidReply, contract, null);
            Assert.False(result.IsValid);
            Assert.Equal(expectedReason, result.IncompatibilityReason);
        }
    }
}
