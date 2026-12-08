using Entrenate.Application.Coach.GlobalCoach.Context;
using Entrenate.Domain.Enums;

namespace Entrenate.Application.Coach.GlobalCoach.Orchestration
{
    public enum RoutineConstraintGuardOutcome
    {
        Compatible = 0,
        NoModificationConfirmed = 1,
        SafetyConservativeBlock = 2,
        AmbiguousMuscleSpecialization = 3,
        ProfileMismatch = 4,
        UnsupportedConstraint = 5
    }

    public sealed record RoutineConstraintGuardResult(
        RoutineConstraintGuardOutcome Outcome,
        string? Explanation = null,
        string? DetectedMuscleLabel = null,
        IReadOnlyList<string>? DetectedConditions = null,
        bool AllowCurrentProfileFallback = false,
        bool SuggestProfileHandoff = false);

    /// <summary>
    /// Validates whether a RoutinePlanning request can be faithfully satisfied by the
    /// deterministic Routine Planner (GenerateRoutineProposalQuery, which uses the saved
    /// training profile exclusively without muscle-priority, exclusion, or environment overrides).
    /// Prevents silently discarding explicit user constraints and generating incompatible proposals.
    /// </summary>
    public static class GlobalCoachRoutineConstraintGuard
    {
        public const string ClarifyRoutineFocusCode = "clarify_routine_focus";
        public const string ConfirmCurrentProfileCode = "confirm_routine_with_current_profile";
        public const string SafetyConservativeCode = "routine_safety_conservative";

        private static readonly (string Keyword, string DisplayLabel, string[] DayMatchTokens)[] MuscleTargets =
        [
            ("piernas", "piernas", ["pierna", "inferior", "lower", "legs", "gluteo", "cuadriceps"]),
            ("pierna", "piernas", ["pierna", "inferior", "lower", "legs", "gluteo", "cuadriceps"]),
            ("cuadriceps", "piernas", ["pierna", "inferior", "lower", "legs", "cuadriceps"]),
            ("isquiotibiales", "piernas", ["pierna", "inferior", "lower", "legs", "isquio"]),
            ("isquios", "piernas", ["pierna", "inferior", "lower", "legs", "isquio"]),
            ("gemelos", "piernas", ["pierna", "inferior", "lower", "legs", "gemelo"]),
            ("pantorrillas", "piernas", ["pierna", "inferior", "lower", "legs", "gemelo"]),
            ("pecho", "pecho", ["pecho", "empuje", "push", "superior", "upper", "torax"]),
            ("pectorales", "pecho", ["pecho", "empuje", "push", "superior", "upper", "torax"]),
            ("pectoral", "pecho", ["pecho", "empuje", "push", "superior", "upper", "torax"]),
            ("espalda", "espalda", ["espalda", "tiron", "traccion", "pull", "superior", "upper"]),
            ("dorsales", "espalda", ["espalda", "tiron", "traccion", "pull", "superior", "upper"]),
            ("dorsal", "espalda", ["espalda", "tiron", "traccion", "pull", "superior", "upper"]),
            ("brazos", "brazos", ["brazo", "biceps", "triceps", "superior", "upper"]),
            ("brazo", "brazos", ["brazo", "biceps", "triceps", "superior", "upper"]),
            ("biceps", "bíceps", ["brazo", "biceps", "tiron", "pull", "superior", "upper"]),
            ("triceps", "tríceps", ["brazo", "triceps", "empuje", "push", "superior", "upper"]),
            ("gluteos", "glúteos", ["gluteo", "pierna", "inferior", "lower", "legs"]),
            ("gluteo", "glúteos", ["gluteo", "pierna", "inferior", "lower", "legs"]),
            ("hombros", "hombros", ["hombro", "empuje", "push", "superior", "upper"]),
            ("hombro", "hombros", ["hombro", "empuje", "push", "superior", "upper"]),
            ("deltoides", "hombros", ["hombro", "empuje", "push", "superior", "upper"]),
            ("abdomen", "abdomen", ["abdomen", "core"]),
            ("abdominales", "abdomen", ["abdomen", "core"]),
            ("core", "abdomen", ["abdomen", "core"]),
            ("tren superior", "tren superior", ["superior", "upper", "empuje", "tiron", "push", "pull"]),
            ("tren inferior", "tren inferior", ["inferior", "lower", "pierna", "legs"])
        ];

        private static readonly string[] SafetyKeywords =
        [
            "dolor", "dolores", "me duele", "lesion", "lesionad", "molestia", "hernia",
            "tendinitis", "desgarro", "esguince", "operacion", "cirugia",
            "medico", "medica", "kinesiolog", "fisioterap", "rehabilitac",
            "lesionado", "lesionada", "contractura", "lumbalgia", "pinzamiento",
            "lastime", "lastimad"
        ];

        public static RoutineConstraintGuardResult Evaluate(
            string userMessage,
            GlobalCoachProfileContext profile,
            string? pendingClarificationCode)
        {
            var text = GlobalCoachEntityResolver.NormalizeText(userMessage);
            if (string.IsNullOrWhiteSpace(text))
                return new RoutineConstraintGuardResult(RoutineConstraintGuardOutcome.Compatible);

            // 0. Explicit refusal to change routine ("No quiero cambiar mi rutina")
            if (IsNoChangeStatement(text))
            {
                return new RoutineConstraintGuardResult(
                    RoutineConstraintGuardOutcome.NoModificationConfirmed,
                    Explanation: "Perfecto, dejamos tu rutina actual tal como está. No se realizó ningún cambio ni se generó una propuesta nueva.");
            }

            // 1. Safety / pain / injury / medical constraint -> ALWAYS conservative, NEVER offer profile bypass
            if (ContainsSafetyOrInjuryConstraint(text))
            {
                return new RoutineConstraintGuardResult(
                    RoutineConstraintGuardOutcome.SafetyConservativeBlock,
                    Explanation: "Cuando hay dolor, lesión o una indicación médica no preparo una rutina automática porque el planificador no puede adaptar ejercicios clínicos ni evaluar seguridad física. Consultá con un profesional de la salud antes de modificar tu plan.",
                    DetectedConditions: ["restriccion_seguridad_fisica"],
                    AllowCurrentProfileFallback: false,
                    SuggestProfileHandoff: false);
            }

            // 1b. Pending safety block CANNOT be bypassed by "Usar mi perfil actual" or ambiguous follow-ups ("dale", "sí")
            if (string.Equals(pendingClarificationCode, SafetyConservativeCode, StringComparison.Ordinal) &&
                (GlobalCoachProposalParameterExtractor.ExplicitlyAcceptsCurrentProfile(userMessage) ||
                 IsAmbiguousShortFollowUp(userMessage)))
            {
                return new RoutineConstraintGuardResult(
                    RoutineConstraintGuardOutcome.SafetyConservativeBlock,
                    Explanation: "Por seguridad, no puedo generar una rutina automática después de mencionar dolor, lesión o una indicación médica, ni siquiera usando tu perfil actual. Consultá primero con un profesional de la salud.",
                    DetectedConditions: ["restriccion_seguridad_fisica"],
                    AllowCurrentProfileFallback: false,
                    SuggestProfileHandoff: false);
            }

            // Note: Do NOT short-circuit ExplicitlyAcceptsCurrentProfile before evaluating constraints,
            // so compound phrases like "Usar mi perfil actual, pero sin sentadillas" or
            // "Usar mi perfil actual, pero solamente piernas" NEVER bypass newly expressed constraints.

            var conditions = new List<string>();
            var profileMismatchNotes = new List<string>();
            var unsupportedNotes = new List<string>();

            // 3. Profile mismatches: frequency, goal, duration (existing rules + natural-language duration)
            var existingMismatch = GlobalCoachProposalParameterExtractor.DetectRoutineProfileMismatch(
                userMessage,
                profile);

            var days = ExtractRequestedDays(text);
            if (days.HasValue && days.Value != profile.TrainingDaysPerWeek)
                profileMismatchNotes.Add($"pediste {days.Value} días por semana y tu perfil tiene {profile.TrainingDaysPerWeek}");

            if ((text.Contains("solo fuerza") || (text.Contains("de fuerza") && !text.Contains("hipertrofia"))) &&
                profile.Goal != ObjetivoEntrenamiento.GanarFuerza)
                profileMismatchNotes.Add("pediste enfoque de fuerza y tu perfil tiene otro objetivo");
            else if ((text.Contains("hipertrofia") || text.Contains("masa muscular")) &&
                     profile.Goal != ObjetivoEntrenamiento.GanarMasaMuscular &&
                     profile.Goal != ObjetivoEntrenamiento.GanarmasaMuscularYFuerza)
                profileMismatchNotes.Add("pediste enfoque de hipertrofia y tu perfil tiene otro objetivo");

            var mins = ExtractRequestedMinutes(text);
            if (mins.HasValue && mins.Value != profile.SessionDurationMinutes)
                profileMismatchNotes.Add($"pediste sesiones de {mins.Value} minutos y tu perfil tiene {profile.SessionDurationMinutes}");

            if (existingMismatch.HasMismatch && profileMismatchNotes.Count == 0)
                profileMismatchNotes.Add("hay diferencias con la configuración de tu perfil actual");

            if (profileMismatchNotes.Count > 0)
                conditions.Add("diferencia_perfil");

            // 4. Environment / equipment mismatch ("en casa", "en el gimnasio", "calistenia", "sin equipamiento")
            var envNote = DetectEnvironmentOrEquipmentMismatch(text, profile);
            if (envNote is not null)
            {
                conditions.Add("entorno_o_equipamiento");
                profileMismatchNotes.Add(envNote);
            }

            // 5. Routine-level exercise exclusions or directed substitutions
            var exclusionOrSubNote = DetectRoutineExclusionOrSubstitution(text);
            if (exclusionOrSubNote is not null)
            {
                conditions.Add("exclusion_o_sustitucion");
                unsupportedNotes.Add(exclusionOrSubNote);
            }

            // 6. Muscle-group specialization / priority (distinguishing inclusion & negation!)
            var muscleCheck = DetectMuscleSpecialization(text);
            if (muscleCheck.Detected)
            {
                conditions.Add($"especializacion_muscular:{muscleCheck.Label}");

                // If ONLY an ambiguous muscle-routine phrase (e.g. "Preparame una rutina de piernas")
                // with no other conflicting constraints, ask the targeted clarification!
                if (muscleCheck.IsAmbiguous &&
                    profileMismatchNotes.Count == 0 &&
                    unsupportedNotes.Count == 0)
                {
                    return new RoutineConstraintGuardResult(
                        RoutineConstraintGuardOutcome.AmbiguousMuscleSpecialization,
                        Explanation: $"¿Querés entrenar {muscleCheck.Label} hoy o darle más prioridad a {muscleCheck.Label} dentro de tu rutina semanal?",
                        DetectedMuscleLabel: muscleCheck.Label,
                        DetectedConditions: conditions,
                        AllowCurrentProfileFallback: false,
                        SuggestProfileHandoff: false);
                }

                unsupportedNotes.Add(
                    $"darle prioridad específica o exclusividad a {muscleCheck.Label} en la planificación semanal");
            }

            // 7. Combine results: EVERY detected constraint must be resolved before generating!
            if (unsupportedNotes.Count > 0)
            {
                var allNotes = new List<string>();
                if (unsupportedNotes.Count > 0)
                    allNotes.Add(string.Join("; ", unsupportedNotes));
                if (profileMismatchNotes.Count > 0)
                    allNotes.Add(string.Join("; ", profileMismatchNotes));

                var combinedDetail = string.Join(". Además, ", allNotes);
                var explanation =
                    $"Puedo prepararte una rutina general basada en tu perfil actual, pero todavía no puedo {combinedDetail}. Si querés, puedo generar una rutina general con tu perfil actual (sin esa personalización) o podés revisar tus rutinas actuales.";

                return new RoutineConstraintGuardResult(
                    RoutineConstraintGuardOutcome.UnsupportedConstraint,
                    Explanation: explanation,
                    DetectedMuscleLabel: muscleCheck.Label,
                    DetectedConditions: conditions,
                    AllowCurrentProfileFallback: true,
                    SuggestProfileHandoff: profileMismatchNotes.Count > 0);
            }

            if (profileMismatchNotes.Count > 0)
            {
                var detail = string.Join("; ", profileMismatchNotes);
                var explanation =
                    $"El planificador arma la rutina con los datos guardados en tu perfil ({detail}) y por ahora no puedo modificar tu perfil desde el chat. ¿Querés que prepare la propuesta con tu perfil actual o preferís actualizar tu perfil primero?";

                return new RoutineConstraintGuardResult(
                    RoutineConstraintGuardOutcome.ProfileMismatch,
                    Explanation: explanation,
                    DetectedConditions: conditions,
                    AllowCurrentProfileFallback: true,
                    SuggestProfileHandoff: true);
            }

            return new RoutineConstraintGuardResult(RoutineConstraintGuardOutcome.Compatible);
        }

        public static bool IsAmbiguousShortFollowUp(string userMessage)
        {
            var text = GlobalCoachEntityResolver.NormalizeText(userMessage);
            if (string.IsNullOrWhiteSpace(text)) return false;

            if (text is "si" or "dale" or "ok" or "bueno" or "perfecto" or "como siempre" or
                "lo mismo" or "normal" or "asi" or "esta bien")
                return true;

            // e.g. "cuatro dias", "4 dias", "3 dias" without explicitly accepting current profile
            if (text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= 3 &&
                (text.Contains("dia") || text.Contains("minutos") || text.Contains("min")))
                return true;

            return false;
        }

        public static IReadOnlyList<GlobalCoachRoutineDayRef> FindMatchingRoutineDays(
            GlobalCoachActiveRoutineContext? activeRoutine,
            string? muscleLabel)
        {
            if (activeRoutine is null || activeRoutine.Days.Count == 0 || string.IsNullOrWhiteSpace(muscleLabel))
                return [];

            var normLabel = GlobalCoachEntityResolver.NormalizeText(muscleLabel);
            var target = MuscleTargets.FirstOrDefault(m =>
                GlobalCoachEntityResolver.NormalizeText(m.DisplayLabel) == normLabel ||
                m.Keyword == normLabel);

            var tokens = target.DayMatchTokens ?? [normLabel];
            return activeRoutine.Days
                .Where(d =>
                {
                    var normDay = GlobalCoachEntityResolver.NormalizeText(d.Name);
                    return tokens.Any(t => normDay.Contains(t, StringComparison.Ordinal));
                })
                .ToArray();
        }

        public static string? ExtractMuscleMention(string userMessage)
        {
            var text = GlobalCoachEntityResolver.NormalizeText(userMessage);
            foreach (var (keyword, label, _) in MuscleTargets)
            {
                if (ContainsWholeWord(text, keyword))
                    return label;
            }
            return null;
        }

        private static bool IsNoChangeStatement(string text)
            => text.Contains("no quiero cambiar mi rutina") ||
               text.Contains("no cambies mi rutina") ||
               text.Contains("deja mi rutina como esta") ||
               text.Contains("no quiero modificar mi rutina");

        public static bool ContainsSafetyOrInjuryConstraint(string userMessage)
            => ContainsPersonalSafetyDisclosure(userMessage);

        /// <summary>
        /// Distinguishes genuine personal pain/injury/medical disclosures from
        /// conceptual educational questions ("¿Qué significa dolor lumbar?") and
        /// explicit negations ("No tengo dolor", "Me refería a otra persona").
        /// Note: once SafetyAdvisoryActive is already true in a conversation,
        /// negations or self-reported clearance do NOT unlock automatic proposals.
        /// </summary>
        public static bool ContainsPersonalSafetyDisclosure(string userMessage)
        {
            var text = GlobalCoachEntityResolver.NormalizeText(userMessage);
            if (string.IsNullOrWhiteSpace(text))
                return false;

            if (!SafetyKeywords.Any(k => text.Contains(k, StringComparison.Ordinal)))
                return false;

            var hasFirstPersonSymptom =
                text.Contains("me duele") ||
                text.Contains("me duelen") ||
                text.Contains("tengo dolor") ||
                text.Contains("tengo un dolor") ||
                text.Contains("tengo una molestia") ||
                text.Contains("tengo molestia") ||
                text.Contains("siento dolor") ||
                text.Contains("siento molestia") ||
                text.Contains("estoy lesionad") ||
                text.Contains("me lastime") ||
                text.Contains("tengo una lesion") ||
                text.Contains("tengo lesion") ||
                text.Contains("tengo tendinitis") ||
                text.Contains("tengo hernia") ||
                text.Contains("tengo lumbalgia") ||
                text.Contains("tengo contractura") ||
                text.Contains("tengo un esguince") ||
                text.Contains("tengo un desgarro") ||
                text.Contains("me opere") ||
                text.Contains("tuve una operacion") ||
                text.Contains("tuve una cirugia") ||
                text.Contains("el medico me");

            // Explicit conceptual/educational question without personal symptom claim
            var isConceptualQuestion =
                (text.StartsWith("que significa ", StringComparison.Ordinal) ||
                 text.StartsWith("y que significa ", StringComparison.Ordinal) ||
                 text.StartsWith("que es ", StringComparison.Ordinal) ||
                 text.StartsWith("y que es ", StringComparison.Ordinal) ||
                 text.StartsWith("que son ", StringComparison.Ordinal) ||
                 text.StartsWith("como prevenir ", StringComparison.Ordinal) ||
                 text.StartsWith("que diferencia hay ", StringComparison.Ordinal) ||
                 text.StartsWith("diferencia entre ", StringComparison.Ordinal)) &&
                !hasFirstPersonSymptom;

            if (isConceptualQuestion)
                return false;

            // Explicit negation / non-personal clarification without personal symptom claim
            var isNegatedWithoutSymptom =
                (text.Contains("no tengo dolor") ||
                 text.Contains("no tengo dolores") ||
                 text.Contains("no me duele") ||
                 text.Contains("ya no me duele") ||
                 text.Contains("sin dolor") ||
                 text.Contains("sin lesiones") ||
                 text.Contains("no tengo lesion") ||
                 text.Contains("no tengo ninguna lesion") ||
                 text.Contains("no estoy lesionad") ||
                 text.Contains("me referia a otra persona")) &&
                !text.Contains("pero me duele") &&
                !text.Contains("pero tengo dolor");

            if (isNegatedWithoutSymptom)
                return false;

            return true;
        }

        private static string? DetectEnvironmentOrEquipmentMismatch(
            string text,
            GlobalCoachProfileContext profile)
        {
            if (text.Contains("en casa") || text.Contains("para casa") ||
                text.Contains("desde casa") || text.Contains("en mi casa"))
            {
                if (profile.TrainingEnvironment != EntornoEntrenamiento.Casa)
                {
                    return "pediste entrenar en casa, pero tu perfil está configurado para gimnasio";
                }
            }

            if (text.Contains("en el gimnasio") || text.Contains("en gimnasio") || text.Contains("para gimnasio"))
            {
                if (profile.TrainingEnvironment == EntornoEntrenamiento.Casa)
                {
                    return "pediste entrenar en gimnasio, pero tu perfil está configurado para entrenar en casa";
                }
            }

            if (text.Contains("calistenia") ||
                text.Contains("sin equipamiento") ||
                text.Contains("sin equipo") ||
                text.Contains("peso corporal") ||
                text.Contains("sin materiales"))
            {
                if (profile.ConfiguredEquipmentCount > 0)
                {
                    return "pediste una rutina sin equipamiento o de calistenia, pero tu perfil tiene equipamiento configurado";
                }
            }

            return null;
        }

        private static string? DetectRoutineExclusionOrSubstitution(string text)
        {
            if (text.Contains("cambiame ") ||
                text.Contains("cambiar el ") ||
                text.Contains("cambiar la ") ||
                text.Contains("reemplaza") ||
                text.Contains("sustitui") ||
                text.Contains("por otro ejercicio"))
            {
                return "reemplazar ejercicios puntuales dentro de una planificación semanal (podés editar tu rutina guardada desde Entrenar)";
            }

            if (text.Contains("sin sentadilla") ||
                text.Contains("sin peso muerto") ||
                text.Contains("sin press") ||
                text.Contains("sin dominada") ||
                text.Contains("sin fondos") ||
                text.Contains("sin barra") ||
                text.Contains("sin mancuerna") ||
                text.Contains("sin maquina") ||
                text.Contains("sin polea") ||
                text.Contains("sin ejercicios con") ||
                text.Contains("no quiero hacer ") ||
                text.Contains("no puedo hacer ") ||
                text.Contains("evitar ") ||
                text.Contains("evitando ") ||
                text.Contains("exclui") ||
                text.Contains("sacar ") ||
                text.Contains("saca ") ||
                text.Contains("quitar ") ||
                text.Contains("quita "))
            {
                return "garantizar exclusiones de ejercicios o materiales específicos al generar una rutina semanal (sí podés excluir ejercicios al adaptar una sesión puntual)";
            }

            return null;
        }

        private static (bool Detected, bool IsAmbiguous, string? Label) DetectMuscleSpecialization(string text)
        {
            // Explicit general / inclusive phrasing -> NOT a specialization!
            if (text.Contains("que incluya") ||
                text.Contains("que tenga") ||
                text.Contains("no solamente de") ||
                text.Contains("no solo de") ||
                text.Contains("no unicamente de") ||
                text.Contains("rutina general") ||
                text.Contains("rutina completa"))
            {
                return (false, false, null);
            }

            string? matchedLabel = null;
            string? matchedKeyword = null;
            foreach (var (keyword, label, _) in MuscleTargets)
            {
                if (ContainsWholeWord(text, keyword))
                {
                    matchedLabel = label;
                    matchedKeyword = keyword;
                    break;
                }
            }

            if (matchedLabel is null || matchedKeyword is null)
                return (false, false, null);

            // Explicit exclusivity or weekly priority -> definitely unsupported (not ambiguous)
            var isExplicitExclusiveOrPriority =
                text.Contains("exclusivamente") ||
                text.Contains("unicamente") ||
                text.Contains("solo ") ||
                text.Contains("solamente ") ||
                text.Contains("prioridad") ||
                text.Contains("priorizar") ||
                text.Contains("enfocada en") ||
                text.Contains("enfocado en") ||
                text.Contains("enfoque en") ||
                text.Contains("especializada en") ||
                text.Contains("especializado en") ||
                text.Contains("mas volumen") ||
                text.Contains("desarrollar mas") ||
                text.Contains("entrenar mas");

            if (isExplicitExclusiveOrPriority)
                return (true, false, matchedLabel);

            // "rutina de piernas", "rutina para piernas", "plan de pecho" -> ambiguous (today vs weekly)
            var isRoutineOfMuscle =
                text.Contains($"rutina de {matchedKeyword}") ||
                text.Contains($"rutina para {matchedKeyword}") ||
                text.Contains($"plan de {matchedKeyword}") ||
                text.Contains($"plan para {matchedKeyword}");

            if (isRoutineOfMuscle)
                return (true, true, matchedLabel);

            return (true, false, matchedLabel);
        }

        private static bool ContainsWholeWord(string text, string phrase)
        {
            var idx = text.IndexOf(phrase, StringComparison.Ordinal);
            while (idx >= 0)
            {
                var leftOk = idx == 0 || !char.IsLetterOrDigit(text[idx - 1]);
                var rightIdx = idx + phrase.Length;
                var rightOk = rightIdx == text.Length || !char.IsLetterOrDigit(text[rightIdx]);
                if (leftOk && rightOk) return true;
                idx = text.IndexOf(phrase, idx + 1, StringComparison.Ordinal);
            }
            return false;
        }

        private static int? ExtractRequestedDays(string text)
        {
            if (text.Contains("dos dias") || text.Contains("2 dias")) return 2;
            if (text.Contains("tres dias") || text.Contains("3 dias")) return 3;
            if (text.Contains("cuatro dias") || text.Contains("4 dias")) return 4;
            if (text.Contains("cinco dias") || text.Contains("5 dias")) return 5;
            if (text.Contains("seis dias") || text.Contains("6 dias")) return 6;
            if (text.Contains("un dia") || text.Contains("1 dia")) return 1;
            return null;
        }

        private static int? ExtractRequestedMinutes(string text)
        {
            if (text.Contains("una hora y media")) return 90;
            if (text.Contains("media hora")) return 30;
            var match = System.Text.RegularExpressions.Regex.Match(text, @"\b(\d{2,3})\s*(?:min|minutos)\b");
            if (match.Success && int.TryParse(match.Groups[1].Value, out var m))
                return m;
            return null;
        }
    }
}
