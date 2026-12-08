using Entrenate.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entrenate.Infrastructure.Persistence.Configurations
{
    public sealed class TurnoConversacionalCoachConfiguration
        : IEntityTypeConfiguration<TurnoConversacionalCoach>
    {
        public void Configure(EntityTypeBuilder<TurnoConversacionalCoach> builder)
        {
            builder.ToTable("TurnosConversacionalesCoach");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.ConversacionId)
                .IsRequired();

            builder.Property(x => x.UsuarioId)
                .IsRequired()
                .HasMaxLength(450);

            builder.Property(x => x.ClientTurnId)
                .IsRequired()
                .HasMaxLength(TurnoConversacionalCoach.MaxClientTurnIdChars);

            builder.Property(x => x.Secuencia)
                .IsRequired();

            builder.Property(x => x.MensajeUsuario)
                .IsRequired()
                .HasMaxLength(TurnoConversacionalCoach.MaxMensajeUsuarioChars);

            builder.Property(x => x.RespuestaCoach)
                .HasMaxLength(TurnoConversacionalCoach.MaxRespuestaCoachChars);

            builder.Property(x => x.PayloadEstructuradoJson)
                .HasMaxLength(TurnoConversacionalCoach.MaxPayloadEstructuradoChars);

            builder.Property(x => x.Estado)
                .IsRequired();

            builder.Property(x => x.AttemptId)
                .IsRequired();

            builder.Property(x => x.CodigoError)
                .HasMaxLength(TurnoConversacionalCoach.MaxCodigoErrorChars);

            builder.Property(x => x.MensajeErrorSeguro)
                .HasMaxLength(TurnoConversacionalCoach.MaxMensajeErrorSeguroChars);

            builder.Property(x => x.CreadoUtc)
                .IsRequired();

            builder.Property(x => x.ActualizadoUtc)
                .IsRequired();

            builder.HasOne(x => x.Conversacion)
                .WithMany(x => x.Turnos)
                .HasForeignKey(x => x.ConversacionId)
                .OnDelete(DeleteBehavior.Cascade);

            // Database-enforced idempotency per conversation + ClientTurnId
            builder.HasIndex(x => new { x.ConversacionId, x.ClientTurnId })
                .IsUnique()
                .HasDatabaseName("UX_TurnosConversacionalesCoach_ConversacionId_ClientTurnId");

            // Deterministic, unique turn sequence per conversation
            builder.HasIndex(x => new { x.ConversacionId, x.Secuencia })
                .IsUnique()
                .HasDatabaseName("UX_TurnosConversacionalesCoach_ConversacionId_Secuencia");

            // Partial unique index: at most ONE active processing turn per conversation across instances
            builder.HasIndex(x => x.ConversacionId)
                .IsUnique()
                .HasFilter("\"Estado\" = 1")
                .HasDatabaseName("UX_TurnosConversacionalesCoach_ConversacionId_Procesando");

            // Context window & paginated retrieval index
            builder.HasIndex(x => new { x.ConversacionId, x.Estado, x.Secuencia })
                .HasDatabaseName("IX_TurnosConversacionalesCoach_ConversacionId_Estado_Secuencia");
        }
    }
}
