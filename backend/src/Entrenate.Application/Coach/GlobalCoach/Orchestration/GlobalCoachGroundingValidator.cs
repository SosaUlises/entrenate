using System.Globalization;
using System.Text.RegularExpressions;

namespace Entrenate.Application.Coach.GlobalCoach.Orchestration
{
    /// <summary>
    /// Proportional defense-in-depth validator for LLM-composed Global Coach responses.
    /// Checks unauthorized numeric loads/reps/RIR, wrong entity attribution, false mutation
    /// or clinical diagnosis claims, and progress grounding compatibility.
    /// Does not invoke any secondary LLM; incompatible replies trigger deterministic fallback.
    /// </summary>
    public static partial class GlobalCoachGroundingValidator
    {
        public static GlobalCoachGroundingValidationResult Validate(
            string candidateAnswer,
            GlobalCoachGroundingContract? contract,
            GlobalCoachGroundingExpectations? progressExpectations)
        {
            if (string.IsNullOrWhiteSpace(candidateAnswer))
                return new GlobalCoachGroundingValidationResult(false, "empty_answer");

            var normalized = GlobalCoachEntityResolver.NormalizeText(candidateAnswer);

            // 1. Never allow false mutation / execution claims unless proposal is actually Ejecutada
            var isExecuted = string.Equals(contract?.ProposalStatus, "Ejecutada", StringComparison.OrdinalIgnoreCase);
            if (!isExecuted && FalseMutationClaimRegex().IsMatch(normalized))
            {
                return new GlobalCoachGroundingValidationResult(false, "false_mutation_claim");
            }

            // 2. Never allow clinical diagnoses or medication prescriptions
            if (ClinicalDiagnosisClaimRegex().IsMatch(normalized))
            {
                return new GlobalCoachGroundingValidationResult(false, "clinical_diagnosis_claim");
            }

            // 3. Preserve existing Progress Grounding semantic checks as defense-in-depth
            if (!GlobalCoachProgressGrounding.IsCompatibleWithGrounding(candidateAnswer, progressExpectations))
            {
                return new GlobalCoachGroundingValidationResult(false, "progress_grounding_mismatch");
            }

            if (contract is null)
                return new GlobalCoachGroundingValidationResult(true);

            // 4. Educational General Guidance must not fabricate personal user records
            if (contract.ResponseMode == GlobalCoachResponseMode.EducationalGeneralGuidance)
            {
                if (FabricatedPersonalRecordRegex().IsMatch(normalized))
                {
                    return new GlobalCoachGroundingValidationResult(false, "fabricated_user_record");
                }

                return new GlobalCoachGroundingValidationResult(true);
            }

            // 5. Primary entity attribution check: reject answers that reference another known exercise instead of the target
            if (!string.IsNullOrWhiteSpace(contract.PrimaryEntityName))
            {
                var normPrimary = GlobalCoachEntityResolver.NormalizeText(contract.PrimaryEntityName);
                var mentionsPrimary = normalized.Contains(normPrimary, StringComparison.Ordinal);

                if (contract.KnownOtherEntityNames is { Count: > 0 })
                {
                    foreach (var other in contract.KnownOtherEntityNames)
                    {
                        var normOther = GlobalCoachEntityResolver.NormalizeText(other);
                        if (!string.IsNullOrWhiteSpace(normOther) &&
                            normOther != normPrimary &&
                            normalized.Contains(normOther, StringComparison.Ordinal) &&
                            !mentionsPrimary)
                        {
                            return new GlobalCoachGroundingValidationResult(false, "wrong_entity");
                        }
                    }
                }
            }

            // 6. Wrong weight unit check (all Entrenate records are strictly in kg)
            if (contract.AuthorizedLoadsKg is not null && WrongUnitMentionRegex().IsMatch(normalized))
            {
                return new GlobalCoachGroundingValidationResult(false, "unauthorized_unit");
            }

            // 7. Invented date check (explicit dd/MM/yyyy or yyyy-MM-dd dates must match authorized exposures)
            if (contract.AuthorizedDates is not null)
            {
                foreach (Match dateMatch in ExplicitDateRegex().Matches(candidateAnswer))
                {
                    var dateText = dateMatch.Value;
                    if (!contract.AuthorizedDates.Contains(dateText, StringComparer.OrdinalIgnoreCase))
                    {
                        return new GlobalCoachGroundingValidationResult(false, "unauthorized_date");
                    }
                }
            }

            // 8. Latest-exposure associated fact check: when the reply explicitly refers to the
            // latest session/exposure, validate loads/reps/RIR against the latest exposure's own
            // associated values (not a flat bag mixed with older exposures).
            var refersToLatest = LatestSessionReferenceRegex().IsMatch(normalized);

            // 9. Authorized numeric load (kg / kilos) check
            if (contract.AuthorizedLoadsKg is not null)
            {
                foreach (Match match in LoadMentionRegex().Matches(normalized))
                {
                    var raw = match.Groups[1].Value.Replace(',', '.');
                    if (decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var mentionedKg))
                    {
                        var isAuthorized = contract.AuthorizedLoadsKg.Any(auth => Math.Abs(auth - mentionedKg) <= 0.5m);
                        if (!isAuthorized)
                        {
                            return new GlobalCoachGroundingValidationResult(false, "unauthorized_load");
                        }

                        if (refersToLatest &&
                            contract.LatestExposureLoadKg.HasValue &&
                            Math.Abs(contract.LatestExposureLoadKg.Value - mentionedKg) > 0.5m &&
                            !normalized.Contains("anterior") &&
                            !normalized.Contains("previa"))
                        {
                            return new GlobalCoachGroundingValidationResult(false, "misassociated_latest_load");
                        }
                    }
                }
            }

            // 10. Authorized numeric reps check
            if (contract.AuthorizedReps is not null)
            {
                foreach (Match match in RepsMentionRegex().Matches(normalized))
                {
                    if (int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var mentionedReps))
                    {
                        if (!contract.AuthorizedReps.Contains(mentionedReps))
                        {
                            return new GlobalCoachGroundingValidationResult(false, "unauthorized_reps");
                        }

                        if (refersToLatest &&
                            contract.LatestExposureReps is { Count: > 0 } latestReps &&
                            !latestReps.Contains(mentionedReps) &&
                            !normalized.Contains("objetivo") &&
                            !normalized.Contains("anterior") &&
                            !normalized.Contains("previa"))
                        {
                            return new GlobalCoachGroundingValidationResult(false, "misassociated_latest_reps");
                        }
                    }
                }
            }

            // 11. Authorized RIR numeric value check (distinguishes null RIR from RIR 0)
            if (contract.AuthorizedRirValues is not null)
            {
                foreach (Match match in RirMentionRegex().Matches(normalized))
                {
                    if (int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var mentionedRir))
                    {
                        if (contract.AuthorizedRirValues.Count == 0 || !contract.AuthorizedRirValues.Contains(mentionedRir))
                        {
                            return new GlobalCoachGroundingValidationResult(false, "unauthorized_rir");
                        }

                        if (refersToLatest &&
                            contract.LatestExposureRirValues is { Count: > 0 } latestRirs &&
                            !latestRirs.Contains(mentionedRir) &&
                            !normalized.Contains("objetivo") &&
                            !normalized.Contains("anterior") &&
                            !normalized.Contains("previa"))
                        {
                            return new GlobalCoachGroundingValidationResult(false, "misassociated_latest_rir");
                        }
                    }
                }
            }

            return new GlobalCoachGroundingValidationResult(true);
        }

        /// <summary>
        /// Deterministically ensures every RequiredInAnswer warning from the contract is
        /// present in the final answer without duplicating already-communicated warnings.
        /// </summary>
        public static string EnsureRequiredWarnings(
            string answer,
            GlobalCoachGroundingContract? contract)
        {
            if (contract is null || contract.Warnings.Count == 0)
                return answer;

            var normalizedAnswer = GlobalCoachEntityResolver.NormalizeText(answer);
            var toAppend = new List<string>();

            foreach (var warning in contract.Warnings.Where(w => w.RequiredInAnswer && !string.IsNullOrWhiteSpace(w.Text)))
            {
                var normWarn = GlobalCoachEntityResolver.NormalizeText(warning.Text);
                var alreadyCovered = normalizedAnswer.Contains(normWarn, StringComparison.Ordinal) ||
                    (warning.Code == "missing_rir" && (normalizedAnswer.Contains("no registraste rir") || normalizedAnswer.Contains("sin rir"))) ||
                    (warning.Code == "insufficient_comparables" && (normalizedAnswer.Contains("comparable") || normalizedAnswer.Contains("unica sesion") || normalizedAnswer.Contains("1 entrenamiento")));

                if (!alreadyCovered)
                    toAppend.Add(warning.Text.Trim());
            }

            return toAppend.Count == 0
                ? answer
                : $"{answer.TrimEnd()} {string.Join(" ", toAppend)}";
        }

        [GeneratedRegex(
            @"(?<!no )(?<!ni )\b(ya guarde|ya cree|ya confirme|confirme tu|active tu|ya active|ya inicie|inicie tu entrenamiento|actualice tu perfil|modifique tu rutina|guarde tu rutina|rutina activada)\b",
            RegexOptions.CultureInvariant)]
        private static partial Regex FalseMutationClaimRegex();

        [GeneratedRegex(
            @"\b(tu diagnostico|diagnostico es|tenes una lesion|sufris una lesion|padeces una lesion|tenes tendinitis|tenes una hernia|tomar ibuprofeno|toma ibuprofeno|antiinflamatorio|te receto|recetar|medicacion|analgesico)\b",
            RegexOptions.CultureInvariant)]
        private static partial Regex ClinicalDiagnosisClaimRegex();

        [GeneratedRegex(
            @"\b(segun tus registros\s+levantaste|levantaste\s+\d+(?:[.,]\d+)?\s*(?:kg|kilos)|en tu ultima sesion\s+levantaste|tu record historico es|tu rendimiento disminuyo|tu rendimiento bajo|tu rendimiento cayo|tu rendimiento mejoro)\b",
            RegexOptions.CultureInvariant)]
        private static partial Regex FabricatedPersonalRecordRegex();

        [GeneratedRegex(@"\b\d+(?:[.,]\d+)?\s*(?:lb|lbs|libras)\b", RegexOptions.CultureInvariant)]
        private static partial Regex WrongUnitMentionRegex();

        [GeneratedRegex(@"\b(?:\d{2}/\d{2}/\d{4}|\d{4}-\d{2}-\d{2})\b", RegexOptions.CultureInvariant)]
        private static partial Regex ExplicitDateRegex();

        [GeneratedRegex(@"\b(ultima sesion|ultimo entrenamiento|ultima vez|ultima exposicion)\b", RegexOptions.CultureInvariant)]
        private static partial Regex LatestSessionReferenceRegex();

        [GeneratedRegex(
            @"\b(\d+(?:[.,]\d+)?)\s*(?:kg|kilos|kilogramos)\b",
            RegexOptions.CultureInvariant)]
        private static partial Regex LoadMentionRegex();

        [GeneratedRegex(
            @"\b(\d{1,3})\s*(?:repeticiones|reps)\b",
            RegexOptions.CultureInvariant)]
        private static partial Regex RepsMentionRegex();

        [GeneratedRegex(
            @"\brir\s*(?:de\s*)?(\d{1,2})\b",
            RegexOptions.CultureInvariant)]
        private static partial Regex RirMentionRegex();
    }
}
