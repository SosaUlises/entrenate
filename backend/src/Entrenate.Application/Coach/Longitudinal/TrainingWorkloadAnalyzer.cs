using Entrenate.Application.Coach.Evidence;
using Entrenate.Domain.Enums;

namespace Entrenate.Application.Coach.Longitudinal
{
    internal static class TrainingWorkloadAnalyzer
    {
        public static TrainingWorkloadSummary Compute(
            IReadOnlyList<HistoricalSessionPatternSnapshot> completedSessions)
        {
            var observablePlannedSets = 0;
            var completedPlannedSets = 0;
            var extraSetsCompleted = 0;
            var omittedExercises = 0;
            var partiallyCompletedExercises = 0;
            var completedPlannedSetsBeforeOmission = 0;
            var includesPreSessionAdaptedTargets = false;

            var durations = new List<double>();
            var muscleAccumulator = new Dictionary<string, MuscleBucket>(StringComparer.OrdinalIgnoreCase);

            foreach (var session in completedSessions)
            {
                if (session.EndedAtUtc.HasValue && session.EndedAtUtc.Value > session.StartedAtUtc)
                {
                    durations.Add((session.EndedAtUtc.Value - session.StartedAtUtc).TotalMinutes);
                }

                if (session.PreSessionAdaptation is not null &&
                    session.PreSessionAdaptation.Changes.Any(c =>
                        c.ChangeType is TipoCambioAdaptacionSesion.SeriesReducidasPorTiempo
                            or TipoCambioAdaptacionSesion.SeriesReducidasPorModoLiviano
                            or TipoCambioAdaptacionSesion.AccesorioEliminadoPorTiempo
                            or TipoCambioAdaptacionSesion.AccesorioEliminadoSinSustituto))
                {
                    includesPreSessionAdaptedTargets = true;
                }

                foreach (var exercise in session.Exercises)
                {
                    var plannedTarget = Math.Max(0, exercise.Prescription.PlannedSets);
                    observablePlannedSets += plannedTarget;

                    var validSets = EvaluateValidSets(session, exercise);
                    var plannedDone = validSets.Count(s => s.IsPlannedSet);
                    var extraDone = validSets.Count(s => !s.IsPlannedSet);

                    completedPlannedSets += plannedDone;
                    extraSetsCompleted += extraDone;

                    if (exercise.IsOmitted)
                    {
                        omittedExercises++;
                        completedPlannedSetsBeforeOmission += plannedDone;
                    }
                    else if (plannedDone > 0 && plannedDone < plannedTarget)
                    {
                        partiallyCompletedExercises++;
                    }

                    if ((plannedDone + extraDone) > 0 && !string.IsNullOrWhiteSpace(exercise.PrimaryMuscleGroup))
                    {
                        var primaryKey = exercise.PrimaryMuscleGroup.Trim();
                        if (!muscleAccumulator.TryGetValue(primaryKey, out var bucket))
                        {
                            bucket = new MuscleBucket(primaryKey);
                            muscleAccumulator[primaryKey] = bucket;
                        }

                        bucket.CompletedPlannedSets += plannedDone;
                        bucket.ExtraSetsCompleted += extraDone;
                        bucket.DistinctSessions.Add(session.SessionId);
                        foreach (var secondary in exercise.SecondaryMuscleGroups)
                        {
                            if (!string.IsNullOrWhiteSpace(secondary))
                            {
                                bucket.SecondaryMuscles.Add(secondary.Trim());
                            }
                        }
                    }
                }
            }

            var totalCompletedSets = completedPlannedSets + extraSetsCompleted;
            var uncompletedPlannedSets = Math.Max(0, observablePlannedSets - completedPlannedSets);
            var complianceRatio = observablePlannedSets == 0
                ? (decimal?)null
                : Math.Round((decimal)completedPlannedSets / observablePlannedSets, 4);

            double? medianDuration = null;
            if (durations.Count > 0)
            {
                durations.Sort();
                var mid = durations.Count / 2;
                medianDuration = Math.Round(
                    durations.Count % 2 == 1
                        ? durations[mid]
                        : (durations[mid - 1] + durations[mid]) / 2.0,
                    2);
            }

            var byMuscle = muscleAccumulator.Values
                .OrderByDescending(b => b.CompletedPlannedSets + b.ExtraSetsCompleted)
                .ThenBy(b => b.PrimaryMuscleGroup, StringComparer.OrdinalIgnoreCase)
                .Select(b => new MuscleGroupWorkloadSummary(
                    b.PrimaryMuscleGroup,
                    b.CompletedPlannedSets,
                    b.ExtraSetsCompleted,
                    b.CompletedPlannedSets + b.ExtraSetsCompleted,
                    b.DistinctSessions.Count,
                    b.SecondaryMuscles.OrderBy(s => s, StringComparer.OrdinalIgnoreCase).ToArray()))
                .ToArray();

            return new TrainingWorkloadSummary(
                completedSessions.Count,
                observablePlannedSets,
                completedPlannedSets,
                complianceRatio,
                extraSetsCompleted,
                totalCompletedSets,
                uncompletedPlannedSets,
                omittedExercises,
                partiallyCompletedExercises,
                completedPlannedSetsBeforeOmission,
                includesPreSessionAdaptedTargets,
                medianDuration,
                byMuscle);
        }

        internal static IReadOnlyList<HistoricalSetEvidence> EvaluateValidSets(
            HistoricalSessionPatternSnapshot session,
            HistoricalSessionExerciseRecord exercise)
        {
            return exercise.CompletedSets
                .Select(set => HistoricalSetEvidenceEvaluator.Evaluate(
                    new HistoricalSetEvidenceInput(
                        exercise.ExerciseId,
                        session.SessionId,
                        exercise.ExerciseSessionId,
                        session.StartedAtUtc,
                        SetId: null,
                        set.SetNumber,
                        set.Weight,
                        set.Repetitions,
                        set.Rir,
                        IsCompleted: true,
                        RecordedAtUtc: null,
                        exercise.Prescription.PlannedSets,
                        set.TargetMinReps,
                        set.TargetMaxReps,
                        set.TargetMinRir,
                        set.TargetMaxRir,
                        exercise.Prescription.MinReps,
                        exercise.Prescription.MaxReps,
                        exercise.Prescription.MinRir,
                        exercise.Prescription.MaxRir)))
                .Where(item => item.IsValidSet)
                .GroupBy(item => item.SetNumber)
                .Select(group => group.Last())
                .OrderBy(item => item.SetNumber)
                .ToList();
        }

        private sealed class MuscleBucket(string primaryMuscleGroup)
        {
            public string PrimaryMuscleGroup { get; } = primaryMuscleGroup;
            public int CompletedPlannedSets { get; set; }
            public int ExtraSetsCompleted { get; set; }
            public HashSet<Guid> DistinctSessions { get; } = [];
            public HashSet<string> SecondaryMuscles { get; } = new(StringComparer.OrdinalIgnoreCase);
        }
    }
}
