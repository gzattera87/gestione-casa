using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class ContoConfigurazione : IEntityTypeConfiguration<Conto>
{
    /// <summary>Indice UNIQUE (AbitazioneId, lower(Nome)), creato con SQL nella migration AddConti.</summary>
    public const string IndiceNomeUnivoco = "IX_Conto_AbitazioneId_lower_Nome";

    public void Configure(EntityTypeBuilder<Conto> builder)
    {
        builder.ConfiguraEntita();
        builder.Property(c => c.Nome).HasMaxLength(Conto.LunghezzaNome).IsRequired();
        builder.Property(c => c.Istituto).HasMaxLength(Conto.LunghezzaIstituto);
        builder.Property(c => c.SaldoIniziale).HasColumnType("numeric(12,2)").HasDefaultValue(0m);
        builder.Property(c => c.DataSaldoIniziale).HasColumnType("date");
        builder.Property(c => c.Icona).HasMaxLength(Conto.LunghezzaIcona);
        builder.Property(c => c.Ordine).HasDefaultValue((short)0);
        builder.Property(c => c.Attivo).HasDefaultValue(true).HasSentinel(true);

        builder.HasOne<Abitazione>()
            .WithMany()
            .HasForeignKey(c => c.AbitazioneId)
            .OnDelete(DeleteBehavior.Cascade);

        // Destinazione delle FK composite (AbitazioneId, ContoId) di IntestatarioConto e ModalitaPagamento.
        builder.HasAlternateKey(c => new { c.AbitazioneId, c.Id });
    }
}
