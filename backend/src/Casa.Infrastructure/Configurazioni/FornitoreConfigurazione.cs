using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class FornitoreConfigurazione : IEntityTypeConfiguration<Fornitore>
{
    /// <summary>Indice UNIQUE (AbitazioneId, lower(Nome)), creato con SQL nella migration AddFornitori.</summary>
    public const string IndiceNomeUnivoco = "IX_Fornitore_AbitazioneId_lower_Nome";

    public void Configure(EntityTypeBuilder<Fornitore> builder)
    {
        builder.ConfiguraEntita();
        builder.Property(f => f.Nome).HasMaxLength(Fornitore.LunghezzaNome).IsRequired();
        builder.Property(f => f.Note).HasMaxLength(Fornitore.LunghezzaNote);
        builder.Property(f => f.Attiva).HasDefaultValue(true).HasSentinel(true);

        builder.HasOne<Abitazione>()
            .WithMany()
            .HasForeignKey(f => f.AbitazioneId)
            .OnDelete(DeleteBehavior.Cascade);

        // Destinazione delle FK composite (AbitazioneId, FornitoreId) di Categoria, Movimento,
        // MovimentoRicorrente e Utenza.
        builder.HasAlternateKey(f => new { f.AbitazioneId, f.Id });
    }
}
