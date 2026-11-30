using Entrenate.Application.Coach.Evidence;
using Entrenate.Application.Coach.Progress.Analysis;
using Entrenate.Application.Coach.Progress.Recommendations;

namespace Entrenate.Application.Coach.Longitudinal
{
    public static class LongitudinalPerformanceAnalyzer
    {
        public static LongitudinalPerformanceAnalysis Analyze(
            Guid exerciseId,
            DateTime evaluatedAtUtc,
            IReadOnlyCollection<LongitudinalHistoricalExposure> exposures,
            LongitudinalAnalysisPolicy? policy = null)
        {
            ArgumentNullException.ThrowIfNull(exposures);
            var activePolicy = policy ?? LongitudinalAnalysisPolicy.Default;
            activePolicy.Validate();

            var windowStartUtc = evaluatedAtUtc.AddDays(-activePolicy.WindowDays);
            var filtered = LongitudinalComparabilityFilter.Filter(
                exerciseId,
                windowStartUtc,
                evaluatedAtUtc,
                exposures,
                activePolicy);

            var reasons = new HashSet<LongitudinalReasonCode>();
            var limitations = new List<string>();
            AddExclusionReasonCodes(filtered, reasons);

            var comparable = filtered.ComparableExposures;
            var overallRirCoverage = CalculateOverallRirCoverage(comparable);

            if (comparable.Count < activePolicy.MinComparableSessionsForTrend)
            {
                reasons.Add(LongitudinalReasonCode.InsufficientComparableSessions);
                if (filtered.SessionsConsidered == 0)
                {
                    reasons.Add(LongitudinalReasonCode.NoCompletedExposuresInWindow);
                }

                limitations.Add(
                    $"Se requieren al menos {activePolicy.MinComparableSessionsForTrend} sesiones comparables dentro de la ventana de {activePolicy.WindowDays} días.");

                return BuildResult(
                    exerciseId,
                    activePolicy,
                    evaluatedAtUtc,
                    windowStartUtc,
                    filtered,
                    LongitudinalPerformanceClassification.InsufficientEvidence,
                    [],
                    EvidenceLevel.Low,
                    reasons,
                    baseline: null,
                    recent: null,
                    changes: null,
                    overallRirCoverage,
                    limitations);
            }

            var (baselineBlock, recentBlock) = SplitBlocks(comparable);
            var baseline = SummarizePeriod(baselineBlock);
            var recent = SummarizePeriod(recentBlock);

            var timeSpanDays = (int)Math.Floor((comparable[^1].StartedAtUtc - comparable[0].StartedAtUtc).TotalDays);
            var loadDelta = baseline.MedianReferenceLoad.HasValue && recent.MedianReferenceLoad.HasValue
                ? recent.MedianReferenceLoad.Value - baseline.MedianReferenceLoad.Value
                : (decimal?)null;
            var repDelta = recent.MedianTotalRepetitions - baseline.MedianTotalRepetitions;
            var repRatio = baseline.MedianTotalRepetitions > 0m
                ? Math.Round(repDelta / baseline.MedianTotalRepetitions, 4)
                : (decimal?)null;
            var rirDelta = baseline.MedianRepresentativeRir.HasValue && recent.MedianRepresentativeRir.HasValue
                ? recent.MedianRepresentativeRir.Value - baseline.MedianRepresentativeRir.Value
                : (decimal?)null;

            var changes = new LongitudinalObservedChanges(
                loadDelta,
                repDelta,
                repRatio,
                rirDelta,
                timeSpanDays);

            var isZeroLoad = comparable.All(item => item.LoadClassification == LoadClassification.ZeroLoad);
            if (isZeroLoad)
            {
                reasons.Add(LongitudinalReasonCode.ZeroExternalLoad);
                limitations.Add("El ejercicio registra carga externa cero; las tendencias se evalúan por repeticiones y esfuerzo.");
            }

            var hasConstantLoad = comparable
                .Select(item => item.ReferenceLoad)
                .Distinct()
                .Count() == 1;

            if (!overallRirCoverage.HasValue || overallRirCoverage.Value < activePolicy.MinPlateauRirCoverage)
            {
                reasons.Add(LongitudinalReasonCode.UnknownRirLimitsEffortConclusions);
                limitations.Add("La cobertura de RIR es insuficiente para confirmar conclusiones dependientes del esfuerzo.");
            }

            var positiveSignals = new List<LongitudinalPerformanceClassification>();
            var hasDecline = false;
            var hasContradiction = false;
            var repGainOffsetWithoutOverload = false;

            var repThreshold = activePolicy.GetRepetitionChangeThreshold(baseline.MedianTotalRepetitions);

            if (!hasConstantLoad && !isZeroLoad)
            {
                EvaluateChangingLoadRegime(
                    baseline,
                    recent,
                    recentBlock,
                    loadDelta,
                    repDelta,
                    repThreshold,
                    activePolicy,
                    reasons,
                    limitations,
                    positiveSignals,
                    ref hasDecline,
                    ref hasContradiction);
            }
            else
            {
                EvaluateConstantLoadRegime(
                    comparable,
                    baseline,
                    recent,
                    recentBlock,
                    repDelta,
                    repThreshold,
                    rirDelta,
                    activePolicy,
                    reasons,
                    limitations,
                    positiveSignals,
                    ref hasDecline,
                    ref hasContradiction,
                    ref repGainOffsetWithoutOverload);
            }

            // Resolve conflicts and primary/complementary classifications
            LongitudinalPerformanceClassification primary;
            IReadOnlyCollection<LongitudinalPerformanceClassification> complementary = [];

            if (hasContradiction || (positiveSignals.Count > 0 && hasDecline))
            {
                reasons.Add(LongitudinalReasonCode.ContradictorySignalsDetected);
                primary = LongitudinalPerformanceClassification.InsufficientEvidence;
            }
            else if (positiveSignals.Count > 0)
            {
                var ordered = OrderPositiveSignals(positiveSignals);
                primary = ordered[0];
                complementary = ordered.Skip(1).ToArray();
            }
            else if (hasDecline)
            {
                primary = LongitudinalPerformanceClassification.DecliningPerformance;
            }
            else if (!hasConstantLoad)
            {
                reasons.Add(LongitudinalReasonCode.LoadContextChanged);
                limitations.Add("Los cambios de carga entre sesiones no presentan un patrón consistente para clasificar tendencia.");
                primary = LongitudinalPerformanceClassification.InsufficientEvidence;
            }
            else if (QualifiesForPossiblePlateau(
                comparable,
                recentBlock,
                recent,
                rirDelta,
                timeSpanDays,
                isZeroLoad,
                activePolicy,
                reasons,
                limitations))
            {
                reasons.Add(LongitudinalReasonCode.SustainedStagnationBelowUpperRange);
                primary = LongitudinalPerformanceClassification.PossiblePlateau;
            }
            else
            {
                reasons.Add(LongitudinalReasonCode.PerformanceStableWithinTolerance);
                if (!overallRirCoverage.HasValue || overallRirCoverage.Value < activePolicy.MinPlateauRirCoverage)
                {
                    limitations.Add("La estabilidad observada corresponde al rendimiento registrado, no necesariamente al esfuerzo percibido.");
                }
                primary = LongitudinalPerformanceClassification.StablePerformance;
            }

            var evidenceLevel = DetermineEvidenceLevel(
                primary,
                comparable,
                timeSpanDays,
                overallRirCoverage,
                filtered.HadReliabilityInterruption || filtered.PrescriptionChangedAcrossSessions,
                repGainOffsetWithoutOverload,
                activePolicy);

            return BuildResult(
                exerciseId,
                activePolicy,
                evaluatedAtUtc,
                windowStartUtc,
                filtered,
                primary,
                complementary,
                evidenceLevel,
                reasons,
                baseline,
                recent,
                changes,
                overallRirCoverage,
                limitations);
        }

        private static void EvaluateChangingLoadRegime(
            LongitudinalPeriodSummary baseline,
            LongitudinalPeriodSummary recent,
            IReadOnlyList<LongitudinalExposureMetrics> recentBlock,
            decimal? loadDelta,
            decimal repDelta,
            decimal repThreshold,
            LongitudinalAnalysisPolicy policy,
            ISet<LongitudinalReasonCode> reasons,
            ICollection<string> limitations,
            ICollection<LongitudinalPerformanceClassification> positiveSignals,
            ref bool hasDecline,
            ref bool hasContradiction)
        {
            if (loadDelta.HasValue && loadDelta.Value > 0m)
            {
                var supportedRecentIncreases = recentBlock.Count(item =>
                    item.ReferenceLoad.HasValue &&
                    baseline.MedianReferenceLoad.HasValue &&
                    item.ReferenceLoad.Value > baseline.MedianReferenceLoad.Value);

                if (supportedRecentIncreases < 2)
                {
                    reasons.Add(LongitudinalReasonCode.IsolatedOutlierNotTrend);
                    return;
                }

                var minAcceptableReps = baseline.MedianTotalRepetitions * (1m - policy.MaxAcceptableRepDropOnLoadIncreaseRatio);
                var sharpRepDrop = recent.MedianTotalRepetitions < minAcceptableReps ||
                    recentBlock.Count(item => item.HasRepetitionOverload) * 2 >= recentBlock.Count;

                var excessiveEffort = recentBlock.Count(item => item.HasRirOverload) * 2 >= recentBlock.Count &&
                    recentBlock.Any(item => item.HasRirOverload);

                if (sharpRepDrop)
                {
                    reasons.Add(LongitudinalReasonCode.LoadIncreaseAccompaniedByRepDrop);
                    limitations.Add("El incremento de carga se acompañó de una caída pronunciada o incumplimiento de repeticiones.");
                    hasContradiction = true;
                }

                if (excessiveEffort)
                {
                    reasons.Add(LongitudinalReasonCode.LoadIncreaseAccompaniedByExcessiveEffort);
                    limitations.Add("El incremento de carga se acompañó de esfuerzo excesivo respecto al RIR objetivo.");
                    hasContradiction = true;
                }

                if (!sharpRepDrop && !excessiveEffort)
                {
                    reasons.Add(LongitudinalReasonCode.LoadImprovedWithSupportedPerformance);
                    positiveSignals.Add(LongitudinalPerformanceClassification.ImprovingLoad);
                }

                return;
            }

            if (loadDelta.HasValue && loadDelta.Value < 0m)
            {
                var supportedRecentDrops = recentBlock.Count(item =>
                    item.ReferenceLoad.HasValue &&
                    baseline.MedianReferenceLoad.HasValue &&
                    item.ReferenceLoad.Value < baseline.MedianReferenceLoad.Value);

                if (supportedRecentDrops >= 2 &&
                    (recentBlock.Any(item => item.HasRepetitionOverload || item.HasRirOverload) ||
                     repDelta <= -repThreshold))
                {
                    reasons.Add(LongitudinalReasonCode.PerformanceDeclinedConsistently);
                    hasDecline = true;
                }
            }
        }

        private static void EvaluateConstantLoadRegime(
            IReadOnlyList<LongitudinalExposureMetrics> comparable,
            LongitudinalPeriodSummary baseline,
            LongitudinalPeriodSummary recent,
            IReadOnlyList<LongitudinalExposureMetrics> recentBlock,
            decimal repDelta,
            decimal repThreshold,
            decimal? rirDelta,
            LongitudinalAnalysisPolicy policy,
            ISet<LongitudinalReasonCode> reasons,
            ICollection<string> limitations,
            ICollection<LongitudinalPerformanceClassification> positiveSignals,
            ref bool hasDecline,
            ref bool hasContradiction,
            ref bool repGainOffsetWithoutOverload)
        {
            var bothBlocksHaveUsableRir =
                baseline.MedianRepresentativeRir.HasValue &&
                recent.MedianRepresentativeRir.HasValue &&
                baseline.AverageRirCoverage >= policy.MinPlateauRirCoverage &&
                recent.AverageRirCoverage >= policy.MinPlateauRirCoverage;

            // 1. Check repetition improvement
            if (repDelta >= repThreshold)
            {
                var supportingRecentCount = recentBlock.Count(item =>
                    item.TotalEvaluableRepetitions > baseline.MedianTotalRepetitions);

                if (supportingRecentCount >= 2)
                {
                    if (bothBlocksHaveUsableRir &&
                        rirDelta.HasValue &&
                        rirDelta.Value <= -policy.MinMeaningfulRirDelta)
                    {
                        reasons.Add(LongitudinalReasonCode.RepIncreaseOffsetByHigherEffort);
                        if (recentBlock.Any(item => item.HasRirOverload))
                        {
                            limitations.Add("El aumento de repeticiones estuvo acompañado por esfuerzo excesivo respecto al RIR objetivo.");
                            hasContradiction = true;
                        }
                        else
                        {
                            limitations.Add("El aumento de repeticiones se registró junto con un mayor esfuerzo percibido.");
                            repGainOffsetWithoutOverload = true;
                            reasons.Add(LongitudinalReasonCode.RepetitionsImprovedConsistently);
                            positiveSignals.Add(LongitudinalPerformanceClassification.ImprovingRepetitions);
                        }
                    }
                    else
                    {
                        reasons.Add(LongitudinalReasonCode.RepetitionsImprovedConsistently);
                        positiveSignals.Add(LongitudinalPerformanceClassification.ImprovingRepetitions);
                    }
                }
                else
                {
                    reasons.Add(LongitudinalReasonCode.IsolatedOutlierNotTrend);
                }
            }
            // 2. Check repetition decline
            else if (repDelta <= -repThreshold)
            {
                var supportingRecentDeclineCount = recentBlock.Count(item =>
                    item.TotalEvaluableRepetitions < baseline.MedianTotalRepetitions);

                if (supportingRecentDeclineCount >= 2)
                {
                    if (bothBlocksHaveUsableRir &&
                        rirDelta.HasValue &&
                        rirDelta.Value >= policy.MinMeaningfulRirDelta)
                    {
                        reasons.Add(LongitudinalReasonCode.RepDropOffsetByLowerEffort);
                        limitations.Add("Las repeticiones disminuyeron con un esfuerzo percibido significativamente menor; no se asume deterioro automático.");
                        hasContradiction = true;
                    }
                    else
                    {
                        reasons.Add(LongitudinalReasonCode.PerformanceDeclinedConsistently);
                        hasDecline = true;
                    }
                }
                else
                {
                    reasons.Add(LongitudinalReasonCode.IsolatedOutlierNotTrend);
                }
            }
            else if (HasSingleExtremeOutlier(baseline, recentBlock, repThreshold))
            {
                reasons.Add(LongitudinalReasonCode.IsolatedOutlierNotTrend);
            }

            // 3. Check efficiency improvement (equivalent or better reps with meaningfully easier RIR)
            if (repDelta > -repThreshold)
            {
                var hasEfficiencyCoverage = HasPositionComparableEfficiencyRir(comparable, policy);
                if (!hasEfficiencyCoverage &&
                    rirDelta.HasValue &&
                    rirDelta.Value >= policy.MinMeaningfulRirDelta)
                {
                    reasons.Add(LongitudinalReasonCode.InsufficientRirCoverage);
                }
                else if (hasEfficiencyCoverage &&
                    rirDelta.HasValue &&
                    rirDelta.Value >= policy.MinMeaningfulRirDelta)
                {
                    var supportingRecentRir = recentBlock.Count(item =>
                        item.RepresentativeRir.HasValue &&
                        baseline.MedianRepresentativeRir.HasValue &&
                        item.RepresentativeRir.Value > baseline.MedianRepresentativeRir.Value);

                    if (supportingRecentRir >= 2)
                    {
                        reasons.Add(LongitudinalReasonCode.EfficiencyImprovedWithEquivalentWork);
                        positiveSignals.Add(LongitudinalPerformanceClassification.ImprovingEfficiency);
                    }
                }
            }
        }

        private static bool HasSingleExtremeOutlier(
            LongitudinalPeriodSummary baseline,
            IReadOnlyList<LongitudinalExposureMetrics> recentBlock,
            decimal repThreshold)
        {
            var positiveOutliers = recentBlock.Count(item =>
                item.TotalEvaluableRepetitions >= baseline.MedianTotalRepetitions + repThreshold);
            var negativeOutliers = recentBlock.Count(item =>
                item.TotalEvaluableRepetitions <= baseline.MedianTotalRepetitions - repThreshold);

            return positiveOutliers == 1 || negativeOutliers == 1;
        }

        private static bool HasPositionComparableEfficiencyRir(
            IReadOnlyList<LongitudinalExposureMetrics> comparable,
            LongitudinalAnalysisPolicy policy)
        {
            if (comparable.Count == 0 ||
                comparable.Any(item => !item.RirCoverage.HasValue || item.RirCoverage.Value < policy.MinEfficiencyRirCoverage))
            {
                return false;
            }

            var plannedSets = comparable[0].PlannedSets;
            if (plannedSets <= 0)
            {
                return false;
            }

            var commonKnownPositions = 0;
            for (var position = 0; position < plannedSets; position++)
            {
                if (comparable.All(item =>
                    position < item.PlannedSetRirsByPosition.Count &&
                    item.PlannedSetRirsByPosition[position].HasValue))
                {
                    commonKnownPositions++;
                }
            }

            return (decimal)commonKnownPositions / plannedSets >= policy.MinEfficiencyRirCoverage;
        }

        private static bool QualifiesForPossiblePlateau(
            IReadOnlyList<LongitudinalExposureMetrics> comparable,
            IReadOnlyList<LongitudinalExposureMetrics> recentBlock,
            LongitudinalPeriodSummary recent,
            decimal? rirDelta,
            int timeSpanDays,
            bool isZeroLoad,
            LongitudinalAnalysisPolicy policy,
            ISet<LongitudinalReasonCode> reasons,
            ICollection<string> limitations)
        {
            if (isZeroLoad ||
                comparable.Count < policy.MinComparableSessionsForPlateau ||
                timeSpanDays < policy.MinPlateauSpanDays)
            {
                return false;
            }

            // If user consistently masters the upper rep range, it is a progression opportunity, not a plateau
            if (recentBlock.All(item => item.IsTopMastery))
            {
                reasons.Add(LongitudinalReasonCode.TopRangeMasteredWithoutLoadProgression);
                limitations.Add("El rendimiento alcanza consistentemente el extremo superior del rango sin progresión de carga registrada.");
                return false;
            }

            // Effort must be sufficiently known across exposures
            if (comparable.Any(item => !item.RirCoverage.HasValue || item.RirCoverage.Value < policy.MinPlateauRirCoverage) ||
                !recent.MedianRepresentativeRir.HasValue)
            {
                reasons.Add(LongitudinalReasonCode.InsufficientRirCoverage);
                return false;
            }

            // Efficiency improvement rules out plateau
            if (rirDelta.HasValue && rirDelta.Value >= policy.MinMeaningfulRirDelta)
            {
                return false;
            }

            // Require relevant effort (representative RIR within or harder than target RIR)
            var maxTargetRir = comparable[^1].EffectiveUniformTarget?.MaxRir;
            if (maxTargetRir.HasValue && recent.MedianRepresentativeRir.Value > maxTargetRir.Value)
            {
                return false;
            }

            return true;
        }

        private static IReadOnlyList<LongitudinalPerformanceClassification> OrderPositiveSignals(
            IEnumerable<LongitudinalPerformanceClassification> signals)
        {
            return signals
                .Distinct()
                .OrderBy(signal => signal switch
                {
                    LongitudinalPerformanceClassification.ImprovingLoad => 1,
                    LongitudinalPerformanceClassification.ImprovingRepetitions => 2,
                    LongitudinalPerformanceClassification.ImprovingEfficiency => 3,
                    _ => 99
                })
                .ToList();
        }

        private static EvidenceLevel DetermineEvidenceLevel(
            LongitudinalPerformanceClassification primary,
            IReadOnlyList<LongitudinalExposureMetrics> comparable,
            int timeSpanDays,
            decimal? overallRirCoverage,
            bool hadContextOrReliabilityInterruption,
            bool repGainOffsetWithoutOverload,
            LongitudinalAnalysisPolicy policy)
        {
            if (primary == LongitudinalPerformanceClassification.InsufficientEvidence ||
                repGainOffsetWithoutOverload)
            {
                return EvidenceLevel.Low;
            }

            var hasAdequateRir = overallRirCoverage.HasValue &&
                overallRirCoverage.Value >= policy.MinPlateauRirCoverage;
            var hasStrongRir = overallRirCoverage.HasValue &&
                overallRirCoverage.Value >= policy.MinEfficiencyRirCoverage;
            var allPersistedSnapshots = comparable.All(item =>
                item.DominantTargetProvenance == HistoricalTargetProvenance.PersistedSetSnapshot);

            var effortDependent = primary is
                LongitudinalPerformanceClassification.ImprovingEfficiency or
                LongitudinalPerformanceClassification.ImprovingLoad or
                LongitudinalPerformanceClassification.PossiblePlateau;

            if (comparable.Count >= policy.MinComparableSessionsForPlateau &&
                timeSpanDays >= policy.MinPlateauSpanDays &&
                !hadContextOrReliabilityInterruption &&
                allPersistedSnapshots &&
                (effortDependent ? hasStrongRir : hasAdequateRir))
            {
                return EvidenceLevel.High;
            }

            if (primary == LongitudinalPerformanceClassification.ImprovingLoad && !hasAdequateRir)
            {
                return EvidenceLevel.Low;
            }

            return comparable.Count >= policy.MinComparableSessionsForTrend
                ? EvidenceLevel.Medium
                : EvidenceLevel.Low;
        }

        private static (IReadOnlyList<LongitudinalExposureMetrics> Baseline, IReadOnlyList<LongitudinalExposureMetrics> Recent)
            SplitBlocks(IReadOnlyList<LongitudinalExposureMetrics> comparable)
        {
            if (comparable.Count == 3)
            {
                return (comparable.Take(1).ToList(), comparable.Skip(1).ToList());
            }

            var splitIndex = comparable.Count / 2;
            return (comparable.Take(splitIndex).ToList(), comparable.Skip(splitIndex).ToList());
        }

        private static LongitudinalPeriodSummary SummarizePeriod(
            IReadOnlyList<LongitudinalExposureMetrics> block)
        {
            var loads = block
                .Where(item => item.ReferenceLoad.HasValue)
                .Select(item => item.ReferenceLoad!.Value)
                .ToList();
            var reps = block
                .Select(item => (decimal)item.TotalEvaluableRepetitions)
                .ToList();
            var avgReps = block
                .Select(item => item.AverageRepetitionsPerSet)
                .ToList();
            var rirs = block
                .Where(item => item.RepresentativeRir.HasValue)
                .Select(item => item.RepresentativeRir!.Value)
                .ToList();
            var rirCoverages = block
                .Select(item => item.RirCoverage ?? 0m)
                .ToList();

            return new LongitudinalPeriodSummary(
                block.Count,
                block[0].StartedAtUtc,
                block[^1].StartedAtUtc,
                loads.Count == block.Count ? LongitudinalExposureMetricsBuilder.CalculateMedian(loads) : null,
                LongitudinalExposureMetricsBuilder.CalculateMedian(reps),
                LongitudinalExposureMetricsBuilder.CalculateMedian(avgReps),
                rirs.Count > 0 ? LongitudinalExposureMetricsBuilder.CalculateMedian(rirs) : null,
                Math.Round(rirCoverages.Average(), 4));
        }

        private static decimal? CalculateOverallRirCoverage(
            IReadOnlyList<LongitudinalExposureMetrics> comparable)
        {
            if (comparable.Count == 0)
            {
                return null;
            }

            var totalPlanned = comparable.Sum(item => item.CompletedPlannedSets);
            if (totalPlanned == 0)
            {
                return null;
            }

            var knownRir = comparable.Sum(item => item.PlannedSetRirsByPosition.Count(rir => rir.HasValue));
            return Math.Round((decimal)knownRir / totalPlanned, 4);
        }

        private static void AddExclusionReasonCodes(
            LongitudinalComparabilityResult filtered,
            ISet<LongitudinalReasonCode> reasons)
        {
            foreach (var excluded in filtered.ExcludedExposures)
            {
                switch (excluded.Reason)
                {
                    case LongitudinalExclusionReason.OutsideWindow:
                        reasons.Add(LongitudinalReasonCode.ExposuresOutsideWindowExcluded);
                        break;
                    case LongitudinalExclusionReason.OmittedExercise:
                        reasons.Add(LongitudinalReasonCode.OmittedExposureExcluded);
                        break;
                    case LongitudinalExclusionReason.IncompleteExposure:
                        reasons.Add(LongitudinalReasonCode.IncompleteExposureExcluded);
                        break;
                    case LongitudinalExclusionReason.MixedLoad:
                        reasons.Add(LongitudinalReasonCode.MixedLoadExcluded);
                        break;
                    case LongitudinalExclusionReason.HeterogeneousPrescription:
                        reasons.Add(LongitudinalReasonCode.HeterogeneousPrescriptionExcluded);
                        break;
                    case LongitudinalExclusionReason.MixedSnapshotProvenance:
                        reasons.Add(LongitudinalReasonCode.MixedSnapshotProvenanceExcluded);
                        break;
                    case LongitudinalExclusionReason.MultipleExposuresInSameSession:
                        reasons.Add(LongitudinalReasonCode.MultipleSameSessionExposuresExcluded);
                        break;
                }
            }

            if (filtered.PrescriptionChangedAcrossSessions)
            {
                reasons.Add(LongitudinalReasonCode.PrescriptionChangedAcrossSessions);
            }

            if (filtered.LoadContextChangedAcrossSessions)
            {
                reasons.Add(LongitudinalReasonCode.LoadContextChanged);
            }
        }

        private static LongitudinalPerformanceAnalysis BuildResult(
            Guid exerciseId,
            LongitudinalAnalysisPolicy policy,
            DateTime evaluatedAtUtc,
            DateTime windowStartUtc,
            LongitudinalComparabilityResult filtered,
            LongitudinalPerformanceClassification primary,
            IReadOnlyCollection<LongitudinalPerformanceClassification> complementary,
            EvidenceLevel evidenceLevel,
            ISet<LongitudinalReasonCode> reasons,
            LongitudinalPeriodSummary? baseline,
            LongitudinalPeriodSummary? recent,
            LongitudinalObservedChanges? changes,
            decimal? overallRirCoverage,
            IReadOnlyCollection<string> limitations)
        {
            return new LongitudinalPerformanceAnalysis(
                exerciseId,
                policy.PolicyVersion,
                evaluatedAtUtc,
                windowStartUtc,
                evaluatedAtUtc,
                filtered.SessionsConsidered,
                filtered.ComparableExposures.Count,
                filtered.ComparableExposures,
                filtered.ExcludedExposures,
                primary,
                complementary,
                evidenceLevel,
                reasons.OrderBy(code => (int)code).ToArray(),
                baseline,
                recent,
                changes,
                overallRirCoverage,
                limitations.Distinct(StringComparer.Ordinal).ToArray());
        }
    }
}
