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
        bool HasTargetRir);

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
        object GroundedFactsForModel);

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
                HasTargetRir: hasTargetRir);

            var deterministicEffort = BuildDeterministicEffortAnswer(exerciseName, progress, rirGrounding);
            var deterministicProgress = BuildDeterministicProgressFallback(exerciseName, progress, rirGrounding);
            var factsForModel = BuildGroundedFactsForModel(exerciseName, progress, rirGrounding);

            return new GlobalCoachProgressGroundingBundle(
                Rir: rirGrounding,
                Expectations: expectations,
                DeterministicProgressFallback: deterministicProgress,
                DeterministicEffortAnswer: deterministicEffort,
                GroundedFactsForModel: factsForModel);
        }

        public static bool IsDirectEffortQuestion(string userMessage)
        {
            var normalized = GlobalCoachEntityResolver.NormalizeText(userMessage);
            return normalized.Contains("esfuerzo") ||
                normalized.Contains("rir") ||
                normalized.Contains("al fallo") ||
                normalized.Contains("cerca del fallo");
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

            // If we don't have >= 2 comparable sessions, reject affirmative improvement claims
            if (!expectations.CanClaimImprovementTrend)
            {
                if (AffirmativeImprovementClaimRegex().IsMatch(text))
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

        private static string BuildDeterministicProgressFallback(
            string exerciseName,
            CoachProgressDto progress,
            GlobalCoachRirGrounding rir)
        {
            if (progress.Analysis.ValidExposureCount == 0)
            {
                return $"Todavía no tengo entrenamientos registrados de {exerciseName} para analizar tu progreso.";
            }

            var parts = new List<string>();
            if (progress.Analysis.ComparableExposureCount < 2)
            {
                var loadNote = progress.Analysis.LoadChanged
                    ? $"En {exerciseName} tenés {progress.Analysis.DistinctSessionCount} entrenamientos registrados, pero las cargas variaron y todavía no hay suficientes entrenamientos comparables para confirmar si estás mejorando."
                    : $"En {exerciseName} todavía no tengo suficientes entrenamientos comparables para confirmar una tendencia clara.";
                parts.Add(loadNote);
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
                        GlobalCoachEffortVsTarget.HarderThanTarget => $"más cerca del fallo que tu objetivo ({range})",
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
            else if (rir.DataAvailability == GlobalCoachRirDataAvailability.CompleteWithoutValues)
            {
                parts.Add("El RIR fue cargado en las series de tu última sesión, aunque no tengo los valores individuales para evaluar cuán cerca del fallo entrenaste.");
            }

            if (!string.IsNullOrWhiteSpace(progress.Explanation.Recommendation))
            {
                parts.Add(progress.Explanation.Recommendation);
            }

            return string.Join(" ", parts);
        }

        private static object BuildGroundedFactsForModel(
            string exerciseName,
            CoachProgressDto progress,
            GlobalCoachRirGrounding rir)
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
                GlobalCoachEffortVsTarget.HarderThanTarget => "Más cerca del fallo que el RIR objetivo (mayor esfuerzo, no implica necesariamente bajo rendimiento).",
                GlobalCoachEffortVsTarget.OnTarget => "Dentro del RIR objetivo.",
                GlobalCoachEffortVsTarget.EasierThanTarget => "Con más margen que el RIR objetivo.",
                GlobalCoachEffortVsTarget.Mixed => "Mixto entre series frente al RIR objetivo.",
                GlobalCoachEffortVsTarget.UnknownNoTarget => "Sin RIR objetivo configurado para comparar.",
                _ => "No evaluable con los datos disponibles (no inferir esfuerzo ni cercanía al fallo)."
            };

            return new
            {
                ejercicio = exerciseName,
                sesionesRegistradas = progress.Analysis.DistinctSessionCount,
                sesionesComparables = progress.Analysis.ComparableExposureCount,
                puedeConfirmarTendenciaDeProgreso = progress.Analysis.ComparableExposureCount >= 2,
                cargaEstableUltimaSesionKg = progress.Analysis.LatestExposure?.ReferenceLoad,
                disponibilidadDatosRir = rirAvailabilityText,
                valoresRirUltimaSesion = rir.RecordedRirValues.Count > 0 ? rir.RecordedRirValues : null,
                rirObjetivo = rir.TargetMinRir.HasValue && rir.TargetMaxRir.HasValue
                    ? FormatRirRange(rir.TargetMinRir.Value, rir.TargetMaxRir.Value)
                    : null,
                evaluacionEsfuerzoUltimaSesion = effortComparisonText,
                hayTendenciaHistoricaDeEsfuerzo = rir.HasHistoricalEffortTrend,
                resumenMotor = progress.Explanation.Detection,
                recomendacionMotor = progress.Explanation.Recommendation,
                motivoMotor = progress.Explanation.Rationale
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
    }
}
