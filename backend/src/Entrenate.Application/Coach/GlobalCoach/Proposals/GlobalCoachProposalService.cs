using System.Text.Json;
using Entrenate.Application.Coach.AdaptiveTraining.Commands.ConfirmSessionAdaptationProposal;
using Entrenate.Application.Coach.AdaptiveTraining.DTOs;
using Entrenate.Application.Coach.GlobalCoach.Orchestration;
using Entrenate.Application.Coach.GlobalCoach.Persistence;
using Entrenate.Application.Coach.RoutinePlanner.Commands.ConfirmRoutineProposal;
using Entrenate.Application.Coach.RoutinePlanner.DTOs;
using Entrenate.Application.Common.Exceptions;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Domain.Enums;
using MediatR;
using Microsoft.Extensions.Options;

namespace Entrenate.Application.Coach.GlobalCoach.Proposals
{
    public sealed class GlobalCoachProposalService : IGlobalCoachProposalService
    {
        private const int CurrentSchemaVersion = 1;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true
        };

        private readonly ICurrentUserService _currentUserService;
        private readonly IGlobalCoachProposalStore _store;
        private readonly ISender _sender;
        private readonly GlobalCoachProposalOptions _options;
        private readonly TimeProvider _timeProvider;

        public GlobalCoachProposalService(
            ICurrentUserService currentUserService,
            IGlobalCoachProposalStore store,
            ISender sender,
            IOptions<GlobalCoachProposalOptions> options,
            TimeProvider? timeProvider = null)
        {
            _currentUserService = currentUserService;
            _store = store;
            _sender = sender;
            _options = options.Value;
            _timeProvider = timeProvider ?? TimeProvider.System;
        }

        public GlobalCoachPreparedProposal PrepareRoutineProposal(
            Guid conversationId,
            RoutinePlannerProposalDto proposal)
        {
            var userId = RequireUserId();
            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
            var expiresAtUtc = nowUtc.AddMinutes(_options.ProposalExpirationMinutes);
            var proposalId = Guid.NewGuid();

            var requestJson = SerializeBounded(
                new RoutineProposalRequestSnapshotV1(CurrentSchemaVersion),
                _options.MaxRequestSnapshotChars,
                "El snapshot de solicitud de rutina supera el límite permitido.");

            var payloadJson = SerializeBounded(
                proposal,
                _options.MaxProposalPayloadChars,
                "La propuesta de rutina supera el tamaño máximo revisable permitido.");

            var isFeasible = !string.Equals(proposal.Feasibility, "NotFeasible", StringComparison.OrdinalIgnoreCase);

            var previewRecord = new GlobalCoachProposalRecord(
                proposalId, conversationId, Guid.Empty, userId,
                TipoPropuestaConversacionCoach.PlanificacionRutina,
                proposal.ProposalId.ToString(), proposal.ProposalHash, CurrentSchemaVersion,
                requestJson, payloadJson, isFeasible,
                EstadoPropuestaConversacionCoach.PendienteConfirmacion,
                nowUtc, expiresAtUtc, nowUtc, null, null, null, null, null, null);

            var commit = new GlobalCoachPendingProposalCommit(
                proposalId,
                TipoPropuestaConversacionCoach.PlanificacionRutina,
                proposal.ProposalId.ToString(),
                proposal.ProposalHash,
                CurrentSchemaVersion,
                requestJson,
                payloadJson,
                isFeasible,
                expiresAtUtc);

            return new GlobalCoachPreparedProposal(BuildRoutineSummary(previewRecord, proposal), commit);
        }

        public GlobalCoachPreparedProposal PrepareAdaptationProposal(
            Guid conversationId,
            SessionAdaptationProposalDto proposal,
            AdaptiveProposalRequestSnapshotV1 requestSnapshot)
        {
            var userId = RequireUserId();
            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
            var expiresAtUtc = nowUtc.AddMinutes(_options.ProposalExpirationMinutes);
            var proposalId = Guid.NewGuid();

            var requestJson = SerializeBounded(
                requestSnapshot,
                _options.MaxRequestSnapshotChars,
                "El snapshot de solicitud de adaptación supera el límite permitido.");

            var payloadJson = SerializeBounded(
                proposal,
                _options.MaxProposalPayloadChars,
                "La propuesta de adaptación supera el tamaño máximo revisable permitido.");

            var isFeasible = !string.Equals(proposal.Feasibility, "NotFeasible", StringComparison.OrdinalIgnoreCase);

            var previewRecord = new GlobalCoachProposalRecord(
                proposalId, conversationId, Guid.Empty, userId,
                TipoPropuestaConversacionCoach.AdaptacionSesion,
                proposal.ProposalId, proposal.ProposalHash, CurrentSchemaVersion,
                requestJson, payloadJson, isFeasible,
                EstadoPropuestaConversacionCoach.PendienteConfirmacion,
                nowUtc, expiresAtUtc, nowUtc, null, null, null, null, null, null);

            var commit = new GlobalCoachPendingProposalCommit(
                proposalId,
                TipoPropuestaConversacionCoach.AdaptacionSesion,
                proposal.ProposalId,
                proposal.ProposalHash,
                CurrentSchemaVersion,
                requestJson,
                payloadJson,
                isFeasible,
                expiresAtUtc);

            return new GlobalCoachPreparedProposal(BuildAdaptationSummary(previewRecord, proposal, requestSnapshot.RoutineDayName), commit);
        }

        public async Task<GlobalCoachProposalSummaryDto> SaveRoutineProposalAsync(
            Guid conversationId,
            Guid turnId,
            RoutinePlannerProposalDto proposal,
            CancellationToken cancellationToken = default)
        {
            var userId = RequireUserId();
            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
            var expiresAtUtc = nowUtc.AddMinutes(_options.ProposalExpirationMinutes);

            var requestJson = SerializeBounded(
                new RoutineProposalRequestSnapshotV1(CurrentSchemaVersion),
                _options.MaxRequestSnapshotChars,
                "El snapshot de solicitud de rutina supera el límite permitido.");

            var payloadJson = SerializeBounded(
                proposal,
                _options.MaxProposalPayloadChars,
                "La propuesta de rutina supera el tamaño máximo revisable permitido.");

            var isFeasible = !string.Equals(proposal.Feasibility, "NotFeasible", StringComparison.OrdinalIgnoreCase);

            var saved = await _store.CreatePendingProposalAsync(
                userId,
                conversationId,
                turnId,
                TipoPropuestaConversacionCoach.PlanificacionRutina,
                proposal.ProposalId.ToString(),
                proposal.ProposalHash,
                CurrentSchemaVersion,
                requestJson,
                payloadJson,
                isFeasible,
                nowUtc,
                expiresAtUtc,
                cancellationToken);

            return BuildRoutineSummary(saved, proposal);
        }

        public async Task<GlobalCoachProposalSummaryDto> SaveAdaptationProposalAsync(
            Guid conversationId,
            Guid turnId,
            SessionAdaptationProposalDto proposal,
            AdaptiveProposalRequestSnapshotV1 requestSnapshot,
            CancellationToken cancellationToken = default)
        {
            var userId = RequireUserId();
            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
            var expiresAtUtc = nowUtc.AddMinutes(_options.ProposalExpirationMinutes);

            var requestJson = SerializeBounded(
                requestSnapshot,
                _options.MaxRequestSnapshotChars,
                "El snapshot de solicitud de adaptación supera el límite permitido.");

            var payloadJson = SerializeBounded(
                proposal,
                _options.MaxProposalPayloadChars,
                "La propuesta de adaptación supera el tamaño máximo revisable permitido.");

            var isFeasible = !string.Equals(proposal.Feasibility, "NotFeasible", StringComparison.OrdinalIgnoreCase);

            var saved = await _store.CreatePendingProposalAsync(
                userId,
                conversationId,
                turnId,
                TipoPropuestaConversacionCoach.AdaptacionSesion,
                proposal.ProposalId,
                proposal.ProposalHash,
                CurrentSchemaVersion,
                requestJson,
                payloadJson,
                isFeasible,
                nowUtc,
                expiresAtUtc,
                cancellationToken);

            return BuildAdaptationSummary(saved, proposal, requestSnapshot.RoutineDayName);
        }

        public async Task<GlobalCoachProposalSummaryDto> RefreshProposalSummaryAsync(
            Guid conversationId,
            GlobalCoachProposalSummaryDto cachedSummary,
            CancellationToken cancellationToken = default)
        {
            var userId = RequireUserId();
            var record = await _store.GetByIdAsync(userId, conversationId, cachedSummary.ProposalId, cancellationToken);
            if (record is null)
            {
                return cachedSummary with
                {
                    Status = EstadoPropuestaConversacionCoach.Cancelada.ToString(),
                    IsConfirmable = false
                };
            }

            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
            record = await ReconcileOrExpireReadViewAsync(userId, record, nowUtc, cancellationToken);
            var isConfirmable = record.IsFeasible &&
                record.Status == EstadoPropuestaConversacionCoach.PendienteConfirmacion &&
                record.ExpiresAtUtc > nowUtc;

            return cachedSummary with
            {
                Status = record.Status.ToString(),
                IsFeasible = record.IsFeasible,
                IsConfirmable = isConfirmable,
                ExpiresAtUtc = record.ExpiresAtUtc,
                CreatedResourceId = record.CreatedResourceId
            };
        }

        public async Task<GlobalCoachProposalDetailDto?> GetProposalAsync(
            Guid conversationId,
            Guid proposalId,
            CancellationToken cancellationToken = default)
        {
            var userId = RequireUserId();
            var record = await _store.GetByIdAsync(userId, conversationId, proposalId, cancellationToken);
            if (record is null)
                return null;

            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
            record = await ReconcileOrExpireReadViewAsync(userId, record, nowUtc, cancellationToken);

            return MapDetail(record, nowUtc);
        }

        public async Task<GlobalCoachProposalConfirmationResponseDto> ConfirmProposalAsync(
            Guid conversationId,
            Guid proposalId,
            CancellationToken cancellationToken = default)
        {
            var userId = RequireUserId();
            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
            var leaseExpiryUtc = nowUtc.AddSeconds(_options.ConfirmationLeaseSeconds);

            var reservation = await _store.BeginConfirmationAsync(
                userId,
                conversationId,
                proposalId,
                nowUtc,
                leaseExpiryUtc,
                allowTakeoverFromReconciliation: false,
                cancellationToken: cancellationToken);

            // Handle reconciliation FIRST before allowing any new execution of an uncertain or lease-expired proposal
            if (reservation.Outcome == ReserveProposalConfirmationOutcome.NeedsReconciliation &&
                reservation.Proposal is not null)
            {
                var reconciled = await _store.FindReconciledResourceAsync(
                    userId,
                    reservation.Proposal.Type,
                    reservation.Proposal.ExternalProposalId,
                    reservation.Proposal.ProposalHash,
                    cancellationToken);

                if (reconciled is not null)
                {
                    var resultDto = new GlobalCoachProposalExecutionResultDto(
                        reconciled.ResourceId,
                        reconciled.ResourceKind,
                        reconciled.Route,
                        reconciled.IsActiveRoutine,
                        reconciled.Summary);

                    var executed = await _store.MarkExecutedAsync(
                        userId,
                        conversationId,
                        proposalId,
                        expectedAttemptId: null,
                        reconciled.ResourceId,
                        SerializeBounded(resultDto, _options.MaxExecutionResultChars, "Resultado de ejecución demasiado grande."),
                        nowUtc,
                        cancellationToken);

                    GlobalCoachDiagnostics.RecordProposalReconciled(reservation.Proposal.Type.ToString());
                    return BuildConfirmationResponse(executed ?? reservation.Proposal, resultDto, wasReplayed: true);
                }

                // Not previously committed: if expired, transition to Expirada and reject
                if (reservation.Proposal.ExpiresAtUtc <= nowUtc)
                {
                    await _store.MarkExpiredAsync(userId, conversationId, proposalId, null, nowUtc, cancellationToken);
                    throw new ConflictException("La propuesta venció y debe generarse nuevamente antes de confirmarla.");
                }

                // Not committed and still within expiration window -> re-reserve confirmation cleanly
                reservation = await _store.BeginConfirmationAsync(
                    userId,
                    conversationId,
                    proposalId,
                    nowUtc,
                    leaseExpiryUtc,
                    allowTakeoverFromReconciliation: true,
                    cancellationToken: cancellationToken);
            }

            switch (reservation.Outcome)
            {
                case ReserveProposalConfirmationOutcome.NotFound:
                    throw new NotFoundException("Propuesta no encontrada.");

                case ReserveProposalConfirmationOutcome.AlreadyExecuted:
                {
                    var existingResult = ParseExecutionResult(reservation.Proposal!);
                    return BuildConfirmationResponse(reservation.Proposal!, existingResult, wasReplayed: true);
                }

                case ReserveProposalConfirmationOutcome.NotFeasible:
                    throw new ConflictException("La propuesta no es viable y no puede confirmarse.");

                case ReserveProposalConfirmationOutcome.AlreadyConfirming:
                    throw new ConflictException("Esta propuesta ya se está confirmando. Esperá a que finalice.");

                case ReserveProposalConfirmationOutcome.Expired:
                    throw new ConflictException("La propuesta venció y debe generarse nuevamente antes de confirmarla.");

                case ReserveProposalConfirmationOutcome.NotConfirmableState:
                    throw new ConflictException(BuildNotConfirmableMessage(reservation.Proposal!.Status));

                case ReserveProposalConfirmationOutcome.Reserved:
                    break;

                default:
                    throw new ConflictException("No se pudo reservar la confirmación de la propuesta.");
            }

            var proposal = reservation.Proposal!;
            var attemptId = reservation.AttemptId!.Value;

            // Step 2: Execute specialized MediatR command OUTSIDE any outer Global Coach SQL transaction
            try
            {
                var executionResult = proposal.Type switch
                {
                    TipoPropuestaConversacionCoach.PlanificacionRutina =>
                        await ExecuteRoutineConfirmationAsync(proposal, cancellationToken),
                    TipoPropuestaConversacionCoach.AdaptacionSesion =>
                        await ExecuteAdaptationConfirmationAsync(proposal, cancellationToken),
                    _ => throw new InvalidOperationException("Tipo de propuesta no soportado.")
                };

                var resultJson = SerializeBounded(
                    executionResult.Result,
                    _options.MaxExecutionResultChars,
                    "Resultado de ejecución demasiado grande.");

                var completed = await _store.MarkExecutedAsync(
                    userId,
                    conversationId,
                    proposalId,
                    attemptId,
                    executionResult.Result.CreatedResourceId,
                    resultJson,
                    _timeProvider.GetUtcNow().UtcDateTime,
                    CancellationToken.None);

                GlobalCoachDiagnostics.RecordProposalConfirmed(proposal.Type.ToString(), !executionResult.CreatedNow);
                return BuildConfirmationResponse(
                    completed ?? proposal,
                    executionResult.Result,
                    wasReplayed: !executionResult.CreatedNow);
            }
            catch (ConflictException ex)
            {
                var failedAtUtc = _timeProvider.GetUtcNow().UtcDateTime;
                if (IsStaleConflictMessage(ex.Message))
                {
                    await _store.MarkStaleAsync(
                        userId,
                        conversationId,
                        proposalId,
                        attemptId,
                        ex.Message,
                        failedAtUtc,
                        CancellationToken.None);
                }
                else if (proposal.ExpiresAtUtc > failedAtUtc)
                {
                    await _store.RestorePendingAsync(
                        userId,
                        conversationId,
                        proposalId,
                        attemptId,
                        "ConfirmationRejected",
                        ex.Message,
                        failedAtUtc,
                        CancellationToken.None);
                }
                else
                {
                    await _store.MarkExpiredAsync(
                        userId,
                        conversationId,
                        proposalId,
                        attemptId,
                        failedAtUtc,
                        CancellationToken.None);
                }

                throw;
            }
            catch (Exception)
            {
                // Operation may have already committed in the specialized handler before this failure/interruption.
                var failedAtUtc = _timeProvider.GetUtcNow().UtcDateTime;
                var reconciled = await _store.FindReconciledResourceAsync(
                    userId,
                    proposal.Type,
                    proposal.ExternalProposalId,
                    proposal.ProposalHash,
                    CancellationToken.None);

                if (reconciled is not null)
                {
                    var resultDto = new GlobalCoachProposalExecutionResultDto(
                        reconciled.ResourceId,
                        reconciled.ResourceKind,
                        reconciled.Route,
                        reconciled.IsActiveRoutine,
                        reconciled.Summary);

                    var completed = await _store.MarkExecutedAsync(
                        userId,
                        conversationId,
                        proposalId,
                        attemptId,
                        reconciled.ResourceId,
                        SerializeBounded(resultDto, _options.MaxExecutionResultChars, "Resultado de ejecución demasiado grande."),
                        failedAtUtc,
                        CancellationToken.None);

                    return BuildConfirmationResponse(completed ?? proposal, resultDto, wasReplayed: false);
                }

                GlobalCoachDiagnostics.RecordProposalUncertain(proposal.Type.ToString());
                await _store.MarkUncertainAsync(
                    userId,
                    conversationId,
                    proposalId,
                    attemptId,
                    "UncertainConfirmation",
                    "No se pudo verificar el resultado de la confirmación. Reintentá para reconciliar el estado sin duplicar la operación.",
                    failedAtUtc,
                    CancellationToken.None);

                throw;
            }
        }

        public async Task<GlobalCoachProposalCancelResponseDto> CancelProposalAsync(
            Guid conversationId,
            Guid proposalId,
            CancellationToken cancellationToken = default)
        {
            var userId = RequireUserId();
            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;

            var existing = await _store.GetByIdAsync(userId, conversationId, proposalId, cancellationToken);
            if (existing is null)
                throw new NotFoundException("Propuesta no encontrada.");

            if (existing.Status == EstadoPropuestaConversacionCoach.Cancelada)
            {
                return new GlobalCoachProposalCancelResponseDto(
                    existing.ProposalId,
                    existing.ConversationId,
                    existing.Status.ToString(),
                    "La propuesta ya estaba cancelada. No se modificó ningún dato deportivo.");
            }

            if (existing.Status != EstadoPropuestaConversacionCoach.PendienteConfirmacion)
            {
                throw new ConflictException(BuildNotCancellableMessage(existing.Status));
            }

            var cancelled = await _store.CancelPendingAsync(
                userId,
                conversationId,
                proposalId,
                nowUtc,
                cancellationToken);

            if (cancelled is null)
            {
                throw new ConflictException("La propuesta cambió de estado y ya no puede cancelarse.");
            }

            return new GlobalCoachProposalCancelResponseDto(
                cancelled.ProposalId,
                cancelled.ConversationId,
                cancelled.Status.ToString(),
                "Propuesta cancelada. No se creó ni modificó ninguna rutina ni sesión.");
        }

        private async Task<(GlobalCoachProposalExecutionResultDto Result, bool CreatedNow)> ExecuteRoutineConfirmationAsync(
            GlobalCoachProposalRecord proposal,
            CancellationToken cancellationToken)
        {
            if (!Guid.TryParse(proposal.ExternalProposalId, out var routineProposalGuid))
                throw new ConflictException("El identificador de propuesta de rutina es inválido.");

            var confirmed = await _sender.Send(
                new ConfirmRoutineProposalCommand(routineProposalGuid, proposal.ProposalHash),
                cancellationToken);

            var summary = confirmed.IsActive
                ? "Rutina creada y activada a partir de la propuesta confirmada."
                : "Rutina creada a partir de la propuesta confirmada.";

            return (
                new GlobalCoachProposalExecutionResultDto(
                    CreatedResourceId: confirmed.RoutineId,
                    ResourceKind: "routine",
                    Route: $"/routines/{confirmed.RoutineId}",
                    IsActiveRoutine: confirmed.IsActive,
                    Summary: summary),
                confirmed.CreatedNow);
        }

        private async Task<(GlobalCoachProposalExecutionResultDto Result, bool CreatedNow)> ExecuteAdaptationConfirmationAsync(
            GlobalCoachProposalRecord proposal,
            CancellationToken cancellationToken)
        {
            var snapshot = JsonSerializer.Deserialize<AdaptiveProposalRequestSnapshotV1>(
                proposal.RequestSnapshotJson,
                JsonOptions)
                ?? throw new ConflictException("El snapshot de solicitud de adaptación no es válido.");

            var confirmed = await _sender.Send(
                new ConfirmSessionAdaptationProposalCommand(
                    ProposalId: proposal.ExternalProposalId,
                    ProposalHash: proposal.ProposalHash,
                    RoutineDayId: snapshot.RoutineDayId,
                    AvailableMinutes: snapshot.AvailableMinutes,
                    AvailableEquipmentIds: snapshot.AvailableEquipmentIds,
                    ExcludedExerciseIds: snapshot.ExcludedExerciseIds,
                    EffortPreference: snapshot.EffortPreference),
                cancellationToken);

            return (
                new GlobalCoachProposalExecutionResultDto(
                    CreatedResourceId: confirmed.SessionId,
                    ResourceKind: "training_session",
                    Route: "/training",
                    IsActiveRoutine: null,
                    Summary: "Sesión adaptada iniciada sin modificar tu rutina original."),
                confirmed.CreatedNow);
        }

        private async Task<GlobalCoachProposalRecord> ReconcileOrExpireReadViewAsync(
            string userId,
            GlobalCoachProposalRecord record,
            DateTime nowUtc,
            CancellationToken cancellationToken)
        {
            var needsReconcile = record.Status == EstadoPropuestaConversacionCoach.ResultadoIncierto ||
                (record.Status == EstadoPropuestaConversacionCoach.Confirmando &&
                 record.ConfirmationLeaseExpiresAtUtc.HasValue &&
                 record.ConfirmationLeaseExpiresAtUtc.Value <= nowUtc);

            if (needsReconcile)
            {
                var reconciled = await _store.FindReconciledResourceAsync(
                    userId,
                    record.Type,
                    record.ExternalProposalId,
                    record.ProposalHash,
                    cancellationToken);

                if (reconciled is not null)
                {
                    var resultDto = new GlobalCoachProposalExecutionResultDto(
                        reconciled.ResourceId,
                        reconciled.ResourceKind,
                        reconciled.Route,
                        reconciled.IsActiveRoutine,
                        reconciled.Summary);

                    return await _store.MarkExecutedAsync(
                        userId,
                        record.ConversationId,
                        record.ProposalId,
                        expectedAttemptId: null,
                        reconciled.ResourceId,
                        SerializeBounded(resultDto, _options.MaxExecutionResultChars, "Resultado de ejecución demasiado grande."),
                        nowUtc,
                        cancellationToken) ?? record;
                }
            }

            if (record.Status == EstadoPropuestaConversacionCoach.PendienteConfirmacion &&
                record.ExpiresAtUtc <= nowUtc)
            {
                return await _store.MarkExpiredAsync(
                    userId,
                    record.ConversationId,
                    record.ProposalId,
                    expectedAttemptId: null,
                    nowUtc,
                    cancellationToken) ?? record;
            }

            return record;
        }

        private static GlobalCoachProposalDetailDto MapDetail(
            GlobalCoachProposalRecord record,
            DateTime nowUtc)
        {
            RoutinePlannerProposalDto? routineDto = null;
            SessionAdaptationProposalDto? adaptationDto = null;

            if (record.Type == TipoPropuestaConversacionCoach.PlanificacionRutina)
            {
                routineDto = JsonSerializer.Deserialize<RoutinePlannerProposalDto>(
                    record.ReviewablePayloadJson,
                    JsonOptions);
            }
            else if (record.Type == TipoPropuestaConversacionCoach.AdaptacionSesion)
            {
                adaptationDto = JsonSerializer.Deserialize<SessionAdaptationProposalDto>(
                    record.ReviewablePayloadJson,
                    JsonOptions);
            }

            var executionResult = string.IsNullOrWhiteSpace(record.ExecutionResultJson)
                ? null
                : JsonSerializer.Deserialize<GlobalCoachProposalExecutionResultDto>(
                    record.ExecutionResultJson,
                    JsonOptions);

            var isConfirmable = record.IsFeasible &&
                record.Status == EstadoPropuestaConversacionCoach.PendienteConfirmacion &&
                record.ExpiresAtUtc > nowUtc;

            return new GlobalCoachProposalDetailDto(
                ProposalId: record.ProposalId,
                ConversationId: record.ConversationId,
                TurnId: record.TurnId,
                Type: record.Type.ToString(),
                ExternalProposalId: record.ExternalProposalId,
                ProposalHash: record.ProposalHash,
                Status: record.Status.ToString(),
                IsFeasible: record.IsFeasible,
                IsConfirmable: isConfirmable,
                CreatedAtUtc: record.CreatedAtUtc,
                ExpiresAtUtc: record.ExpiresAtUtc,
                CreatedResourceId: record.CreatedResourceId,
                RoutineProposal: routineDto,
                AdaptationProposal: adaptationDto,
                ExecutionResult: executionResult);
        }

        private static GlobalCoachProposalSummaryDto BuildRoutineSummary(
            GlobalCoachProposalRecord saved,
            RoutinePlannerProposalDto proposal)
        {
            var totalExercises = proposal.Days.Sum(d => d.Exercises.Count);
            var totalSets = proposal.Days.Sum(d => d.Exercises.Sum(e => e.Sets));
            var avgMinutes = proposal.Days.Count > 0
                ? (int)Math.Round(proposal.Days.Average(d => d.EstimatedDurationSeconds) / 60.0)
                : 0;

            var highlights = proposal.Days
                .OrderBy(d => d.Order)
                .Select(d => $"Día {d.Order} ({d.ScheduledDay}): {d.Exercises.Count} ejercicios (~{(int)Math.Round(d.EstimatedDurationSeconds / 60.0)} min estimados)")
                .ToArray();

            var warnings = new List<string>();
            if (!saved.IsFeasible)
                warnings.Add("La propuesta no es viable con la configuración actual y no puede confirmarse.");
            if (proposal.SelectionDiagnostics.Count > 0 || proposal.PrescriptionDiagnostics.Count > 0)
                warnings.Add($"Se registraron {proposal.SelectionDiagnostics.Count + proposal.PrescriptionDiagnostics.Count} observaciones del planificador para revisar antes de confirmar.");

            return new GlobalCoachProposalSummaryDto(
                ProposalId: saved.ProposalId,
                ConversationId: saved.ConversationId,
                Type: saved.Type.ToString(),
                Status: saved.Status.ToString(),
                IsFeasible: saved.IsFeasible,
                IsConfirmable: saved.IsFeasible,
                Title: "Propuesta de rutina basada en tu perfil",
                Subtitle: $"{proposal.Days.Count} días por semana · pendiente de confirmación",
                Metrics:
                [
                    new("Días", proposal.Days.Count.ToString()),
                    new("Ejercicios", totalExercises.ToString()),
                    new("Series totales", totalSets.ToString()),
                    new("Duración estimada", $"~{avgMinutes} min")
                ],
                Highlights: highlights,
                Warnings: warnings,
                ExpiresAtUtc: saved.ExpiresAtUtc,
                CreatedResourceId: null);
        }

        private static GlobalCoachProposalSummaryDto BuildAdaptationSummary(
            GlobalCoachProposalRecord saved,
            SessionAdaptationProposalDto proposal,
            string? dayName)
        {
            var origMin = (int)Math.Round(proposal.OriginalDurationSeconds / 60.0);
            var adaptMin = (int)Math.Round(proposal.AdaptedDurationSeconds / 60.0);

            var highlights = new List<string>
            {
                $"Duración estimada: ~{origMin} min original → ~{adaptMin} min adaptada (estimación, no garantizada).",
                $"Ejercicios: {proposal.OriginalExercises.Count} originales → {proposal.AdaptedExercises.Count} adaptados ({proposal.Changes.Count} ajustes)."
            };

            var warnings = proposal.Diagnostics
                .Select(FormatAdaptationDiagnosticWarning)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (!saved.IsFeasible)
                warnings.Add("La adaptación no es viable con estas restricciones y no puede confirmarse.");

            var title = string.IsNullOrWhiteSpace(dayName)
                ? "Propuesta de adaptación de sesión"
                : $"Adaptación propuesta · {dayName}";

            return new GlobalCoachProposalSummaryDto(
                ProposalId: saved.ProposalId,
                ConversationId: saved.ConversationId,
                Type: saved.Type.ToString(),
                Status: saved.Status.ToString(),
                IsFeasible: saved.IsFeasible,
                IsConfirmable: saved.IsFeasible,
                Title: title,
                Subtitle: "Pendiente de confirmación · no modifica tu rutina original",
                Metrics:
                [
                    new("Original est.", $"~{origMin} min"),
                    new("Adaptada est.", $"~{adaptMin} min"),
                    new("Ejercicios", proposal.AdaptedExercises.Count.ToString()),
                    new("Cambios", proposal.Changes.Count.ToString())
                ],
                Highlights: highlights,
                Warnings: warnings,
                ExpiresAtUtc: saved.ExpiresAtUtc,
                CreatedResourceId: null);
        }

        public static string FormatAdaptationDiagnosticWarning(AdaptiveDiagnosticDto diagnostic)
        {
            return diagnostic.Code switch
            {
                "RequiredExerciseHasNoSubstitute" => "Uno o más ejercicios principales no tienen reemplazo compatible con el equipamiento disponible.",
                "ExerciseSubstituted" => "Se sustituyeron ejercicios para ajustarse a tus restricciones.",
                "InsufficientTime" or "TimeBudgetExceeded" => "El tiempo disponible es demasiado corto para conservar una sesión viable.",
                "NoCompatibleEquipment" => "El equipamiento disponible no alcanza para cubrir los ejercicios de este día.",
                _ => !string.IsNullOrWhiteSpace(diagnostic.Message) &&
                     !diagnostic.Message.StartsWith("Diagnóstico de adaptación:", StringComparison.OrdinalIgnoreCase)
                    ? diagnostic.Message
                    : "Se registraron restricciones al adaptar esta sesión."
            };
        }

        private static GlobalCoachProposalConfirmationResponseDto BuildConfirmationResponse(
            GlobalCoachProposalRecord proposal,
            GlobalCoachProposalExecutionResultDto result,
            bool wasReplayed)
        {
            return new GlobalCoachProposalConfirmationResponseDto(
                ProposalId: proposal.ProposalId,
                ConversationId: proposal.ConversationId,
                Type: proposal.Type.ToString(),
                Status: EstadoPropuestaConversacionCoach.Ejecutada.ToString(),
                WasReplayed: wasReplayed,
                CreatedResourceId: result.CreatedResourceId,
                ResourceKind: result.ResourceKind,
                Route: result.Route,
                Summary: result.Summary);
        }

        private static GlobalCoachProposalExecutionResultDto ParseExecutionResult(GlobalCoachProposalRecord proposal)
        {
            if (!string.IsNullOrWhiteSpace(proposal.ExecutionResultJson))
            {
                var parsed = JsonSerializer.Deserialize<GlobalCoachProposalExecutionResultDto>(
                    proposal.ExecutionResultJson,
                    JsonOptions);
                if (parsed is not null)
                    return parsed;
            }

            var isRoutine = proposal.Type == TipoPropuestaConversacionCoach.PlanificacionRutina;
            var resourceId = proposal.CreatedResourceId ?? Guid.Empty;
            return new GlobalCoachProposalExecutionResultDto(
                CreatedResourceId: resourceId,
                ResourceKind: isRoutine ? "routine" : "training_session",
                Route: isRoutine ? $"/routines/{resourceId}" : "/training",
                IsActiveRoutine: null,
                Summary: isRoutine
                    ? "Rutina confirmada previamente."
                    : "Sesión adaptada iniciada previamente.");
        }

        private static bool IsStaleConflictMessage(string? message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return false;

            return message.Contains("cambió", StringComparison.OrdinalIgnoreCase) ||
                message.Contains("regenerarse", StringComparison.OrdinalIgnoreCase) ||
                message.Contains("desactualiz", StringComparison.OrdinalIgnoreCase);
        }

        private static string BuildNotConfirmableMessage(EstadoPropuestaConversacionCoach status) => status switch
        {
            EstadoPropuestaConversacionCoach.Cancelada => "La propuesta fue cancelada y ya no puede confirmarse.",
            EstadoPropuestaConversacionCoach.Reemplazada => "La propuesta fue reemplazada por una más reciente y ya no puede confirmarse.",
            EstadoPropuestaConversacionCoach.Desactualizada => "La propuesta quedó desactualizada respecto a tus datos actuales y debe generarse nuevamente.",
            EstadoPropuestaConversacionCoach.Expirada => "La propuesta venció y debe generarse nuevamente.",
            _ => "La propuesta no está en un estado confirmable."
        };

        private static string BuildNotCancellableMessage(EstadoPropuestaConversacionCoach status) => status switch
        {
            EstadoPropuestaConversacionCoach.Ejecutada => "La propuesta ya fue ejecutada y no puede cancelarse.",
            EstadoPropuestaConversacionCoach.Confirmando => "La propuesta está en proceso de confirmación y no puede cancelarse ahora.",
            EstadoPropuestaConversacionCoach.ResultadoIncierto => "La propuesta tiene un resultado incierto pendiente de reconciliación y no puede cancelarse.",
            _ => "La propuesta ya no está pendiente de confirmación."
        };

        private static string SerializeBounded<T>(T value, int maxChars, string errorMessage)
        {
            var json = JsonSerializer.Serialize(value, JsonOptions);
            if (json.Length > maxChars)
                throw new InvalidOperationException(errorMessage);
            return json;
        }

        private string RequireUserId()
        {
            var userId = _currentUserService.UserId;
            if (string.IsNullOrWhiteSpace(userId))
                throw new UnauthorizedAccessException("No se pudo identificar al usuario autenticado.");
            return userId;
        }
    }
}
