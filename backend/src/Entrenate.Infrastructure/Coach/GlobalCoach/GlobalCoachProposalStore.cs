using Entrenate.Application.Coach.GlobalCoach.Proposals;
using Entrenate.Application.Common.Exceptions;
using Entrenate.Domain.Entidades;
using Entrenate.Domain.Enums;
using Entrenate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Entrenate.Infrastructure.Coach.GlobalCoach
{
    public sealed class GlobalCoachProposalStore : IGlobalCoachProposalStore
    {
        private readonly EntrenateDbContext _context;

        public GlobalCoachProposalStore(EntrenateDbContext context)
        {
            _context = context;
        }

        public async Task<GlobalCoachProposalRecord> CreatePendingProposalAsync(
            string userId,
            Guid conversationId,
            Guid turnId,
            TipoPropuestaConversacionCoach type,
            string externalProposalId,
            string proposalHash,
            int schemaVersion,
            string requestSnapshotJson,
            string reviewablePayloadJson,
            bool isFeasible,
            DateTime nowUtc,
            DateTime expiresAtUtc,
            CancellationToken cancellationToken = default)
        {
            await using var tx = await _context.Database.BeginTransactionAsync(cancellationToken);

            var ownsConversation = await _context.ConversacionesCoach
                .AsNoTracking()
                .AnyAsync(c => c.Id == conversationId && c.UsuarioId == userId, cancellationToken);

            if (!ownsConversation)
                throw new NotFoundException("Conversación no encontrada.");

            var hasInFlight = await _context.PropuestasConversacionCoach
                .AsNoTracking()
                .AnyAsync(
                    p => p.ConversacionId == conversationId &&
                         p.UsuarioId == userId &&
                         (p.Estado == EstadoPropuestaConversacionCoach.Confirmando ||
                          p.Estado == EstadoPropuestaConversacionCoach.ResultadoIncierto),
                    cancellationToken);

            if (hasInFlight)
                throw new ConflictException(
                    "Hay una propuesta en confirmación o pendiente de reconciliación en esta conversación. Esperá a que finalice antes de generar otra.");

            // Atomically mark any previous pending proposal in this conversation as Reemplazada
            await _context.PropuestasConversacionCoach
                .Where(p => p.ConversacionId == conversationId &&
                            p.UsuarioId == userId &&
                            p.Estado == EstadoPropuestaConversacionCoach.PendienteConfirmacion)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(p => p.Estado, EstadoPropuestaConversacionCoach.Reemplazada)
                        .SetProperty(p => p.ConfirmacionAttemptId, (Guid?)null)
                        .SetProperty(p => p.ConfirmandoExpiraUtc, (DateTime?)null)
                        .SetProperty(p => p.ActualizadoEnUtc, nowUtc),
                    cancellationToken);

            var entity = new PropuestaConversacionCoach(
                conversationId,
                turnId,
                userId,
                type,
                externalProposalId,
                proposalHash,
                schemaVersion,
                requestSnapshotJson,
                reviewablePayloadJson,
                isFeasible,
                nowUtc,
                expiresAtUtc);

            _context.PropuestasConversacionCoach.Add(entity);
            await _context.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);

            return Map(entity);
        }

        public async Task<GlobalCoachProposalRecord?> GetByIdAsync(
            string userId,
            Guid conversationId,
            Guid proposalId,
            CancellationToken cancellationToken = default)
        {
            var entity = await _context.PropuestasConversacionCoach
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    p => p.Id == proposalId &&
                         p.ConversacionId == conversationId &&
                         p.UsuarioId == userId,
                    cancellationToken);

            return entity is null ? null : Map(entity);
        }

        public async Task<GlobalCoachProposalRecord?> GetLatestForConversationAsync(
            string userId,
            Guid conversationId,
            CancellationToken cancellationToken = default)
        {
            var entity = await _context.PropuestasConversacionCoach
                .AsNoTracking()
                .Where(p => p.ConversacionId == conversationId && p.UsuarioId == userId)
                .OrderByDescending(p => p.CreadoEnUtc)
                .FirstOrDefaultAsync(cancellationToken);

            return entity is null ? null : Map(entity);
        }

        public async Task<ReserveProposalConfirmationResult> BeginConfirmationAsync(
            string userId,
            Guid conversationId,
            Guid proposalId,
            DateTime nowUtc,
            DateTime leaseExpiryUtc,
            bool allowTakeoverFromReconciliation = false,
            CancellationToken cancellationToken = default)
        {
            await using var tx = await _context.Database.BeginTransactionAsync(cancellationToken);

            var entity = await _context.PropuestasConversacionCoach
                .SingleOrDefaultAsync(
                    p => p.Id == proposalId &&
                         p.ConversacionId == conversationId &&
                         p.UsuarioId == userId,
                    cancellationToken);

            if (entity is null)
            {
                await tx.RollbackAsync(cancellationToken);
                return new ReserveProposalConfirmationResult(ReserveProposalConfirmationOutcome.NotFound, null, null);
            }

            if (entity.Estado == EstadoPropuestaConversacionCoach.Ejecutada)
            {
                await tx.RollbackAsync(cancellationToken);
                return new ReserveProposalConfirmationResult(
                    ReserveProposalConfirmationOutcome.AlreadyExecuted,
                    Map(entity),
                    null);
            }

            var isUncertain = entity.Estado == EstadoPropuestaConversacionCoach.ResultadoIncierto;
            var isExpiredConfirmingLease =
                entity.Estado == EstadoPropuestaConversacionCoach.Confirmando &&
                entity.ConfirmandoExpiraUtc.HasValue &&
                entity.ConfirmandoExpiraUtc.Value <= nowUtc;

            if (isUncertain || isExpiredConfirmingLease)
            {
                if (!allowTakeoverFromReconciliation)
                {
                    await tx.RollbackAsync(cancellationToken);
                    return new ReserveProposalConfirmationResult(
                        ReserveProposalConfirmationOutcome.NeedsReconciliation,
                        Map(entity),
                        null);
                }

                if (!entity.EsFactible)
                {
                    await tx.RollbackAsync(cancellationToken);
                    return new ReserveProposalConfirmationResult(
                        ReserveProposalConfirmationOutcome.NotFeasible,
                        Map(entity),
                        null);
                }

                if (entity.ExpiraEnUtc <= nowUtc)
                {
                    entity.MarcarExpirada(nowUtc);
                    await _context.SaveChangesAsync(cancellationToken);
                    await tx.CommitAsync(cancellationToken);
                    return new ReserveProposalConfirmationResult(
                        ReserveProposalConfirmationOutcome.Expired,
                        Map(entity),
                        null);
                }

                var takeoverAttemptId = Guid.NewGuid();
                var takeoverUpdated = await _context.PropuestasConversacionCoach
                    .Where(p => p.Id == proposalId &&
                                p.ConversacionId == conversationId &&
                                p.UsuarioId == userId &&
                                p.ExpiraEnUtc > nowUtc &&
                                (p.Estado == EstadoPropuestaConversacionCoach.ResultadoIncierto ||
                                 (p.Estado == EstadoPropuestaConversacionCoach.Confirmando &&
                                  p.ConfirmandoExpiraUtc != null &&
                                  p.ConfirmandoExpiraUtc <= nowUtc)))
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(p => p.Estado, EstadoPropuestaConversacionCoach.Confirmando)
                            .SetProperty(p => p.ConfirmacionAttemptId, takeoverAttemptId)
                            .SetProperty(p => p.ConfirmandoExpiraUtc, leaseExpiryUtc)
                            .SetProperty(p => p.UltimoCodigoError, (string?)null)
                            .SetProperty(p => p.UltimoMensajeErrorSeguro, (string?)null)
                            .SetProperty(p => p.ActualizadoEnUtc, nowUtc),
                        cancellationToken);

                if (takeoverUpdated == 0)
                {
                    await tx.RollbackAsync(cancellationToken);
                    var freshTakeover = await GetByIdAsync(userId, conversationId, proposalId, cancellationToken);
                    if (freshTakeover is null)
                        return new ReserveProposalConfirmationResult(ReserveProposalConfirmationOutcome.NotFound, null, null);
                    if (freshTakeover.Status == EstadoPropuestaConversacionCoach.Ejecutada)
                        return new ReserveProposalConfirmationResult(ReserveProposalConfirmationOutcome.AlreadyExecuted, freshTakeover, null);
                    if (freshTakeover.Status == EstadoPropuestaConversacionCoach.Confirmando)
                        return new ReserveProposalConfirmationResult(ReserveProposalConfirmationOutcome.AlreadyConfirming, freshTakeover, null);
                    return new ReserveProposalConfirmationResult(ReserveProposalConfirmationOutcome.NotConfirmableState, freshTakeover, null);
                }

                await tx.CommitAsync(cancellationToken);
                _context.ChangeTracker.Clear();

                var takenOver = await GetByIdAsync(userId, conversationId, proposalId, cancellationToken);
                return new ReserveProposalConfirmationResult(
                    ReserveProposalConfirmationOutcome.Reserved,
                    takenOver,
                    takeoverAttemptId);
            }

            if (entity.Estado == EstadoPropuestaConversacionCoach.Confirmando)
            {
                await tx.RollbackAsync(cancellationToken);
                return new ReserveProposalConfirmationResult(
                    ReserveProposalConfirmationOutcome.AlreadyConfirming,
                    Map(entity),
                    null);
            }

            if (entity.Estado != EstadoPropuestaConversacionCoach.PendienteConfirmacion)
            {
                await tx.RollbackAsync(cancellationToken);
                return new ReserveProposalConfirmationResult(
                    ReserveProposalConfirmationOutcome.NotConfirmableState,
                    Map(entity),
                    null);
            }

            if (!entity.EsFactible)
            {
                await tx.RollbackAsync(cancellationToken);
                return new ReserveProposalConfirmationResult(
                    ReserveProposalConfirmationOutcome.NotFeasible,
                    Map(entity),
                    null);
            }

            if (entity.ExpiraEnUtc <= nowUtc)
            {
                entity.MarcarExpirada(nowUtc);
                await _context.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);
                return new ReserveProposalConfirmationResult(
                    ReserveProposalConfirmationOutcome.Expired,
                    Map(entity),
                    null);
            }

            var attemptId = Guid.NewGuid();
            var updated = await _context.PropuestasConversacionCoach
                .Where(p => p.Id == proposalId &&
                            p.ConversacionId == conversationId &&
                            p.UsuarioId == userId &&
                            p.Estado == EstadoPropuestaConversacionCoach.PendienteConfirmacion &&
                            p.ExpiraEnUtc > nowUtc)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(p => p.Estado, EstadoPropuestaConversacionCoach.Confirmando)
                        .SetProperty(p => p.ConfirmacionAttemptId, attemptId)
                        .SetProperty(p => p.ConfirmandoExpiraUtc, leaseExpiryUtc)
                        .SetProperty(p => p.UltimoCodigoError, (string?)null)
                        .SetProperty(p => p.UltimoMensajeErrorSeguro, (string?)null)
                        .SetProperty(p => p.ActualizadoEnUtc, nowUtc),
                    cancellationToken);

            if (updated == 0)
            {
                await tx.RollbackAsync(cancellationToken);
                var fresh = await GetByIdAsync(userId, conversationId, proposalId, cancellationToken);
                if (fresh is null)
                    return new ReserveProposalConfirmationResult(ReserveProposalConfirmationOutcome.NotFound, null, null);
                if (fresh.Status == EstadoPropuestaConversacionCoach.Ejecutada)
                    return new ReserveProposalConfirmationResult(ReserveProposalConfirmationOutcome.AlreadyExecuted, fresh, null);
                if (fresh.Status == EstadoPropuestaConversacionCoach.Confirmando)
                    return new ReserveProposalConfirmationResult(ReserveProposalConfirmationOutcome.AlreadyConfirming, fresh, null);
                return new ReserveProposalConfirmationResult(ReserveProposalConfirmationOutcome.NotConfirmableState, fresh, null);
            }

            await tx.CommitAsync(cancellationToken);
            _context.ChangeTracker.Clear();

            var reserved = await GetByIdAsync(userId, conversationId, proposalId, cancellationToken);
            return new ReserveProposalConfirmationResult(
                ReserveProposalConfirmationOutcome.Reserved,
                reserved,
                attemptId);
        }

        public async Task<GlobalCoachProposalRecord?> MarkExecutedAsync(
            string userId,
            Guid conversationId,
            Guid proposalId,
            Guid? expectedAttemptId,
            Guid createdResourceId,
            string executionResultJson,
            DateTime nowUtc,
            CancellationToken cancellationToken = default)
        {
            var query = _context.PropuestasConversacionCoach
                .Where(p => p.Id == proposalId &&
                            p.ConversacionId == conversationId &&
                            p.UsuarioId == userId);

            if (expectedAttemptId.HasValue)
            {
                query = query.Where(p =>
                    p.Estado == EstadoPropuestaConversacionCoach.Confirmando &&
                    p.ConfirmacionAttemptId == expectedAttemptId.Value);
            }
            else
            {
                query = query.Where(p =>
                    p.Estado == EstadoPropuestaConversacionCoach.ResultadoIncierto ||
                    p.Estado == EstadoPropuestaConversacionCoach.Confirmando);
            }

            var updated = await query.ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(p => p.Estado, EstadoPropuestaConversacionCoach.Ejecutada)
                    .SetProperty(p => p.RecursoCreadoId, createdResourceId)
                    .SetProperty(p => p.ResultadoEjecucionJson, executionResultJson)
                    .SetProperty(p => p.ConfirmacionAttemptId, (Guid?)null)
                    .SetProperty(p => p.ConfirmandoExpiraUtc, (DateTime?)null)
                    .SetProperty(p => p.UltimoCodigoError, (string?)null)
                    .SetProperty(p => p.UltimoMensajeErrorSeguro, (string?)null)
                    .SetProperty(p => p.ActualizadoEnUtc, nowUtc),
                cancellationToken);

            _context.ChangeTracker.Clear();
            return updated == 0 ? null : await GetByIdAsync(userId, conversationId, proposalId, cancellationToken);
        }

        public async Task<GlobalCoachProposalRecord?> MarkStaleAsync(
            string userId,
            Guid conversationId,
            Guid proposalId,
            Guid expectedAttemptId,
            string? safeErrorMessage,
            DateTime nowUtc,
            CancellationToken cancellationToken = default)
        {
            var updated = await _context.PropuestasConversacionCoach
                .Where(p => p.Id == proposalId &&
                            p.ConversacionId == conversationId &&
                            p.UsuarioId == userId &&
                            p.Estado == EstadoPropuestaConversacionCoach.Confirmando &&
                            p.ConfirmacionAttemptId == expectedAttemptId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(p => p.Estado, EstadoPropuestaConversacionCoach.Desactualizada)
                        .SetProperty(p => p.ConfirmacionAttemptId, (Guid?)null)
                        .SetProperty(p => p.ConfirmandoExpiraUtc, (DateTime?)null)
                        .SetProperty(p => p.UltimoCodigoError, "ProposalStale")
                        .SetProperty(p => p.UltimoMensajeErrorSeguro, TruncateSafe(safeErrorMessage, 500))
                        .SetProperty(p => p.ActualizadoEnUtc, nowUtc),
                    cancellationToken);

            _context.ChangeTracker.Clear();
            return updated == 0 ? null : await GetByIdAsync(userId, conversationId, proposalId, cancellationToken);
        }

        public async Task<GlobalCoachProposalRecord?> MarkExpiredAsync(
            string userId,
            Guid conversationId,
            Guid proposalId,
            Guid? expectedAttemptId,
            DateTime nowUtc,
            CancellationToken cancellationToken = default)
        {
            var query = _context.PropuestasConversacionCoach
                .Where(p => p.Id == proposalId &&
                            p.ConversacionId == conversationId &&
                            p.UsuarioId == userId);

            if (expectedAttemptId.HasValue)
            {
                query = query.Where(p =>
                    p.Estado == EstadoPropuestaConversacionCoach.Confirmando &&
                    p.ConfirmacionAttemptId == expectedAttemptId.Value);
            }
            else
            {
                query = query.Where(p =>
                    p.Estado == EstadoPropuestaConversacionCoach.PendienteConfirmacion ||
                    p.Estado == EstadoPropuestaConversacionCoach.ResultadoIncierto ||
                    p.Estado == EstadoPropuestaConversacionCoach.Confirmando);
            }

            var updated = await query.ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(p => p.Estado, EstadoPropuestaConversacionCoach.Expirada)
                    .SetProperty(p => p.ConfirmacionAttemptId, (Guid?)null)
                    .SetProperty(p => p.ConfirmandoExpiraUtc, (DateTime?)null)
                    .SetProperty(p => p.UltimoCodigoError, "ProposalExpired")
                    .SetProperty(p => p.UltimoMensajeErrorSeguro, "La propuesta venció y debe generarse nuevamente.")
                    .SetProperty(p => p.ActualizadoEnUtc, nowUtc),
                cancellationToken);

            _context.ChangeTracker.Clear();
            return updated == 0 ? null : await GetByIdAsync(userId, conversationId, proposalId, cancellationToken);
        }

        public async Task<GlobalCoachProposalRecord?> MarkUncertainAsync(
            string userId,
            Guid conversationId,
            Guid proposalId,
            Guid expectedAttemptId,
            string? safeErrorCode,
            string? safeErrorMessage,
            DateTime nowUtc,
            CancellationToken cancellationToken = default)
        {
            var updated = await _context.PropuestasConversacionCoach
                .Where(p => p.Id == proposalId &&
                            p.ConversacionId == conversationId &&
                            p.UsuarioId == userId &&
                            p.Estado == EstadoPropuestaConversacionCoach.Confirmando &&
                            p.ConfirmacionAttemptId == expectedAttemptId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(p => p.Estado, EstadoPropuestaConversacionCoach.ResultadoIncierto)
                        .SetProperty(p => p.ConfirmacionAttemptId, (Guid?)null)
                        .SetProperty(p => p.ConfirmandoExpiraUtc, (DateTime?)null)
                        .SetProperty(p => p.UltimoCodigoError, TruncateSafe(safeErrorCode, 100) ?? "UncertainConfirmation")
                        .SetProperty(p => p.UltimoMensajeErrorSeguro, TruncateSafe(safeErrorMessage, 500))
                        .SetProperty(p => p.ActualizadoEnUtc, nowUtc),
                    cancellationToken);

            _context.ChangeTracker.Clear();
            return updated == 0 ? null : await GetByIdAsync(userId, conversationId, proposalId, cancellationToken);
        }

        public async Task<GlobalCoachProposalRecord?> RestorePendingAsync(
            string userId,
            Guid conversationId,
            Guid proposalId,
            Guid expectedAttemptId,
            string? safeErrorCode,
            string? safeErrorMessage,
            DateTime nowUtc,
            CancellationToken cancellationToken = default)
        {
            var updated = await _context.PropuestasConversacionCoach
                .Where(p => p.Id == proposalId &&
                            p.ConversacionId == conversationId &&
                            p.UsuarioId == userId &&
                            p.Estado == EstadoPropuestaConversacionCoach.Confirmando &&
                            p.ConfirmacionAttemptId == expectedAttemptId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(p => p.Estado, EstadoPropuestaConversacionCoach.PendienteConfirmacion)
                        .SetProperty(p => p.ConfirmacionAttemptId, (Guid?)null)
                        .SetProperty(p => p.ConfirmandoExpiraUtc, (DateTime?)null)
                        .SetProperty(p => p.UltimoCodigoError, TruncateSafe(safeErrorCode, 100))
                        .SetProperty(p => p.UltimoMensajeErrorSeguro, TruncateSafe(safeErrorMessage, 500))
                        .SetProperty(p => p.ActualizadoEnUtc, nowUtc),
                    cancellationToken);

            _context.ChangeTracker.Clear();
            return updated == 0 ? null : await GetByIdAsync(userId, conversationId, proposalId, cancellationToken);
        }

        public async Task<GlobalCoachProposalRecord?> CancelPendingAsync(
            string userId,
            Guid conversationId,
            Guid proposalId,
            DateTime nowUtc,
            CancellationToken cancellationToken = default)
        {
            var updated = await _context.PropuestasConversacionCoach
                .Where(p => p.Id == proposalId &&
                            p.ConversacionId == conversationId &&
                            p.UsuarioId == userId &&
                            p.Estado == EstadoPropuestaConversacionCoach.PendienteConfirmacion)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(p => p.Estado, EstadoPropuestaConversacionCoach.Cancelada)
                        .SetProperty(p => p.ConfirmacionAttemptId, (Guid?)null)
                        .SetProperty(p => p.ConfirmandoExpiraUtc, (DateTime?)null)
                        .SetProperty(p => p.ActualizadoEnUtc, nowUtc),
                    cancellationToken);

            _context.ChangeTracker.Clear();
            return updated == 0 ? null : await GetByIdAsync(userId, conversationId, proposalId, cancellationToken);
        }

        public async Task<ReconciledProposalResource?> FindReconciledResourceAsync(
            string userId,
            TipoPropuestaConversacionCoach type,
            string externalProposalId,
            string proposalHash,
            CancellationToken cancellationToken = default)
        {
            if (type == TipoPropuestaConversacionCoach.PlanificacionRutina)
            {
                if (!Guid.TryParse(externalProposalId, out var routineProposalGuid))
                    return null;

                var routine = await _context.Rutinas
                    .AsNoTracking()
                    .Where(r => r.UsuarioId == userId && r.PlannerProposalId == routineProposalGuid)
                    .Select(r => new { r.Id, r.Activa, r.PlannerProposalHash })
                    .SingleOrDefaultAsync(cancellationToken);

                if (routine is null ||
                    !string.Equals(routine.PlannerProposalHash, proposalHash, StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                return new ReconciledProposalResource(
                    ResourceId: routine.Id,
                    ResourceKind: "routine",
                    Route: $"/routines/{routine.Id}",
                    IsActiveRoutine: routine.Activa,
                    Summary: routine.Activa
                        ? "Rutina confirmada y activada (reconciliada sin duplicar)."
                        : "Rutina confirmada (reconciliada sin duplicar).");
            }

            if (type == TipoPropuestaConversacionCoach.AdaptacionSesion)
            {
                var adaptation = await _context.SesionesAdaptacion
                    .AsNoTracking()
                    .Where(a => a.UsuarioId == userId && a.AdaptationProposalId == externalProposalId)
                    .Select(a => new { a.SesionEntrenamientoId, a.ProposalHash })
                    .SingleOrDefaultAsync(cancellationToken);

                if (adaptation is null ||
                    !string.Equals(adaptation.ProposalHash, proposalHash, StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                return new ReconciledProposalResource(
                    ResourceId: adaptation.SesionEntrenamientoId,
                    ResourceKind: "training_session",
                    Route: "/training",
                    IsActiveRoutine: null,
                    Summary: "Sesión adaptada iniciada (reconciliada sin duplicar).");
            }

            return null;
        }

        private static GlobalCoachProposalRecord Map(PropuestaConversacionCoach e) => new(
            ProposalId: e.Id,
            ConversationId: e.ConversacionId,
            TurnId: e.TurnoOrigenId,
            UserId: e.UsuarioId,
            Type: e.Tipo,
            ExternalProposalId: e.ExternalProposalId,
            ProposalHash: e.ProposalHash,
            SchemaVersion: e.SchemaVersion,
            RequestSnapshotJson: e.RequestSnapshotJson,
            ReviewablePayloadJson: e.ResumenEstructuradoJson,
            IsFeasible: e.EsFactible,
            Status: e.Estado,
            CreatedAtUtc: e.CreadoEnUtc,
            ExpiresAtUtc: e.ExpiraEnUtc,
            UpdatedAtUtc: e.ActualizadoEnUtc,
            ConfirmationAttemptId: e.ConfirmacionAttemptId,
            ConfirmationLeaseExpiresAtUtc: e.ConfirmandoExpiraUtc,
            CreatedResourceId: e.RecursoCreadoId,
            ExecutionResultJson: e.ResultadoEjecucionJson,
            LastErrorCode: e.UltimoCodigoError,
            LastSafeErrorMessage: e.UltimoMensajeErrorSeguro);

        private static string? TruncateSafe(string? value, int maxChars)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;
            var trimmed = value.Trim();
            return trimmed.Length <= maxChars ? trimmed : trimmed[..maxChars];
        }
    }
}
