using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class ListaSpesaConfigurazione : IEntityTypeConfiguration<ListaSpesa>
{
    /// <summary>Indice UNIQUE (AbitazioneId, lower(Nome)), creato con SQL nella migration AddListaSpesa.</summary>
    public const string IndiceNomeUnivoco = "IX_ListaSpesa_AbitazioneId_lower_Nome";

    public void Configure(EntityTypeBuilder<ListaSpesa> builder)
    {
        builder.ConfiguraEntita();
        builder.Property(l => l.Nome).HasMaxLength(ListaSpesa.LunghezzaNome).IsRequired();

        builder.ToTable(t => t.HasCheckConstraint("CK_ListaSpesa_Nome", "length(btrim(\"Nome\")) > 0"));

        builder.HasOne<Abitazione>()
            .WithMany()
            .HasForeignKey(l => l.AbitazioneId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(l => l.CreatoDa)
            .WithMany()
            .HasForeignKey(l => l.CreatoDaUtenteId)
            .OnDelete(DeleteBehavior.NoAction);

        // Destinazione della FK composita (AbitazioneId, ListaSpesaId) degli articoli.
        builder.HasAlternateKey(l => new { l.AbitazioneId, l.Id });
    }
}
