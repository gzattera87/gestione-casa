using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class CategoriaUtenzaConfigurazione : IEntityTypeConfiguration<CategoriaUtenza>
{
    /// <summary>Indice UNIQUE (AbitazioneId, lower(Nome)), creato con SQL nella migration AddCategorieUtenza.</summary>
    public const string IndiceNomeUnivoco = "IX_CategoriaUtenza_AbitazioneId_lower_Nome";

    public void Configure(EntityTypeBuilder<CategoriaUtenza> builder)
    {
        builder.ConfiguraEntita();
        builder.Property(c => c.Nome).HasMaxLength(CategoriaUtenza.LunghezzaNome).IsRequired();
        builder.Property(c => c.Attiva).HasDefaultValue(true).HasSentinel(true);

        builder.HasOne<Abitazione>()
            .WithMany()
            .HasForeignKey(c => c.AbitazioneId)
            .OnDelete(DeleteBehavior.Cascade);

        // Destinazione della FK composita (AbitazioneId, CategoriaUtenzaId) di Utenza.
        builder.HasAlternateKey(c => new { c.AbitazioneId, c.Id });
    }
}
