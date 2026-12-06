using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class MembroAbitazioneConfigurazione : IEntityTypeConfiguration<MembroAbitazione>
{
    public void Configure(EntityTypeBuilder<MembroAbitazione> builder)
    {
        builder.ConfiguraEntita();
        builder.Property(m => m.Ruolo).HasColumnType("smallint").IsRequired();

        builder.HasOne(m => m.Abitazione)
            .WithMany(a => a.Membri)
            .HasForeignKey(m => m.AbitazioneId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(m => m.Utente)
            .WithMany(u => u.Membri)
            .HasForeignKey(m => m.UtenteId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(m => new { m.AbitazioneId, m.UtenteId }).IsUnique();
        builder.HasIndex(m => m.UtenteId);
    }
}
