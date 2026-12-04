using Entrenate.Domain.Enums;

namespace Entrenate.Domain.Entidades
{
    public class PropuestaConversacionCoach
    {
        public Guid Id { get; private set; }

        public Guid ConversacionId { get; private set; }

        public Guid TurnoOrigenId { get; private set; }

        public string UsuarioId { get; private set; } = string.Empty;

        public TipoPropuestaConversacionCoach Tipo { get; private set; }

        public string ExternalProposalId { get; private set; } = string.Empty;

        public string ProposalHash { get; private set; } = string.Empty;

        public int SchemaVersion { get; private set; }

        public string RequestSnapshotJson { get; private set; } = string.Empty;

        public string ResumenEstructuradoJson { get; private set; } = string.Empty;

        public bool EsFactible { get; private set; }

        public EstadoPropuestaConversacionCoach Estado { get; private set; }

        public DateTime CreadoEnUtc { get; private set; }

        public DateTime ExpiraEnUtc { get; private set; }

        public DateTime ActualizadoEnUtc { get; private set; }

        public Guid? ConfirmacionAttemptId { get; private set; }

        public DateTime? ConfirmandoExpiraUtc { get; private set; }

        public Guid? RecursoCreadoId { get; private set; }

        public string? ResultadoEjecucionJson { get; private set; }

        public string? UltimoCodigoError { get; private set; }

        public string? UltimoMensajeErrorSeguro { get; private set; }

        public uint RowVersion { get; private set; }

        public ConversacionCoach Conversacion { get; private set; } = null!;

        public TurnoConversacionalCoach TurnoOrigen { get; private set; } = null!;

        private PropuestaConversacionCoach()
        {
        }

        public PropuestaConversacionCoach(
            Guid conversacionId,
            Guid turnoOrigenId,
            string usuarioId,
            TipoPropuestaConversacionCoach tipo,
            string externalProposalId,
            string proposalHash,
            int schemaVersion,
            string requestSnapshotJson,
            string resumenEstructuradoJson,
            bool esFactible,
            DateTime creadoEnUtc,
            DateTime expiraEnUtc,
            Guid? id = null)
        {
            if (conversacionId == Guid.Empty)
                throw new ArgumentException("La conversación es obligatoria.", nameof(conversacionId));
            if (turnoOrigenId == Guid.Empty)
                throw new ArgumentException("El turno de origen es obligatorio.", nameof(turnoOrigenId));
            if (string.IsNullOrWhiteSpace(usuarioId))
                throw new ArgumentException("El usuario propietario es obligatorio.", nameof(usuarioId));
            if (string.IsNullOrWhiteSpace(externalProposalId))
                throw new ArgumentException("El identificador de propuesta es obligatorio.", nameof(externalProposalId));
            if (string.IsNullOrWhiteSpace(proposalHash))
                throw new ArgumentException("El hash de propuesta es obligatorio.", nameof(proposalHash));
            if (string.IsNullOrWhiteSpace(requestSnapshotJson))
                throw new ArgumentException("El snapshot de solicitud es obligatorio.", nameof(requestSnapshotJson));
            if (string.IsNullOrWhiteSpace(resumenEstructuradoJson))
                throw new ArgumentException("El contenido revisable es obligatorio.", nameof(resumenEstructuradoJson));
            if (expiraEnUtc <= creadoEnUtc)
                throw new ArgumentException("La expiración debe ser posterior a la creación.", nameof(expiraEnUtc));

            Id = id.HasValue && id.Value != Guid.Empty ? id.Value : Guid.NewGuid();
            ConversacionId = conversacionId;
            TurnoOrigenId = turnoOrigenId;
            UsuarioId = usuarioId.Trim();
            Tipo = tipo;
            ExternalProposalId = externalProposalId.Trim();
            ProposalHash = proposalHash.Trim();
            SchemaVersion = schemaVersion;
            RequestSnapshotJson = requestSnapshotJson;
            ResumenEstructuradoJson = resumenEstructuradoJson;
            EsFactible = esFactible;
            Estado = EstadoPropuestaConversacionCoach.PendienteConfirmacion;
            CreadoEnUtc = creadoEnUtc;
            ExpiraEnUtc = expiraEnUtc;
            ActualizadoEnUtc = creadoEnUtc;
        }

        public void ReservarConfirmacion(Guid attemptId, DateTime nowUtc, DateTime leaseExpiryUtc)
        {
            if (attemptId == Guid.Empty)
                throw new ArgumentException("AttemptId inválido.", nameof(attemptId));

            Estado = EstadoPropuestaConversacionCoach.Confirmando;
            ConfirmacionAttemptId = attemptId;
            ConfirmandoExpiraUtc = leaseExpiryUtc;
            UltimoCodigoError = null;
            UltimoMensajeErrorSeguro = null;
            ActualizadoEnUtc = nowUtc;
        }

        public void MarcarEjecutada(Guid recursoCreadoId, string resultadoEjecucionJson, DateTime nowUtc)
        {
            if (recursoCreadoId == Guid.Empty)
                throw new ArgumentException("RecursoCreadoId inválido.", nameof(recursoCreadoId));

            Estado = EstadoPropuestaConversacionCoach.Ejecutada;
            RecursoCreadoId = recursoCreadoId;
            ResultadoEjecucionJson = resultadoEjecucionJson;
            ConfirmacionAttemptId = null;
            ConfirmandoExpiraUtc = null;
            UltimoCodigoError = null;
            UltimoMensajeErrorSeguro = null;
            ActualizadoEnUtc = nowUtc;
        }

        public void MarcarCancelada(DateTime nowUtc)
        {
            Estado = EstadoPropuestaConversacionCoach.Cancelada;
            ConfirmacionAttemptId = null;
            ConfirmandoExpiraUtc = null;
            ActualizadoEnUtc = nowUtc;
        }

        public void MarcarReemplazada(DateTime nowUtc)
        {
            Estado = EstadoPropuestaConversacionCoach.Reemplazada;
            ConfirmacionAttemptId = null;
            ConfirmandoExpiraUtc = null;
            ActualizadoEnUtc = nowUtc;
        }

        public void MarcarDesactualizada(string? safeErrorMessage, DateTime nowUtc)
        {
            Estado = EstadoPropuestaConversacionCoach.Desactualizada;
            ConfirmacionAttemptId = null;
            ConfirmandoExpiraUtc = null;
            UltimoCodigoError = "ProposalStale";
            UltimoMensajeErrorSeguro = safeErrorMessage;
            ActualizadoEnUtc = nowUtc;
        }

        public void MarcarExpirada(DateTime nowUtc)
        {
            Estado = EstadoPropuestaConversacionCoach.Expirada;
            ConfirmacionAttemptId = null;
            ConfirmandoExpiraUtc = null;
            UltimoCodigoError = "ProposalExpired";
            UltimoMensajeErrorSeguro = "La propuesta venció y debe generarse nuevamente antes de confirmarla.";
            ActualizadoEnUtc = nowUtc;
        }

        public void MarcarResultadoIncierto(string? safeErrorCode, string? safeErrorMessage, DateTime nowUtc)
        {
            Estado = EstadoPropuestaConversacionCoach.ResultadoIncierto;
            ConfirmacionAttemptId = null;
            ConfirmandoExpiraUtc = null;
            UltimoCodigoError = safeErrorCode ?? "UncertainConfirmation";
            UltimoMensajeErrorSeguro = safeErrorMessage;
            ActualizadoEnUtc = nowUtc;
        }

        public void RestaurarPendiente(string? safeErrorCode, string? safeErrorMessage, DateTime nowUtc)
        {
            Estado = EstadoPropuestaConversacionCoach.PendienteConfirmacion;
            ConfirmacionAttemptId = null;
            ConfirmandoExpiraUtc = null;
            UltimoCodigoError = safeErrorCode;
            UltimoMensajeErrorSeguro = safeErrorMessage;
            ActualizadoEnUtc = nowUtc;
        }
    }
}
