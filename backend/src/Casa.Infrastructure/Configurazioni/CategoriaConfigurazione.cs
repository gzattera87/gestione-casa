using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class CategoriaConfigurazione : IEntityTypeConfiguration<Categoria>
{
    /// <summary>
    /// Indice UNIQUE (AbitazioneId, Tipo, lower(Nome)): indice su espressione, creato con SQL
    /// nella migration AddAnagrafiche perché EF Core non sa esprimerlo nel modello.
    /// </summary>
    public const string IndiceNomeUnivoco = "IX_Categoria_AbitazioneId_Tipo_lower_Nome";

    public void Configure(EntityTypeBuilder<Categoria> builder)
    {
        builder.ConfiguraEntita();
        builder.Property(c => c.Nome).HasMaxLength(Categoria.LunghezzaNome).IsRequired();
        builder.Property(c => c.Tipo).HasColumnType("smallint").IsRequired();
        // Una categoria è di entrata o di uscita, mai di giroconto.
        builder.ToTable(t => t.HasCheckConstraint("CK_Categoria_Tipo", "\"Tipo\" IN (1, 2)"));
        builder.Property(c => c.Icona).HasMaxLength(Categoria.LunghezzaIcona);
        builder.Property(c => c.Colore).HasColumnType("char(7)");
        builder.Property(c => c.Ordine).HasDefaultValue((short)0);
        builder.Property(c => c.DiSistema).HasDefaultValue(false);
        builder.Property(c => c.Attiva).HasDefaultValue(true).HasSentinel(true);
        builder.Property(c => c.ImportoNascosto).HasDefaultValue(false);

        builder.HasOne<Abitazione>()
            .WithMany()
            .HasForeignKey(c => c.AbitazioneId)
            .OnDelete(DeleteBehavior.Cascade);

        // FK composita: la modalità abituale è della stessa abitazione (come per Utenza).
        builder.HasOne(c => c.ModalitaPagamento)
            .WithMany()
            .HasForeignKey(c => new { c.AbitazioneId, c.ModalitaPagamentoId })
            .HasPrincipalKey(m => new { m.AbitazioneId, m.Id })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(c => c.Fornitore)
            .WithMany()
            .HasForeignKey(c => new { c.AbitazioneId, c.FornitoreId })
            .HasPrincipalKey(f => new { f.AbitazioneId, f.Id })
            .OnDelete(DeleteBehavior.NoAction);

        // Destinazione delle FK composite (AbitazioneId, CategoriaId) di Movimento, Bolletta e SogliaSpesa.
        builder.HasAlternateKey(c => new { c.AbitazioneId, c.Id });
    }
}
