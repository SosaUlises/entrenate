using System.Globalization;
using System.Text;

namespace Entrenate.Application.Coach.LiveCoach.PostSession
{
    public static class PostSessionCoachAnswerResolver
    {
        public static string Resolve(PostSessionCoachSummaryDto summary, string question)
        {
            var text = Normalize(question);
            if (text.Contains("salio bien") || text.Contains("fue bien"))
                return ResolvePositive(summary);
            if (text.Contains("rendi peor") || text.Contains("salio peor"))
                return ResolveWorst(summary);
            if (text.Contains("adaptacion") || text.Contains("ajuste") || text.Contains("cambiaste"))
                return ResolveAdaptations(summary);
            if (text.Contains("mejor serie"))
                return ResolveBestSet(summary);
            if (text.Contains("proxima") || text.Contains("deberia mirar") || text.Contains("observar"))
                return ResolveNext(summary);
            var ranked = PostSessionDeviationReview.Rank(summary.Exercises);
            var assessed = summary.Exercises.Sum(item => item.AssessedSets);
            var repMet = summary.Exercises.Sum(item => item.RepetitionTargetMetSets);
            var affected = ranked.Sum(item => item.AffectedSets);
            var prefix = $"Completaste {summary.CompletedExercises} de {summary.TotalExercises} ejercicios planificados y registraste {summary.CompletedSets} series. " +
                (summary.OmittedExercises > 0 ? $"Ejercicios omitidos: {summary.OmittedExercises}. " : string.Empty);

            if (assessed == 0)
                return prefix + "No hay series evaluables contra la prescripción.";
            if (summary.UnderperformanceEvents == 0 && summary.ExcessiveEffortEvents == 0)
                return prefix + $"No hubo repeticiones por debajo del objetivo ni registros con RIR por debajo del objetivo en las {assessed} series evaluadas.";
            if (summary.UnderperformanceEvents == 0)
            {
                var repPrefix = repMet == assessed
                    ? "Todas las series evaluadas cumplieron las repeticiones previstas."
                    : "No hubo repeticiones por debajo del objetivo.";
                return prefix + $"{repPrefix} En {FormatSets(summary.ExcessiveEffortEvents)} entrenaste con mayor esfuerzo del previsto (RIR por debajo del objetivo).";
            }
            if (summary.ExcessiveEffortEvents == 0)
                return prefix + $"Repeticiones por debajo del objetivo en {affected} de {assessed} evaluadas.";

            return prefix + $"Hubo diferencias frente a la prescripción en {affected} de {assessed} evaluadas: repeticiones por debajo del objetivo en {FormatSets(summary.UnderperformanceEvents)} y mayor esfuerzo del previsto (RIR por debajo del objetivo) en {FormatSets(summary.ExcessiveEffortEvents)}.";
        }

        private static string ResolvePositive(PostSessionCoachSummaryDto summary)
        {
            var positive = summary.Exercises.Where(item => item.RepetitionTargetMetSets > 0)
                .OrderByDescending(item => item.RepetitionTargetMetSets)
                .ThenBy(item => item.ExerciseName, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (positive.Length == 0)
                return "No hay series registradas dentro del rango objetivo de repeticiones.";

            var examples = positive.Take(PostSessionDeviationReview.HighlightLimit)
                .Select(item => $"{item.ExerciseName} ({item.RepetitionTargetMetSets})");
            var total = positive.Sum(item => item.RepetitionTargetMetSets);
            return $"Repeticiones dentro del objetivo en {FormatSets(total)}. " +
                $"Series en rango por ejercicio{(positive.Length > PostSessionDeviationReview.HighlightLimit ? " destacado" : "")}: {string.Join(", ", examples)}.";
        }

        private static string ResolveWorst(PostSessionCoachSummaryDto summary)
        {
            var ranked = PostSessionDeviationReview.Rank(summary.Exercises);
            if (ranked.Length == 0)
                return summary.Exercises.Any(item => item.AssessedSets > 0)
                    ? "No hubo repeticiones por debajo del objetivo ni registros con RIR por debajo del objetivo."
                    : "No hay series evaluables contra la prescripción.";

            if (summary.UnderperformanceEvents == 0 && summary.ExcessiveEffortEvents > 0)
            {
                var effortDetails = ranked.Take(PostSessionDeviationReview.HighlightLimit).Select(item =>
                    $"{item.ExerciseName}: RIR por debajo del objetivo en {FormatSets(item.ExcessiveEffortSets)}.");
                var effortIntro = ranked.Length > PostSessionDeviationReview.HighlightLimit ? " Algunos ejemplos:" : "";
                return $"No hubo repeticiones por debajo del objetivo. Registraste mayor esfuerzo del previsto (RIR por debajo del objetivo), lo que indica mayor proximidad al fallo y no equivale necesariamente a bajo rendimiento.{effortIntro} {string.Join(" ", effortDetails)}";
            }

            var details = ranked.Take(PostSessionDeviationReview.HighlightLimit).Select(item =>
            {
                var notes = new List<string>();
                if (item.MissedRepetitionSets > 0)
                    notes.Add($"repeticiones por debajo del objetivo en {item.MissedRepetitionSets}, con un faltante máximo de {item.MaxRepetitionShortfall}");
                if (item.ExcessiveEffortSets > 0)
                    notes.Add($"mayor esfuerzo del previsto (RIR por debajo del objetivo en {item.ExcessiveEffortSets})");
                return $"{item.ExerciseName}: {item.AffectedSets} de {item.AssessedSets} series afectadas ({string.Join(" y ", notes)}).";
            });
            var introduction = ranked.Length > PostSessionDeviationReview.HighlightLimit ? " Algunos ejemplos:" : "";
            return $"{PostSessionDeviationReview.DescribePattern(ranked)}{introduction} {string.Join(" ", details)}";
        }

        private static string ResolveAdaptations(PostSessionCoachSummaryDto summary)
        {
            if (summary.AdaptationsApplied.Count == 0)
                return "No se aplicaron adaptaciones durante esta sesión.";

            var labels = string.Join(", ", summary.AdaptationsApplied.Select(item => item.Label.ToLowerInvariant()));
            return summary.AdaptationsApplied.Count == 1
                ? $"Se aplicó 1 ajuste: {labels}."
                : $"Se aplicaron {summary.AdaptationsApplied.Count} ajustes: {labels}.";
        }

        private static string ResolveBestSet(PostSessionCoachSummaryDto summary)
        {
            var best = summary.BestSets.FirstOrDefault(item => item.Criterion == "Volume" && item.Volume > 0)
                ?? summary.BestSets.FirstOrDefault(item => item.Criterion == "Repetitions");
            return best is null
                ? "No hay series completadas para comparar."
                : best.Volume > 0
                    ? $"Por volumen, tu mejor serie fue {best.ExerciseName}: {best.WeightKg:0.##} kg por {best.Repetitions} repeticiones."
                    : $"Por repeticiones, tu mejor serie fue {best.ExerciseName}: {best.Repetitions} repeticiones.";
        }

        private static string ResolveNext(PostSessionCoachSummaryDto summary)
        {
            var ranked = PostSessionDeviationReview.Rank(summary.Exercises);
            if (ranked.Length == 0)
                return "La próxima vez, registrá las repeticiones y el RIR para poder compararlos con sus objetivos.";

            if (summary.UnderperformanceEvents == 0 && summary.ExcessiveEffortEvents > 0)
            {
                if (ranked.Length > 1)
                    return "No hubo repeticiones por debajo del objetivo. La próxima vez, observá el RIR registrado en los ejercicios con mayor esfuerzo del previsto para decidir si querés mantener esa proximidad al fallo o ajustarla al objetivo.";

                var effortExercise = ranked[0];
                return $"No hubo repeticiones por debajo del objetivo. La próxima vez, observá el RIR registrado en {effortExercise.ExerciseName} para decidir si querés mantener esa proximidad al fallo o ajustarla al RIR objetivo.";
            }

            var measure = summary.ExcessiveEffortEvents == 0
                ? "las repeticiones frente a su mínimo objetivo"
                : "las repeticiones y el RIR registrado frente a sus objetivos";
            if (ranked.Length > 1)
                return $"La próxima vez, compará {measure} en los ejercicios afectados. Fijate si los desvíos vuelven a aparecer en varios ejercicios.";

            var exercise = ranked[0];
            return exercise.AffectedSets == 1
                ? $"La próxima vez, compará {measure} en {exercise.ExerciseName} para ver si se repite ese desvío aislado."
                : $"La próxima vez, compará {measure} en las series de {exercise.ExerciseName} para ver si el patrón se repite.";
        }

        private static string FormatSets(int count) => count == 1 ? "1 serie" : $"{count} series";

        private static string Normalize(string value)
        {
            var decomposed = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var builder = new StringBuilder(decomposed.Length);
            foreach (var character in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                    builder.Append(char.IsLetterOrDigit(character) ? character : ' ');
            }
            return string.Join(' ', builder.ToString().Normalize(NormalizationForm.FormC)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }
    }
}
