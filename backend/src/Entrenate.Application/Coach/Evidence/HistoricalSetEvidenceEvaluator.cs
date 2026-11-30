using Entrenate.Domain.Entidades;

namespace Entrenate.Application.Coach.Evidence
{
    public static class HistoricalSetEvidenceEvaluator
    {
        public static HistoricalSetEvidence Evaluate(
            EjercicioSesion exercise,
            SerieEntrenamiento set,
            DateTime sessionStartedAtUtc)
        {
            ArgumentNullException.ThrowIfNull(exercise);
            ArgumentNullException.ThrowIfNull(set);

            return Evaluate(new HistoricalSetEvidenceInput(
                exercise.EjercicioId,
                exercise.SesionEntrenamientoId,
                exercise.Id,
                sessionStartedAtUtc,
                set.Id,
                set.NumeroSerie,
                set.Peso,
                set.Repeticiones,
                set.Rir,
                set.Completada,
                set.FechaHoraRegistro,
                exercise.SeriesObjetivo,
                set.RepeticionesObjetivoMinimas,
                set.RepeticionesObjetivoMaximas,
                set.RirObjetivoMinimo,
                set.RirObjetivoMaximo,
                exercise.RepeticionesMinimasObjetivo,
                exercise.RepeticionesMaximasObjetivo,
                exercise.RirObjetivoMinimo,
                exercise.RirObjetivoMaximo));
        }

        public static HistoricalSetEvidence Evaluate(HistoricalSetEvidenceInput input)
        {
            ArgumentNullException.ThrowIfNull(input);

            var isPlannedSet = input.PlannedSets >= 1 &&
                input.SetNumber >= 1 &&
                input.SetNumber <= input.PlannedSets;

            var isValidSet = input.IsCompleted &&
                input.SetNumber >= 1 &&
                input.Repetitions is >= 1 and <= 200 &&
                input.Weight is >= 0m and <= 1000m &&
                (!input.Rir.HasValue || input.Rir.Value is >= 0 and <= 5) &&
                (!input.RecordedAtUtc.HasValue || input.RecordedAtUtc.Value != default);

            var target = ResolveTarget(input, isPlannedSet);

            if (!isValidSet)
            {
                return new HistoricalSetEvidence(
                    input.ExerciseId,
                    input.SessionId,
                    input.ExerciseSessionId,
                    input.SessionStartedAtUtc,
                    input.SetId,
                    input.SetNumber,
                    input.Weight,
                    input.Repetitions,
                    input.Rir,
                    isPlannedSet,
                    IsValidSet: false,
                    target,
                    IsEvaluable: false,
                    HistoricalRepetitionEvaluation.NotEvaluable,
                    ReachedUpperRepetitionTarget: false,
                    RepetitionShortfall: 0,
                    HistoricalEffortEvaluation.NotEvaluable,
                    RirShortfall: 0);
            }

            var (repEvaluation, reachedUpper, repShortfall) = EvaluateRepetitions(
                input.Repetitions,
                target);

            var (effortEvaluation, rirShortfall) = EvaluateEffort(
                input.Rir,
                target);

            var isEvaluable = target.HasRepetitionTarget ||
                (target.HasRirTarget && input.Rir.HasValue);

            return new HistoricalSetEvidence(
                input.ExerciseId,
                input.SessionId,
                input.ExerciseSessionId,
                input.SessionStartedAtUtc,
                input.SetId,
                input.SetNumber,
                input.Weight,
                input.Repetitions,
                input.Rir,
                isPlannedSet,
                IsValidSet: true,
                target,
                isEvaluable,
                repEvaluation,
                reachedUpper,
                repShortfall,
                effortEvaluation,
                rirShortfall);
        }

        private static HistoricalSetTarget ResolveTarget(
            HistoricalSetEvidenceInput input,
            bool isPlannedSet)
        {
            var hasAnySnapshotField =
                input.SnapshotMinReps.HasValue ||
                input.SnapshotMaxReps.HasValue ||
                input.SnapshotMinRir.HasValue ||
                input.SnapshotMaxRir.HasValue;

            if (hasAnySnapshotField)
            {
                return BuildTarget(
                    input.SnapshotMinReps,
                    input.SnapshotMaxReps,
                    input.SnapshotMinRir,
                    input.SnapshotMaxRir,
                    HistoricalTargetProvenance.PersistedSetSnapshot);
            }

            if (!isPlannedSet)
            {
                return HistoricalSetTarget.UnavailableTarget;
            }

            return BuildTarget(
                input.ExerciseMinReps,
                input.ExerciseMaxReps,
                input.ExerciseMinRir,
                input.ExerciseMaxRir,
                HistoricalTargetProvenance.ExerciseSessionFallback);
        }

        private static HistoricalSetTarget BuildTarget(
            int? minReps,
            int? maxReps,
            int? minRir,
            int? maxRir,
            HistoricalTargetProvenance provenance)
        {
            var hasValidReps = minReps.HasValue &&
                maxReps.HasValue &&
                minReps.Value >= 1 &&
                maxReps.Value >= minReps.Value;

            var hasValidRir = minRir.HasValue &&
                maxRir.HasValue &&
                minRir.Value >= 0 &&
                maxRir.Value <= 5 &&
                maxRir.Value >= minRir.Value;

            if (!hasValidReps && !hasValidRir)
            {
                return HistoricalSetTarget.UnavailableTarget;
            }

            return new HistoricalSetTarget(
                hasValidReps ? minReps : null,
                hasValidReps ? maxReps : null,
                hasValidRir ? minRir : null,
                hasValidRir ? maxRir : null,
                provenance);
        }

        private static (HistoricalRepetitionEvaluation Evaluation, bool ReachedUpper, int Shortfall)
            EvaluateRepetitions(int repetitions, HistoricalSetTarget target)
        {
            if (!target.HasRepetitionTarget)
            {
                return (HistoricalRepetitionEvaluation.NotEvaluable, false, 0);
            }

            var min = target.MinReps!.Value;
            var max = target.MaxReps!.Value;

            if (repetitions < min)
            {
                return (HistoricalRepetitionEvaluation.BelowTarget, false, min - repetitions);
            }

            if (repetitions <= max)
            {
                return (HistoricalRepetitionEvaluation.WithinTarget, repetitions == max, 0);
            }

            return (HistoricalRepetitionEvaluation.AboveTarget, true, 0);
        }

        private static (HistoricalEffortEvaluation Evaluation, int Shortfall)
            EvaluateEffort(int? rir, HistoricalSetTarget target)
        {
            if (!rir.HasValue || !target.HasRirTarget)
            {
                return (HistoricalEffortEvaluation.NotEvaluable, 0);
            }

            var min = target.MinRir!.Value;
            var max = target.MaxRir!.Value;

            if (rir.Value < min)
            {
                return (HistoricalEffortEvaluation.HarderThanTarget, min - rir.Value);
            }

            return rir.Value <= max
                ? (HistoricalEffortEvaluation.OnTarget, 0)
                : (HistoricalEffortEvaluation.EasierThanTarget, 0);
        }
    }
}
