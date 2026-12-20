using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class BollettaConfigurazione : IEntityTypeConfiguration<Bolletta>
{
    public void Configure(EntityTypeBuilder<Bolletta> builder)
    {
        builder.ConfiguraEntita();
        builder.Property(b => b.NumeroDocumento).HasMaxLength(Bolletta.LunghezzaNumeroDocumento);
        builder.Property(b => b.DataEmissione).HasColumnType("date");
        builder.Property(b => b.PeriodoDal).HasColumnType("date").IsRequired();
        builder.Property(b => b.PeriodoAl).HasColumnType("date").IsRequired();
        builder.Property(b => b.Consumo).HasColumnType("numeric(12,3)");
        builder.Property(b => b.Importo).HasColumnType("numeric(12,2)").IsRequired();
        builder.Property(b => b.Conguaglio).HasDefaultValue(false);
        builder.Property(b => b.QuotaConguaglio).HasColumnType("numeric(12,2)");
        builder.Property(b => b.DataScadenza).HasColumnType("date").IsRequired();
        builder.Property(b => b.DataPagamento).HasColumnType("date");
        builder.Property(b => b.Note).HasMaxLength(Bolletta.LunghezzaNote);
        builder.Ignore(b => b.ACredito);
        builder.Ignore(b => b.CostoUnitario);
        builder.Ignore(b => b.TipoMovimentoPagamento);
        builder.Ignore(b => b.ImportoMovimento);
        builder.Property(b => b.DataOccorrenza).HasColumnType("date");

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Bolletta_Periodo", "\"PeriodoAl\" >= \"PeriodoDal\"");
            t.HasCheckConstraint("CK_Bolletta_Consumo", "\"Consumo\" >= 0");
            // Importo negativo = conguaglio a credito; zero non ha senso.
            t.HasCheckConstraint("CK_Bolletta_Importo", "\"Importo\" <> 0");
            t.HasCheckConstraint("CK_Bolletta_Conguaglio", "\"Importo\" > 0 OR \"Conguaglio\"");
            t.HasCheckConstraint(
                "CK_Bolletta_QuotaConguaglio",
                "\"QuotaConguaglio\" IS NULL OR (\"Conguaglio\" AND \"QuotaConguaglio\" <> 0)");
            // Pagata ⇔ ha data di pagamento e movimento collegato.
            t.HasCheckConstraint("CK_Bolletta_Pagamento", "(\"DataPagamento\" IS NULL) = (\"MovimentoId\" IS NULL)");
            t.HasCheckConstraint(
                "CK_Bolletta_Ricorrenza",
                "(\"MovimentoRicorrenteId\" IS NULL) = (\"DataOccorrenza\" IS NULL)");
        });

        // Ricorrenza che l'ha generata: stessa abitazione; una ricorrenza con bollette non si cancella.
        builder.HasOne(b => b.MovimentoRicorrente)
            .WithMany()
            .HasForeignKey(b => new { b.AbitazioneId, b.MovimentoRicorrenteId })
            .HasPrincipalKey(r => new { r.AbitazioneId, r.Id })
            .OnDelete(DeleteBehavior.NoAction);

        // Idempotenza della generazione, come per Movimento: ogni occorrenza al più una bolletta.
        builder.HasIndex(b => new { b.MovimentoRicorrenteId, b.DataOccorrenza })
            .IsUnique()
            .HasFilter("\"MovimentoRicorrenteId\" IS NOT NULL");

        builder.HasOne<Abitazione>()
            .WithMany()
            .HasForeignKey(b => b.AbitazioneId)
            .OnDelete(DeleteBehavior.Cascade);

        // FK composita: la bolletta è di un'utenza della stessa abitazione.
        builder.HasOne(b => b.Utenza)
            .WithMany()
            .HasForeignKey(b => new { b.AbitazioneId, b.UtenzaId })
            .HasPrincipalKey(u => new { u.AbitazioneId, u.Id })
            .OnDelete(DeleteBehavior.NoAction);

        // Un movimento paga al più una bolletta (indice UNIQUE dalla relazione uno a uno).
        builder.HasOne(b => b.Movimento)
            .WithOne(m => m.Bolletta)
            .HasForeignKey<Bolletta>(b => b.MovimentoId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(b => b.CreatoDa)
            .WithMany()
            .HasForeignKey(b => b.CreatoDaUtenteId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(b => new { b.AbitazioneId, b.DataScadenza });
        builder.HasIndex(b => new { b.UtenzaId, b.PeriodoDal });
    }
}
