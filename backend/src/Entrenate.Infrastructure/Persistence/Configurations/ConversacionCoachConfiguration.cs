using Entrenate.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entrenate.Infrastructure.Persistence.Configurations
{
    public sealed class ConversacionCoachConfiguration
        : IEntityTypeConfiguration<ConversacionCoach>
    {
        public void Configure(EntityTypeBuilder<ConversacionCoach> builder)
        {
            builder.ToTable("ConversacionesCoach");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.UsuarioId)
                .IsRequired()
                .HasMaxLength(450);

            builder.Property(x => x.CreadaUtc)
                .IsRequired();

            builder.Property(x => x.UltimaActividadUtc)
                .IsRequired();

            builder.Property(x => x.UltimaSecuencia)
                .IsRequired();

            builder.Property(x => x.EstadoEstructuradoJson)
                .HasMaxLength(ConversacionCoach.MaxEstadoEstructuradoChars);

            builder.Property(x => x.VersionEstadoEstructurado)
                .IsRequired();

            builder.Property(x => x.RowVersion)
                .IsRowVersion();

            builder.HasIndex(x => new { x.UsuarioId, x.UltimaActividadUtc })
                .HasDatabaseName("IX_ConversacionesCoach_UsuarioId_UltimaActividadUtc");

            builder.HasIndex(x => x.UltimaActividadUtc)
                .HasDatabaseName("IX_ConversacionesCoach_UltimaActividadUtc");
        }
    }
}
