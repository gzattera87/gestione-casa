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
        builder.Property(m => m.SaldoIniziale).HasColumnType("numeric(12,2)").HasDefaultValue(0m);
        builder.Property(m => m.DataSaldoIniziale).HasColumnType("date");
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

        // Eliminando un conto mai usato, le carte collegate restano senza conto di addebito.
        builder.HasOne(m => m.ContoAddebito)
            .WithMany()
            .HasForeignKey(m => m.ContoAddebitoId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(m => m.AbitazioneId)
            .HasDatabaseName(IndicePredefinita)
            .IsUnique()
            .HasFilter("\"Predefinita\" = true");

        builder.HasIndex(m => m.TitolareUtenteId);
        builder.HasIndex(m => m.ContoAddebitoId);

        // Destinazione delle FK composite (AbitazioneId, ModalitaPagamentoId) di Movimento e Bolletta.
        builder.HasAlternateKey(m => new { m.AbitazioneId, m.Id });
    }
}
