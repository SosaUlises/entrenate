using Entrenate.Application.Coach.AdaptiveTraining.Proposal;
using Entrenate.Application.Coach.AdaptiveTraining.Substitution;
using Entrenate.Application.Coach.Longitudinal;
using Entrenate.Application.Coach.Progress.Recommendations;

namespace Entrenate.Application.Coach.AdaptiveTraining.Personalization
{
    internal static class AdaptiveTrainingPersonalizationEvaluator
    {
        public static AdaptivePersonalizationPlan? Evaluate(
            PlannedAdaptiveSession originalSession,
            SessionAdaptationRequest request,
            IReadOnlyCollection<AdaptiveSubstitutionCandidate>? catalog,
            AdaptiveTrainingHistoricalContext? historicalContext,
            AdaptiveTrainingPersonalizationPolicy? policy = null)
        {
            if (historicalContext is null || historicalContext.SessionsConsidered == 0)
            {
                return null;
            }

            var activePolicy = policy ?? AdaptiveTrainingPersonalizationPolicy.Default;
            var catalogById = (catalog ?? [])
                .GroupBy(c => c.ExerciseId)
                .ToDictionary(g => g.Key, g => g.First());
            var sessionExercisesById = originalSession.Exercises
                .GroupBy(e => e.ExerciseId)
                .ToDictionary(g => g.Key, g => g.First());

            var availableEquipmentSet = request.AvailableEquipmentIds is not null
                ? request.AvailableEquipmentIds.Where(id => id != Guid.Empty).ToHashSet()
                : null;
            var excludedSet = request.ExcludedExerciseIds is not null
                ? request.ExcludedExerciseIds.Where(id => id != Guid.Empty).ToHashSet()
                : new HashSet<Guid>();

            var continuityPreferred = new HashSet<Guid>();
            var continuityEvidence = new Dictionary<Guid, EvidenceLevel>();
            var omissionDeprioritized = new HashSet<Guid>();
            var conflictingExercises = new HashSet<Guid>();
            var initialInfluences = new List<AdaptiveHistoricalInfluence>();

            if (historicalContext.IsHistoryTruncated)
            {
                initialInfluences.Add(new AdaptiveHistoricalInfluence(
                    AdaptiveHistoricalInfluenceType.HistoricalEvidenceInsufficient,
                    AdaptiveInfluenceDisposition.ObservedOnly,
                    null,
                    null,
                    null,
                    null,
                    null,
                    EvidenceLevel.Medium,
                    "HistoryTruncated",
                    null,
                    null,
                    "El historial excede la ventana acotada de sesiones; las señales de alta confianza permanecen limitadas."));
            }

            // 1. Evaluate per-exercise longitudinal trends (LTI 1.1)
            foreach (var trend in historicalContext.ExerciseTrendsById.Values
                .OrderBy(t => t.ExerciseName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(t => t.ExerciseId))
            {
                var effectiveEvidence =
                    activePolicy.CapTrendEvidenceBelowHighWhenTruncated &&
                    historicalContext.IsHistoryTruncated &&
                    trend.EvidenceLevel == EvidenceLevel.High
                        ? EvidenceLevel.Medium
                        : trend.EvidenceLevel;

                var code = catalogById.GetValueOrDefault(trend.ExerciseId)?.Code
                    ?? sessionExercisesById.GetValueOrDefault(trend.ExerciseId)?.ExerciseCode;

                if (trend.PrimaryClassification is
                    LongitudinalPerformanceClassification.ImprovingLoad or
                    LongitudinalPerformanceClassification.ImprovingRepetitions or
                    LongitudinalPerformanceClassification.ImprovingEfficiency)
                {
                    if (effectiveEvidence < activePolicy.MinEvidenceForContinuity)
                    {
                        initialInfluences.Add(new AdaptiveHistoricalInfluence(
                            AdaptiveHistoricalInfluenceType.PreferExerciseContinuity,
                            AdaptiveInfluenceDisposition.Discarded,
                            trend.ExerciseId,
                            code,
                            trend.ExerciseName,
                            null,
                            null,
                            effectiveEvidence,
                            trend.PrimaryClassification.ToString(),
                            "EvidenceLevelLow",
                            null,
                            $"No se utilizó el progreso de {trend.ExerciseName} porque la evidencia es baja."));
                        continue;
                    }

                    if (excludedSet.Contains(trend.ExerciseId))
                    {
                        initialInfluences.Add(new AdaptiveHistoricalInfluence(
                            AdaptiveHistoricalInfluenceType.PreferExerciseContinuity,
                            AdaptiveInfluenceDisposition.Discarded,
                            trend.ExerciseId,
                            code,
                            trend.ExerciseName,
                            null,
                            null,
                            effectiveEvidence,
                            trend.PrimaryClassification.ToString(),
                            "ExcludedByUserToday",
                            null,
                            $"Se respetó la exclusión actual de {trend.ExerciseName} por sobre su progreso histórico."));
                        continue;
                    }

                    var isInSession = sessionExercisesById.TryGetValue(trend.ExerciseId, out var plannedExercise);
                    var isInCatalog = catalogById.TryGetValue(trend.ExerciseId, out var candidate);

                    if (!isInSession && (!isInCatalog || !candidate!.IsActive))
                    {
                        initialInfluences.Add(new AdaptiveHistoricalInfluence(
                            AdaptiveHistoricalInfluenceType.PreferExerciseContinuity,
                            AdaptiveInfluenceDisposition.Discarded,
                            trend.ExerciseId,
                            code,
                            trend.ExerciseName,
                            null,
                            null,
                            effectiveEvidence,
                            trend.PrimaryClassification.ToString(),
                            "ExerciseUnavailable",
                            null,
                            $"No se priorizó {trend.ExerciseName} porque no está activo o disponible en el catálogo actual."));
                        continue;
                    }

                    if (availableEquipmentSet is not null)
                    {
                        var requiredEquipment = isInCatalog
                            ? candidate!.RequiredEquipmentIds
                            : plannedExercise?.RequiredEquipmentIds;

                        var equipmentOk = requiredEquipment is null ||
                            requiredEquipment.All(id => id != Guid.Empty && availableEquipmentSet.Contains(id));

                        if (!equipmentOk)
                        {
                            initialInfluences.Add(new AdaptiveHistoricalInfluence(
                                AdaptiveHistoricalInfluenceType.PreferExerciseContinuity,
                                AdaptiveInfluenceDisposition.Discarded,
                                trend.ExerciseId,
                                code,
                                trend.ExerciseName,
                                null,
                                null,
                                effectiveEvidence,
                                trend.PrimaryClassification.ToString(),
                                "EquipmentUnavailableToday",
                                null,
                                $"No se priorizó {trend.ExerciseName} porque su equipamiento no está disponible hoy."));
                            continue;
                        }
                    }

                    continuityPreferred.Add(trend.ExerciseId);
                    continuityEvidence[trend.ExerciseId] = effectiveEvidence;
                }
                else if (trend.PrimaryClassification is
                    LongitudinalPerformanceClassification.PossiblePlateau or
                    LongitudinalPerformanceClassification.DecliningPerformance &&
                    effectiveEvidence >= EvidenceLevel.Medium)
                {
                    initialInfluences.Add(new AdaptiveHistoricalInfluence(
                        AdaptiveHistoricalInfluenceType.ObserveLongitudinalSignal,
                        AdaptiveInfluenceDisposition.ObservedOnly,
                        trend.ExerciseId,
                        code,
                        trend.ExerciseName,
                        null,
                        null,
                        effectiveEvidence,
                        trend.PrimaryClassification.ToString(),
                        null,
                        null,
                        trend.PrimaryClassification == LongitudinalPerformanceClassification.PossiblePlateau
                            ? $"Se observó posible estancamiento histórico en {trend.ExerciseName} (solo contexto)."
                            : $"Se observó descenso reciente en {trend.ExerciseName} (solo contexto, sin eliminación automática)."));
                }
            }

            // 2. Evaluate per-exercise patterns (LTI 1.2)
            foreach (var kvp in historicalContext.ExercisePatternsById
                .OrderBy(k => k.Key))
            {
                var exerciseId = kvp.Key;
                var code = catalogById.GetValueOrDefault(exerciseId)?.Code
                    ?? sessionExercisesById.GetValueOrDefault(exerciseId)?.ExerciseCode;

                foreach (var pattern in kvp.Value)
                {
                    switch (pattern.PatternType)
                    {
                        case TrainingPatternType.RecurringExerciseOmission:
                            if (pattern.EvidenceLevel >= activePolicy.MinEvidenceForOptionalTrimPriority &&
                                !historicalContext.IsHistoryTruncated)
                            {
                                omissionDeprioritized.Add(exerciseId);
                            }
                            else if (pattern.EvidenceLevel == EvidenceLevel.Medium)
                            {
                                initialInfluences.Add(new AdaptiveHistoricalInfluence(
                                    AdaptiveHistoricalInfluenceType.PrioritizeOptionalAccessoryTrim,
                                    AdaptiveInfluenceDisposition.ObservedOnly,
                                    exerciseId,
                                    code,
                                    pattern.ExerciseName,
                                    null,
                                    null,
                                    pattern.EvidenceLevel,
                                    nameof(TrainingPatternType.RecurringExerciseOmission),
                                    null,
                                    null,
                                    $"Se observaron omisiones recurrentes con evidencia media en {pattern.ExerciseName} (sin motivo registrado; sin recorte adicional)."));
                            }
                            break;

                        case TrainingPatternType.RecurringExcessiveEffort:
                            // LTI 1.4 NEVER adds another RIR increment (prevents accumulation with Routine Planner / Lighter Mode / Live Coach)
                            initialInfluences.Add(new AdaptiveHistoricalInfluence(
                                AdaptiveHistoricalInfluenceType.ObserveRecurringExcessiveEffort,
                                AdaptiveInfluenceDisposition.ObservedOnly,
                                exerciseId,
                                code,
                                pattern.ExerciseName,
                                null,
                                null,
                                pattern.EvidenceLevel,
                                nameof(TrainingPatternType.RecurringExcessiveEffort),
                                null,
                                null,
                                $"Se registró esfuerzo histórico elevado en {pattern.ExerciseName}; se conserva como contexto sin acumular ajustes adicionales de RIR."));
                            break;

                        case TrainingPatternType.RecurringMissedRepetitions:
                            initialInfluences.Add(new AdaptiveHistoricalInfluence(
                                AdaptiveHistoricalInfluenceType.ObserveLongitudinalSignal,
                                AdaptiveInfluenceDisposition.ObservedOnly,
                                exerciseId,
                                code,
                                pattern.ExerciseName,
                                null,
                                null,
                                pattern.EvidenceLevel,
                                nameof(TrainingPatternType.RecurringMissedRepetitions),
                                null,
                                null,
                                $"Se registraron repeticiones por debajo del objetivo en {pattern.ExerciseName} (solo contexto histórico)."));
                            break;
                    }
                }
            }

            // 3. Conflict resolution: if an exercise has BOTH positive continuity AND high recurring omission,
            // do not let contradictory signals override the engine's original decision.
            foreach (var exerciseId in continuityPreferred.Intersect(omissionDeprioritized).ToArray())
            {
                conflictingExercises.Add(exerciseId);
                continuityPreferred.Remove(exerciseId);
                omissionDeprioritized.Remove(exerciseId);

                var name = historicalContext.ExerciseTrendsById.GetValueOrDefault(exerciseId)?.ExerciseName
                    ?? sessionExercisesById.GetValueOrDefault(exerciseId)?.Name
                    ?? string.Empty;
                var code = catalogById.GetValueOrDefault(exerciseId)?.Code
                    ?? sessionExercisesById.GetValueOrDefault(exerciseId)?.ExerciseCode;

                initialInfluences.Add(new AdaptiveHistoricalInfluence(
                    AdaptiveHistoricalInfluenceType.PreferExerciseContinuity,
                    AdaptiveInfluenceDisposition.Discarded,
                    exerciseId,
                    code,
                    name,
                    null,
                    null,
                    EvidenceLevel.Medium,
                    "ConflictingHistoricalSignals",
                    "ConflictingProgressAndOmission",
                    null,
                    $"Existen señales históricas contradictorias (progreso y omisiones recurrentes) en {name}; se conserva el criterio original del motor."));
            }

            // 4. Evaluate session-level patterns (contextual only in LTI 1.4)
            foreach (var sessionPattern in historicalContext.SessionPatterns)
            {
                switch (sessionPattern.PatternType)
                {
                    case TrainingPatternType.RecurringReportedFatigue:
                        initialInfluences.Add(new AdaptiveHistoricalInfluence(
                            AdaptiveHistoricalInfluenceType.ObserveReportedFatigue,
                            AdaptiveInfluenceDisposition.ObservedOnly,
                            null,
                            null,
                            null,
                            null,
                            null,
                            sessionPattern.EvidenceLevel,
                            nameof(TrainingPatternType.RecurringReportedFatigue),
                            null,
                            null,
                            "Se registró fatiga informada en sesiones anteriores; no activa modo liviano ni recortes automáticos hoy."));
                        break;

                    case TrainingPatternType.RecurringTimeConstraints:
                        initialInfluences.Add(new AdaptiveHistoricalInfluence(
                            AdaptiveHistoricalInfluenceType.ObserveRecurringTimeConstraints,
                            AdaptiveInfluenceDisposition.ObservedOnly,
                            null,
                            null,
                            null,
                            null,
                            null,
                            sessionPattern.EvidenceLevel,
                            nameof(TrainingPatternType.RecurringTimeConstraints),
                            null,
                            null,
                            "Se registraron restricciones recurrentes de tiempo en el historial; solo se aplican recortes si hoy existe una restricción de tiempo."));
                        break;

                    case TrainingPatternType.RecurringTrainingAdaptations:
                        initialInfluences.Add(new AdaptiveHistoricalInfluence(
                            AdaptiveHistoricalInfluenceType.ObserveLongitudinalSignal,
                            AdaptiveInfluenceDisposition.ObservedOnly,
                            null,
                            null,
                            null,
                            null,
                            null,
                            sessionPattern.EvidenceLevel,
                            nameof(TrainingPatternType.RecurringTrainingAdaptations),
                            null,
                            null,
                            "Se registraron adaptaciones recurrentes en el historial reciente (solo contexto informativo)."));
                        break;
                }
            }

            return new AdaptivePersonalizationPlan(
                activePolicy.PolicyVersion,
                continuityPreferred,
                continuityEvidence,
                omissionDeprioritized,
                conflictingExercises,
                initialInfluences);
        }
    }
}
