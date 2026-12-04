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
            if (normalizedMention.Length < 2)
                return new ExerciseResolutionResult(EntityResolutionStatus.NotFound, null, null, []);

            var activeExercises = await _exerciseRepository.GetActiveAsync(cancellationToken);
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

            return new ExerciseResolutionResult(EntityResolutionStatus.NotFound, null, null, []);
        }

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
