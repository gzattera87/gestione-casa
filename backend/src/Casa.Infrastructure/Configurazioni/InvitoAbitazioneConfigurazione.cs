using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class InvitoAbitazioneConfigurazione : IEntityTypeConfiguration<InvitoAbitazione>
{
    public void Configure(EntityTypeBuilder<InvitoAbitazione> builder)
    {
        builder.ConfiguraEntita();
        builder.Property(i => i.Codice).HasMaxLength(InvitoAbitazione.LunghezzaCodice).IsRequired();
        builder.Property(i => i.Ruolo).HasColumnType("smallint").IsRequired();
        builder.Property(i => i.ScadeIl).HasColumnType("timestamptz").IsRequired();
        builder.Property(i => i.UsatoIl).HasColumnType("timestamptz");
        builder.Property(i => i.RevocatoIl).HasColumnType("timestamptz");

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_InvitoAbitazione_Ruolo", "\"Ruolo\" IN (1, 2)");
            // Usato ⇔ ha sia l'utente sia la data d'uso.
            t.HasCheckConstraint("CK_InvitoAbitazione_Uso", "(\"UsatoIl\" IS NULL) = (\"UsatoDaUtenteId\" IS NULL)");
        });

        builder.HasOne(i => i.Abitazione)
            .WithMany()
            .HasForeignKey(i => i.AbitazioneId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(i => i.CreatoDa)
            .WithMany()
            .HasForeignKey(i => i.CreatoDaUtenteId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(i => i.UsatoDa)
            .WithMany()
            .HasForeignKey(i => i.UsatoDaUtenteId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(i => i.Codice).IsUnique();
        builder.HasIndex(i => i.AbitazioneId);
    }
}
