using Entrenate.Application.Coach.Progress.Analysis;
using Entrenate.Domain.Enums;

namespace Entrenate.Application.Coach.Longitudinal
{
    internal sealed record LongitudinalComparabilityResult(
        int SessionsConsidered,
        IReadOnlyList<LongitudinalExposureMetrics> ComparableExposures,
        IReadOnlyList<ExcludedLongitudinalExposure> ExcludedExposures,
        bool PrescriptionChangedAcrossSessions,
        bool LoadContextChangedAcrossSessions,
        bool HadReliabilityInterruption);

    internal static class LongitudinalComparabilityFilter
    {
        public static LongitudinalComparabilityResult Filter(
            Guid exerciseId,
            DateTime windowStartUtc,
            DateTime evaluatedAtUtc,
            IReadOnlyCollection<LongitudinalHistoricalExposure> rawExposures,
            LongitudinalAnalysisPolicy policy)
        {
            var excluded = new List<ExcludedLongitudinalExposure>();
            var matchingExercise = rawExposures
                .Where(item => item.ExerciseId == exerciseId)
                .ToList();

            var inWindowCompleted = new List<LongitudinalHistoricalExposure>();

            foreach (var exposure in matchingExercise)
            {
                if (exposure.SessionState != EstadoSesionEntrenamiento.Completada)
                {
                    excluded.Add(new ExcludedLongitudinalExposure(
                        exposure.ExerciseSessionId,
                        exposure.SessionId,
                        exposure.StartedAtUtc,
                        LongitudinalExclusionReason.NotCompletedSession));
                    continue;
                }

                if (exposure.StartedAtUtc < windowStartUtc || exposure.StartedAtUtc > evaluatedAtUtc)
                {
                    excluded.Add(new ExcludedLongitudinalExposure(
                        exposure.ExerciseSessionId,
                        exposure.SessionId,
                        exposure.StartedAtUtc,
                        LongitudinalExclusionReason.OutsideWindow));
                    continue;
                }

                inWindowCompleted.Add(exposure);
            }

            // Cap to at most MaxDistinctSessions distinct sessions (most recent first)
            var sessionGroupsDesc = inWindowCompleted
                .GroupBy(item => item.SessionId)
                .OrderByDescending(group => group.Max(item => item.StartedAtUtc))
                .ThenByDescending(group => group.Key)
                .ToList();

            var consideredGroups = sessionGroupsDesc
                .Take(policy.MaxDistinctSessions)
                .ToList();

            foreach (var overflowGroup in sessionGroupsDesc.Skip(policy.MaxDistinctSessions))
            {
                foreach (var item in overflowGroup)
                {
                    excluded.Add(new ExcludedLongitudinalExposure(
                        item.ExerciseSessionId,
                        item.SessionId,
                        item.StartedAtUtc,
                        LongitudinalExclusionReason.OutsideWindow));
                }
            }

            var reliableDesc = new List<LongitudinalExposureMetrics>();
            var hadReliabilityInterruption = false;

            foreach (var group in consideredGroups)
            {
                var items = group.ToList();

                // Conservative deterministic policy: if an exercise appears multiple times
                // in the same session, never pick "best" and never count the session twice.
                if (items.Count > 1)
                {
                    hadReliabilityInterruption = true;
                    foreach (var item in items)
                    {
                        excluded.Add(new ExcludedLongitudinalExposure(
                            item.ExerciseSessionId,
                            item.SessionId,
                            item.StartedAtUtc,
                            LongitudinalExclusionReason.MultipleExposuresInSameSession));
                    }
                    continue;
                }

                var single = items[0];
                var metrics = LongitudinalExposureMetricsBuilder.Build(single, policy);
                var exclusion = EvaluateReliabilityExclusion(metrics);

                if (exclusion.HasValue)
                {
                    hadReliabilityInterruption = true;
                    excluded.Add(new ExcludedLongitudinalExposure(
                        metrics.ExerciseSessionId,
                        metrics.SessionId,
                        metrics.StartedAtUtc,
                        exclusion.Value));
                    continue;
                }

                reliableDesc.Add(metrics);
            }

            if (reliableDesc.Count == 0)
            {
                return new LongitudinalComparabilityResult(
                    consideredGroups.Count,
                    [],
                    excluded,
                    PrescriptionChangedAcrossSessions: false,
                    LoadContextChangedAcrossSessions: false,
                    hadReliabilityInterruption);
            }

            // Anchor on the most recent reliable exposure and collect contiguous compatible context
            var anchor = reliableDesc[0];
            var comparableDesc = new List<LongitudinalExposureMetrics> { anchor };
            var prescriptionChanged = false;
            var loadContextChanged = false;
            var contextBroken = false;

            foreach (var candidate in reliableDesc.Skip(1))
            {
                if (contextBroken)
                {
                    var reason = !anchor.HasCompatiblePrescriptionWith(candidate)
                        ? LongitudinalExclusionReason.IncompatiblePrescription
                        : LongitudinalExclusionReason.IncompatibleLoadContext;
                    excluded.Add(new ExcludedLongitudinalExposure(
                        candidate.ExerciseSessionId,
                        candidate.SessionId,
                        candidate.StartedAtUtc,
                        reason));
                    continue;
                }

                if (!anchor.HasCompatiblePrescriptionWith(candidate))
                {
                    prescriptionChanged = true;
                    contextBroken = true;
                    excluded.Add(new ExcludedLongitudinalExposure(
                        candidate.ExerciseSessionId,
                        candidate.SessionId,
                        candidate.StartedAtUtc,
                        LongitudinalExclusionReason.IncompatiblePrescription));
                    continue;
                }

                if (anchor.LoadClassification != candidate.LoadClassification)
                {
                    loadContextChanged = true;
                    contextBroken = true;
                    excluded.Add(new ExcludedLongitudinalExposure(
                        candidate.ExerciseSessionId,
                        candidate.SessionId,
                        candidate.StartedAtUtc,
                        LongitudinalExclusionReason.IncompatibleLoadContext));
                    continue;
                }

                comparableDesc.Add(candidate);
            }

            // Chronological order: oldest -> newest
            comparableDesc.Reverse();

            return new LongitudinalComparabilityResult(
                consideredGroups.Count,
                comparableDesc,
                excluded,
                prescriptionChanged,
                loadContextChanged,
                hadReliabilityInterruption);
        }

        private static LongitudinalExclusionReason? EvaluateReliabilityExclusion(
            LongitudinalExposureMetrics metrics)
        {
            if (metrics.IsOmitted)
                return LongitudinalExclusionReason.OmittedExercise;

            if (metrics.CompletedPlannedSets == 0)
                return LongitudinalExclusionReason.NoValidPlannedSets;

            if (!metrics.IsComplete)
                return LongitudinalExclusionReason.IncompleteExposure;

            if (metrics.LoadClassification == LoadClassification.MixedLoad ||
                !metrics.LoadClassification.HasValue)
                return LongitudinalExclusionReason.MixedLoad;

            if (!metrics.HasUniformPrescription)
                return LongitudinalExclusionReason.HeterogeneousPrescription;

            if (metrics.HasMixedTargetProvenance)
                return LongitudinalExclusionReason.MixedSnapshotProvenance;

            return null;
        }
    }
}
