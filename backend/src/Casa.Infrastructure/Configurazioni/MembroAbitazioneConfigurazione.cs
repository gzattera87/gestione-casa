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

        // Preferenze di notifica: i default del database valgono per i membri già esistenti (nessun
        // backfill); EF invia sempre il valore dell'entità (ValueGeneratedNever), così "false" non
        // viene scambiato per "non impostato".
        builder.Property(m => m.PromemoriaBollette)
            .IsRequired()
            .HasDefaultValue(true)
            .ValueGeneratedNever();
        builder.Property(m => m.GiorniPreavvisoBollette)
            .HasColumnType("smallint")
            .IsRequired()
            .HasDefaultValue(MembroAbitazione.GiorniPreavvisoPredefiniti)
            .ValueGeneratedNever();

        builder.ToTable(t => t.HasCheckConstraint(
            "CK_MembroAbitazione_GiorniPreavvisoBollette",
            $"\"GiorniPreavvisoBollette\" IN ({string.Join(", ", MembroAbitazione.GiorniPreavvisoAmmessi)})"));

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
