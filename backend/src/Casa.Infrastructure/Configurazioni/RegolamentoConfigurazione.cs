using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class RegolamentoConfigurazione : IEntityTypeConfiguration<Regolamento>
{
    public void Configure(EntityTypeBuilder<Regolamento> builder)
    {
        builder.ConfiguraEntita();
        builder.Property(r => r.Importo).HasColumnType("numeric(12,2)").IsRequired();
        builder.Property(r => r.Data).HasColumnType("date").IsRequired();
        builder.Property(r => r.Nota).HasMaxLength(Regolamento.LunghezzaNota);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Regolamento_Importo", "\"Importo\" > 0");
            t.HasCheckConstraint("CK_Regolamento_Persone", "\"DaUtenteId\" <> \"AUtenteId\"");
        });

        builder.HasOne<Abitazione>()
            .WithMany()
            .HasForeignKey(r => r.AbitazioneId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(r => r.Da)
            .WithMany()
            .HasForeignKey(r => r.DaUtenteId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(r => r.A)
            .WithMany()
            .HasForeignKey(r => r.AUtenteId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(r => r.CreatoDa)
            .WithMany()
            .HasForeignKey(r => r.CreatoDaUtenteId)
            .OnDelete(DeleteBehavior.NoAction);

        // Elenco e saldi a una data.
        builder.HasIndex(r => new { r.AbitazioneId, r.Data });
    }
}
