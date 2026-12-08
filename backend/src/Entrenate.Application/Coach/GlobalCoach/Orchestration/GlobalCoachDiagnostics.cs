using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Entrenate.Application.Coach.GlobalCoach.Orchestration
{
    /// <summary>
    /// Privacy-safe technical metrics for Global Coach using System.Diagnostics.Metrics.
    /// Emits low-cardinality operational tags only (zero PII, zero user IDs, zero prompts).
    /// </summary>
    public static class GlobalCoachDiagnostics
    {
        public const string MeterName = "Entrenate.GlobalCoach";

        private static readonly Meter Meter = new(MeterName, "1.0.0");

        private static readonly Histogram<double> TurnDurationMs =
            Meter.CreateHistogram<double>("entrenate.global_coach.turn.duration_ms", "ms");

        private static readonly Counter<long> TurnsTotal =
            Meter.CreateCounter<long>("entrenate.global_coach.turns.total");

        private static readonly Counter<long> GroundingFallbacksTotal =
            Meter.CreateCounter<long>("entrenate.global_coach.grounding.fallbacks.total");

        private static readonly Counter<long> GroundingValidationsTotal =
            Meter.CreateCounter<long>("entrenate.global_coach.grounding.validations.total");

        private static readonly Histogram<double> GroundingCompositionDurationMs =
            Meter.CreateHistogram<double>("entrenate.global_coach.grounding.composition.duration_ms", "ms");

        private static readonly Counter<long> GroundingModelCallsTotal =
            Meter.CreateCounter<long>("entrenate.global_coach.grounding.model_calls.total");

        private static readonly Counter<long> ProposalsGeneratedTotal =
            Meter.CreateCounter<long>("entrenate.global_coach.proposals.generated.total");

        private static readonly Counter<long> ProposalsConfirmedTotal =
            Meter.CreateCounter<long>("entrenate.global_coach.proposals.confirmed.total");

        private static readonly Counter<long> ProposalsRejectedTotal =
            Meter.CreateCounter<long>("entrenate.global_coach.proposals.rejected.total");

        private static readonly Counter<long> ProposalsUncertainTotal =
            Meter.CreateCounter<long>("entrenate.global_coach.proposals.uncertain.total");

        private static readonly Counter<long> ProposalsReconciledTotal =
            Meter.CreateCounter<long>("entrenate.global_coach.proposals.reconciled.total");

        private static readonly Counter<long> RetentionPurgedTotal =
            Meter.CreateCounter<long>("entrenate.global_coach.retention.purged.total");

        private static readonly Counter<long> RetentionDeferredTotal =
            Meter.CreateCounter<long>("entrenate.global_coach.retention.deferred.total");

        private static readonly Counter<long> VoiceSttRequestsTotal =
            Meter.CreateCounter<long>("entrenate.global_coach.voice.stt.requests.total");

        private static readonly Histogram<double> VoiceSttDurationMs =
            Meter.CreateHistogram<double>("entrenate.global_coach.voice.stt.duration_ms", "ms");

        private static readonly Histogram<long> VoiceSttAudioBytes =
            Meter.CreateHistogram<long>("entrenate.global_coach.voice.stt.audio_bytes", "By");

        private static readonly Counter<long> VoiceTtsRequestsTotal =
            Meter.CreateCounter<long>("entrenate.global_coach.voice.tts.requests.total");

        private static readonly Histogram<double> VoiceTtsTtfbMs =
            Meter.CreateHistogram<double>("entrenate.global_coach.voice.tts.ttfb_ms", "ms");

        private static readonly Histogram<double> VoiceTtsDurationMs =
            Meter.CreateHistogram<double>("entrenate.global_coach.voice.tts.duration_ms", "ms");

        private static readonly Histogram<long> VoiceTtsAudioBytes =
            Meter.CreateHistogram<long>("entrenate.global_coach.voice.tts.audio_bytes", "By");

        public static void RecordTurnCompleted(string intent, bool usedDeterministicRoute, double elapsedMs)
        {
            var route = usedDeterministicRoute ? "deterministic" : "llm";
            TurnsTotal.Add(1, new TagList { { "intent", intent }, { "route", route }, { "outcome", "completed" } });
            TurnDurationMs.Record(elapsedMs, new TagList { { "intent", intent }, { "route", route } });
        }

        public static void RecordTurnFailed(string errorCode, double elapsedMs)
        {
            TurnsTotal.Add(1, new TagList { { "outcome", "failed" }, { "error_code", errorCode } });
            TurnDurationMs.Record(elapsedMs, new TagList { { "outcome", "failed" } });
        }

        public static void RecordGroundingFallback() => GroundingFallbacksTotal.Add(1);

        public static void RecordGroundingValidation(
            string capability,
            string outcome,
            bool fallbackUsed,
            string? incompatibilityReason,
            bool missingRequiredWarning,
            double compositionElapsedMs,
            int modelCalls)
        {
            GroundingValidationsTotal.Add(1, new TagList
            {
                { "capability", capability },
                { "outcome", outcome },
                { "fallback_used", fallbackUsed },
                { "reason", incompatibilityReason ?? "none" },
                { "missing_warning", missingRequiredWarning }
            });
            GroundingCompositionDurationMs.Record(compositionElapsedMs, new TagList
            {
                { "capability", capability },
                { "outcome", outcome }
            });
            if (modelCalls > 0)
            {
                GroundingModelCallsTotal.Add(modelCalls, new TagList
                {
                    { "capability", capability }
                });
            }
        }

        public static void RecordProposalGenerated(string type)
            => ProposalsGeneratedTotal.Add(1, new TagList { { "type", type } });

        public static void RecordProposalConfirmed(string type, bool wasReplayed)
            => ProposalsConfirmedTotal.Add(1, new TagList { { "type", type }, { "replayed", wasReplayed } });

        public static void RecordProposalRejected(string reason)
            => ProposalsRejectedTotal.Add(1, new TagList { { "reason", reason } });

        public static void RecordProposalUncertain(string type)
            => ProposalsUncertainTotal.Add(1, new TagList { { "type", type } });

        public static void RecordProposalReconciled(string type)
            => ProposalsReconciledTotal.Add(1, new TagList { { "type", type } });

        public static void RecordRetentionPurged(int count) => RetentionPurgedTotal.Add(count);

        public static void RecordRetentionDeferred(int count) => RetentionDeferredTotal.Add(count);

        public static void RecordVoiceStt(string outcome, double elapsedMs, long audioBytes)
        {
            VoiceSttRequestsTotal.Add(1, new TagList { { "outcome", outcome } });
            VoiceSttDurationMs.Record(elapsedMs, new TagList { { "outcome", outcome } });
            if (audioBytes > 0)
                VoiceSttAudioBytes.Record(audioBytes, new TagList { { "outcome", outcome } });
        }

        public static void RecordVoiceTts(
            string outcome,
            double totalElapsedMs,
            double ttfbMs = 0,
            long audioBytes = 0)
        {
            VoiceTtsRequestsTotal.Add(1, new TagList { { "outcome", outcome } });
            VoiceTtsDurationMs.Record(totalElapsedMs, new TagList { { "outcome", outcome } });
            if (ttfbMs > 0)
                VoiceTtsTtfbMs.Record(ttfbMs, new TagList { { "outcome", outcome } });
            if (audioBytes > 0)
                VoiceTtsAudioBytes.Record(audioBytes, new TagList { { "outcome", outcome } });
        }
    }
}
