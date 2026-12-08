using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class SogliaSpesaConfigurazione : IEntityTypeConfiguration<SogliaSpesa>
{
    public void Configure(EntityTypeBuilder<SogliaSpesa> builder)
    {
        builder.ConfiguraEntita();
        builder.Property(s => s.Periodo).HasColumnType("smallint").IsRequired();
        builder.Property(s => s.Importo).HasColumnType("numeric(12,2)").IsRequired();
        builder.Property(s => s.PercentualeAvviso).IsRequired();

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_SogliaSpesa_Periodo", "\"Periodo\" IN (1, 2)");
            t.HasCheckConstraint("CK_SogliaSpesa_Importo", "\"Importo\" > 0");
            t.HasCheckConstraint("CK_SogliaSpesa_PercentualeAvviso", "\"PercentualeAvviso\" BETWEEN 1 AND 100");
        });

        builder.HasOne<Abitazione>()
            .WithMany()
            .HasForeignKey(s => s.AbitazioneId)
            .OnDelete(DeleteBehavior.Cascade);

        // FK composita: la soglia è della stessa abitazione della categoria e sparisce con essa.
        // Crea l'indice (AbitazioneId, CategoriaId).
        builder.HasOne(s => s.Categoria)
            .WithMany(c => c.Soglie)
            .HasForeignKey(s => new { s.AbitazioneId, s.CategoriaId })
            .HasPrincipalKey(c => new { c.AbitazioneId, c.Id })
            .OnDelete(DeleteBehavior.Cascade);
    }
}
