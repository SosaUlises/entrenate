using Entrenate.Application.Coach.Longitudinal;
using Entrenate.Application.Coach.Progress.Recommendations;
using Entrenate.Application.Coach.RoutinePlanner.ExerciseSelection;
using Entrenate.Application.Coach.RoutinePlanner.Proposal;

namespace Entrenate.Application.Coach.RoutinePlanner.Personalization
{
    internal static class RoutinePlannerPersonalizationEvaluator
    {
        public static RoutinePlannerPersonalizationPlan? Evaluate(
            RoutinePlannerInput input,
            IReadOnlyCollection<PlannerExerciseCandidate> catalog,
            IReadOnlySet<Guid> availableEquipmentIds,
            RoutinePlannerPersonalizationPolicy? policy = null)
        {
            var context = input.HistoricalContext;
            if (context is null || context.SessionsConsidered == 0)
            {
                return null;
            }

            var activePolicy = policy ?? RoutinePlannerPersonalizationPolicy.Default;
            var catalogById = catalog.ToDictionary(c => c.ExerciseId);

            var continuityPreferred = new HashSet<Guid>();
            var omissionDeprioritized = new HashSet<Guid>();
            var rirIncrementIds = new HashSet<Guid>();
            var initialInfluences = new List<RoutinePlannerHistoricalInfluence>();

            // 1. Evaluate per-exercise longitudinal trends (LTI 1.1)
            foreach (var evidence in context.ExerciseEvidenceById.Values
                .OrderBy(e => e.ExerciseName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(e => e.ExerciseId))
            {
                var trend = evidence.LongitudinalTrend;
                if (trend is null)
                {
                    continue;
                }

                // Cap trend evidence below High when derived from a truncated general history
                var effectiveEvidence = context.IsHistoryTruncated && trend.EvidenceLevel == EvidenceLevel.High
                    ? EvidenceLevel.Medium
                    : trend.EvidenceLevel;

                if (trend.PrimaryClassification is
                    LongitudinalPerformanceClassification.ImprovingLoad or
                    LongitudinalPerformanceClassification.ImprovingRepetitions or
                    LongitudinalPerformanceClassification.ImprovingEfficiency)
                {
                    if (effectiveEvidence < EvidenceLevel.Medium)
                    {
                        initialInfluences.Add(new RoutinePlannerHistoricalInfluence(
                            RoutinePlannerHistoricalInfluenceType.PreferExerciseContinuity,
                            RoutinePlannerInfluenceDisposition.Discarded,
                            evidence.ExerciseId,
                            catalogById.GetValueOrDefault(evidence.ExerciseId)?.Code,
                            evidence.ExerciseName,
                            effectiveEvidence,
                            trend.PrimaryClassification.ToString(),
                            "EvidenceLevelLow",
                            $"No se priorizó {evidence.ExerciseName} porque la evidencia de progreso es baja."));
                        continue;
                    }

                    if (!catalogById.TryGetValue(evidence.ExerciseId, out var candidate) || !candidate.IsActive)
                    {
                        initialInfluences.Add(new RoutinePlannerHistoricalInfluence(
                            RoutinePlannerHistoricalInfluenceType.PreferExerciseContinuity,
                            RoutinePlannerInfluenceDisposition.Discarded,
                            evidence.ExerciseId,
                            candidate?.Code,
                            evidence.ExerciseName,
                            effectiveEvidence,
                            trend.PrimaryClassification.ToString(),
                            "ExerciseInactive",
                            $"No se priorizó {evidence.ExerciseName} porque no está activo en el catálogo actual."));
                        continue;
                    }

                    var equipmentEligible = candidate.EquipmentRequirements.All(req =>
                        req.EquipmentId != Guid.Empty &&
                        req.IsActive &&
                        availableEquipmentIds.Contains(req.EquipmentId));

                    if (!equipmentEligible)
                    {
                        initialInfluences.Add(new RoutinePlannerHistoricalInfluence(
                            RoutinePlannerHistoricalInfluenceType.PreferExerciseContinuity,
                            RoutinePlannerInfluenceDisposition.Discarded,
                            evidence.ExerciseId,
                            candidate.Code,
                            evidence.ExerciseName,
                            effectiveEvidence,
                            trend.PrimaryClassification.ToString(),
                            "EquipmentUnavailable",
                            $"No se priorizó {evidence.ExerciseName} porque el equipamiento requerido no está disponible actualmente."));
                        continue;
                    }

                    continuityPreferred.Add(evidence.ExerciseId);
                }
                else if (trend.PrimaryClassification == LongitudinalPerformanceClassification.PossiblePlateau &&
                    effectiveEvidence >= EvidenceLevel.Medium)
                {
                    initialInfluences.Add(new RoutinePlannerHistoricalInfluence(
                        RoutinePlannerHistoricalInfluenceType.InformPossiblePlateau,
                        RoutinePlannerInfluenceDisposition.ObservedOnly,
                        evidence.ExerciseId,
                        catalogById.GetValueOrDefault(evidence.ExerciseId)?.Code,
                        evidence.ExerciseName,
                        effectiveEvidence,
                        nameof(LongitudinalPerformanceClassification.PossiblePlateau),
                        null,
                        $"Se observó un posible estancamiento reciente en {evidence.ExerciseName}; se mantiene para revisión sin eliminarlo."));
                }
                else if (trend.PrimaryClassification == LongitudinalPerformanceClassification.DecliningPerformance &&
                    effectiveEvidence >= EvidenceLevel.Medium)
                {
                    initialInfluences.Add(new RoutinePlannerHistoricalInfluence(
                        RoutinePlannerHistoricalInfluenceType.InformDecliningPerformance,
                        RoutinePlannerInfluenceDisposition.ObservedOnly,
                        evidence.ExerciseId,
                        catalogById.GetValueOrDefault(evidence.ExerciseId)?.Code,
                        evidence.ExerciseName,
                        effectiveEvidence,
                        nameof(LongitudinalPerformanceClassification.DecliningPerformance),
                        null,
                        $"Se observó un descenso reciente en {evidence.ExerciseName}; se conserva como contexto de revisión."));
                }
            }

            // 2. Evaluate per-exercise and session-level patterns (LTI 1.2)
            var preferCompactTime = false;

            foreach (var pattern in context.Patterns)
            {
                switch (pattern.Type)
                {
                    case TrainingPatternType.RecurringExerciseOmission when pattern.ExerciseId.HasValue:
                        if (pattern.EvidenceLevel == EvidenceLevel.High && !context.IsHistoryTruncated)
                        {
                            omissionDeprioritized.Add(pattern.ExerciseId.Value);
                        }
                        else if (pattern.EvidenceLevel == EvidenceLevel.Medium)
                        {
                            initialInfluences.Add(new RoutinePlannerHistoricalInfluence(
                                RoutinePlannerHistoricalInfluenceType.InformRecurringOmission,
                                RoutinePlannerInfluenceDisposition.ObservedOnly,
                                pattern.ExerciseId,
                                catalogById.GetValueOrDefault(pattern.ExerciseId.Value)?.Code,
                                pattern.ExerciseName,
                                pattern.EvidenceLevel,
                                nameof(TrainingPatternType.RecurringExerciseOmission),
                                null,
                                $"Se observaron omisiones frecuentes en {pattern.ExerciseName} sin motivo registrado."));
                        }
                        break;

                    case TrainingPatternType.RecurringExcessiveEffort when pattern.ExerciseId.HasValue:
                    {
                        var exId = pattern.ExerciseId.Value;
                        var trend = context.ExerciseEvidenceById.GetValueOrDefault(exId)?.LongitudinalTrend;
                        var hasContradictoryEfficiency =
                            trend?.PrimaryClassification == LongitudinalPerformanceClassification.ImprovingEfficiency ||
                            (trend?.ComplementarySignals.Contains(LongitudinalPerformanceClassification.ImprovingEfficiency) ?? false);

                        if (pattern.EvidenceLevel != EvidenceLevel.High)
                        {
                            initialInfluences.Add(new RoutinePlannerHistoricalInfluence(
                                RoutinePlannerHistoricalInfluenceType.IncreaseTargetRir,
                                RoutinePlannerInfluenceDisposition.Discarded,
                                exId,
                                catalogById.GetValueOrDefault(exId)?.Code,
                                pattern.ExerciseName,
                                pattern.EvidenceLevel,
                                nameof(TrainingPatternType.RecurringExcessiveEffort),
                                "EvidenceBelowHigh",
                                $"No se ajustó el RIR objetivo de {pattern.ExerciseName} porque la evidencia no es alta."));
                        }
                        else if (context.IsHistoryTruncated)
                        {
                            initialInfluences.Add(new RoutinePlannerHistoricalInfluence(
                                RoutinePlannerHistoricalInfluenceType.IncreaseTargetRir,
                                RoutinePlannerInfluenceDisposition.Discarded,
                                exId,
                                catalogById.GetValueOrDefault(exId)?.Code,
                                pattern.ExerciseName,
                                pattern.EvidenceLevel,
                                nameof(TrainingPatternType.RecurringExcessiveEffort),
                                "HistoryTruncated",
                                $"No se ajustó el RIR objetivo de {pattern.ExerciseName} porque el historial está truncado."));
                        }
                        else if (hasContradictoryEfficiency)
                        {
                            initialInfluences.Add(new RoutinePlannerHistoricalInfluence(
                                RoutinePlannerHistoricalInfluenceType.IncreaseTargetRir,
                                RoutinePlannerInfluenceDisposition.Discarded,
                                exId,
                                catalogById.GetValueOrDefault(exId)?.Code,
                                pattern.ExerciseName,
                                pattern.EvidenceLevel,
                                nameof(TrainingPatternType.RecurringExcessiveEffort),
                                "ContradictoryEvidence",
                                $"No se ajustó el RIR objetivo de {pattern.ExerciseName} por coexistir con una mejora de eficiencia."));
                        }
                        else
                        {
                            rirIncrementIds.Add(exId);
                        }
                        break;
                    }

                    case TrainingPatternType.RecurringMissedRepetitions when pattern.ExerciseId.HasValue:
                        if (pattern.EvidenceLevel >= EvidenceLevel.Medium)
                        {
                            initialInfluences.Add(new RoutinePlannerHistoricalInfluence(
                                RoutinePlannerHistoricalInfluenceType.InformRecurringMissedRepetitions,
                                RoutinePlannerInfluenceDisposition.ObservedOnly,
                                pattern.ExerciseId,
                                catalogById.GetValueOrDefault(pattern.ExerciseId.Value)?.Code,
                                pattern.ExerciseName,
                                pattern.EvidenceLevel,
                                nameof(TrainingPatternType.RecurringMissedRepetitions),
                                null,
                                $"Se observaron incumplimientos frecuentes de repeticiones en {pattern.ExerciseName}; se registra como contexto sin eliminar el ejercicio."));
                        }
                        break;

                    case TrainingPatternType.RecurringTimeConstraints:
                    {
                        var historicalDuration = context.WorkloadSummary.MedianObservedSessionDurationMinutes;
                        var currentDurationMuchLarger = historicalDuration.HasValue &&
                            historicalDuration.Value > 0 &&
                            (decimal)input.TargetSessionDurationMinutes >
                                (decimal)historicalDuration.Value * activePolicy.MaxDurationIncreaseRatioForHistoricalTimeConstraint;

                        if (pattern.EvidenceLevel != EvidenceLevel.High)
                        {
                            initialInfluences.Add(new RoutinePlannerHistoricalInfluence(
                                RoutinePlannerHistoricalInfluenceType.PreferCompactTimeSelection,
                                RoutinePlannerInfluenceDisposition.Discarded,
                                null, null, null,
                                pattern.EvidenceLevel,
                                nameof(TrainingPatternType.RecurringTimeConstraints),
                                "EvidenceBelowHigh",
                                "Las restricciones históricas de tiempo no alcanzan evidencia alta para compactar la propuesta."));
                        }
                        else if (context.IsHistoryTruncated)
                        {
                            initialInfluences.Add(new RoutinePlannerHistoricalInfluence(
                                RoutinePlannerHistoricalInfluenceType.PreferCompactTimeSelection,
                                RoutinePlannerInfluenceDisposition.Discarded,
                                null, null, null,
                                pattern.EvidenceLevel,
                                nameof(TrainingPatternType.RecurringTimeConstraints),
                                "HistoryTruncated",
                                "No se compactó la propuesta por restricciones de tiempo porque el historial está truncado."));
                        }
                        else if (currentDurationMuchLarger)
                        {
                            initialInfluences.Add(new RoutinePlannerHistoricalInfluence(
                                RoutinePlannerHistoricalInfluenceType.PreferCompactTimeSelection,
                                RoutinePlannerInfluenceDisposition.Discarded,
                                null, null, null,
                                pattern.EvidenceLevel,
                                nameof(TrainingPatternType.RecurringTimeConstraints),
                                "CurrentAvailabilityExceedsHistoricalConstraint",
                                "La disponibilidad de tiempo actual supera ampliamente la duración histórica observada; se conserva la selección estándar."));
                        }
                        else
                        {
                            preferCompactTime = true;
                        }
                        break;
                    }

                    case TrainingPatternType.RecurringReportedFatigue:
                        if (pattern.EvidenceLevel >= EvidenceLevel.Medium)
                        {
                            initialInfluences.Add(new RoutinePlannerHistoricalInfluence(
                                RoutinePlannerHistoricalInfluenceType.InformRecurringReportedFatigue,
                                RoutinePlannerInfluenceDisposition.ObservedOnly,
                                null, null, null,
                                pattern.EvidenceLevel,
                                nameof(TrainingPatternType.RecurringReportedFatigue),
                                null,
                                "Se observaron adaptaciones recurrentes asociadas a fatiga informada; se conserva como contexto sin reducir globalmente el volumen."));
                        }
                        break;
                }
            }

            return new RoutinePlannerPersonalizationPlan(
                activePolicy,
                continuityPreferred,
                omissionDeprioritized,
                rirIncrementIds,
                preferCompactTime,
                initialInfluences);
        }
    }
}
