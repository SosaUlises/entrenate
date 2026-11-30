using Entrenate.Application.Coach.Evidence;
using Entrenate.Application.Coach.Progress.Recommendations;
using Entrenate.Domain.Enums;

namespace Entrenate.Application.Coach.Longitudinal
{
    public static class TrainingPatternDetector
    {
        public static TrainingPatternAnalysis Analyze(
            DateTime evaluatedAtUtc,
            IReadOnlyCollection<HistoricalSessionPatternSnapshot> sessions,
            bool hasMoreSessionsInWindow = false,
            TrainingPatternPolicy? policy = null)
        {
            ArgumentNullException.ThrowIfNull(sessions);
            var activePolicy = policy ?? TrainingPatternPolicy.Default;
            activePolicy.Validate();

            var windowStartUtc = evaluatedAtUtc.AddDays(-activePolicy.WindowDays);

            var validCompletedDesc = sessions
                .Where(s =>
                    s.SessionState == EstadoSesionEntrenamiento.Completada &&
                    s.StartedAtUtc >= windowStartUtc &&
                    s.StartedAtUtc <= evaluatedAtUtc)
                .GroupBy(s => s.SessionId)
                .Select(g => g.First())
                .OrderByDescending(s => s.StartedAtUtc)
                .ThenByDescending(s => s.SessionId)
                .ToList();

            var isTruncated = hasMoreSessionsInWindow ||
                validCompletedDesc.Count > activePolicy.MaxDistinctSessions;

            var boundedSessions = validCompletedDesc
                .Take(activePolicy.MaxDistinctSessions)
                .OrderBy(s => s.StartedAtUtc)
                .ThenBy(s => s.SessionId)
                .ToList();

            var globalReasons = new HashSet<TrainingPatternReasonCode>
            {
                TrainingPatternReasonCode.ScheduledAttendanceDenominatorUnavailable
            };
            var globalLimitations = new List<string>
            {
                "Entrenate no registra un calendario histórico de días planificados no iniciados; la adherencia refleja frecuencia completada y cumplimiento intra-sesión."
            };

            if (isTruncated)
            {
                globalReasons.Add(TrainingPatternReasonCode.HistoryTruncatedBySessionLimit);
                globalLimitations.Add(
                    $"El análisis fue acotado a las últimas {activePolicy.MaxDistinctSessions} sesiones completadas dentro de la ventana de {activePolicy.WindowDays} días.");
            }

            if (boundedSessions.Count == 0)
            {
                globalReasons.Add(TrainingPatternReasonCode.NoCompletedSessionsInWindow);
                return new TrainingPatternAnalysis(
                    activePolicy.PolicyVersion,
                    evaluatedAtUtc,
                    windowStartUtc,
                    evaluatedAtUtc,
                    SessionsConsidered: 0,
                    IsHistoryTruncated: isTruncated,
                    DetectedPatterns: [],
                    ExerciseEvidence: [],
                    WorkloadSummary: TrainingWorkloadAnalyzer.Compute([]),
                    AdaptationSummary: new AdaptationHistorySummary(0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
                    ReasonCodes: globalReasons.OrderBy(r => (int)r).ToArray(),
                    Limitations: globalLimitations.ToArray());
            }

            var workload = TrainingWorkloadAnalyzer.Compute(boundedSessions);

            if (workload.VolumeByPrimaryMuscle.Count > 0)
            {
                globalReasons.Add(TrainingPatternReasonCode.MuscleClassificationFromCurrentCatalog);
                globalLimitations.Add("El volumen por grupo muscular principal utiliza la clasificación del catálogo actual de ejercicios y no duplica series en músculos secundarios.");
            }

            if (workload.IncludesPreSessionAdaptedTargets)
            {
                globalReasons.Add(TrainingPatternReasonCode.ObservablePlannedSetsReflectAdaptedSession);
                globalLimitations.Add("Las series planificadas observables reflejan la prescripción efectivamente persistida tras adaptaciones previas al inicio de sesión.");
            }

            var detectedPatterns = new List<TrainingPattern>();

            var adaptationSummary = AnalyzeSessionAdaptations(
                boundedSessions,
                isTruncated,
                activePolicy,
                detectedPatterns,
                globalReasons,
                globalLimitations);

            var exerciseEvidence = AnalyzeExercises(
                evaluatedAtUtc,
                boundedSessions,
                isTruncated,
                activePolicy,
                detectedPatterns,
                globalReasons);

            var orderedPatterns = detectedPatterns
                .OrderBy(p => (int)p.Type)
                .ThenBy(p => (int)p.Scope)
                .ThenBy(p => p.ExerciseName ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .ThenBy(p => p.ExerciseId)
                .ToArray();

            return new TrainingPatternAnalysis(
                activePolicy.PolicyVersion,
                evaluatedAtUtc,
                windowStartUtc,
                evaluatedAtUtc,
                boundedSessions.Count,
                isTruncated,
                orderedPatterns,
                exerciseEvidence,
                workload,
                adaptationSummary,
                globalReasons.OrderBy(r => (int)r).ToArray(),
                globalLimitations.Distinct(StringComparer.Ordinal).ToArray());
        }

        private static AdaptationHistorySummary AnalyzeSessionAdaptations(
            IReadOnlyList<HistoricalSessionPatternSnapshot> sessions,
            bool isTruncated,
            TrainingPatternPolicy policy,
            ICollection<TrainingPattern> detectedPatterns,
            ISet<TrainingPatternReasonCode> globalReasons,
            ICollection<string> globalLimitations)
        {
            var totalEvents = 0;
            var anyAdaptationSessions = new List<DateTime>();
            var timeSessions = new List<DateTime>();
            var fatigueSessions = new List<DateTime>();
            var performanceSessions = 0;
            var combinedSessions = 0;
            var repReductionSessions = 0;
            var rirAdjustmentSessions = 0;
            var preLightModeSessions = 0;
            var preSubOrExclSessions = 0;
            var hadMultipleEventsInOneSession = false;

            foreach (var session in sessions)
            {
                var seenPreIds = new HashSet<Guid>();
                var seenLiveIds = new HashSet<Guid>();
                var sessionEventCount = 0;

                var hasTime = false;
                var hasFatigue = false;
                var hasPerformance = false;
                var hasCombined = false;
                var hasRepReduction = false;
                var hasRirAdjustment = false;
                var hasLightMode = false;
                var hasSubOrExcl = false;

                if (session.PreSessionAdaptation is not null &&
                    seenPreIds.Add(session.PreSessionAdaptation.AdaptationId))
                {
                    sessionEventCount++;
                    var pre = session.PreSessionAdaptation;

                    if (pre.Changes.Any(c =>
                            c.ChangeType is TipoCambioAdaptacionSesion.SeriesReducidasPorTiempo
                                or TipoCambioAdaptacionSesion.AccesorioEliminadoPorTiempo))
                    {
                        hasTime = true;
                    }

                    if (pre.EffortPreference == PreferenciaEsfuerzoSesion.Liviana ||
                        pre.Changes.Any(c =>
                            c.ChangeType is TipoCambioAdaptacionSesion.SeriesReducidasPorModoLiviano
                                or TipoCambioAdaptacionSesion.RirAumentado))
                    {
                        hasLightMode = true;
                    }

                    if (pre.Changes.Any(c =>
                        c.ChangeType is TipoCambioAdaptacionSesion.EjercicioSustituido
                            or TipoCambioAdaptacionSesion.AccesorioEliminadoSinSustituto
                            or TipoCambioAdaptacionSesion.EjercicioRequeridoNoDisponible))
                    {
                        hasSubOrExcl = true;
                    }
                }

                foreach (var live in session.LiveCoachAdaptations)
                {
                    if (!seenLiveIds.Add(live.AdaptationId))
                    {
                        continue;
                    }

                    sessionEventCount++;
                    switch (live.Type)
                    {
                        case TipoAdaptacionLiveCoach.Tiempo:
                            hasTime = true;
                            break;
                        case TipoAdaptacionLiveCoach.Fatiga:
                            hasFatigue = true;
                            break;
                        case TipoAdaptacionLiveCoach.Rendimiento:
                            hasPerformance = true;
                            break;
                        case TipoAdaptacionLiveCoach.Combinada:
                            hasCombined = true;
                            break;
                        case TipoAdaptacionLiveCoach.Prescripcion:
                            if (live.NewMinReps.HasValue && live.PreviousMinReps.HasValue &&
                                live.NewMinReps.Value < live.PreviousMinReps.Value)
                            {
                                hasRepReduction = true;
                            }
                            if (live.NewMinRir.HasValue && live.PreviousMinRir.HasValue &&
                                live.NewMinRir.Value != live.PreviousMinRir.Value)
                            {
                                hasRirAdjustment = true;
                            }
                            break;
                    }
                }

                totalEvents += sessionEventCount;
                if (sessionEventCount > 1)
                {
                    hadMultipleEventsInOneSession = true;
                }

                if (sessionEventCount > 0) anyAdaptationSessions.Add(session.StartedAtUtc);
                if (hasTime) timeSessions.Add(session.StartedAtUtc);
                if (hasFatigue) fatigueSessions.Add(session.StartedAtUtc);
                if (hasPerformance) performanceSessions++;
                if (hasCombined) combinedSessions++;
                if (hasRepReduction) repReductionSessions++;
                if (hasRirAdjustment) rirAdjustmentSessions++;
                if (hasLightMode) preLightModeSessions++;
                if (hasSubOrExcl) preSubOrExclSessions++;
            }

            if (hadMultipleEventsInOneSession)
            {
                globalReasons.Add(TrainingPatternReasonCode.MultipleEventsInSameSessionDeduplicated);
            }

            if (combinedSessions > 0)
            {
                globalReasons.Add(TrainingPatternReasonCode.CombinedAdaptationWithoutComponentBreakdown);
                globalLimitations.Add("Las adaptaciones combinadas de Live Coach no persisten el desglose individual de tiempo/fatiga y no se atribuyen automáticamente a una causa específica.");
            }

            var totalSessions = sessions.Count;

            TryAddSessionPattern(
                TrainingPatternType.RecurringTimeConstraints,
                timeSessions,
                totalSessions,
                isTruncated,
                policy,
                [TrainingPatternReasonCode.TimeConstraintExplicitlyAudited],
                ["Basado exclusivamente en adaptaciones aplicadas con evidencia explícita de tiempo; no se infiere por duración transcurrida."],
                detectedPatterns);

            TryAddSessionPattern(
                TrainingPatternType.RecurringReportedFatigue,
                fatigueSessions,
                totalSessions,
                isTruncated,
                policy,
                [TrainingPatternReasonCode.ReportedFatigueExplicitlyAudited],
                ["Se observaron adaptaciones recurrentes asociadas a fatiga informada; no constituye un diagnóstico fisiológico ni de sobreentrenamiento."],
                detectedPatterns);

            TryAddSessionPattern(
                TrainingPatternType.RecurringTrainingAdaptations,
                anyAdaptationSessions,
                totalSessions,
                isTruncated,
                policy,
                hadMultipleEventsInOneSession ? [TrainingPatternReasonCode.MultipleEventsInSameSessionDeduplicated] : [],
                ["Las adaptaciones recurrentes reflejan ajustes aplicados y no representan necesariamente un fallo del entrenamiento."],
                detectedPatterns);

            return new AdaptationHistorySummary(
                totalEvents,
                anyAdaptationSessions.Count,
                timeSessions.Count,
                fatigueSessions.Count,
                performanceSessions,
                combinedSessions,
                repReductionSessions,
                rirAdjustmentSessions,
                preLightModeSessions,
                preSubOrExclSessions);
        }

        private static void TryAddSessionPattern(
            TrainingPatternType type,
            IReadOnlyList<DateTime> occurrenceDatesUtc,
            int evaluableSessions,
            bool isTruncated,
            TrainingPatternPolicy policy,
            IReadOnlyCollection<TrainingPatternReasonCode> extraReasons,
            IReadOnlyCollection<string> limitations,
            ICollection<TrainingPattern> detectedPatterns)
        {
            if (evaluableSessions < policy.MinEvaluableOpportunities ||
                occurrenceDatesUtc.Count < policy.MinDistinctSessionOccurrences)
            {
                return;
            }

            var ratio = Math.Round((decimal)occurrenceDatesUtc.Count / evaluableSessions, 4);
            if (ratio < policy.MinRecurrenceRatio)
            {
                return;
            }

            var first = occurrenceDatesUtc.Min();
            var last = occurrenceDatesUtc.Max();
            var spanDays = (int)Math.Floor((last - first).TotalDays);
            var evidenceLevel = DeterminePatternEvidenceLevel(
                evaluableSessions,
                occurrenceDatesUtc.Count,
                spanDays,
                hasLegacyAmbiguity: false,
                isTruncated,
                policy);

            var reasons = new HashSet<TrainingPatternReasonCode>(extraReasons)
            {
                TrainingPatternReasonCode.RecurrenceThresholdMet
            };
            if (evidenceLevel == EvidenceLevel.High)
            {
                reasons.Add(TrainingPatternReasonCode.SustainedRecurrenceAcrossSessions);
            }

            detectedPatterns.Add(new TrainingPattern(
                type,
                TrainingPatternScope.Session,
                ExerciseId: null,
                ExerciseName: null,
                MuscleGroup: null,
                OccurrenceCount: occurrenceDatesUtc.Count,
                EvaluableOpportunities: evaluableSessions,
                OccurrenceRatio: ratio,
                DistinctSessionsInvolved: occurrenceDatesUtc.Count,
                FirstOccurrenceUtc: first,
                LastOccurrenceUtc: last,
                EvidenceLevel: evidenceLevel,
                ReasonCodes: reasons.OrderBy(r => (int)r).ToArray(),
                Limitations: limitations.ToArray()));
        }

        private static IReadOnlyCollection<ExercisePatternEvidence> AnalyzeExercises(
            DateTime evaluatedAtUtc,
            IReadOnlyList<HistoricalSessionPatternSnapshot> sessions,
            bool isTruncated,
            TrainingPatternPolicy policy,
            ICollection<TrainingPattern> detectedPatterns,
            ISet<TrainingPatternReasonCode> globalReasons)
        {
            var exercisesById = sessions
                .SelectMany(s => s.Exercises.Select(e => (Session: s, Exercise: e)))
                .GroupBy(item => item.Exercise.ExerciseId)
                .OrderBy(group => group.First().Exercise.ExerciseName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(group => group.Key)
                .ToList();

            var summaries = new List<ExercisePatternEvidence>();

            foreach (var exerciseGroup in exercisesById)
            {
                var exerciseId = exerciseGroup.Key;
                var latestMeta = exerciseGroup.OrderByDescending(i => i.Session.StartedAtUtc).First().Exercise;

                var bySession = exerciseGroup
                    .GroupBy(i => i.Session.SessionId)
                    .OrderBy(g => g.First().Session.StartedAtUtc)
                    .ToList();

                var omissionDates = new List<DateTime>();
                var repEvaluableSessions = 0;
                var repAffectedDates = new List<DateTime>();
                var repUsedLegacy = false;

                var rirEvaluableSessions = 0;
                var rirAffectedDates = new List<DateTime>();
                var rirUsedLegacy = false;

                var hadMultipleAppearancesInSession = false;

                foreach (var sessionGroup in bySession)
                {
                    var items = sessionGroup.ToList();
                    var session = items[0].Session;
                    if (items.Count > 1)
                    {
                        hadMultipleAppearancesInSession = true;
                        globalReasons.Add(TrainingPatternReasonCode.MultipleExerciseAppearancesInSameSessionCollapsed);
                    }

                    if (items.Any(i => i.Exercise.IsOmitted))
                    {
                        omissionDates.Add(session.StartedAtUtc);
                    }

                    var nonOmitted = items.Where(i => !i.Exercise.IsOmitted).ToList();
                    if (nonOmitted.Count == 0)
                    {
                        continue;
                    }

                    var sessionRepEvaluable = false;
                    var sessionRepAffected = false;
                    var sessionRirEvaluable = false;
                    var sessionRirAffected = false;

                    foreach (var item in nonOmitted)
                    {
                        var validSets = TrainingWorkloadAnalyzer.EvaluateValidSets(session, item.Exercise);
                        var plannedSets = validSets.Where(s => s.IsPlannedSet).ToList();
                        if (plannedSets.Count == 0)
                        {
                            continue;
                        }

                        var plannedTargetCount = Math.Max(1, item.Exercise.Prescription.PlannedSets);
                        var repSets = plannedSets.Where(s => s.Target.HasRepetitionTarget).ToList();
                        var repCoverage = (decimal)repSets.Count / plannedTargetCount;
                        if (repSets.Count > 0 && repCoverage >= policy.MinPlannedSetCoverageForRepPattern)
                        {
                            sessionRepEvaluable = true;
                            if (repSets.Any(s => s.Target.Provenance == HistoricalTargetProvenance.ExerciseSessionFallback))
                            {
                                repUsedLegacy = true;
                            }

                            var missedCount = repSets.Count(s => s.HasRepetitionDeviation);
                            if ((decimal)missedCount / repSets.Count >= policy.ExposureAffectedSetRatio)
                            {
                                sessionRepAffected = true;
                            }
                        }

                        var rirKnownSets = plannedSets.Where(s => s.Rir.HasValue && s.Target.HasRirTarget).ToList();
                        var rirCoverage = (decimal)rirKnownSets.Count / plannedTargetCount;
                        if (rirKnownSets.Count > 0 && rirCoverage >= policy.MinRirCoverageForEffortPattern)
                        {
                            sessionRirEvaluable = true;
                            if (rirKnownSets.Any(s => s.Target.Provenance == HistoricalTargetProvenance.ExerciseSessionFallback))
                            {
                                rirUsedLegacy = true;
                            }

                            var excessiveCount = rirKnownSets.Count(s => s.HasExcessiveEffort);
                            if ((decimal)excessiveCount / rirKnownSets.Count >= policy.ExposureAffectedSetRatio)
                            {
                                sessionRirAffected = true;
                            }
                        }
                    }

                    if (sessionRepEvaluable)
                    {
                        repEvaluableSessions++;
                        if (sessionRepAffected)
                        {
                            repAffectedDates.Add(session.StartedAtUtc);
                        }
                    }

                    if (sessionRirEvaluable)
                    {
                        rirEvaluableSessions++;
                        if (sessionRirAffected)
                        {
                            rirAffectedDates.Add(session.StartedAtUtc);
                        }
                    }
                }

                TryAddExercisePattern(
                    TrainingPatternType.RecurringExerciseOmission,
                    exerciseId,
                    latestMeta.ExerciseName,
                    latestMeta.PrimaryMuscleGroup,
                    omissionDates,
                    bySession.Count,
                    hasLegacyAmbiguity: false,
                    hadMultipleAppearancesInSession,
                    isTruncated,
                    policy,
                    [TrainingPatternReasonCode.OmissionReasonUnknown],
                    ["El motivo individual de omisión no se persiste; no se asume causa."],
                    detectedPatterns);

                TryAddExercisePattern(
                    TrainingPatternType.RecurringMissedRepetitions,
                    exerciseId,
                    latestMeta.ExerciseName,
                    latestMeta.PrimaryMuscleGroup,
                    repAffectedDates,
                    repEvaluableSessions,
                    hasLegacyAmbiguity: repUsedLegacy,
                    hadMultipleAppearancesInSession,
                    isTruncated,
                    policy,
                    [repUsedLegacy
                        ? TrainingPatternReasonCode.LegacyFallbackEvidencePresent
                        : TrainingPatternReasonCode.PersistedSetSnapshotEvidence],
                    repUsedLegacy
                        ? ["Incluye series legacy evaluadas mediante fallback de EjercicioSesion."]
                        : [],
                    detectedPatterns);

                TryAddExercisePattern(
                    TrainingPatternType.RecurringExcessiveEffort,
                    exerciseId,
                    latestMeta.ExerciseName,
                    latestMeta.PrimaryMuscleGroup,
                    rirAffectedDates,
                    rirEvaluableSessions,
                    hasLegacyAmbiguity: rirUsedLegacy,
                    hadMultipleAppearancesInSession,
                    isTruncated,
                    policy,
                    [rirUsedLegacy
                        ? TrainingPatternReasonCode.LegacyFallbackEvidencePresent
                        : TrainingPatternReasonCode.PersistedSetSnapshotEvidence],
                    ["Refleja RIR registrado por debajo del objetivo histórico; no equivale a fatiga informada ni diagnóstico de recuperación."],
                    detectedPatterns);

                // Reuse LTI 1.1 LongitudinalPerformanceAnalyzer directly from already-loaded sessions
                var longitudinalExposures = exerciseGroup
                    .Select(item => new LongitudinalHistoricalExposure(
                        item.Exercise.ExerciseSessionId,
                        item.Session.SessionId,
                        item.Exercise.ExerciseId,
                        item.Session.StartedAtUtc,
                        item.Session.SessionState,
                        item.Exercise.IsOmitted,
                        item.Exercise.Prescription,
                        item.Exercise.CompletedSets))
                    .ToList();

                var longitudinalTrend = LongitudinalPerformanceAnalyzer.Analyze(
                    exerciseId,
                    evaluatedAtUtc,
                    longitudinalExposures,
                    policy.EffectiveLongitudinalPolicy);

                summaries.Add(new ExercisePatternEvidence(
                    exerciseId,
                    latestMeta.ExerciseName,
                    latestMeta.PrimaryMuscleGroup,
                    bySession.Count,
                    omissionDates.Count,
                    repEvaluableSessions,
                    repAffectedDates.Count,
                    rirEvaluableSessions,
                    rirAffectedDates.Count,
                    longitudinalTrend));
            }

            return summaries;
        }

        private static void TryAddExercisePattern(
            TrainingPatternType type,
            Guid exerciseId,
            string exerciseName,
            string muscleGroup,
            IReadOnlyList<DateTime> occurrenceDatesUtc,
            int evaluableOpportunities,
            bool hasLegacyAmbiguity,
            bool hadMultipleAppearancesInSession,
            bool isTruncated,
            TrainingPatternPolicy policy,
            IReadOnlyCollection<TrainingPatternReasonCode> extraReasons,
            IReadOnlyCollection<string> limitations,
            ICollection<TrainingPattern> detectedPatterns)
        {
            if (evaluableOpportunities < policy.MinEvaluableOpportunities ||
                occurrenceDatesUtc.Count < policy.MinDistinctSessionOccurrences)
            {
                return;
            }

            var ratio = Math.Round((decimal)occurrenceDatesUtc.Count / evaluableOpportunities, 4);
            if (ratio < policy.MinRecurrenceRatio)
            {
                return;
            }

            var first = occurrenceDatesUtc.Min();
            var last = occurrenceDatesUtc.Max();
            var spanDays = (int)Math.Floor((last - first).TotalDays);
            var evidenceLevel = DeterminePatternEvidenceLevel(
                evaluableOpportunities,
                occurrenceDatesUtc.Count,
                spanDays,
                hasLegacyAmbiguity,
                isTruncated,
                policy);

            var reasons = new HashSet<TrainingPatternReasonCode>(extraReasons)
            {
                TrainingPatternReasonCode.RecurrenceThresholdMet
            };
            if (evidenceLevel == EvidenceLevel.High)
            {
                reasons.Add(TrainingPatternReasonCode.SustainedRecurrenceAcrossSessions);
            }
            if (hadMultipleAppearancesInSession)
            {
                reasons.Add(TrainingPatternReasonCode.MultipleExerciseAppearancesInSameSessionCollapsed);
            }

            detectedPatterns.Add(new TrainingPattern(
                type,
                TrainingPatternScope.Exercise,
                exerciseId,
                exerciseName,
                muscleGroup,
                OccurrenceCount: occurrenceDatesUtc.Count,
                EvaluableOpportunities: evaluableOpportunities,
                OccurrenceRatio: ratio,
                DistinctSessionsInvolved: occurrenceDatesUtc.Count,
                FirstOccurrenceUtc: first,
                LastOccurrenceUtc: last,
                EvidenceLevel: evidenceLevel,
                ReasonCodes: reasons.OrderBy(r => (int)r).ToArray(),
                Limitations: limitations.ToArray()));
        }

        private static EvidenceLevel DeterminePatternEvidenceLevel(
            int evaluableOpportunities,
            int occurrences,
            int spanDays,
            bool hasLegacyAmbiguity,
            bool isTruncated,
            TrainingPatternPolicy policy)
        {
            if (hasLegacyAmbiguity)
            {
                return EvidenceLevel.Low;
            }

            if (evaluableOpportunities >= policy.HighEvidenceMinOpportunities &&
                occurrences >= policy.HighEvidenceMinOccurrences &&
                spanDays >= policy.HighEvidenceMinSpanDays &&
                !isTruncated)
            {
                return EvidenceLevel.High;
            }

            return EvidenceLevel.Medium;
        }
    }
}
