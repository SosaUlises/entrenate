using Entrenate.Application.Coach.GlobalCoach.Persistence;
using Entrenate.Application.Coach.GlobalCoach.Voice;
using Entrenate.Application.Common.Exceptions;
using Entrenate.Domain.Entidades;
using Entrenate.Domain.Enums;
using Entrenate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Entrenate.Infrastructure.Coach.GlobalCoach
{
    public sealed class GlobalCoachConversationStore : IGlobalCoachConversationStore
    {
        private readonly EntrenateDbContext _context;

        public GlobalCoachConversationStore(EntrenateDbContext context)
        {
            _context = context;
        }

        public async Task<GlobalCoachConversationSummaryDto> CreateConversationAsync(
            string userId,
            DateTime nowUtc,
            CancellationToken cancellationToken = default)
        {
            var conversation = new ConversacionCoach(userId, nowUtc);
            _context.ConversacionesCoach.Add(conversation);
            await _context.SaveChangesAsync(cancellationToken);

            return MapSummary(conversation);
        }

        public async Task<GlobalCoachConversationSummaryDto?> GetConversationAsync(
            Guid conversationId,
            string userId,
            CancellationToken cancellationToken = default)
        {
            var row = await _context.ConversacionesCoach
                .AsNoTracking()
                .Where(x => x.Id == conversationId && x.UsuarioId == userId)
                .Select(c => new
                {
                    c.Id,
                    c.CreadaUtc,
                    c.UltimaActividadUtc,
                    c.UltimaSecuencia,
                    c.EstadoEstructuradoJson,
                    FirstUserMessage = _context.TurnosConversacionalesCoach
                        .Where(t => t.ConversacionId == c.Id && t.UsuarioId == userId)
                        .OrderBy(t => t.Secuencia)
                        .Select(t => t.MensajeUsuario)
                        .FirstOrDefault()
                })
                .FirstOrDefaultAsync(cancellationToken);

            return row is null
                ? null
                : new GlobalCoachConversationSummaryDto(
                    ConversationId: row.Id,
                    CreatedAtUtc: row.CreadaUtc,
                    LastActivityAtUtc: row.UltimaActividadUtc,
                    LastSequence: row.UltimaSecuencia,
                    StructuredState: GlobalCoachStructuredState.DeserializeSafe(row.EstadoEstructuradoJson),
                    FirstUserMessage: GlobalCoachConversationCursor.FormatFirstUserMessagePreview(row.FirstUserMessage));
        }

        public async Task<IReadOnlyList<GlobalCoachConversationSummaryDto>> ListConversationsAsync(
            string userId,
            int maxCount,
            CancellationToken cancellationToken = default)
        {
            var page = await ListConversationsPageAsync(
                userId,
                maxCount,
                cursorLastActivityUtc: null,
                cursorConversationId: null,
                cancellationToken);
            return page.Items;
        }

        public async Task<GlobalCoachConversationPageDto> ListConversationsPageAsync(
            string userId,
            int pageSize,
            DateTime? cursorLastActivityUtc,
            Guid? cursorConversationId,
            CancellationToken cancellationToken = default)
        {
            var boundedPageSize = Math.Max(1, pageSize);

            var query = _context.ConversacionesCoach
                .AsNoTracking()
                .Where(x => x.UsuarioId == userId);

            if (cursorLastActivityUtc.HasValue && cursorConversationId.HasValue)
            {
                var cUtc = cursorLastActivityUtc.Value;
                var cId = cursorConversationId.Value;
                query = query.Where(x =>
                    x.UltimaActividadUtc < cUtc ||
                    (x.UltimaActividadUtc == cUtc && x.Id.CompareTo(cId) < 0));
            }

            var rows = await query
                .OrderByDescending(x => x.UltimaActividadUtc)
                .ThenByDescending(x => x.Id)
                .Take(boundedPageSize + 1)
                .Select(c => new
                {
                    c.Id,
                    c.CreadaUtc,
                    c.UltimaActividadUtc,
                    c.UltimaSecuencia,
                    c.EstadoEstructuradoJson,
                    FirstUserMessage = _context.TurnosConversacionalesCoach
                        .Where(t => t.ConversacionId == c.Id && t.UsuarioId == userId)
                        .OrderBy(t => t.Secuencia)
                        .Select(t => t.MensajeUsuario)
                        .FirstOrDefault()
                })
                .ToListAsync(cancellationToken);

            var hasMore = rows.Count > boundedPageSize;
            var items = rows
                .Take(boundedPageSize)
                .Select(r => new GlobalCoachConversationSummaryDto(
                    ConversationId: r.Id,
                    CreatedAtUtc: r.CreadaUtc,
                    LastActivityAtUtc: r.UltimaActividadUtc,
                    LastSequence: r.UltimaSecuencia,
                    StructuredState: GlobalCoachStructuredState.DeserializeSafe(r.EstadoEstructuradoJson),
                    FirstUserMessage: GlobalCoachConversationCursor.FormatFirstUserMessagePreview(r.FirstUserMessage)))
                .ToArray();

            string? nextCursor = null;
            if (hasMore && items.Length > 0)
            {
                var last = items[^1];
                nextCursor = GlobalCoachConversationCursor.Encode(
                    last.LastActivityAtUtc,
                    last.ConversationId);
            }

            return new GlobalCoachConversationPageDto(
                Items: items,
                HasMore: hasMore,
                NextCursor: nextCursor);
        }

        public async Task<GlobalCoachTurnPageDto?> GetTurnsPageAsync(
            Guid conversationId,
            string userId,
            int pageSize,
            int? beforeSequence,
            CancellationToken cancellationToken = default)
        {
            var exists = await _context.ConversacionesCoach
                .AsNoTracking()
                .AnyAsync(
                    x => x.Id == conversationId && x.UsuarioId == userId,
                    cancellationToken);

            if (!exists)
                return null;

            var query = _context.TurnosConversacionalesCoach
                .AsNoTracking()
                .Where(x => x.ConversacionId == conversationId && x.UsuarioId == userId);

            if (beforeSequence.HasValue)
                query = query.Where(x => x.Secuencia < beforeSequence.Value);

            var rows = await query
                .OrderByDescending(x => x.Secuencia)
                .Take(pageSize + 1)
                .ToListAsync(cancellationToken);

            var hasMore = rows.Count > pageSize;
            var pageItems = rows
                .Take(pageSize)
                .OrderBy(x => x.Secuencia)
                .Select(MapTurn)
                .ToArray();

            int? nextBefore = hasMore && pageItems.Length > 0
                ? pageItems[0].Sequence
                : null;

            return new GlobalCoachTurnPageDto(
                ConversationId: conversationId,
                Turns: pageItems,
                HasMore: hasMore,
                NextBeforeSequence: nextBefore);
        }

        public async Task<GlobalCoachContextWindowDto?> GetRecentContextWindowAsync(
            Guid conversationId,
            string userId,
            int maxTurns,
            CancellationToken cancellationToken = default)
        {
            var conversation = await _context.ConversacionesCoach
                .AsNoTracking()
                .Where(x => x.Id == conversationId && x.UsuarioId == userId)
                .Select(x => new { x.Id, x.EstadoEstructuradoJson })
                .FirstOrDefaultAsync(cancellationToken);

            if (conversation is null)
                return null;

            var recentCompleted = await _context.TurnosConversacionalesCoach
                .AsNoTracking()
                .Where(x =>
                    x.ConversacionId == conversationId &&
                    x.UsuarioId == userId &&
                    x.Estado == EstadoTurnoConversacionalCoach.Completado &&
                    x.RespuestaCoach != null &&
                    x.CompletadoUtc != null)
                .OrderByDescending(x => x.Secuencia)
                .Take(Math.Max(1, maxTurns))
                .Select(x => new GlobalCoachContextWindowTurnDto(
                    x.Secuencia,
                    x.MensajeUsuario,
                    x.RespuestaCoach!,
                    x.CompletadoUtc!.Value))
                .ToListAsync(cancellationToken);

            recentCompleted.Reverse();

            return new GlobalCoachContextWindowDto(
                ConversationId: conversation.Id,
                Turns: recentCompleted,
                StructuredState: GlobalCoachStructuredState.DeserializeSafe(
                    conversation.EstadoEstructuradoJson));
        }

        public async Task<BeginGlobalCoachTurnResult> BeginTurnAsync(
            Guid conversationId,
            string userId,
            string clientTurnId,
            string normalizedUserMessage,
            DateTime nowUtc,
            TimeSpan processingLease,
            CancellationToken cancellationToken = default)
        {
            var leaseExpiryUtc = nowUtc.Add(processingLease);
            _context.ChangeTracker.Clear();

            await using var tx = await _context.Database
                .BeginTransactionAsync(cancellationToken);

            try
            {
                // Acquire row-level lock on the single conversation (parent -> child lock order)
                // so concurrent BeginTurnAsync calls on the same conversation cannot interleave
                // READ COMMITTED snapshots between idempotency lookup, active-turn check, and insert.
                var conversation = await LockConversationForUpdateAsync(
                    conversationId,
                    userId,
                    cancellationToken);

                if (conversation is null)
                {
                    await tx.RollbackAsync(cancellationToken);
                    return new BeginGlobalCoachTurnResult(
                        BeginGlobalCoachTurnOutcome.ConversationNotFound,
                        null,
                        null);
                }

                // 1. Check idempotency by (ConversacionId, ClientTurnId)
                var existing = await _context.TurnosConversacionalesCoach
                    .FirstOrDefaultAsync(
                        x => x.ConversacionId == conversationId &&
                             x.ClientTurnId == clientTurnId,
                        cancellationToken);

                if (existing is not null)
                {
                    var existingOutcome = ClassifyExistingTurn(
                        existing,
                        conversation.UltimaSecuencia,
                        normalizedUserMessage,
                        nowUtc);

                    if (existingOutcome is not null)
                    {
                        await tx.RollbackAsync(cancellationToken);
                        return existingOutcome;
                    }

                    // Failed turn retry or expired/abandoned processing takeover
                    if (existing.Estado == EstadoTurnoConversacionalCoach.Fallido)
                    {
                        var blockingOther = await ResolveActiveProcessingTurnAsync(
                            conversationId,
                            existing.Id,
                            nowUtc,
                            cancellationToken);
                        if (blockingOther is not null)
                        {
                            await tx.RollbackAsync(cancellationToken);
                            return new BeginGlobalCoachTurnResult(
                                BeginGlobalCoachTurnOutcome.ConversationBusy,
                                MapTurn(blockingOther),
                                null);
                        }
                    }

                    var retryAttemptId = Guid.NewGuid();
                    existing.Reintentar(retryAttemptId, nowUtc, leaseExpiryUtc);
                    conversation.RegistrarActividad(nowUtc);

                    await _context.SaveChangesAsync(cancellationToken);
                    await tx.CommitAsync(cancellationToken);

                    return new BeginGlobalCoachTurnResult(
                        BeginGlobalCoachTurnOutcome.Reserved,
                        MapTurn(existing),
                        retryAttemptId);
                }

                // 2. Ensure no other unexpired turn is currently processing in this conversation
                var activeOther = await ResolveActiveProcessingTurnAsync(
                    conversationId,
                    excludeTurnId: null,
                    nowUtc,
                    cancellationToken);

                if (activeOther is not null)
                {
                    await tx.RollbackAsync(cancellationToken);

                    // Defense-in-depth: never misclassify the same ClientTurnId as ConversationBusy.
                    if (string.Equals(activeOther.ClientTurnId, clientTurnId, StringComparison.Ordinal))
                    {
                        return ClassifyExistingTurn(
                                   activeOther,
                                   conversation.UltimaSecuencia,
                                   normalizedUserMessage,
                                   nowUtc)
                               ?? new BeginGlobalCoachTurnResult(
                                   BeginGlobalCoachTurnOutcome.AlreadyProcessing,
                                   MapTurn(activeOther),
                                   null);
                    }

                    return new BeginGlobalCoachTurnResult(
                        BeginGlobalCoachTurnOutcome.ConversationBusy,
                        MapTurn(activeOther),
                        null);
                }

                // 3. Reserve new turn atomically
                var attemptId = Guid.NewGuid();
                var newTurn = conversation.ReservarNuevoTurno(
                    clientTurnId,
                    normalizedUserMessage,
                    attemptId,
                    nowUtc,
                    leaseExpiryUtc);

                _context.TurnosConversacionalesCoach.Add(newTurn);
                await _context.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);

                return new BeginGlobalCoachTurnResult(
                    BeginGlobalCoachTurnOutcome.Reserved,
                    MapTurn(newTurn),
                    attemptId);
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync(cancellationToken);
                _context.ChangeTracker.Clear();
                return await ClassifyRaceOutcomeAsync(
                    conversationId,
                    userId,
                    clientTurnId,
                    normalizedUserMessage,
                    nowUtc,
                    constraintName: null,
                    cancellationToken);
            }
            catch (DbUpdateException ex) when (TryGetUniqueConstraintName(ex, out var constraintName))
            {
                await tx.RollbackAsync(cancellationToken);
                _context.ChangeTracker.Clear();
                return await ClassifyRaceOutcomeAsync(
                    conversationId,
                    userId,
                    clientTurnId,
                    normalizedUserMessage,
                    nowUtc,
                    constraintName,
                    cancellationToken);
            }
        }

        public async Task<CompleteGlobalCoachTurnResult> CompleteTurnAsync(
            Guid conversationId,
            string userId,
            Guid turnId,
            Guid attemptId,
            string coachResponse,
            string? structuredStateJson,
            int structuredStateVersion,
            bool updateStructuredState,
            DateTime nowUtc,
            string? structuredPayloadJson = null,
            GlobalCoachPendingProposalCommit? pendingProposal = null,
            CancellationToken cancellationToken = default)
        {
            await using var tx = await _context.Database
                .BeginTransactionAsync(cancellationToken);

            // Consistent parent -> child lock order prevents AB-BA deadlocks with BeginTurnAsync.
            var lockedConversation = await LockConversationForUpdateAsync(
                conversationId,
                userId,
                cancellationToken);

            if (lockedConversation is null)
            {
                await tx.RollbackAsync(cancellationToken);
                return new CompleteGlobalCoachTurnResult(
                    CompleteGlobalCoachTurnOutcome.ConversationNotFound,
                    null);
            }

            // Conditional atomic update: only succeeds if conversation still exists,
            // belongs to userId, turn is still Procesando, and AttemptId matches.
            var affected = await _context.TurnosConversacionalesCoach
                .Where(x =>
                    x.Id == turnId &&
                    x.ConversacionId == conversationId &&
                    x.UsuarioId == userId &&
                    x.Estado == EstadoTurnoConversacionalCoach.Procesando &&
                    x.AttemptId == attemptId &&
                    x.Conversacion.UsuarioId == userId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(x => x.RespuestaCoach, coachResponse)
                        .SetProperty(x => x.PayloadEstructuradoJson, structuredPayloadJson)
                        .SetProperty(x => x.Estado, EstadoTurnoConversacionalCoach.Completado)
                        .SetProperty(x => x.ProcesandoExpiraUtc, (DateTime?)null)
                        .SetProperty(x => x.CodigoError, (string?)null)
                        .SetProperty(x => x.MensajeErrorSeguro, (string?)null)
                        .SetProperty(x => x.CompletadoUtc, nowUtc)
                        .SetProperty(x => x.ActualizadoUtc, nowUtc),
                    cancellationToken);

            if (affected == 0)
            {
                await tx.RollbackAsync(cancellationToken);
                var outcome = await DiagnoseConditionalFailureAsync(
                    conversationId,
                    userId,
                    turnId,
                    cancellationToken);
                return new CompleteGlobalCoachTurnResult(
                    outcome == ConditionalFailureKind.ConversationNotFound
                        ? CompleteGlobalCoachTurnOutcome.ConversationNotFound
                        : outcome == ConditionalFailureKind.TurnNotFound
                            ? CompleteGlobalCoachTurnOutcome.TurnNotFound
                            : CompleteGlobalCoachTurnOutcome.StaleAttempt,
                    null);
            }

            if (pendingProposal is not null)
            {
                var hasInFlight = await _context.PropuestasConversacionCoach
                    .AsNoTracking()
                    .AnyAsync(
                        p => p.ConversacionId == conversationId &&
                             p.UsuarioId == userId &&
                             (p.Estado == EstadoPropuestaConversacionCoach.Confirmando ||
                              p.Estado == EstadoPropuestaConversacionCoach.ResultadoIncierto),
                        cancellationToken);

                if (hasInFlight)
                {
                    await tx.RollbackAsync(cancellationToken);
                    throw new ConflictException(
                        "Hay una propuesta en confirmación o pendiente de reconciliación en esta conversación. Esperá a que finalice antes de generar otra.");
                }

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

                var proposalEntity = new PropuestaConversacionCoach(
                    conversacionId: conversationId,
                    turnoOrigenId: turnId,
                    usuarioId: userId,
                    tipo: pendingProposal.Type,
                    externalProposalId: pendingProposal.ExternalProposalId,
                    proposalHash: pendingProposal.ProposalHash,
                    schemaVersion: pendingProposal.SchemaVersion,
                    requestSnapshotJson: pendingProposal.RequestSnapshotJson,
                    resumenEstructuradoJson: pendingProposal.ReviewablePayloadJson,
                    esFactible: pendingProposal.IsFeasible,
                    creadoEnUtc: nowUtc,
                    expiraEnUtc: pendingProposal.ExpiresAtUtc,
                    id: pendingProposal.ProposalId);

                _context.PropuestasConversacionCoach.Add(proposalEntity);
                await _context.SaveChangesAsync(cancellationToken);
            }

            if (updateStructuredState)
            {
                await _context.ConversacionesCoach
                    .Where(x => x.Id == conversationId && x.UsuarioId == userId)
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(x => x.UltimaActividadUtc, nowUtc)
                            .SetProperty(x => x.EstadoEstructuradoJson, structuredStateJson)
                            .SetProperty(x => x.VersionEstadoEstructurado, structuredStateVersion),
                        cancellationToken);
            }
            else
            {
                await _context.ConversacionesCoach
                    .Where(x => x.Id == conversationId && x.UsuarioId == userId)
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(x => x.UltimaActividadUtc, nowUtc),
                        cancellationToken);
            }

            await tx.CommitAsync(cancellationToken);
            _context.ChangeTracker.Clear();

            var completed = await _context.TurnosConversacionalesCoach
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Id == turnId && x.UsuarioId == userId,
                    cancellationToken);

            return new CompleteGlobalCoachTurnResult(
                CompleteGlobalCoachTurnOutcome.Completed,
                completed is null ? null : MapTurn(completed));
        }

        public async Task<FailGlobalCoachTurnResult> FailTurnAsync(
            Guid conversationId,
            string userId,
            Guid turnId,
            Guid attemptId,
            string safeErrorCode,
            string safeErrorMessage,
            DateTime nowUtc,
            CancellationToken cancellationToken = default)
        {
            var affected = await _context.TurnosConversacionalesCoach
                .Where(x =>
                    x.Id == turnId &&
                    x.ConversacionId == conversationId &&
                    x.UsuarioId == userId &&
                    x.Estado == EstadoTurnoConversacionalCoach.Procesando &&
                    x.AttemptId == attemptId &&
                    x.Conversacion.UsuarioId == userId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(x => x.Estado, EstadoTurnoConversacionalCoach.Fallido)
                        .SetProperty(x => x.ProcesandoExpiraUtc, (DateTime?)null)
                        .SetProperty(x => x.CodigoError, safeErrorCode)
                        .SetProperty(x => x.MensajeErrorSeguro, safeErrorMessage)
                        .SetProperty(x => x.ActualizadoUtc, nowUtc),
                    cancellationToken);

            if (affected == 0)
            {
                var outcome = await DiagnoseConditionalFailureAsync(
                    conversationId,
                    userId,
                    turnId,
                    cancellationToken);
                return new FailGlobalCoachTurnResult(
                    outcome == ConditionalFailureKind.ConversationNotFound
                        ? FailGlobalCoachTurnOutcome.ConversationNotFound
                        : outcome == ConditionalFailureKind.TurnNotFound
                            ? FailGlobalCoachTurnOutcome.TurnNotFound
                            : FailGlobalCoachTurnOutcome.StaleAttempt,
                    null);
            }

            _context.ChangeTracker.Clear();

            var failed = await _context.TurnosConversacionalesCoach
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Id == turnId && x.UsuarioId == userId,
                    cancellationToken);

            return new FailGlobalCoachTurnResult(
                FailGlobalCoachTurnOutcome.Failed,
                failed is null ? null : MapTurn(failed));
        }

        public async Task<bool> DeleteConversationAsync(
            Guid conversationId,
            string userId,
            CancellationToken cancellationToken = default)
        {
            var hasUncertainOrConfirming = await _context.PropuestasConversacionCoach
                .AsNoTracking()
                .AnyAsync(
                    p => p.ConversacionId == conversationId &&
                         p.UsuarioId == userId &&
                         (p.Estado == EstadoPropuestaConversacionCoach.Confirmando ||
                          p.Estado == EstadoPropuestaConversacionCoach.ResultadoIncierto),
                    cancellationToken);

            if (hasUncertainOrConfirming)
            {
                throw new ConflictException(
                    "No se puede eliminar la conversación mientras exista una propuesta en confirmación o pendiente de reconciliación.");
            }

            var deleted = await _context.ConversacionesCoach
                .Where(x => x.Id == conversationId && x.UsuarioId == userId)
                .ExecuteDeleteAsync(cancellationToken);

            _context.ChangeTracker.Clear();
            return deleted > 0;
        }

        public async Task<PurgeExpiredConversationsResult> PurgeExpiredConversationsAsync(
            DateTime cutoffUtc,
            int batchSize = 100,
            CancellationToken cancellationToken = default)
        {
            var effectiveBatch = Math.Clamp(batchSize, 1, 1000);

            // Count expired conversations deferred because of an in-flight or uncertain proposal
            var deferredCount = await _context.ConversacionesCoach
                .AsNoTracking()
                .Where(x => x.UltimaActividadUtc < cutoffUtc &&
                            _context.PropuestasConversacionCoach.Any(p =>
                                p.ConversacionId == x.Id &&
                                (p.Estado == EstadoPropuestaConversacionCoach.Confirmando ||
                                 p.Estado == EstadoPropuestaConversacionCoach.ResultadoIncierto)))
                .CountAsync(cancellationToken);

            // Bounded batch deletion: never delete conversations needing proposal reconciliation
            var eligibleIds = await _context.ConversacionesCoach
                .AsNoTracking()
                .Where(x => x.UltimaActividadUtc < cutoffUtc &&
                            !_context.PropuestasConversacionCoach.Any(p =>
                                p.ConversacionId == x.Id &&
                                (p.Estado == EstadoPropuestaConversacionCoach.Confirmando ||
                                 p.Estado == EstadoPropuestaConversacionCoach.ResultadoIncierto)))
                .OrderBy(x => x.UltimaActividadUtc)
                .Take(effectiveBatch)
                .Select(x => x.Id)
                .ToListAsync(cancellationToken);

            var deleted = 0;
            if (eligibleIds.Count > 0)
            {
                deleted = await _context.ConversacionesCoach
                    .Where(x => eligibleIds.Contains(x.Id) &&
                                !_context.PropuestasConversacionCoach.Any(p =>
                                    p.ConversacionId == x.Id &&
                                    (p.Estado == EstadoPropuestaConversacionCoach.Confirmando ||
                                     p.Estado == EstadoPropuestaConversacionCoach.ResultadoIncierto)))
                    .ExecuteDeleteAsync(cancellationToken);
            }

            _context.ChangeTracker.Clear();
            return new PurgeExpiredConversationsResult(deleted, cutoffUtc, deferredCount);
        }

        private async Task<TurnoConversacionalCoach?> ResolveActiveProcessingTurnAsync(
            Guid conversationId,
            Guid? excludeTurnId,
            DateTime nowUtc,
            CancellationToken cancellationToken)
        {
            var active = await _context.TurnosConversacionalesCoach
                .FirstOrDefaultAsync(
                    x => x.ConversacionId == conversationId &&
                         x.Estado == EstadoTurnoConversacionalCoach.Procesando &&
                         (!excludeTurnId.HasValue || x.Id != excludeTurnId.Value),
                    cancellationToken);

            if (active is null)
                return null;

            if (!active.EstaProcesandoExpirado(nowUtc))
                return active;

            // Abandoned processing lease expired: release the partial unique index slot.
            active.MarcarAbandonado(nowUtc);
            await _context.SaveChangesAsync(cancellationToken);
            return null;
        }

        private async Task<ConversacionCoach?> LockConversationForUpdateAsync(
            Guid conversationId,
            string userId,
            CancellationToken cancellationToken)
        {
            if (_context.Database.IsNpgsql())
            {
                var lockedId = await _context.Database
                    .SqlQuery<Guid>(
                        $"""
                        SELECT "Id" AS "Value"
                        FROM "ConversacionesCoach"
                        WHERE "Id" = {conversationId} AND "UsuarioId" = {userId}
                        FOR UPDATE
                        """)
                    .FirstOrDefaultAsync(cancellationToken);

                if (lockedId == Guid.Empty)
                    return null;
            }

            return await _context.ConversacionesCoach
                .FirstOrDefaultAsync(
                    x => x.Id == conversationId && x.UsuarioId == userId,
                    cancellationToken);
        }

        private static BeginGlobalCoachTurnResult? ClassifyExistingTurn(
            TurnoConversacionalCoach existing,
            int conversationLastSequence,
            string normalizedUserMessage,
            DateTime nowUtc)
        {
            if (!string.Equals(existing.MensajeUsuario, normalizedUserMessage, StringComparison.Ordinal))
            {
                return new BeginGlobalCoachTurnResult(
                    BeginGlobalCoachTurnOutcome.IdempotencyConflict,
                    MapTurn(existing),
                    null);
            }

            if (existing.Estado == EstadoTurnoConversacionalCoach.Completado)
            {
                return new BeginGlobalCoachTurnResult(
                    BeginGlobalCoachTurnOutcome.ReplayedCompleted,
                    MapTurn(existing),
                    null);
            }

            if (existing.Estado == EstadoTurnoConversacionalCoach.Procesando &&
                !existing.EstaProcesandoExpirado(nowUtc))
            {
                return new BeginGlobalCoachTurnResult(
                    BeginGlobalCoachTurnOutcome.AlreadyProcessing,
                    MapTurn(existing),
                    null);
            }

            // Do not allow retrying an older failed/expired turn once a newer turn exists.
            // Prevents temporal incoherence and overwriting fresher conversational state.
            if (existing.Secuencia < conversationLastSequence)
            {
                return new BeginGlobalCoachTurnResult(
                    BeginGlobalCoachTurnOutcome.SupersededTurn,
                    MapTurn(existing),
                    null);
            }

            return null;
        }

        private async Task<BeginGlobalCoachTurnResult> ClassifyRaceOutcomeAsync(
            Guid conversationId,
            string userId,
            string clientTurnId,
            string normalizedUserMessage,
            DateTime nowUtc,
            string? constraintName,
            CancellationToken cancellationToken)
        {
            var conversation = await _context.ConversacionesCoach
                .AsNoTracking()
                .Where(x => x.Id == conversationId && x.UsuarioId == userId)
                .Select(x => new { x.Id, x.UltimaSecuencia })
                .FirstOrDefaultAsync(cancellationToken);

            if (conversation is null)
            {
                return new BeginGlobalCoachTurnResult(
                    BeginGlobalCoachTurnOutcome.ConversationNotFound,
                    null,
                    null);
            }

            var existing = await _context.TurnosConversacionalesCoach
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.ConversacionId == conversationId &&
                         x.UsuarioId == userId &&
                         x.ClientTurnId == clientTurnId,
                    cancellationToken);

            if (existing is not null)
            {
                var classified = ClassifyExistingTurn(
                    existing,
                    conversation.UltimaSecuencia,
                    normalizedUserMessage,
                    nowUtc);

                if (classified is not null)
                    return classified;

                // Existing turn is Fallido or expired (not superseded) after a collision:
                // check whether another unexpired turn is currently processing.
                var blocking = await _context.TurnosConversacionalesCoach
                    .AsNoTracking()
                    .FirstOrDefaultAsync(
                        x => x.ConversacionId == conversationId &&
                             x.UsuarioId == userId &&
                             x.Id != existing.Id &&
                             x.Estado == EstadoTurnoConversacionalCoach.Procesando,
                        cancellationToken);

                return new BeginGlobalCoachTurnResult(
                    BeginGlobalCoachTurnOutcome.ConversationBusy,
                    blocking is null ? MapTurn(existing) : MapTurn(blocking),
                    null);
            }

            var active = await _context.TurnosConversacionalesCoach
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.ConversacionId == conversationId &&
                         x.UsuarioId == userId &&
                         x.Estado == EstadoTurnoConversacionalCoach.Procesando,
                    cancellationToken);

            if (active is not null &&
                string.Equals(active.ClientTurnId, clientTurnId, StringComparison.Ordinal))
            {
                return ClassifyExistingTurn(
                           active,
                           conversation.UltimaSecuencia,
                           normalizedUserMessage,
                           nowUtc)
                       ?? new BeginGlobalCoachTurnResult(
                           BeginGlobalCoachTurnOutcome.AlreadyProcessing,
                           MapTurn(active),
                           null);
            }

            // Constraint UX_TurnosConversacionalesCoach_ConversacionId_Procesando or Secuencia
            // or xmin collision when another ClientTurnId won the turn slot.
            _ = constraintName;
            return new BeginGlobalCoachTurnResult(
                BeginGlobalCoachTurnOutcome.ConversationBusy,
                active is null ? null : MapTurn(active),
                null);
        }

        private async Task<ConditionalFailureKind> DiagnoseConditionalFailureAsync(
            Guid conversationId,
            string userId,
            Guid turnId,
            CancellationToken cancellationToken)
        {
            var conversationExists = await _context.ConversacionesCoach
                .AsNoTracking()
                .AnyAsync(x => x.Id == conversationId && x.UsuarioId == userId, cancellationToken);
            if (!conversationExists)
                return ConditionalFailureKind.ConversationNotFound;

            var turnExists = await _context.TurnosConversacionalesCoach
                .AsNoTracking()
                .AnyAsync(
                    x => x.Id == turnId &&
                         x.ConversacionId == conversationId &&
                         x.UsuarioId == userId,
                    cancellationToken);

            return turnExists
                ? ConditionalFailureKind.StaleAttempt
                : ConditionalFailureKind.TurnNotFound;
        }

        private static bool TryGetUniqueConstraintName(
            DbUpdateException exception,
            out string? constraintName)
        {
            if (exception.InnerException is PostgresException pg &&
                pg.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                constraintName = pg.ConstraintName;
                return true;
            }

            constraintName = null;
            return false;
        }

        public async Task<GlobalCoachSpeakableTurnDto?> GetTurnForSpeechAsync(
            Guid conversationId,
            Guid turnId,
            string userId,
            CancellationToken cancellationToken = default)
        {
            return await _context.TurnosConversacionalesCoach
                .AsNoTracking()
                .Where(x =>
                    x.Id == turnId &&
                    x.ConversacionId == conversationId &&
                    x.UsuarioId == userId &&
                    x.Conversacion.UsuarioId == userId)
                .Select(x => new GlobalCoachSpeakableTurnDto(
                    x.ConversacionId,
                    x.Id,
                    x.Estado,
                    x.RespuestaCoach))
                .FirstOrDefaultAsync(cancellationToken);
        }

        private static GlobalCoachConversationSummaryDto MapSummary(ConversacionCoach c)
            => new(
                ConversationId: c.Id,
                CreatedAtUtc: c.CreadaUtc,
                LastActivityAtUtc: c.UltimaActividadUtc,
                LastSequence: c.UltimaSecuencia,
                StructuredState: GlobalCoachStructuredState.DeserializeSafe(c.EstadoEstructuradoJson));

        private static GlobalCoachTurnDto MapTurn(TurnoConversacionalCoach t)
            => new(
                TurnId: t.Id,
                ConversationId: t.ConversacionId,
                ClientTurnId: t.ClientTurnId,
                Sequence: t.Secuencia,
                UserMessage: t.MensajeUsuario,
                CoachResponse: t.RespuestaCoach,
                Status: t.Estado,
                ActiveAttemptId: t.Estado == EstadoTurnoConversacionalCoach.Procesando
                    ? t.AttemptId
                    : null,
                ErrorCode: t.CodigoError,
                SafeErrorMessage: t.MensajeErrorSeguro,
                CreatedAtUtc: t.CreadoUtc,
                CompletedAtUtc: t.CompletadoUtc,
                StructuredPayloadJson: t.PayloadEstructuradoJson);

        private enum ConditionalFailureKind
        {
            ConversationNotFound,
            TurnNotFound,
            StaleAttempt
        }
    }
}
