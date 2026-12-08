using Entrenate.Application.Coach.GlobalCoach.Context;
using Entrenate.Application.Coach.GlobalCoach.Orchestration;
using Entrenate.Domain.Enums;
using Xunit;

namespace Entrenate.Application.UnitTests.Coach.GlobalCoach.Orchestration
{
    public sealed class GlobalCoachRoutineConstraintGuardTests
    {
        private static GlobalCoachProfileContext DefaultGymProfile => new(
            Goal: ObjetivoEntrenamiento.GanarMasaMuscular,
            ExperienceLevel: NivelExperiencia.Principiante,
            TrainingDaysPerWeek: 4,
            PreferredDays: [DiaSemana.Lunes, DiaSemana.Martes, DiaSemana.Jueves, DiaSemana.Viernes],
            SessionDurationMinutes: 60,
            TrainingEnvironment: EntornoEntrenamiento.GimnasioComercial,
            ConfiguredEquipmentCount: 9);

        [Theory]
        [InlineData("Preparame una rutina basada en mi perfil")]
        [InlineData("Armame mi primera rutina")]
        [InlineData("Quiero una rutina de cuatro días")]
        [InlineData("Preparame una rutina completa que incluya piernas")]
        [InlineData("Quiero una rutina general, no solamente de piernas")]
        public void Evaluate_CompatibleAndInclusiveRequests_ReturnCompatible(string message)
        {
            var result = GlobalCoachRoutineConstraintGuard.Evaluate(message, DefaultGymProfile, null);
            Assert.Equal(RoutineConstraintGuardOutcome.Compatible, result.Outcome);
        }

        [Fact]
        public void Evaluate_AmbiguousRoutineOfLegs_RequestsFocusClarification()
        {
            var result = GlobalCoachRoutineConstraintGuard.Evaluate(
                "Preparame una rutina de piernas",
                DefaultGymProfile,
                null);

            Assert.Equal(RoutineConstraintGuardOutcome.AmbiguousMuscleSpecialization, result.Outcome);
            Assert.Equal("piernas", result.DetectedMuscleLabel);
            Assert.False(result.AllowCurrentProfileFallback);
            Assert.Contains("piernas", result.Explanation!, StringComparison.OrdinalIgnoreCase);
        }

        [Theory]
        [InlineData("Armame una rutina exclusivamente de piernas", "piernas")]
        [InlineData("Quiero darle más prioridad al pecho", "pecho")]
        [InlineData("Quiero una rutina enfocada en espalda", "espalda")]
        [InlineData("Dale prioridad a los glúteos", "glúteos")]
        [InlineData("Solo quiero entrenar tren superior", "tren superior")]
        [InlineData("Quiero desarrollar más los hombros", "hombros")]
        public void Evaluate_ExplicitMuscleSpecializationOrPriority_ReturnsUnsupportedConstraint(
            string message,
            string expectedMuscle)
        {
            var result = GlobalCoachRoutineConstraintGuard.Evaluate(message, DefaultGymProfile, null);
            Assert.Equal(RoutineConstraintGuardOutcome.UnsupportedConstraint, result.Outcome);
            Assert.Equal(expectedMuscle, result.DetectedMuscleLabel);
            Assert.True(result.AllowCurrentProfileFallback);
        }

        [Theory]
        [InlineData("Quiero entrenar tres días en lugar de cuatro")]
        [InlineData("Armame una rutina de dos días")]
        [InlineData("Quiero una rutina de sesiones de 45 minutos")]
        [InlineData("Armame una planificación de una hora y media por día")]
        [InlineData("Quiero una rutina de fuerza")]
        [InlineData("Preparame una rutina para casa")]
        [InlineData("Quiero una rutina de calistenia")]
        [InlineData("Armame una rutina sin equipamiento")]
        public void Evaluate_ProfileOrEnvironmentMismatch_ReturnsProfileMismatch(string message)
        {
            var result = GlobalCoachRoutineConstraintGuard.Evaluate(message, DefaultGymProfile, null);
            Assert.Equal(RoutineConstraintGuardOutcome.ProfileMismatch, result.Outcome);
            Assert.True(result.AllowCurrentProfileFallback);
            Assert.True(result.SuggestProfileHandoff);
        }

        [Theory]
        [InlineData("Preparame una rutina sin sentadillas")]
        [InlineData("No quiero hacer peso muerto")]
        [InlineData("Quiero evitar los fondos")]
        [InlineData("Cambiame el press militar por otro ejercicio")]
        [InlineData("Preparame una rutina sin ejercicios con barra")]
        public void Evaluate_RoutineExclusionsOrSubstitutions_ReturnsUnsupportedConstraint(string message)
        {
            var result = GlobalCoachRoutineConstraintGuard.Evaluate(message, DefaultGymProfile, null);
            Assert.Equal(RoutineConstraintGuardOutcome.UnsupportedConstraint, result.Outcome);
            Assert.True(result.AllowCurrentProfileFallback);
        }

        [Fact]
        public void Evaluate_CombinedConstraints_CapturesAllUnsatisfiedConditions()
        {
            var result = GlobalCoachRoutineConstraintGuard.Evaluate(
                "Quiero una rutina de tres días en casa y sin barra",
                DefaultGymProfile,
                null);

            Assert.Equal(RoutineConstraintGuardOutcome.UnsupportedConstraint, result.Outcome);
            Assert.Contains("diferencia_perfil", result.DetectedConditions!);
            Assert.Contains("entorno_o_equipamiento", result.DetectedConditions!);
            Assert.Contains("exclusion_o_sustitucion", result.DetectedConditions!);
            Assert.True(result.SuggestProfileHandoff);
        }

        [Fact]
        public void Evaluate_NoChangeRefusal_ReturnsNoModificationConfirmed()
        {
            var result = GlobalCoachRoutineConstraintGuard.Evaluate(
                "No quiero cambiar mi rutina",
                DefaultGymProfile,
                null);

            Assert.Equal(RoutineConstraintGuardOutcome.NoModificationConfirmed, result.Outcome);
        }

        [Theory]
        [InlineData("Tengo dolor lumbar, armame una rutina")]
        [InlineData("Me duele el hombro y quiero una rutina nueva")]
        [InlineData("Tengo una lesión de rodilla, preparame una rutina")]
        public void Evaluate_PainOrInjuryConstraint_BlocksConservativelyWithoutProfileBypass(string message)
        {
            var result = GlobalCoachRoutineConstraintGuard.Evaluate(message, DefaultGymProfile, null);
            Assert.Equal(RoutineConstraintGuardOutcome.SafetyConservativeBlock, result.Outcome);
            Assert.False(result.AllowCurrentProfileFallback);
            Assert.False(result.SuggestProfileHandoff);
        }

        [Fact]
        public void Evaluate_ExplicitCurrentProfileAcceptance_AllowedAfterMismatchButBlockedAfterSafety()
        {
            var afterMismatch = GlobalCoachRoutineConstraintGuard.Evaluate(
                "Usar mi perfil actual",
                DefaultGymProfile,
                GlobalCoachRoutineConstraintGuard.ConfirmCurrentProfileCode);
            Assert.Equal(RoutineConstraintGuardOutcome.Compatible, afterMismatch.Outcome);

            // Even if user types "Usar mi perfil actual" when pain is mentioned, safety wins
            var withPain = GlobalCoachRoutineConstraintGuard.Evaluate(
                "Usar mi perfil actual aunque tengo dolor de espalda",
                DefaultGymProfile,
                GlobalCoachRoutineConstraintGuard.ConfirmCurrentProfileCode);
            Assert.Equal(RoutineConstraintGuardOutcome.SafetyConservativeBlock, withPain.Outcome);
        }

        [Theory]
        [InlineData("Dale", true)]
        [InlineData("Sí", true)]
        [InlineData("Cuatro días", true)]
        [InlineData("Como siempre", true)]
        [InlineData("Usar mi perfil actual", false)]
        [InlineData("¿Cómo vengo en press banca?", false)]
        public void IsAmbiguousShortFollowUp_DistinguishesAmbiguousRepliesFromExplicitIntent(
            string message,
            bool expected)
        {
            Assert.Equal(expected, GlobalCoachRoutineConstraintGuard.IsAmbiguousShortFollowUp(message));
        }

        [Fact]
        public void FindMatchingRoutineDays_MatchesOnlyRealActiveRoutineDays()
        {
            var routine = new GlobalCoachActiveRoutineContext(
                RoutineId: Guid.NewGuid(),
                Name: "Torso Pierna",
                IsActive: true,
                TotalDays: 4,
                Days:
                [
                    new(Guid.NewGuid(), 1, "Tren superior A", DiaSemana.Lunes, 5),
                    new(Guid.NewGuid(), 2, "Tren inferior A", DiaSemana.Martes, 5),
                    new(Guid.NewGuid(), 3, "Tren superior B", DiaSemana.Jueves, 5),
                    new(Guid.NewGuid(), 4, "Tren inferior B", DiaSemana.Viernes, 5)
                ],
                DaysTruncated: false,
                HasScheduleAmbiguity: false);

            var legDays = GlobalCoachRoutineConstraintGuard.FindMatchingRoutineDays(routine, "piernas");
            Assert.Equal(2, legDays.Count);
            Assert.All(legDays, d => Assert.Contains("inferior", d.Name, StringComparison.OrdinalIgnoreCase));

            var coreDays = GlobalCoachRoutineConstraintGuard.FindMatchingRoutineDays(routine, "abdomen");
            Assert.Empty(coreDays);
        }

        [Theory]
        [InlineData("Usar mi perfil actual, pero sin sentadillas", RoutineConstraintGuardOutcome.UnsupportedConstraint)]
        [InlineData("Usar mi perfil actual, pero solamente piernas", RoutineConstraintGuardOutcome.UnsupportedConstraint)]
        [InlineData("Dale, pero quiero entrenar en casa", RoutineConstraintGuardOutcome.ProfileMismatch)]
        public void Evaluate_CurrentProfileAcceptanceWithNewConstraints_NeverBypassesGuard(
            string message,
            RoutineConstraintGuardOutcome expectedOutcome)
        {
            var result = GlobalCoachRoutineConstraintGuard.Evaluate(
                message,
                DefaultGymProfile,
                GlobalCoachRoutineConstraintGuard.ConfirmCurrentProfileCode);

            Assert.Equal(expectedOutcome, result.Outcome);
            Assert.NotNull(result.DetectedConditions);
            Assert.NotEmpty(result.DetectedConditions);
        }

        [Theory]
        [InlineData("Usar mi perfil actual")]
        [InlineData("Dale")]
        [InlineData("Sí")]
        [InlineData("Cuatro días")]
        public void Evaluate_PendingSafetyBlock_CannotBeBypassedByProfileAcceptanceOrAmbiguousFollowUp(
            string followUpMessage)
        {
            var result = GlobalCoachRoutineConstraintGuard.Evaluate(
                followUpMessage,
                DefaultGymProfile,
                GlobalCoachRoutineConstraintGuard.SafetyConservativeCode);

            Assert.Equal(RoutineConstraintGuardOutcome.SafetyConservativeBlock, result.Outcome);
            Assert.False(result.AllowCurrentProfileFallback);
            Assert.False(result.SuggestProfileHandoff);
        }

        [Theory]
        [InlineData("Quiero más volumen de cuádriceps e isquios", RoutineConstraintGuardOutcome.UnsupportedConstraint)]
        [InlineData("Rutina especializada en pectorales", RoutineConstraintGuardOutcome.UnsupportedConstraint)]
        [InlineData("No puedo hacer peso muerto, preparame una rutina", RoutineConstraintGuardOutcome.UnsupportedConstraint)]
        [InlineData("Quitar dominadas de mi rutina semanal", RoutineConstraintGuardOutcome.UnsupportedConstraint)]
        [InlineData("Tengo lumbalgia, armame una rutina", RoutineConstraintGuardOutcome.SafetyConservativeBlock)]
        [InlineData("Me lastimé la rodilla, quiero una rutina nueva", RoutineConstraintGuardOutcome.SafetyConservativeBlock)]
        public void Evaluate_SemanticVariations_AreDetectedDeterministically(
            string message,
            RoutineConstraintGuardOutcome expectedOutcome)
        {
            var result = GlobalCoachRoutineConstraintGuard.Evaluate(
                message,
                DefaultGymProfile,
                pendingClarificationCode: null);

            Assert.Equal(expectedOutcome, result.Outcome);
        }

        [Theory]
        [InlineData("Tengo dolor lumbar y solo tengo 30 minutos para entrenar", true)]
        [InlineData("Me duele la rodilla, adaptame el entrenamiento de hoy", true)]
        [InlineData("Tengo tendinitis en el hombro, hacela más liviana", true)]
        [InlineData("Hoy estoy cansado y tengo 30 minutos", false)]
        [InlineData("Adaptame el día de empuje a 40 minutos", false)]
        public void ContainsSafetyOrInjuryConstraint_ProtectsAdaptiveTrainingFromPainAndInjuryRequests(
            string message,
            bool expectedBlocked)
        {
            Assert.Equal(expectedBlocked, GlobalCoachRoutineConstraintGuard.ContainsSafetyOrInjuryConstraint(message));
        }
    }
}
