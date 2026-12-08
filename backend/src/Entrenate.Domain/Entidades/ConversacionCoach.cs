namespace Entrenate.Domain.Entidades
{
    public class ConversacionCoach
    {
        public const int MaxEstadoEstructuradoChars = 4000;

        private readonly List<TurnoConversacionalCoach> _turnos = [];

        public Guid Id { get; private set; }

        public string UsuarioId { get; private set; } = string.Empty;

        public DateTime CreadaUtc { get; private set; }

        /// <summary>
        /// Timestamp of last valid conversational activity (creation, turn reservation/retry,
        /// or turn completion). Used as the retention expiration baseline.
        /// </summary>
        public DateTime UltimaActividadUtc { get; private set; }

        public int UltimaSecuencia { get; private set; }

        public string? EstadoEstructuradoJson { get; private set; }

        public int VersionEstadoEstructurado { get; private set; }

        /// <summary>Mapped to PostgreSQL xmin optimistic concurrency token in Infrastructure.</summary>
        public uint RowVersion { get; private set; }

        public IReadOnlyCollection<TurnoConversacionalCoach> Turnos
            => _turnos.AsReadOnly();

        private ConversacionCoach()
        {
        }

        public ConversacionCoach(string usuarioId, DateTime ahoraUtc)
        {
            if (string.IsNullOrWhiteSpace(usuarioId))
                throw new ArgumentException("El usuario es obligatorio.", nameof(usuarioId));

            if (ahoraUtc.Kind != DateTimeKind.Utc)
                throw new ArgumentException("La fecha debe estar en UTC.", nameof(ahoraUtc));

            Id = Guid.NewGuid();
            UsuarioId = usuarioId.Trim();
            CreadaUtc = ahoraUtc;
            UltimaActividadUtc = ahoraUtc;
            UltimaSecuencia = 0;
            VersionEstadoEstructurado = 0;
        }

        public TurnoConversacionalCoach ReservarNuevoTurno(
            string clientTurnId,
            string mensajeUsuario,
            Guid attemptId,
            DateTime ahoraUtc,
            DateTime expiraProcesamientoUtc)
        {
            if (ahoraUtc.Kind != DateTimeKind.Utc)
                throw new ArgumentException("La fecha debe estar en UTC.", nameof(ahoraUtc));

            UltimaSecuencia += 1;
            UltimaActividadUtc = ahoraUtc;

            var turno = new TurnoConversacionalCoach(
                Id,
                UsuarioId,
                clientTurnId,
                UltimaSecuencia,
                mensajeUsuario,
                attemptId,
                ahoraUtc,
                expiraProcesamientoUtc);

            _turnos.Add(turno);
            return turno;
        }

        public void RegistrarActividad(DateTime ahoraUtc)
        {
            if (ahoraUtc.Kind != DateTimeKind.Utc)
                throw new ArgumentException("La fecha debe estar en UTC.", nameof(ahoraUtc));

            if (ahoraUtc > UltimaActividadUtc)
                UltimaActividadUtc = ahoraUtc;
        }

        public void ActualizarEstadoEstructurado(
            string? estadoJson,
            int version,
            DateTime ahoraUtc)
        {
            if (ahoraUtc.Kind != DateTimeKind.Utc)
                throw new ArgumentException("La fecha debe estar en UTC.", nameof(ahoraUtc));

            if (estadoJson is not null && estadoJson.Length > MaxEstadoEstructuradoChars)
                throw new ArgumentException(
                    $"El estado estructurado excede el máximo de {MaxEstadoEstructuradoChars} caracteres.",
                    nameof(estadoJson));

            if (version < 0)
                throw new ArgumentOutOfRangeException(nameof(version));

            EstadoEstructuradoJson = estadoJson;
            VersionEstadoEstructurado = estadoJson is null ? 0 : version;
            RegistrarActividad(ahoraUtc);
        }
    }
}
