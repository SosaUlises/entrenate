using Entrenate.Domain.Enums;

namespace Entrenate.Domain.Entidades
{
    public class TurnoConversacionalCoach
    {
        public const int MaxClientTurnIdChars = 128;
        public const int MaxMensajeUsuarioChars = 500;
        public const int MaxRespuestaCoachChars = 8000;
        public const int MaxPayloadEstructuradoChars = 8000;
        public const int MaxCodigoErrorChars = 100;
        public const int MaxMensajeErrorSeguroChars = 300;

        public Guid Id { get; private set; }

        public Guid ConversacionId { get; private set; }

        public string UsuarioId { get; private set; } = string.Empty;

        public string ClientTurnId { get; private set; } = string.Empty;

        public int Secuencia { get; private set; }

        public string MensajeUsuario { get; private set; } = string.Empty;

        public string? RespuestaCoach { get; private set; }

        public string? PayloadEstructuradoJson { get; private set; }

        public EstadoTurnoConversacionalCoach Estado { get; private set; }

        public Guid AttemptId { get; private set; }

        public DateTime? ProcesandoExpiraUtc { get; private set; }

        public string? CodigoError { get; private set; }

        public string? MensajeErrorSeguro { get; private set; }

        public DateTime CreadoUtc { get; private set; }

        public DateTime ActualizadoUtc { get; private set; }

        public DateTime? CompletadoUtc { get; private set; }

        public ConversacionCoach Conversacion { get; private set; } = null!;

        private TurnoConversacionalCoach()
        {
        }

        internal TurnoConversacionalCoach(
            Guid conversacionId,
            string usuarioId,
            string clientTurnId,
            int secuencia,
            string mensajeUsuario,
            Guid attemptId,
            DateTime ahoraUtc,
            DateTime expiraProcesamientoUtc)
        {
            if (conversacionId == Guid.Empty)
                throw new ArgumentException("La conversación es obligatoria.", nameof(conversacionId));
            if (string.IsNullOrWhiteSpace(usuarioId))
                throw new ArgumentException("El usuario es obligatorio.", nameof(usuarioId));
            if (string.IsNullOrWhiteSpace(clientTurnId) || clientTurnId.Trim().Length > MaxClientTurnIdChars)
                throw new ArgumentException("El ClientTurnId es inválido.", nameof(clientTurnId));
            if (secuencia <= 0)
                throw new ArgumentOutOfRangeException(nameof(secuencia));
            if (string.IsNullOrWhiteSpace(mensajeUsuario) || mensajeUsuario.Trim().Length > MaxMensajeUsuarioChars)
                throw new ArgumentException("El mensaje del usuario es inválido.", nameof(mensajeUsuario));
            if (attemptId == Guid.Empty)
                throw new ArgumentException("El identificador de intento es obligatorio.", nameof(attemptId));
            if (ahoraUtc.Kind != DateTimeKind.Utc || expiraProcesamientoUtc.Kind != DateTimeKind.Utc)
                throw new ArgumentException("Las fechas deben estar en UTC.");
            if (expiraProcesamientoUtc <= ahoraUtc)
                throw new ArgumentException("La expiración de procesamiento debe ser posterior al inicio.");

            Id = Guid.NewGuid();
            ConversacionId = conversacionId;
            UsuarioId = usuarioId.Trim();
            ClientTurnId = clientTurnId.Trim();
            Secuencia = secuencia;
            MensajeUsuario = mensajeUsuario.Trim();
            Estado = EstadoTurnoConversacionalCoach.Procesando;
            AttemptId = attemptId;
            ProcesandoExpiraUtc = expiraProcesamientoUtc;
            CreadoUtc = ahoraUtc;
            ActualizadoUtc = ahoraUtc;
        }

        public bool EstaProcesandoExpirado(DateTime ahoraUtc)
            => Estado == EstadoTurnoConversacionalCoach.Procesando &&
               ProcesandoExpiraUtc.HasValue &&
               ProcesandoExpiraUtc.Value <= ahoraUtc;

        public void Completar(
            Guid attemptId,
            string respuestaCoach,
            DateTime ahoraUtc)
        {
            if (Estado != EstadoTurnoConversacionalCoach.Procesando)
                throw new InvalidOperationException("Solo se puede completar un turno en procesamiento.");
            if (AttemptId != attemptId)
                throw new InvalidOperationException("El intento no coincide con la reserva activa del turno.");
            if (string.IsNullOrWhiteSpace(respuestaCoach) || respuestaCoach.Trim().Length > MaxRespuestaCoachChars)
                throw new ArgumentException("La respuesta del Coach es inválida.", nameof(respuestaCoach));
            if (ahoraUtc.Kind != DateTimeKind.Utc)
                throw new ArgumentException("La fecha debe estar en UTC.", nameof(ahoraUtc));

            RespuestaCoach = respuestaCoach.Trim();
            Estado = EstadoTurnoConversacionalCoach.Completado;
            ProcesandoExpiraUtc = null;
            CodigoError = null;
            MensajeErrorSeguro = null;
            CompletadoUtc = ahoraUtc;
            ActualizadoUtc = ahoraUtc;
        }

        public void MarcarFallido(
            Guid attemptId,
            string codigoError,
            string mensajeErrorSeguro,
            DateTime ahoraUtc)
        {
            if (Estado != EstadoTurnoConversacionalCoach.Procesando)
                throw new InvalidOperationException("Solo se puede marcar fallido un turno en procesamiento.");
            if (AttemptId != attemptId)
                throw new InvalidOperationException("El intento no coincide con la reserva activa del turno.");
            if (string.IsNullOrWhiteSpace(codigoError) || codigoError.Trim().Length > MaxCodigoErrorChars)
                throw new ArgumentException("El código de error es inválido.", nameof(codigoError));
            if (string.IsNullOrWhiteSpace(mensajeErrorSeguro) || mensajeErrorSeguro.Trim().Length > MaxMensajeErrorSeguroChars)
                throw new ArgumentException("El mensaje de error seguro es inválido.", nameof(mensajeErrorSeguro));
            if (ahoraUtc.Kind != DateTimeKind.Utc)
                throw new ArgumentException("La fecha debe estar en UTC.", nameof(ahoraUtc));

            Estado = EstadoTurnoConversacionalCoach.Fallido;
            ProcesandoExpiraUtc = null;
            CodigoError = codigoError.Trim();
            MensajeErrorSeguro = mensajeErrorSeguro.Trim();
            ActualizadoUtc = ahoraUtc;
        }

        public void MarcarAbandonado(DateTime ahoraUtc)
        {
            if (!EstaProcesandoExpirado(ahoraUtc))
                throw new InvalidOperationException("El turno no está vencido para marcarse como abandonado.");

            Estado = EstadoTurnoConversacionalCoach.Fallido;
            ProcesandoExpiraUtc = null;
            CodigoError = "ProcessingTimeout";
            MensajeErrorSeguro = "El procesamiento anterior se interrumpió antes de completarse.";
            ActualizadoUtc = ahoraUtc;
        }

        public void Reintentar(
            Guid newAttemptId,
            DateTime ahoraUtc,
            DateTime expiraProcesamientoUtc)
        {
            var canRetry = Estado == EstadoTurnoConversacionalCoach.Fallido ||
                EstaProcesandoExpirado(ahoraUtc);
            if (!canRetry)
                throw new InvalidOperationException("Solo se puede reintentar un turno fallido o vencido.");
            if (newAttemptId == Guid.Empty)
                throw new ArgumentException("El identificador de intento es obligatorio.", nameof(newAttemptId));
            if (ahoraUtc.Kind != DateTimeKind.Utc || expiraProcesamientoUtc.Kind != DateTimeKind.Utc)
                throw new ArgumentException("Las fechas deben estar en UTC.");
            if (expiraProcesamientoUtc <= ahoraUtc)
                throw new ArgumentException("La expiración de procesamiento debe ser posterior al inicio.");

            Estado = EstadoTurnoConversacionalCoach.Procesando;
            AttemptId = newAttemptId;
            ProcesandoExpiraUtc = expiraProcesamientoUtc;
            CodigoError = null;
            MensajeErrorSeguro = null;
            ActualizadoUtc = ahoraUtc;
        }
    }
}
