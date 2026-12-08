using System.Text.RegularExpressions;
using Entrenate.Application.Coach.GlobalCoach.Context;
using Entrenate.Application.Coach.Progress.Analysis;
using Entrenate.Application.Coach.Progress.DTOs;

namespace Entrenate.Application.Coach.GlobalCoach.Orchestration
{
    public enum GlobalCoachRirDataAvailability
    {
        Unavailable = 0,
        None = 1,
        Partial = 2,
        CompleteWithValues = 3,
        CompleteWithoutValues = 4
    }

    public enum GlobalCoachEffortVsTarget
    {
        UnknownNoValues = 0,
        UnknownNoTarget = 1,
        HarderThanTarget = 2,
        OnTarget = 3,
        EasierThanTarget = 4,
        Mixed = 5
    }

    public sealed record GlobalCoachGroundingExpectations(
        bool EnforceProgressGrounding,
        bool CanClaimImprovementTrend,
        bool HasIndividualRirValues,
        bool CanClaimNearFailure,
        bool CanClaimOnTargetEffort,
        bool CanClaimHistoricalEffortTrend,
        bool HasTargetRir,
        int DistinctSessionCount = 0,
        int ComparableExposureCount = 0);

    public sealed record GlobalCoachRirGrounding(
        GlobalCoachRirDataAvailability DataAvailability,
        int EvaluatedSetCount,
        int SetsWithRirCount,
        IReadOnlyList<int> RecordedRirValues,
        int? TargetMinRir,
        int? TargetMaxRir,
        GlobalCoachEffortVsTarget EffortVsTarget,
        bool HasNearFailureSet,
        bool HasHistoricalEffortTrend);

    public sealed record GlobalCoachProgressGroundingBundle(
        GlobalCoachRirGrounding Rir,
        GlobalCoachGroundingExpectations Expectations,
        string DeterministicProgressFallback,
        string DeterministicEffortAnswer,
        string DeterministicLastExposureAnswer,
        object GroundedFactsForModel,
        string StructuredSubtitle,
        IReadOnlyList<string> StructuredHighlights);

    /// <summary>
    /// Grounds Progress Coach outputs and authorized exposure details into
    /// unambiguous sports facts, separating RIR data availability from actual
    /// effort intensity, target alignment, and historical trend.
    /// Also provides a heuristic contradiction guard (not a formal semantic verifier)
    /// that triggers deterministic fallback if an LLM reply contradicts structured facts.
    /// </summary>
    public static partial class GlobalCoachProgressGrounding
    {
        public static GlobalCoachProgressGroundingBundle Build(
            string exerciseName,
            CoachProgressDto progress,
            GlobalCoachExerciseExposuresContext? exposures)
        {
            var latestDto = progress.Analysis.LatestExposure;
            var latestExposure = MatchLatestExposure(latestDto, exposures);

            // Evaluate strictly on the same denominator as ProgressExposureAnalyzer:
            // completed planned sets where 1 <= SetNumber <= Prescription.PlannedSets.
            var evaluatedSetCount = latestDto?.CompletedPlannedSetCount ?? 0;
            int setsWithRirCount = 0;
            int[] recordedRirValues = [];
            int? targetMinRir = null;
            int? targetMaxRir = null;

            if (latestExposure is not null)
            {
                var evaluatedSets = latestExposure.CompletedSets
                    .Where(s => s.SetNumber >= 1 && s.SetNumber <= latestExposure.Prescription.PlannedSets)
                    .OrderBy(s => s.SetNumber)
                    .ToArray();

                evaluatedSetCount = evaluatedSets.Length;
                recordedRirValues = evaluatedSets
                    .Where(s => s.Rir.HasValue)
                    .Select(s => s.Rir!.Value)
                    .ToArray();
                setsWithRirCount = recordedRirValues.Length;

                if (latestExposure.Prescription.MinRir >= 0 &&
                    latestExposure.Prescription.MaxRir >= latestExposure.Prescription.MinRir)
                {
                    targetMinRir = latestExposure.Prescription.MinRir;
                    targetMaxRir = latestExposure.Prescription.MaxRir;
                }
            }
            else if (latestDto is not null)
            {
                if (latestDto.Prescription is not null &&
                    latestDto.Prescription.MinRir >= 0 &&
                    latestDto.Prescription.MaxRir >= latestDto.Prescription.MinRir)
                {
                    targetMinRir = latestDto.Prescription.MinRir;
                    targetMaxRir = latestDto.Prescription.MaxRir;
                }

                if (latestDto.RirCoverage.HasValue && evaluatedSetCount > 0)
                {
                    setsWithRirCount = (int)Math.Round(
                        latestDto.RirCoverage.Value * evaluatedSetCount,
                        MidpointRounding.AwayFromZero);
                }
            }

            var availability = ClassifyAvailability(latestDto, latestExposure, evaluatedSetCount, setsWithRirCount, recordedRirValues);
            var hasTargetRir = targetMinRir.HasValue && targetMaxRir.HasValue;
            var effortVsTarget = ClassifyEffortVsTarget(recordedRirValues, targetMinRir, targetMaxRir);
            var hasNearFailureSet = recordedRirValues.Any(r => r <= 1);
            var hasHistoricalEffortTrend = HasComparableHistoricalEffort(progress, exposures);

            var rirGrounding = new GlobalCoachRirGrounding(
                DataAvailability: availability,
                EvaluatedSetCount: evaluatedSetCount,
                SetsWithRirCount: setsWithRirCount,
                RecordedRirValues: recordedRirValues,
                TargetMinRir: targetMinRir,
                TargetMaxRir: targetMaxRir,
                EffortVsTarget: effortVsTarget,
                HasNearFailureSet: hasNearFailureSet,
                HasHistoricalEffortTrend: hasHistoricalEffortTrend);

            var canClaimImprovementTrend = progress.Analysis.ComparableExposureCount >= 2;
            var hasIndividualValues = recordedRirValues.Length > 0;
            var canClaimOnTargetEffort = hasIndividualValues &&
                hasTargetRir &&
                effortVsTarget == GlobalCoachEffortVsTarget.OnTarget;

            var expectations = new GlobalCoachGroundingExpectations(
                EnforceProgressGrounding: true,
                CanClaimImprovementTrend: canClaimImprovementTrend,
                HasIndividualRirValues: hasIndividualValues,
                CanClaimNearFailure: hasIndividualValues && hasNearFailureSet,
                CanClaimOnTargetEffort: canClaimOnTargetEffort,
                CanClaimHistoricalEffortTrend: hasHistoricalEffortTrend,
                HasTargetRir: hasTargetRir,
                DistinctSessionCount: progress.Analysis.DistinctSessionCount,
                ComparableExposureCount: progress.Analysis.ComparableExposureCount);

            var deterministicEffort = BuildDeterministicEffortAnswer(exerciseName, progress, rirGrounding);
            var deterministicLastExposure = BuildDeterministicLastExposureAnswer(exerciseName, progress, rirGrounding, latestExposure);
            var (structuredSubtitle, structuredHighlights) = BuildStructuredPresentation(exerciseName, progress, rirGrounding);
            var deterministicProgress = BuildDeterministicProgressFallback(exerciseName, progress, rirGrounding);
            var factsForModel = BuildGroundedFactsForModel(exerciseName, progress, rirGrounding, latestExposure, structuredSubtitle, structuredHighlights);

            return new GlobalCoachProgressGroundingBundle(
                Rir: rirGrounding,
                Expectations: expectations,
                DeterministicProgressFallback: deterministicProgress,
                DeterministicEffortAnswer: deterministicEffort,
                DeterministicLastExposureAnswer: deterministicLastExposure,
                GroundedFactsForModel: factsForModel,
                StructuredSubtitle: structuredSubtitle,
                StructuredHighlights: structuredHighlights);
        }

        public static bool IsDirectEffortQuestion(string userMessage)
        {
            var normalized = GlobalCoachEntityResolver.NormalizeText(userMessage);
            return normalized.Contains("esfuerzo") ||
                normalized.Contains("rir") ||
                normalized.Contains("al fallo") ||
                normalized.Contains("cerca del fallo");
        }

        public static bool IsDirectLastExposureQuestion(string userMessage)
        {
            var normalized = GlobalCoachEntityResolver.NormalizeText(userMessage);
            return normalized.Contains("ultima vez") ||
                normalized.Contains("cuantas repeticiones") ||
                normalized.Contains("cuanto levante") ||
                normalized.Contains("que peso use") ||
                normalized.Contains("que carga use") ||
                normalized.Contains("ultima carga") ||
                normalized.Contains("cuantas series");
        }

        /// <summary>
        /// Heuristic contradiction guard: verifies that an LLM-composed reply does not
        /// assert effort intensity, target alignment, or historical trends unsupported
        /// by the structured sports facts. Not a formal semantic verifier; on mismatch,
        /// callers must fall back to the deterministic answer.
        /// </summary>
        public static bool IsCompatibleWithGrounding(
            string candidateAnswer,
            GlobalCoachGroundingExpectations? expectations)
        {
            if (expectations is null || !expectations.EnforceProgressGrounding)
                return true;

            if (string.IsNullOrWhiteSpace(candidateAnswer))
                return false;

            var text = GlobalCoachEntityResolver.NormalizeText(candidateAnswer);

            // Never allow conflating 100% RIR coverage with 100% effort intensity
            if (CoverageConflationRegex().IsMatch(text))
                return false;

            // Never allow claiming injury-immunity "margen de seguridad"
            if (text.Contains("margen de seguridad"))
                return false;

            // If we don't have individual RIR values OR actual RIR isn't near failure,
            // reject claims that the user trained at RIR 0 / near failure / at the limit.
            if (!expectations.HasIndividualRirValues || !expectations.CanClaimNearFailure)
            {
                if (NearFailureClaimRegex().IsMatch(text))
                    return false;
            }

            // If we cannot confirm effort was on target, reject claims asserting on-target effort
            if (!expectations.CanClaimOnTargetEffort)
            {
                if (OnTargetEffortClaimRegex().IsMatch(text))
                    return false;
            }

            // If we don't have comparable historical effort sessions, reject trend claims
            if (!expectations.CanClaimHistoricalEffortTrend)
            {
                if (HistoricalEffortTrendClaimRegex().IsMatch(text))
                    return false;
            }

            // If we don't have >= 2 comparable sessions, reject affirmative improvement,
            // comparative deterioration/drop, historical stability, or nonexistent multi-session claims.
            if (!expectations.CanClaimImprovementTrend)
            {
                if (AffirmativeImprovementClaimRegex().IsMatch(text))
                    return false;

                if (ComparativePerformanceClaimRegex().IsMatch(text))
                    return false;

                if (HistoricalStabilityClaimRegex().IsMatch(text))
                    return false;
            }

            if (expectations.DistinctSessionCount <= 1 &&
                MultipleExposuresClaimRegex().IsMatch(text))
            {
                return false;
            }

            return true;
        }

        private static ProgressExposure? MatchLatestExposure(
            CoachProgressLatestExposureDto? latestDto,
            GlobalCoachExerciseExposuresContext? exposures)
        {
            if (exposures is null || exposures.RecentExposures.Count == 0)
                return null;

            if (latestDto is not null)
            {
                var exact = exposures.RecentExposures
                    .FirstOrDefault(e => e.ExerciseSessionId == latestDto.ExerciseSessionId);
                if (exact is not null)
                    return exact;
            }

            return exposures.RecentExposures[0];
        }

        private static GlobalCoachRirDataAvailability ClassifyAvailability(
            CoachProgressLatestExposureDto? latestDto,
            ProgressExposure? latestExposure,
            int evaluatedSetCount,
            int setsWithRirCount,
            int[] recordedRirValues)
        {
            if (latestDto is null && latestExposure is null)
                return GlobalCoachRirDataAvailability.Unavailable;

            if (latestExposure is not null)
            {
                if (evaluatedSetCount == 0 || setsWithRirCount == 0)
                    return GlobalCoachRirDataAvailability.None;
                if (setsWithRirCount < evaluatedSetCount)
                    return GlobalCoachRirDataAvailability.Partial;
                return GlobalCoachRirDataAvailability.CompleteWithValues;
            }

            // Only CoachProgressDto is available (no individual set RIR values)
            if (!latestDto!.RirCoverage.HasValue || latestDto.RirCoverage.Value <= 0m)
                return GlobalCoachRirDataAvailability.None;
            if (latestDto.RirCoverage.Value < 1m)
                return GlobalCoachRirDataAvailability.Partial;
            return GlobalCoachRirDataAvailability.CompleteWithoutValues;
        }

        private static GlobalCoachEffortVsTarget ClassifyEffortVsTarget(
            int[] recordedRirValues,
            int? targetMinRir,
            int? targetMaxRir)
        {
            if (recordedRirValues.Length == 0)
                return GlobalCoachEffortVsTarget.UnknownNoValues;

            if (!targetMinRir.HasValue || !targetMaxRir.HasValue)
                return GlobalCoachEffortVsTarget.UnknownNoTarget;

            var anyHarder = recordedRirValues.Any(r => r < targetMinRir.Value);
            var anyEasier = recordedRirValues.Any(r => r > targetMaxRir.Value);
            var anyOnTarget = recordedRirValues.Any(r => r >= targetMinRir.Value && r <= targetMaxRir.Value);

            if (anyHarder && !anyEasier && !anyOnTarget)
                return GlobalCoachEffortVsTarget.HarderThanTarget;
            if (anyOnTarget && !anyHarder && !anyEasier)
                return GlobalCoachEffortVsTarget.OnTarget;
            if (anyEasier && !anyHarder && !anyOnTarget)
                return GlobalCoachEffortVsTarget.EasierThanTarget;
            return GlobalCoachEffortVsTarget.Mixed;
        }

        private static bool HasComparableHistoricalEffort(
            CoachProgressDto progress,
            GlobalCoachExerciseExposuresContext? exposures)
        {
            if (progress.Analysis.ComparableExposureCount < 2 || exposures is null)
                return false;

            var sessionsWithRir = exposures.RecentExposures
                .Where(e => e.CompletedSets.Any(s =>
                    s.SetNumber >= 1 &&
                    s.SetNumber <= e.Prescription.PlannedSets &&
                    s.Rir.HasValue))
                .Select(e => e.SessionId)
                .Distinct()
                .Count();

            return sessionsWithRir >= 2;
        }

        private static string BuildDeterministicEffortAnswer(
            string exerciseName,
            CoachProgressDto progress,
            GlobalCoachRirGrounding rir)
        {
            if (progress.Analysis.ValidExposureCount == 0 ||
                rir.DataAvailability == GlobalCoachRirDataAvailability.Unavailable)
            {
                return $"Todavía no tengo entrenamientos registrados de {exerciseName} para evaluar tu esfuerzo.";
            }

            var trendNote = rir.HasHistoricalEffortTrend
                ? " Hay más de un entrenamiento comparable con RIR registrado para seguir observando cómo evoluciona."
                : " Todavía no tengo suficientes entrenamientos comparables con RIR registrado como para hablar de una tendencia histórica.";

            switch (rir.DataAvailability)
            {
                case GlobalCoachRirDataAvailability.None:
                    return $"En tu último entrenamiento de {exerciseName} no registraste valores de RIR, así que no tengo datos para evaluar qué tan cerca del fallo entrenaste.{trendNote}";

                case GlobalCoachRirDataAvailability.CompleteWithoutValues:
                    return $"En tu último entrenamiento de {exerciseName} el RIR fue registrado en todas las series evaluadas, pero no tengo disponibles los valores individuales de cada serie para decirte qué tan cerca del fallo entrenaste ni si estuvo dentro del objetivo.{trendNote}";

                case GlobalCoachRirDataAvailability.Partial when rir.RecordedRirValues.Count == 0:
                    return $"En tu último entrenamiento de {exerciseName} el RIR fue registrado solo en parte de las series ({rir.SetsWithRirCount} de {rir.EvaluatedSetCount}) y no tengo los valores individuales disponibles, así que no alcanza para sacar una conclusión sobre el esfuerzo.{trendNote}";

                case GlobalCoachRirDataAvailability.Partial:
                    return $"En tu último entrenamiento de {exerciseName} registraste RIR solo en {rir.SetsWithRirCount} de {rir.EvaluatedSetCount} series ({FormatRirValues(rir.RecordedRirValues)}). Como faltan datos en las demás series, no alcanza para sacar una conclusión completa sobre el esfuerzo de esa sesión.{trendNote}";

                case GlobalCoachRirDataAvailability.CompleteWithValues:
                {
                    var valuesText = FormatRirValues(rir.RecordedRirValues);
                    var targetText = rir.TargetMinRir.HasValue && rir.TargetMaxRir.HasValue
                        ? FormatRirRange(rir.TargetMinRir.Value, rir.TargetMaxRir.Value)
                        : null;

                    var assessment = rir.EffortVsTarget switch
                    {
                        GlobalCoachEffortVsTarget.HarderThanTarget when targetText is not null =>
                            $"En tu último entrenamiento de {exerciseName} registraste {valuesText} en las {rir.EvaluatedSetCount} series, más cerca del fallo que tu objetivo ({targetText}). Eso refleja mayor esfuerzo, pero no implica por sí mismo bajo rendimiento si cumpliste las repeticiones previstas.",
                        GlobalCoachEffortVsTarget.OnTarget when targetText is not null =>
                            $"En tu último entrenamiento de {exerciseName} registraste {valuesText} en las {rir.EvaluatedSetCount} series, dentro de tu objetivo ({targetText}).",
                        GlobalCoachEffortVsTarget.EasierThanTarget when targetText is not null =>
                            $"En tu último entrenamiento de {exerciseName} registraste {valuesText} en las {rir.EvaluatedSetCount} series, con más margen que tu objetivo ({targetText}).",
                        GlobalCoachEffortVsTarget.Mixed when targetText is not null =>
                            $"En tu último entrenamiento de {exerciseName} registraste {valuesText} en las {rir.EvaluatedSetCount} series (objetivo {targetText}), con variación de esfuerzo entre series.",
                        _ =>
                            $"En tu último entrenamiento de {exerciseName} registraste {valuesText} en las {rir.EvaluatedSetCount} series, pero no tengo un RIR objetivo configurado para comparar si estuvo dentro de lo previsto."
                    };

                    return assessment + trendNote;
                }

                default:
                    return $"No tengo datos suficientes sobre el esfuerzo en {exerciseName} para sacar una conclusión.";
            }
        }

        private static (string Subtitle, IReadOnlyList<string> Highlights) BuildStructuredPresentation(
            string exerciseName,
            CoachProgressDto progress,
            GlobalCoachRirGrounding rir)
        {
            if (progress.Analysis.ComparableExposureCount >= 2)
            {
                var motorHighlights = new List<string>();
                if (!string.IsNullOrWhiteSpace(progress.Explanation.Detection))
                    motorHighlights.Add(progress.Explanation.Detection);
                if (!string.IsNullOrWhiteSpace(progress.Explanation.Recommendation))
                    motorHighlights.Add(progress.Explanation.Recommendation);
                if (!string.IsNullOrWhiteSpace(progress.Explanation.Rationale))
                    motorHighlights.Add(progress.Explanation.Rationale);

                return (progress.Explanation.Detection, motorHighlights);
            }

            // Fewer than 2 comparable exposures: never claim trend, improvement, deterioration,
            // stability, or multi-session variation that isn't backed by comparable history.
            if (progress.Analysis.ValidExposureCount == 0 || progress.Analysis.DistinctSessionCount == 0)
            {
                const string subtitle = "Todavía no hay entrenamientos registrados para analizar este ejercicio.";
                return (subtitle, [
                    subtitle,
                    "Registrá al menos dos sesiones completas con la misma carga y prescripción para empezar a evaluar tu evolución."
                ]);
            }

            var isMixedLoadInLatest = string.Equals(
                progress.Analysis.LatestExposure?.LoadClassification,
                nameof(LoadClassification.MixedLoad),
                StringComparison.OrdinalIgnoreCase);
            var isPartialLatest = progress.Analysis.LatestExposure is not null &&
                !progress.Analysis.LatestExposure.IsComplete;

            string groundedSubtitle;
            var highlights = new List<string>();

            if (progress.Analysis.DistinctSessionCount == 1)
            {
                if (progress.Analysis.ComparableExposureCount == 0)
                {
                    groundedSubtitle = isMixedLoadInLatest
                        ? "Tu única sesión registrada tuvo cargas distintas entre series; todavía no hay exposiciones comparables."
                        : isPartialLatest
                            ? "Tu única sesión registrada quedó incompleta; todavía no hay exposiciones comparables."
                            : "Tenés una única sesión registrada y todavía no hay exposiciones comparables para evaluar tendencia.";
                }
                else
                {
                    groundedSubtitle = "Tenés una única sesión registrada; hace falta al menos otra sesión comparable para evaluar tendencia.";
                }
            }
            else
            {
                groundedSubtitle = progress.Analysis.PrescriptionChanged
                    ? $"Tenés {progress.Analysis.DistinctSessionCount} sesiones registradas, pero cambió la prescripción y todavía faltan sesiones comparables."
                    : progress.Analysis.LoadChanged
                        ? $"Tenés {progress.Analysis.DistinctSessionCount} sesiones registradas, pero la carga cambió entre sesiones y todavía faltan sesiones comparables."
                        : $"Tenés {progress.Analysis.DistinctSessionCount} sesiones registradas, pero todavía no alcanzan sesiones comparables para confirmar una tendencia.";
            }

            highlights.Add(groundedSubtitle);

            if (progress.Analysis.LatestExposure?.ReferenceLoad is decimal load && load > 0)
            {
                highlights.Add($"Última carga estable registrada: {load:0.##} kg.");
            }

            if (rir.DataAvailability == GlobalCoachRirDataAvailability.CompleteWithValues &&
                rir.TargetMinRir.HasValue && rir.TargetMaxRir.HasValue)
            {
                var valuesText = FormatRirValues(rir.RecordedRirValues);
                var range = FormatRirRange(rir.TargetMinRir.Value, rir.TargetMaxRir.Value);
                if (rir.EffortVsTarget == GlobalCoachEffortVsTarget.HarderThanTarget)
                {
                    highlights.Add(
                        $"En esa sesión registraste {valuesText} frente a un objetivo de {range}: mayor esfuerzo, sin que eso implique por sí solo una pérdida de rendimiento.");
                }
                else if (rir.EffortVsTarget == GlobalCoachEffortVsTarget.OnTarget)
                {
                    highlights.Add($"En esa sesión registraste {valuesText}, dentro de tu objetivo ({range}).");
                }
                else if (rir.EffortVsTarget == GlobalCoachEffortVsTarget.EasierThanTarget)
                {
                    highlights.Add($"En esa sesión registraste {valuesText}, con más margen que tu objetivo ({range}).");
                }
            }

            highlights.Add(
                $"Registrá otra sesión completa de {exerciseName} con carga y prescripción consistentes para poder comparar tu progreso.");

            return (groundedSubtitle, highlights);
        }

        private static string BuildDeterministicProgressFallback(
            string exerciseName,
            CoachProgressDto progress,
            GlobalCoachRirGrounding rir)
        {
            if (progress.Analysis.ValidExposureCount == 0 || progress.Analysis.DistinctSessionCount == 0)
            {
                return $"Todavía no tengo entrenamientos registrados de {exerciseName} para analizar tu progreso.";
            }

            var parts = new List<string>();
            if (progress.Analysis.ComparableExposureCount < 2)
            {
                var isMixedLoadInLatest = string.Equals(
                    progress.Analysis.LatestExposure?.LoadClassification,
                    nameof(LoadClassification.MixedLoad),
                    StringComparison.OrdinalIgnoreCase);
                var isPartialLatest = progress.Analysis.LatestExposure is not null &&
                    !progress.Analysis.LatestExposure.IsComplete;

                if (progress.Analysis.DistinctSessionCount == 1)
                {
                    if (progress.Analysis.ComparableExposureCount == 0)
                    {
                        var singleSessionReason = isMixedLoadInLatest
                            ? $"En {exerciseName} tenés 1 entrenamiento registrado, pero las cargas variaron entre series dentro de esa misma sesión, así que todavía no hay exposiciones comparables ni se puede evaluar una tendencia."
                            : isPartialLatest
                                ? $"En {exerciseName} tenés 1 entrenamiento registrado pero quedó incompleto, así que todavía no hay exposiciones comparables para evaluar una tendencia."
                                : $"En {exerciseName} tenés 1 entrenamiento registrado y todavía no hay exposiciones comparables para evaluar una tendencia.";
                        parts.Add(singleSessionReason);
                    }
                    else
                    {
                        parts.Add(
                            $"En {exerciseName} tenés 1 entrenamiento registrado. Hace falta al menos otro entrenamiento comparable para evaluar una tendencia o comparar tu rendimiento.");
                    }
                }
                else
                {
                    var multiSessionReason = progress.Analysis.PrescriptionChanged
                        ? $"En {exerciseName} tenés {progress.Analysis.DistinctSessionCount} entrenamientos registrados, pero cambió la prescripción y todavía no hay suficientes sesiones comparables para confirmar una tendencia."
                        : progress.Analysis.LoadChanged
                            ? $"En {exerciseName} tenés {progress.Analysis.DistinctSessionCount} entrenamientos registrados, pero la carga cambió entre sesiones y todavía no hay suficientes sesiones comparables para confirmar una tendencia."
                            : $"En {exerciseName} tenés {progress.Analysis.DistinctSessionCount} entrenamientos registrados, pero todavía no hay suficientes sesiones comparables para confirmar una tendencia.";
                    parts.Add(multiSessionReason);
                }
            }
            else if (!string.IsNullOrWhiteSpace(progress.Explanation.Detection))
            {
                parts.Add(progress.Explanation.Detection);
            }

            if (progress.Analysis.LatestExposure?.ReferenceLoad is decimal load && load > 0)
            {
                parts.Add($"La última carga estable registrada fue de {load:0.##} kg.");
            }

            if (rir.DataAvailability == GlobalCoachRirDataAvailability.CompleteWithValues)
            {
                var valuesText = FormatRirValues(rir.RecordedRirValues);
                if (rir.TargetMinRir.HasValue && rir.TargetMaxRir.HasValue)
                {
                    var range = FormatRirRange(rir.TargetMinRir.Value, rir.TargetMaxRir.Value);
                    var relation = rir.EffortVsTarget switch
                    {
                        GlobalCoachEffortVsTarget.HarderThanTarget =>
                            $"más cerca del fallo que tu objetivo ({range}); eso refleja mayor esfuerzo en esa sesión, pero no demuestra por sí solo una pérdida de rendimiento",
                        GlobalCoachEffortVsTarget.OnTarget => $"dentro de tu objetivo ({range})",
                        GlobalCoachEffortVsTarget.EasierThanTarget => $"con más margen que tu objetivo ({range})",
                        _ => $"frente a un objetivo de {range}"
                    };
                    parts.Add($"En la última sesión anotaste {valuesText}, {relation}.");
                }
                else
                {
                    parts.Add($"En la última sesión anotaste {valuesText}.");
                }
            }
            else if (rir.DataAvailability == GlobalCoachRirDataAvailability.None)
            {
                parts.Add("En esa sesión no registraste RIR, así que el esfuerzo no es evaluable.");
            }
            else if (rir.DataAvailability == GlobalCoachRirDataAvailability.CompleteWithoutValues)
            {
                parts.Add("El RIR fue cargado en las series de tu última sesión, aunque no tengo los valores individuales para evaluar cuán cerca del fallo entrenaste.");
            }

            if (progress.Analysis.ComparableExposureCount >= 2 &&
                !string.IsNullOrWhiteSpace(progress.Explanation.Recommendation))
            {
                parts.Add(progress.Explanation.Recommendation);
            }
            else if (progress.Analysis.ComparableExposureCount < 2)
            {
                parts.Add("Registrá al menos una sesión completa más con carga y prescripción consistentes para poder evaluar tu evolución.");
            }

            return string.Join(" ", parts);
        }

        private static string BuildDeterministicLastExposureAnswer(
            string exerciseName,
            CoachProgressDto progress,
            GlobalCoachRirGrounding rir,
            ProgressExposure? latestExposure)
        {
            if (progress.Analysis.ValidExposureCount == 0 || progress.Analysis.LatestExposure is null)
            {
                return $"Todavía no tengo entrenamientos registrados de {exerciseName} para revisar tu última sesión.";
            }

            var dateText = (latestExposure?.StartedAt ?? progress.Analysis.LatestExposure.StartedAt).ToString("dd/MM/yyyy");
            var parts = new List<string>();

            if (latestExposure is not null && latestExposure.CompletedSets.Count > 0)
            {
                var orderedSets = latestExposure.CompletedSets
                    .Where(s => s.SetNumber >= 1 && s.SetNumber <= latestExposure.Prescription.PlannedSets)
                    .OrderBy(s => s.SetNumber)
                    .ToArray();

                if (orderedSets.Length > 0)
                {
                    var distinctWeights = orderedSets.Select(s => s.Weight).Distinct().ToArray();
                    var weightText = distinctWeights.Length == 1
                        ? (distinctWeights[0] > 0 ? $"con {distinctWeights[0]:0.##} kg" : "sin carga externa registrada")
                        : $"con cargas variadas ({string.Join(", ", orderedSets.Select(s => $"{s.Weight:0.##} kg"))})";

                    var distinctReps = orderedSets.Select(s => s.Repetitions).Distinct().ToArray();
                    var repsText = distinctReps.Length == 1
                        ? $"{distinctReps[0]} repeticiones por serie"
                        : $"{string.Join(", ", orderedSets.Select(s => s.Repetitions))} repeticiones";

                    parts.Add($"En tu última sesión de {exerciseName} ({dateText}) registraste {orderedSets.Length} {(orderedSets.Length == 1 ? "serie" : "series")} {weightText}: {repsText}.");
                }
            }

            if (parts.Count == 0)
            {
                var loadText = progress.Analysis.LatestExposure.ReferenceLoad is decimal load && load > 0
                    ? $" con una carga estable de {load:0.##} kg"
                    : string.Empty;
                parts.Add($"En tu última sesión de {exerciseName} ({dateText}) completaste {progress.Analysis.LatestExposure.CompletedPlannedSetCount} series planificadas{loadText}.");
            }

            if (rir.DataAvailability == GlobalCoachRirDataAvailability.CompleteWithValues)
            {
                var valuesText = FormatRirValues(rir.RecordedRirValues);
                if (rir.TargetMinRir.HasValue && rir.TargetMaxRir.HasValue)
                {
                    var range = FormatRirRange(rir.TargetMinRir.Value, rir.TargetMaxRir.Value);
                    parts.Add($"Anotaste {valuesText} frente a un objetivo de {range}.");
                }
                else
                {
                    parts.Add($"Anotaste {valuesText}.");
                }
            }
            else if (rir.DataAvailability == GlobalCoachRirDataAvailability.None)
            {
                parts.Add("No registraste RIR en esa sesión.");
            }

            if (progress.Analysis.ComparableExposureCount < 2)
            {
                parts.Add("Todavía no hay suficientes sesiones comparables para confirmar una tendencia.");
            }

            return string.Join(" ", parts);
        }

        private static object BuildGroundedFactsForModel(
            string exerciseName,
            CoachProgressDto progress,
            GlobalCoachRirGrounding rir,
            ProgressExposure? latestExposure,
            string structuredSubtitle,
            IReadOnlyList<string> structuredHighlights)
        {
            var rirAvailabilityText = rir.DataAvailability switch
            {
                GlobalCoachRirDataAvailability.CompleteWithValues =>
                    $"RIR registrado en {rir.SetsWithRirCount} de {rir.EvaluatedSetCount} series (disponibilidad de datos, no intensidad).",
                GlobalCoachRirDataAvailability.CompleteWithoutValues =>
                    "RIR registrado en todas las series evaluadas, pero los valores individuales de RIR NO están disponibles; NO inferir cercanía al fallo ni cumplimiento del objetivo.",
                GlobalCoachRirDataAvailability.Partial =>
                    $"RIR registrado solo parcialmente ({rir.SetsWithRirCount} de {rir.EvaluatedSetCount} series).",
                GlobalCoachRirDataAvailability.None =>
                    "Sin registros de RIR en la última sesión.",
                _ => "Sin datos de RIR disponibles."
            };

            var effortComparisonText = rir.EffortVsTarget switch
            {
                GlobalCoachEffortVsTarget.HarderThanTarget => "Más cerca del fallo que el RIR objetivo (mayor esfuerzo en esa sesión; por sí solo NO demuestra pérdida de rendimiento ni permite comparar contra referencias previas inexistentes).",
                GlobalCoachEffortVsTarget.OnTarget => "Dentro del RIR objetivo.",
                GlobalCoachEffortVsTarget.EasierThanTarget => "Con más margen que el RIR objetivo.",
                GlobalCoachEffortVsTarget.Mixed => "Mixto entre series frente al RIR objetivo.",
                GlobalCoachEffortVsTarget.UnknownNoTarget => "Sin RIR objetivo configurado para comparar.",
                _ => "No evaluable con los datos disponibles (no inferir esfuerzo ni cercanía al fallo)."
            };

            var hasComparableHistory = progress.Analysis.ComparableExposureCount >= 2;

            return new
            {
                ejercicio = exerciseName,
                sesionesRegistradas = progress.Analysis.DistinctSessionCount,
                sesionesComparables = progress.Analysis.ComparableExposureCount,
                puedeConfirmarTendenciaDeProgreso = hasComparableHistory,
                reglasDeFundamentacion = hasComparableHistory
                    ? "Hay sesiones comparables suficientes; mantenete fiel a los hechos del motor."
                    : "NO hay sesiones comparables suficientes: NO afirmar mejora, empeoramiento, estabilidad, caída de rendimiento ni variación entre sesiones inexistentes. Diferenciar comparabilidad, esfuerzo (RIR) y rendimiento.",
                cargaEstableUltimaSesionKg = progress.Analysis.LatestExposure?.ReferenceLoad,
                detalleUltimaExposicion = latestExposure is null
                    ? null
                    : new
                    {
                        fecha = latestExposure.StartedAt.ToString("dd/MM/yyyy"),
                        series = latestExposure.CompletedSets
                            .Where(s => s.SetNumber >= 1 && s.SetNumber <= latestExposure.Prescription.PlannedSets)
                            .OrderBy(s => s.SetNumber)
                            .Select(s => new { serie = s.SetNumber, pesoKg = s.Weight, repeticiones = s.Repetitions, rir = s.Rir })
                            .ToArray()
                    },
                disponibilidadDatosRir = rirAvailabilityText,
                valoresRirUltimaSesion = rir.RecordedRirValues.Count > 0 ? rir.RecordedRirValues : null,
                rirObjetivo = rir.TargetMinRir.HasValue && rir.TargetMaxRir.HasValue
                    ? FormatRirRange(rir.TargetMinRir.Value, rir.TargetMaxRir.Value)
                    : null,
                evaluacionEsfuerzoUltimaSesion = effortComparisonText,
                hayTendenciaHistoricaDeEsfuerzo = rir.HasHistoricalEffortTrend,
                resumenMotor = hasComparableHistory ? progress.Explanation.Detection : structuredSubtitle,
                recomendacionMotor = hasComparableHistory
                    ? progress.Explanation.Recommendation
                    : "Registrar al menos una sesión completa más con carga y prescripción consistentes antes de ajustar la progresión.",
                motivoMotor = hasComparableHistory
                    ? progress.Explanation.Rationale
                    : string.Join(" ", structuredHighlights)
            };
        }

        private static string FormatRirValues(IReadOnlyList<int> values)
        {
            if (values.Count == 0)
                return "sin RIR";
            if (values.Distinct().Count() == 1)
                return $"RIR {values[0]}";
            return "RIR " + string.Join(", ", values);
        }

        private static string FormatRirRange(int minRir, int maxRir)
            => minRir == maxRir ? $"RIR {minRir}" : $"RIR {minRir} a {maxRir}";

        [GeneratedRegex(@"(cobertura.{0,30}(100|limite|fallo|esfuerzo al)|esfuerzo.{0,15}al 100|esfuerzo.{0,15}del 100)", RegexOptions.CultureInvariant)]
        private static partial Regex CoverageConflationRegex();

        [GeneratedRegex(@"(rir.{0,12}\b0\b|cercan[oa] a 0|al limite|hasta el limite|llegaste al fallo|cerca del fallo|esfuerzo maximo)", RegexOptions.CultureInvariant)]
        private static partial Regex NearFailureClaimRegex();

        [GeneratedRegex(@"(esfuerzo.{0,30}dentro del objetivo|rir.{0,30}dentro del objetivo|esfuerzo.{0,25}alineado|rir.{0,25}alineado)", RegexOptions.CultureInvariant)]
        private static partial Regex OnTargetEffortClaimRegex();

        [GeneratedRegex(@"(esfuerzo.{0,25}estable entre sesiones|tendencia.{0,15}de esfuerzo|el esfuerzo viene (subiendo|bajando|estable))", RegexOptions.CultureInvariant)]
        private static partial Regex HistoricalEffortTrendClaimRegex();

        [GeneratedRegex(@"(?<!no )(?<!ni )(?<!si )(estas mejorando|venis mejorando|tu rendimiento esta subiendo|mejoraste tu rendimiento)", RegexOptions.CultureInvariant)]
        private static partial Regex AffirmativeImprovementClaimRegex();

        [GeneratedRegex(@"(por debajo de tu rendimiento comparable|por encima de tu rendimiento comparable|quedo por debajo de tu rendimiento|caida de rendimiento|perdiste rendimiento|empeor[oa]ste|empeoro tu rendimiento|bajo tu rendimiento|rendimiento (inferior|superior) al comparable|rendimiento empeor)", RegexOptions.CultureInvariant)]
        private static partial Regex ComparativePerformanceClaimRegex();

        [GeneratedRegex(@"(?<!no )(tu rendimiento se mantiene estable|se mantiene estable entre sesiones|tendencia estable|progreso estable|venis estable)", RegexOptions.CultureInvariant)]
        private static partial Regex HistoricalStabilityClaimRegex();

        [GeneratedRegex(@"(dentro de las exposiciones recientes|en las exposiciones recientes|en tus ultimas sesiones|entre tus sesiones|entre sesiones recientes|variaron entre sesiones)", RegexOptions.CultureInvariant)]
        private static partial Regex MultipleExposuresClaimRegex();
    }
}
