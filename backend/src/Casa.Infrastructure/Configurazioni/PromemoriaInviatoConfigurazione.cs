using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class PromemoriaInviatoConfigurazione : IEntityTypeConfiguration<PromemoriaInviato>
{
    public void Configure(EntityTypeBuilder<PromemoriaInviato> builder)
    {
        builder.ConfiguraEntita();
        builder.Property(p => p.Tipo).HasColumnType("smallint").IsRequired();
        builder.Property(p => p.InviatoIl).HasColumnType("timestamptz").IsRequired();

        // Idempotenza: ogni promemoria (bolletta, utente, tipo) al più una volta.
        builder.HasIndex(p => new { p.BollettaId, p.UtenteId, p.Tipo }).IsUnique();
        builder.HasIndex(p => p.UtenteId);

        builder.HasOne<Abitazione>()
            .WithMany()
            .HasForeignKey(p => p.AbitazioneId)
            .OnDelete(DeleteBehavior.Cascade);

        // FK composita: il promemoria è di una bolletta della stessa abitazione; sparisce con lei.
        builder.HasOne(p => p.Bolletta)
            .WithMany()
            .HasForeignKey(p => new { p.AbitazioneId, p.BollettaId })
            .HasPrincipalKey(b => new { b.AbitazioneId, b.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Utente>()
            .WithMany()
            .HasForeignKey(p => p.UtenteId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
