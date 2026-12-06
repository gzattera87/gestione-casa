using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class UtenteConfigurazione : IEntityTypeConfiguration<Utente>
{
    public void Configure(EntityTypeBuilder<Utente> builder)
    {
        builder.ConfiguraEntita();
        builder.Property(u => u.FirebaseUid).HasMaxLength(128).IsRequired();
        builder.Property(u => u.Email).HasMaxLength(256).IsRequired();
        builder.Property(u => u.NomeVisualizzato).HasMaxLength(100);
        builder.HasIndex(u => u.FirebaseUid).IsUnique();
    }
}
