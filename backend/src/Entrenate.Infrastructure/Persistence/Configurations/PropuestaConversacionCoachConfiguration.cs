using Entrenate.Domain.Entidades;
using Entrenate.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entrenate.Infrastructure.Persistence.Configurations
{
    public sealed class PropuestaConversacionCoachConfiguration
        : IEntityTypeConfiguration<PropuestaConversacionCoach>
    {
        public void Configure(EntityTypeBuilder<PropuestaConversacionCoach> builder)
        {
            builder.ToTable("PropuestasConversacionCoach");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.ConversacionId)
                .IsRequired();

            builder.Property(x => x.TurnoOrigenId)
                .IsRequired();

            builder.Property(x => x.UsuarioId)
                .IsRequired()
                .HasMaxLength(450);

            builder.Property(x => x.Tipo)
                .IsRequired();

            builder.Property(x => x.ExternalProposalId)
                .IsRequired()
                .HasMaxLength(128);

            builder.Property(x => x.ProposalHash)
                .IsRequired()
                .HasMaxLength(128);

            builder.Property(x => x.SchemaVersion)
                .IsRequired();

            builder.Property(x => x.RequestSnapshotJson)
                .IsRequired()
                .HasMaxLength(8000);

            builder.Property(x => x.ResumenEstructuradoJson)
                .IsRequired()
                .HasMaxLength(64000);

            builder.Property(x => x.EsFactible)
                .IsRequired();

            builder.Property(x => x.Estado)
                .IsRequired();

            builder.Property(x => x.CreadoEnUtc)
                .IsRequired();

            builder.Property(x => x.ExpiraEnUtc)
                .IsRequired();

            builder.Property(x => x.ActualizadoEnUtc)
                .IsRequired();

            builder.Property(x => x.ResultadoEjecucionJson)
                .HasMaxLength(4000);

            builder.Property(x => x.UltimoCodigoError)
                .HasMaxLength(100);

            builder.Property(x => x.UltimoMensajeErrorSeguro)
                .HasMaxLength(500);

            builder.Property(x => x.RowVersion)
                .IsRowVersion();

            builder.HasOne(x => x.Conversacion)
                .WithMany()
                .HasForeignKey(x => x.ConversacionId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(x => x.TurnoOrigen)
                .WithMany()
                .HasForeignKey(x => x.TurnoOrigenId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasIndex(x => new { x.UsuarioId, x.ConversacionId, x.CreadoEnUtc })
                .HasDatabaseName("IX_PropuestasConversacionCoach_Usuario_Conversacion_Creado");

            builder.HasIndex(x => new { x.ConversacionId, x.Estado })
                .HasDatabaseName("IX_PropuestasConversacionCoach_Conversacion_Estado");

            // At most ONE PendienteConfirmacion proposal per conversation across instances
            builder.HasIndex(x => x.ConversacionId)
                .IsUnique()
                .HasFilter($"\"Estado\" = {(int)EstadoPropuestaConversacionCoach.PendienteConfirmacion}")
                .HasDatabaseName("UX_PropuestasConversacionCoach_Conversacion_Pendiente");

            // At most ONE Confirmando proposal per conversation across instances
            builder.HasIndex(x => x.ConversacionId)
                .IsUnique()
                .HasFilter($"\"Estado\" = {(int)EstadoPropuestaConversacionCoach.Confirmando}")
                .HasDatabaseName("UX_PropuestasConversacionCoach_Conversacion_Confirmando");
        }
    }
}
