using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class ModalitaPagamentoConfigurazione : IEntityTypeConfiguration<ModalitaPagamento>
{
    /// <summary>Indice UNIQUE (AbitazioneId, lower(Nome)), creato con SQL nella migration AddAnagrafiche.</summary>
    public const string IndiceNomeUnivoco = "IX_ModalitaPagamento_AbitazioneId_lower_Nome";

    /// <summary>Indice UNIQUE parziale: una sola modalità predefinita per abitazione.</summary>
    public const string IndicePredefinita = "IX_ModalitaPagamento_AbitazioneId_Predefinita";

    public void Configure(EntityTypeBuilder<ModalitaPagamento> builder)
    {
        builder.ConfiguraEntita();
        builder.Property(m => m.Nome).HasMaxLength(ModalitaPagamento.LunghezzaNome).IsRequired();
        builder.Property(m => m.Tipo).HasColumnType("smallint").IsRequired();
        builder.Property(m => m.Icona).HasMaxLength(ModalitaPagamento.LunghezzaIcona);
        builder.Property(m => m.Ordine).HasDefaultValue((short)0);
        builder.Property(m => m.Predefinita).HasDefaultValue(false);
        builder.Property(m => m.Attiva).HasDefaultValue(true).HasSentinel(true);

        builder.HasOne<Abitazione>()
            .WithMany()
            .HasForeignKey(m => m.AbitazioneId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(m => m.Titolare)
            .WithMany()
            .HasForeignKey(m => m.TitolareUtenteId)
            .OnDelete(DeleteBehavior.SetNull);

        // FK composita: il conto è della stessa abitazione. Un conto con modalità non si cancella, si disattiva.
        // Crea l'indice (AbitazioneId, ContoId).
        builder.HasOne(m => m.Conto)
            .WithMany(c => c.Modalita)
            .HasForeignKey(m => new { m.AbitazioneId, m.ContoId })
            .HasPrincipalKey(c => new { c.AbitazioneId, c.Id })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(m => m.AbitazioneId)
            .HasDatabaseName(IndicePredefinita)
            .IsUnique()
            .HasFilter("\"Predefinita\" = true");

        builder.HasIndex(m => m.TitolareUtenteId);

        // Destinazione delle FK composite (AbitazioneId, ModalitaPagamentoId) di Movimento e Bolletta.
        builder.HasAlternateKey(m => new { m.AbitazioneId, m.Id });
    }
}
