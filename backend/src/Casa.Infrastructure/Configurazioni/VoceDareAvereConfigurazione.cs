using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class VoceDareAvereConfigurazione : IEntityTypeConfiguration<VoceDareAvere>
{
    public void Configure(EntityTypeBuilder<VoceDareAvere> builder)
    {
        builder.ConfiguraEntita();
        builder.Property(v => v.Tipo).HasColumnType("smallint").IsRequired();
        builder.Property(v => v.Controparte).HasMaxLength(VoceDareAvere.LunghezzaControparte).IsRequired();
        builder.Property(v => v.Importo).HasColumnType("numeric(12,2)").IsRequired();
        builder.Property(v => v.Data).HasColumnType("date").IsRequired();
        builder.Property(v => v.Descrizione).HasMaxLength(VoceDareAvere.LunghezzaDescrizione);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_VoceDareAvere_Tipo", "\"Tipo\" IN (1, 2)");
            t.HasCheckConstraint("CK_VoceDareAvere_Controparte", "length(btrim(\"Controparte\")) > 0");
            t.HasCheckConstraint("CK_VoceDareAvere_Importo", "\"Importo\" > 0");
        });

        builder.HasOne<Abitazione>()
            .WithMany()
            .HasForeignKey(v => v.AbitazioneId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(v => v.CreatoDa)
            .WithMany()
            .HasForeignKey(v => v.CreatoDaUtenteId)
            .OnDelete(DeleteBehavior.NoAction);

        // FK composita: il movimento di saldo è della stessa abitazione e può saldare più voci.
        builder.HasOne(v => v.Movimento)
            .WithMany(m => m.VociDareAvere)
            .HasForeignKey(v => new { v.AbitazioneId, v.MovimentoId })
            .HasPrincipalKey(m => new { m.AbitazioneId, m.Id })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(v => new { v.AbitazioneId, v.MovimentoId });

        // Elenco personale.
        builder.HasIndex(v => new { v.AbitazioneId, v.CreatoDaUtenteId, v.Data });
    }
}
