using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class DispositivoNotificheConfigurazione : IEntityTypeConfiguration<DispositivoNotifiche>
{
    public void Configure(EntityTypeBuilder<DispositivoNotifiche> builder)
    {
        builder.ConfiguraEntita();
        builder.Property(d => d.Token).HasMaxLength(DispositivoNotifiche.LunghezzaToken).IsRequired();
        builder.Property(d => d.Piattaforma).HasColumnType("smallint").IsRequired();
        builder.Property(d => d.Descrizione).HasMaxLength(DispositivoNotifiche.LunghezzaDescrizione);
        builder.Property(d => d.UltimoUsoIl).HasColumnType("timestamptz").IsRequired();

        // Un token identifica un solo dispositivo: registrarlo per un altro utente lo sposta.
        builder.HasIndex(d => d.Token).IsUnique();
        builder.HasIndex(d => d.UtenteId);

        builder.HasOne(d => d.Utente)
            .WithMany()
            .HasForeignKey(d => d.UtenteId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
