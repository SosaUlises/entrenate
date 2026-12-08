using System.Globalization;
using System.Text;
using Entrenate.Application.Coach.GlobalCoach.Context;
using Entrenate.Application.Coach.GlobalCoach.Persistence;
using Entrenate.Application.Common.Interfaces;

namespace Entrenate.Application.Coach.GlobalCoach.Orchestration
{
    public enum EntityResolutionStatus
    {
        Resolved = 1,
        Ambiguous = 2,
        NotFound = 3
    }

    public sealed record ExerciseResolutionResult(
        EntityResolutionStatus Status,
        Guid? ExerciseId,
        string? ExerciseName,
        IReadOnlyList<string> AmbiguousOptions);

    public sealed record RoutineDayResolutionResult(
        EntityResolutionStatus Status,
        GlobalCoachRoutineDayRef? Day,
        IReadOnlyList<string> AmbiguousOptions);

    public interface IGlobalCoachEntityResolver
    {
        Task<ExerciseResolutionResult> ResolveExerciseAsync(
            string? mention,
            GlobalCoachSnapshot snapshot,
            GlobalCoachStructuredState? structuredState,
            CancellationToken cancellationToken = default);

        RoutineDayResolutionResult ResolveRoutineDay(
            string? mention,
            GlobalCoachSnapshot snapshot,
            GlobalCoachStructuredState? structuredState);

        Task<GlobalCoachCompletedSessionContext?> ResolveCompletedSessionAsync(
            string? sessionReference,
            GlobalCoachSnapshot snapshot,
            GlobalCoachStructuredState? structuredState,
            CancellationToken cancellationToken = default);
    }

    public sealed class GlobalCoachEntityResolver : IGlobalCoachEntityResolver
    {
        private readonly IExerciseRepository _exerciseRepository;
        private readonly IGlobalCoachContextBuilder _contextBuilder;

        public GlobalCoachEntityResolver(
            IExerciseRepository exerciseRepository,
            IGlobalCoachContextBuilder contextBuilder)
        {
            _exerciseRepository = exerciseRepository;
            _contextBuilder = contextBuilder;
        }

        public async Task<ExerciseResolutionResult> ResolveExerciseAsync(
            string? mention,
            GlobalCoachSnapshot snapshot,
            GlobalCoachStructuredState? structuredState,
            CancellationToken cancellationToken = default)
        {
            // 1. If no explicit mention, try re-validating the conversational reference
            if (string.IsNullOrWhiteSpace(mention))
            {
                if (structuredState?.SelectedExerciseId is Guid rememberedId &&
                    rememberedId != Guid.Empty)
                {
                    var remembered = await _exerciseRepository.GetByIdAsync(
                        rememberedId,
                        cancellationToken);
                    if (remembered is not null)
                    {
                        return new ExerciseResolutionResult(
                            EntityResolutionStatus.Resolved,
                            remembered.Id,
                            remembered.Nombre,
                            []);
                    }
                }

                return new ExerciseResolutionResult(EntityResolutionStatus.NotFound, null, null, []);
            }

            // Never accept raw GUIDs invented by user/model without catalog resolution
            if (Guid.TryParse(mention.Trim(), out _))
            {
                return new ExerciseResolutionResult(EntityResolutionStatus.NotFound, null, null, []);
            }

            var normalizedMention = NormalizeText(mention);
            if (normalizedMention.Length < 2 && normalizedMention is not ("1" or "2" or "3" or "4"))
                return new ExerciseResolutionResult(EntityResolutionStatus.NotFound, null, null, []);

            // 1a. Relative reference to the already remembered authorized exercise ("ese mismo", "el de la última vez")
            if (normalizedMention is "ese mismo" or "el mismo" or "esa misma" or "la misma" or "el de la ultima vez" or "el ultimo" or "el anterior")
            {
                if (structuredState?.SelectedExerciseId is Guid rememberedId && rememberedId != Guid.Empty)
                {
                    var remembered = await _exerciseRepository.GetByIdAsync(rememberedId, cancellationToken);
                    if (remembered is not null)
                    {
                        return new ExerciseResolutionResult(
                            EntityResolutionStatus.Resolved,
                            remembered.Id,
                            remembered.Nombre,
                            []);
                    }
                }
            }

            var activeExercises = await _exerciseRepository.GetActiveAsync(cancellationToken);

            // 1b. If there are pending disambiguation options from the previous turn
            // (e.g. "Press banca con barra" vs "Press banca con mancuernas"), allow short
            // contextual replies like "Con barra", "El primero", "El segundo", or "No, el otro"
            // to narrow strictly within those options without guessing across the catalog.
            if (string.Equals(structuredState?.PendingClarificationCode, "select_exercise", StringComparison.Ordinal) &&
                structuredState?.PendingExerciseOptions is { Count: > 0 } pendingOptions)
            {
                var pendingOptionSet = new HashSet<string>(pendingOptions, StringComparer.OrdinalIgnoreCase);
                var candidatePool = activeExercises
                    .Where(e => pendingOptionSet.Contains(e.Nombre))
                    .OrderBy(e => e.Nombre, StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                if (candidatePool.Length > 0)
                {
                    // Preserves the exact order presented to the user in PendingExerciseOptions
                    var orderedCandidates = pendingOptions
                        .Select(opt => candidatePool.FirstOrDefault(e => e.Nombre.Equals(opt, StringComparison.OrdinalIgnoreCase)))
                        .Where(e => e is not null)
                        .Select(e => e!)
                        .ToArray();

                    int? ordinalIndex = normalizedMention switch
                    {
                        "1" or "primero" or "el primero" or "la primera" or "el 1" or "opcion 1" => 0,
                        "2" or "segundo" or "el segundo" or "la segunda" or "el 2" or "opcion 2" => 1,
                        "3" or "tercero" or "el tercero" or "la tercera" or "el 3" or "opcion 3" => 2,
                        "4" or "cuarto" or "el cuarto" or "la cuarta" or "el 4" or "opcion 4" => 3,
                        _ => null
                    };

                    if (ordinalIndex.HasValue)
                    {
                        if (ordinalIndex.Value >= pendingOptions.Count)
                        {
                            return new ExerciseResolutionResult(
                                EntityResolutionStatus.Ambiguous,
                                null,
                                null,
                                orderedCandidates.Select(e => e.Nombre).ToArray());
                        }

                        var targetOptionName = pendingOptions[ordinalIndex.Value];
                        var picked = candidatePool.FirstOrDefault(e =>
                            e.Nombre.Equals(targetOptionName, StringComparison.OrdinalIgnoreCase));

                        if (picked is not null)
                        {
                            return new ExerciseResolutionResult(
                                EntityResolutionStatus.Resolved,
                                picked.Id,
                                picked.Nombre,
                                []);
                        }

                        return new ExerciseResolutionResult(EntityResolutionStatus.NotFound, null, null, []);
                    }

                    if (normalizedMention is "el otro" or "la otra" or "no el otro" or "no la otra")
                    {
                        if (orderedCandidates.Length == 2 &&
                            structuredState.SelectedExerciseId is Guid prevId &&
                            orderedCandidates.Any(e => e.Id == prevId))
                        {
                            var other = orderedCandidates.First(e => e.Id != prevId);
                            return new ExerciseResolutionResult(
                                EntityResolutionStatus.Resolved,
                                other.Id,
                                other.Nombre,
                                []);
                        }

                        return new ExerciseResolutionResult(
                            EntityResolutionStatus.Ambiguous,
                            null,
                            null,
                            orderedCandidates.Select(e => e.Nombre).ToArray());
                    }
                    var canonicalForPending = CanonicalizeCatalogMention(normalizedMention);
                    var pendingTokens = ExtractMeaningfulTokens(canonicalForPending);

                    var narrowed = candidatePool
                        .Where(e =>
                        {
                            var name = NormalizeText(e.Nombre);
                            if (name == normalizedMention || name == canonicalForPending)
                                return true;
                            if (name.Contains(normalizedMention, StringComparison.Ordinal) ||
                                name.Contains(canonicalForPending, StringComparison.Ordinal))
                                return true;
                            if (pendingTokens.Length > 0)
                            {
                                var exTokens = ExtractMeaningfulTokens(name);
                                return pendingTokens.All(mt =>
                                    exTokens.Any(et => et.Equals(mt, StringComparison.Ordinal) ||
                                                       (mt.Length >= 4 && et.StartsWith(mt, StringComparison.Ordinal))));
                            }
                            return false;
                        })
                        .ToArray();

                    if (narrowed.Length == 1)
                    {
                        return new ExerciseResolutionResult(
                            EntityResolutionStatus.Resolved,
                            narrowed[0].Id,
                            narrowed[0].Nombre,
                            []);
                    }

                    if (narrowed.Length > 1)
                    {
                        return new ExerciseResolutionResult(
                            EntityResolutionStatus.Ambiguous,
                            null,
                            null,
                            narrowed.Select(e => e.Nombre).ToArray());
                    }
                }
            }

            var exactMatches = activeExercises
                .Where(e => NormalizeText(e.Nombre) == normalizedMention)
                .OrderBy(e => e.Nombre, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (exactMatches.Length == 1)
            {
                return new ExerciseResolutionResult(
                    EntityResolutionStatus.Resolved,
                    exactMatches[0].Id,
                    exactMatches[0].Nombre,
                    []);
            }

            var partialMatches = activeExercises
                .Where(e =>
                {
                    var name = NormalizeText(e.Nombre);
                    return name.Contains(normalizedMention, StringComparison.Ordinal) ||
                           normalizedMention.Contains(name, StringComparison.Ordinal);
                })
                .OrderBy(e => e.Nombre, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (partialMatches.Length == 1)
            {
                return new ExerciseResolutionResult(
                    EntityResolutionStatus.Resolved,
                    partialMatches[0].Id,
                    partialMatches[0].Nombre,
                    []);
            }

            if (partialMatches.Length > 1)
            {
                var prioritizedOptions = await PrioritizeAmbiguousMatchesAsync(
                    partialMatches,
                    normalizedMention,
                    snapshot,
                    structuredState,
                    cancellationToken);

                return new ExerciseResolutionResult(
                    EntityResolutionStatus.Ambiguous,
                    null,
                    null,
                    prioritizedOptions);
            }

            // 3. Catalog-grounded canonical phrasing normalization (e.g. "pecho plano con barra" -> "press banca con barra")
            var canonicalMention = CanonicalizeCatalogMention(normalizedMention);
            if (!string.Equals(canonicalMention, normalizedMention, StringComparison.Ordinal))
            {
                var canonicalExact = activeExercises
                    .Where(e => NormalizeText(e.Nombre) == canonicalMention)
                    .OrderBy(e => e.Nombre, StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                if (canonicalExact.Length == 1)
                {
                    return new ExerciseResolutionResult(
                        EntityResolutionStatus.Resolved,
                        canonicalExact[0].Id,
                        canonicalExact[0].Nombre,
                        []);
                }

                var canonicalPartial = activeExercises
                    .Where(e =>
                    {
                        var name = NormalizeText(e.Nombre);
                        return name.Contains(canonicalMention, StringComparison.Ordinal) ||
                               canonicalMention.Contains(name, StringComparison.Ordinal);
                    })
                    .OrderBy(e => e.Nombre, StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                if (canonicalPartial.Length == 1)
                {
                    return new ExerciseResolutionResult(
                        EntityResolutionStatus.Resolved,
                        canonicalPartial[0].Id,
                        canonicalPartial[0].Nombre,
                        []);
                }

                if (canonicalPartial.Length > 1)
                {
                    var prioritizedOptions = await PrioritizeAmbiguousMatchesAsync(
                        canonicalPartial,
                        canonicalMention,
                        snapshot,
                        structuredState,
                        cancellationToken);

                    return new ExerciseResolutionResult(
                        EntityResolutionStatus.Ambiguous,
                        null,
                        null,
                        prioritizedOptions);
                }
            }

            // 4. Token-subset matching against catalog names (ignoring Spanish connectors like "con", "de", "en")
            var mentionTokens = ExtractMeaningfulTokens(canonicalMention);
            if (mentionTokens.Length >= 2)
            {
                var tokenMatches = activeExercises
                    .Where(e =>
                    {
                        var exerciseTokens = ExtractMeaningfulTokens(NormalizeText(e.Nombre));
                        return mentionTokens.All(mt =>
                            exerciseTokens.Any(et => et.Equals(mt, StringComparison.Ordinal) ||
                                                     (mt.Length >= 4 && et.StartsWith(mt, StringComparison.Ordinal))));
                    })
                    .OrderBy(e => e.Nombre, StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                if (tokenMatches.Length == 1)
                {
                    return new ExerciseResolutionResult(
                        EntityResolutionStatus.Resolved,
                        tokenMatches[0].Id,
                        tokenMatches[0].Nombre,
                        []);
                }

                if (tokenMatches.Length > 1)
                {
                    var prioritizedOptions = await PrioritizeAmbiguousMatchesAsync(
                        tokenMatches,
                        canonicalMention,
                        snapshot,
                        structuredState,
                        cancellationToken);

                    return new ExerciseResolutionResult(
                        EntityResolutionStatus.Ambiguous,
                        null,
                        null,
                        prioritizedOptions);
                }
            }

            return new ExerciseResolutionResult(EntityResolutionStatus.NotFound, null, null, []);
        }

        private static readonly HashSet<string> ConnectorStopwords = new(StringComparer.Ordinal)
        {
            "con", "de", "del", "en", "el", "la", "los", "las", "al", "a", "para", "por", "un", "una"
        };

        private static string CanonicalizeCatalogMention(string normalizedMention)
        {
            // Grounded strictly on real catalog names in DatabaseSeeder ("Press banca con barra",
            // "Press banca con mancuernas", "Press inclinado con mancuernas", "Press militar con barra").
            var text = normalizedMention;
            // Handle occasional STT compound word joins observed with Whisper (e.g. "PressBanca" -> "press banca")
            text = text.Replace("pressbanca", "press banca", StringComparison.Ordinal);
            text = text.Replace("pechoplano", "press banca", StringComparison.Ordinal);
            text = text.Replace("pecho plano", "press banca", StringComparison.Ordinal);
            text = text.Replace("banco plano", "press banca", StringComparison.Ordinal);
            text = text.Replace("press de pecho", "press banca", StringComparison.Ordinal);
            text = text.Replace("press pecho", "press banca", StringComparison.Ordinal);
            text = text.Replace("press de banca", "press banca", StringComparison.Ordinal);
            text = text.Replace("bench press", "press banca", StringComparison.Ordinal);
            text = text.Replace("pecho inclinado", "press inclinado", StringComparison.Ordinal);
            text = text.Replace("banco inclinado", "press inclinado", StringComparison.Ordinal);
            return text;
        }

        private static string[] ExtractMeaningfulTokens(string normalizedText)
            => normalizedText
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(t => t.Length >= 2 && !ConnectorStopwords.Contains(t))
                .Distinct(StringComparer.Ordinal)
                .ToArray();

        private async Task<IReadOnlyList<string>> PrioritizeAmbiguousMatchesAsync(
            Entrenate.Domain.Entidades.Ejercicio[] partialMatches,
            string normalizedMention,
            GlobalCoachSnapshot snapshot,
            GlobalCoachStructuredState? structuredState,
            CancellationToken cancellationToken)
        {
            var rememberedId = structuredState?.SelectedExerciseId;
            var activeRoutineExerciseIds = new HashSet<Guid>();

            if (snapshot.ActiveRoutine is not null)
            {
                var routineDetail = await _contextBuilder.GetRoutineDetailAsync(
                    snapshot.ActiveRoutine.RoutineId,
                    cancellationToken);
                if (routineDetail is not null)
                {
                    foreach (var day in routineDetail.Days)
                    {
                        foreach (var ex in day.Exercises)
                        {
                            activeRoutineExerciseIds.Add(ex.ExerciseId);
                        }
                    }
                }
            }

            return partialMatches
                .OrderBy(e =>
                {
                    // 1. Current conversation exercise
                    if (rememberedId.HasValue && e.Id == rememberedId.Value)
                        return 0;
                    // 2. Exercises in the user's active routine
                    if (activeRoutineExerciseIds.Contains(e.Id))
                        return 1;
                    // 3. Pertinent catalog matches (prefix match before general substring)
                    if (NormalizeText(e.Nombre).StartsWith(normalizedMention, StringComparison.Ordinal))
                        return 2;
                    return 3;
                })
                .ThenBy(e => e.Nombre, StringComparer.OrdinalIgnoreCase)
                .Take(4)
                .Select(e => e.Nombre)
                .ToArray();
        }

        public RoutineDayResolutionResult ResolveRoutineDay(
            string? mention,
            GlobalCoachSnapshot snapshot,
            GlobalCoachStructuredState? structuredState)
        {
            if (snapshot.ActiveRoutine is null || snapshot.ActiveRoutine.Days.Count == 0)
                return new RoutineDayResolutionResult(EntityResolutionStatus.NotFound, null, []);

            if (string.IsNullOrWhiteSpace(mention))
            {
                if (structuredState?.SelectedRoutineDayId is Guid rememberedDayId)
                {
                    var remembered = snapshot.ActiveRoutine.Days
                        .FirstOrDefault(d => d.RoutineDayId == rememberedDayId);
                    if (remembered is not null)
                        return new RoutineDayResolutionResult(EntityResolutionStatus.Resolved, remembered, []);
                }

                return new RoutineDayResolutionResult(EntityResolutionStatus.NotFound, null, []);
            }

            var normalized = NormalizeText(mention);
            var matches = snapshot.ActiveRoutine.Days
                .Where(d =>
                    NormalizeText(d.Name).Contains(normalized, StringComparison.Ordinal) ||
                    (d.DayOfWeek.HasValue && NormalizeText(d.DayOfWeek.Value.ToString()).Contains(normalized, StringComparison.Ordinal)))
                .ToArray();

            if (matches.Length == 1)
                return new RoutineDayResolutionResult(EntityResolutionStatus.Resolved, matches[0], []);

            if (matches.Length > 1)
                return new RoutineDayResolutionResult(
                    EntityResolutionStatus.Ambiguous,
                    null,
                    matches.Take(4).Select(d => d.Name).ToArray());

            return new RoutineDayResolutionResult(EntityResolutionStatus.NotFound, null, []);
        }

        public async Task<GlobalCoachCompletedSessionContext?> ResolveCompletedSessionAsync(
            string? sessionReference,
            GlobalCoachSnapshot snapshot,
            GlobalCoachStructuredState? structuredState,
            CancellationToken cancellationToken = default)
        {
            // Explicit "último entrenamiento" or no specific reference -> fresh snapshot's last completed session
            if (string.IsNullOrWhiteSpace(sessionReference) ||
                NormalizeText(sessionReference).Contains("ultim", StringComparison.Ordinal) ||
                NormalizeText(sessionReference).Contains("reciente", StringComparison.Ordinal) ||
                NormalizeText(sessionReference).Contains("ayer", StringComparison.Ordinal))
            {
                return snapshot.LastCompletedSession;
            }

            // Re-validate remembered session reference against ownership & completed status
            if (structuredState?.ReferencedSessionId is Guid rememberedSessionId &&
                rememberedSessionId != Guid.Empty)
            {
                var revalidated = await _contextBuilder.GetCompletedSessionReferenceAsync(
                    rememberedSessionId,
                    cancellationToken);
                if (revalidated is not null)
                    return revalidated;
            }

            return snapshot.LastCompletedSession;
        }

        internal static string NormalizeText(string value)
        {
            var decomposed = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var builder = new StringBuilder(decomposed.Length);
            foreach (var ch in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                    builder.Append(char.IsLetterOrDigit(ch) ? ch : ' ');
            }

            return string.Join(
                ' ',
                builder.ToString()
                    .Normalize(NormalizationForm.FormC)
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }
    }
}
