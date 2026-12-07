using Entrenate.Application.Common.Interfaces;
using Entrenate.Domain.Entidades;
using Microsoft.Extensions.Options;

namespace Entrenate.Application.Coach.GlobalCoach.Persistence
{
    public sealed class GlobalCoachConversationService : IGlobalCoachConversationService
    {
        private readonly ICurrentUserService _currentUserService;
        private readonly IGlobalCoachConversationStore _store;
        private readonly GlobalCoachPersistenceOptions _options;

        public GlobalCoachConversationService(
            ICurrentUserService currentUserService,
            IGlobalCoachConversationStore store,
            IOptions<GlobalCoachPersistenceOptions> options)
        {
            _currentUserService = currentUserService;
            _store = store;
            _options = options.Value;
        }

        public Task<GlobalCoachConversationSummaryDto> CreateConversationAsync(
            CancellationToken cancellationToken = default)
        {
            var userId = RequireAuthenticatedUserId();
            return _store.CreateConversationAsync(userId, DateTime.UtcNow, cancellationToken);
        }

        public Task<GlobalCoachConversationSummaryDto?> GetConversationAsync(
            Guid conversationId,
            CancellationToken cancellationToken = default)
        {
            var userId = RequireAuthenticatedUserId();
            if (conversationId == Guid.Empty)
                return Task.FromResult<GlobalCoachConversationSummaryDto?>(null);

            return _store.GetConversationAsync(conversationId, userId, cancellationToken);
        }

        public async Task<IReadOnlyList<GlobalCoachConversationSummaryDto>> ListConversationsAsync(
            int? maxCount = null,
            CancellationToken cancellationToken = default)
        {
            var page = await ListConversationsPageAsync(
                limit: maxCount,
                cursor: null,
                cancellationToken: cancellationToken);
            return page.Items;
        }

        public Task<GlobalCoachConversationPageDto> ListConversationsPageAsync(
            int? limit = null,
            string? cursor = null,
            CancellationToken cancellationToken = default)
        {
            var userId = RequireAuthenticatedUserId();

            if (limit.HasValue && limit.Value <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(limit),
                    "limit debe ser mayor que cero.");
            }

            var bounded = limit.HasValue
                ? Math.Clamp(limit.Value, 1, _options.MaxHistoryPageSize)
                : Math.Min(20, _options.MaxHistoryPageSize);

            DateTime? cursorUtc = null;
            Guid? cursorId = null;
            if (!string.IsNullOrWhiteSpace(cursor))
            {
                if (!GlobalCoachConversationCursor.TryDecode(cursor, out var parsedUtc, out var parsedId))
                {
                    throw new ArgumentException(
                        "El cursor de paginación es inválido.",
                        nameof(cursor));
                }

                cursorUtc = parsedUtc;
                cursorId = parsedId;
            }

            return _store.ListConversationsPageAsync(
                userId,
                bounded,
                cursorUtc,
                cursorId,
                cancellationToken);
        }

        public Task<GlobalCoachTurnPageDto?> GetTurnsPageAsync(
            Guid conversationId,
            int? pageSize = null,
            int? beforeSequence = null,
            CancellationToken cancellationToken = default)
        {
            var userId = RequireAuthenticatedUserId();
            if (conversationId == Guid.Empty)
                return Task.FromResult<GlobalCoachTurnPageDto?>(null);

            if (beforeSequence.HasValue && beforeSequence.Value <= 0)
                throw new ArgumentOutOfRangeException(
                    nameof(beforeSequence),
                    "beforeSequence debe ser mayor que cero.");

            var boundedPageSize = pageSize.HasValue
                ? Math.Clamp(pageSize.Value, 1, _options.MaxHistoryPageSize)
                : Math.Min(20, _options.MaxHistoryPageSize);

            return _store.GetTurnsPageAsync(
                conversationId,
                userId,
                boundedPageSize,
                beforeSequence,
                cancellationToken);
        }

        public Task<GlobalCoachContextWindowDto?> GetRecentContextWindowAsync(
            Guid conversationId,
            CancellationToken cancellationToken = default)
        {
            var userId = RequireAuthenticatedUserId();
            if (conversationId == Guid.Empty)
                return Task.FromResult<GlobalCoachContextWindowDto?>(null);

            return _store.GetRecentContextWindowAsync(
                conversationId,
                userId,
                _options.MaxRecentTurnsInPrompt,
                cancellationToken);
        }

        public Task<BeginGlobalCoachTurnResult> BeginTurnAsync(
            Guid conversationId,
            string clientTurnId,
            string userMessage,
            CancellationToken cancellationToken = default)
        {
            var userId = RequireAuthenticatedUserId();

            if (conversationId == Guid.Empty)
                return Task.FromResult(new BeginGlobalCoachTurnResult(
                    BeginGlobalCoachTurnOutcome.ConversationNotFound,
                    null,
                    null));

            var normalizedClientTurnId = ValidateClientTurnId(clientTurnId);
            var normalizedMessage = ValidateUserMessage(userMessage);

            return _store.BeginTurnAsync(
                conversationId,
                userId,
                normalizedClientTurnId,
                normalizedMessage,
                DateTime.UtcNow,
                TimeSpan.FromSeconds(_options.ProcessingLeaseSeconds),
                cancellationToken);
        }

        public Task<CompleteGlobalCoachTurnResult> CompleteTurnAsync(
            Guid conversationId,
            Guid turnId,
            Guid attemptId,
            string coachResponse,
            GlobalCoachStructuredState? updatedStructuredState = null,
            bool updateStructuredState = false,
            string? structuredPayloadJson = null,
            GlobalCoachPendingProposalCommit? pendingProposal = null,
            CancellationToken cancellationToken = default)
        {
            var userId = RequireAuthenticatedUserId();

            if (conversationId == Guid.Empty)
                return Task.FromResult(new CompleteGlobalCoachTurnResult(
                    CompleteGlobalCoachTurnOutcome.ConversationNotFound,
                    null));
            if (turnId == Guid.Empty)
                return Task.FromResult(new CompleteGlobalCoachTurnResult(
                    CompleteGlobalCoachTurnOutcome.TurnNotFound,
                    null));
            if (attemptId == Guid.Empty)
                throw new ArgumentException("AttemptId es obligatorio.", nameof(attemptId));

            var normalizedResponse = ValidateCoachResponse(coachResponse);
            if (structuredPayloadJson is not null &&
                structuredPayloadJson.Length > TurnoConversacionalCoach.MaxPayloadEstructuradoChars)
            {
                throw new ArgumentException(
                    "El payload estructurado excede el límite permitido.",
                    nameof(structuredPayloadJson));
            }

            string? serializedState = null;
            var stateVersion = 0;
            if (updateStructuredState)
            {
                serializedState = GlobalCoachStructuredState.SerializeAndValidate(
                    updatedStructuredState,
                    _options.MaxStructuredStateChars);
                stateVersion = serializedState is null
                    ? 0
                    : updatedStructuredState!.SchemaVersion;
            }

            return _store.CompleteTurnAsync(
                conversationId,
                userId,
                turnId,
                attemptId,
                normalizedResponse,
                serializedState,
                stateVersion,
                updateStructuredState,
                DateTime.UtcNow,
                structuredPayloadJson,
                pendingProposal,
                cancellationToken);
        }

        public Task<FailGlobalCoachTurnResult> FailTurnAsync(
            Guid conversationId,
            Guid turnId,
            Guid attemptId,
            string safeErrorCode,
            string safeErrorMessage,
            CancellationToken cancellationToken = default)
        {
            var userId = RequireAuthenticatedUserId();

            if (conversationId == Guid.Empty)
                return Task.FromResult(new FailGlobalCoachTurnResult(
                    FailGlobalCoachTurnOutcome.ConversationNotFound,
                    null));
            if (turnId == Guid.Empty)
                return Task.FromResult(new FailGlobalCoachTurnResult(
                    FailGlobalCoachTurnOutcome.TurnNotFound,
                    null));
            if (attemptId == Guid.Empty)
                throw new ArgumentException("AttemptId es obligatorio.", nameof(attemptId));

            if (string.IsNullOrWhiteSpace(safeErrorCode) ||
                safeErrorCode.Trim().Length > TurnoConversacionalCoach.MaxCodigoErrorChars)
                throw new ArgumentException("El código de error es inválido.", nameof(safeErrorCode));

            if (string.IsNullOrWhiteSpace(safeErrorMessage) ||
                safeErrorMessage.Trim().Length > TurnoConversacionalCoach.MaxMensajeErrorSeguroChars)
                throw new ArgumentException("El mensaje de error seguro es inválido.", nameof(safeErrorMessage));

            return _store.FailTurnAsync(
                conversationId,
                userId,
                turnId,
                attemptId,
                safeErrorCode.Trim(),
                safeErrorMessage.Trim(),
                DateTime.UtcNow,
                cancellationToken);
        }

        public Task<bool> DeleteConversationAsync(
            Guid conversationId,
            CancellationToken cancellationToken = default)
        {
            var userId = RequireAuthenticatedUserId();
            if (conversationId == Guid.Empty)
                return Task.FromResult(false);

            return _store.DeleteConversationAsync(conversationId, userId, cancellationToken);
        }

        public Task<PurgeExpiredConversationsResult> PurgeExpiredConversationsAsync(
            DateTime? asOfUtc = null,
            CancellationToken cancellationToken = default)
        {
            var referenceUtc = asOfUtc ?? DateTime.UtcNow;
            if (referenceUtc.Kind != DateTimeKind.Utc)
                throw new ArgumentException("La fecha de referencia debe estar en UTC.", nameof(asOfUtc));

            var cutoffUtc = referenceUtc.AddDays(-_options.RetentionDays);
            return _store.PurgeExpiredConversationsAsync(cutoffUtc, _options.RetentionPurgeBatchSize, cancellationToken);
        }

        private string RequireAuthenticatedUserId()
        {
            var userId = _currentUserService.UserId;
            if (string.IsNullOrWhiteSpace(userId))
                throw new UnauthorizedAccessException(
                    "Se requiere un usuario autenticado para operar sobre conversaciones del Coach.");

            return userId;
        }

        private static string ValidateClientTurnId(string clientTurnId)
        {
            if (string.IsNullOrWhiteSpace(clientTurnId))
                throw new ArgumentException("ClientTurnId es obligatorio.", nameof(clientTurnId));

            var trimmed = clientTurnId.Trim();
            if (trimmed.Length > TurnoConversacionalCoach.MaxClientTurnIdChars)
                throw new ArgumentException(
                    $"ClientTurnId no puede superar {TurnoConversacionalCoach.MaxClientTurnIdChars} caracteres.",
                    nameof(clientTurnId));

            return trimmed;
        }

        private string ValidateUserMessage(string userMessage)
        {
            if (string.IsNullOrWhiteSpace(userMessage))
                throw new ArgumentException("El mensaje no puede estar vacío.", nameof(userMessage));

            var trimmed = userMessage.Trim();
            if (trimmed.Length > _options.MaxUserMessageChars)
                throw new ArgumentException(
                    $"El mensaje no puede superar {_options.MaxUserMessageChars} caracteres.",
                    nameof(userMessage));

            return trimmed;
        }

        private string ValidateCoachResponse(string coachResponse)
        {
            if (string.IsNullOrWhiteSpace(coachResponse))
                throw new ArgumentException("La respuesta del Coach no puede estar vacía.", nameof(coachResponse));

            var trimmed = coachResponse.Trim();
            if (trimmed.Length > _options.MaxCoachResponseChars)
                throw new ArgumentException(
                    $"La respuesta del Coach no puede superar {_options.MaxCoachResponseChars} caracteres.",
                    nameof(coachResponse));

            return trimmed;
        }
    }
}
