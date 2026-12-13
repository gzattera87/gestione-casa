using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class ArticoloSpesaConfigurazione : IEntityTypeConfiguration<ArticoloSpesa>
{
    /// <summary>
    /// Indice UNIQUE parziale (ListaSpesaId, lower(Nome)) sugli articoli da acquistare, creato con SQL
    /// nella migration AddListaSpesa.
    /// </summary>
    public const string IndiceNomeUnivoco = "IX_ArticoloSpesa_ListaSpesaId_lower_Nome_DaAcquistare";

    public void Configure(EntityTypeBuilder<ArticoloSpesa> builder)
    {
        builder.ConfiguraEntita();
        builder.Property(a => a.Nome).HasMaxLength(ArticoloSpesa.LunghezzaNome).IsRequired();
        builder.Property(a => a.Quantita).HasMaxLength(ArticoloSpesa.LunghezzaQuantita);
        builder.Property(a => a.Nota).HasMaxLength(ArticoloSpesa.LunghezzaNota);
        builder.Property(a => a.AcquistatoIl).HasColumnType("timestamptz");
        builder.Ignore(a => a.Acquistato);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_ArticoloSpesa_Nome", "length(btrim(\"Nome\")) > 0");
            t.HasCheckConstraint(
                "CK_ArticoloSpesa_Acquisto", "(\"AcquistatoIl\" IS NULL) = (\"AcquistatoDaUtenteId\" IS NULL)");
        });

        builder.HasOne<Abitazione>()
            .WithMany()
            .HasForeignKey(a => a.AbitazioneId)
            .OnDelete(DeleteBehavior.Cascade);

        // FK composita: la lista è della stessa abitazione dell'articolo.
        builder.HasOne<ListaSpesa>()
            .WithMany(l => l.Articoli)
            .HasForeignKey(a => new { a.AbitazioneId, a.ListaSpesaId })
            .HasPrincipalKey(l => new { l.AbitazioneId, l.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(a => a.AcquistatoDa)
            .WithMany()
            .HasForeignKey(a => a.AcquistatoDaUtenteId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(a => a.CreatoDa)
            .WithMany()
            .HasForeignKey(a => a.CreatoDaUtenteId)
            .OnDelete(DeleteBehavior.NoAction);

        // Dettaglio di una lista.
        builder.HasIndex(a => a.ListaSpesaId);
    }
}
