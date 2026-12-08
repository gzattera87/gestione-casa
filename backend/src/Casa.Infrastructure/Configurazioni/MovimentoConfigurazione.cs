using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class MovimentoConfigurazione : IEntityTypeConfiguration<Movimento>
{
    public void Configure(EntityTypeBuilder<Movimento> builder)
    {
        builder.ConfiguraEntita();
        builder.Property(m => m.Tipo).HasColumnType("smallint").IsRequired();
        builder.Property(m => m.Data).HasColumnType("date").IsRequired();
        builder.Property(m => m.Importo).HasColumnType("numeric(12,2)").IsRequired();
        builder.Property(m => m.Descrizione).HasMaxLength(Movimento.LunghezzaDescrizione);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Movimento_Tipo", "\"Tipo\" IN (1, 2, 3)");
            t.HasCheckConstraint("CK_Movimento_Importo", "\"Importo\" > 0");
            t.HasCheckConstraint(
                "CK_Movimento_Coerenza",
                """
                ("Tipo" IN (1, 2) AND "CategoriaId" IS NOT NULL AND "ModalitaDestinazioneId" IS NULL)
                OR ("Tipo" = 3 AND "CategoriaId" IS NULL AND "ModalitaDestinazioneId" IS NOT NULL
                    AND "ModalitaDestinazioneId" <> "ModalitaPagamentoId")
                """);
            t.HasCheckConstraint(
                "CK_Movimento_Ricorrenza",
                "(\"MovimentoRicorrenteId\" IS NULL) = (\"DataOccorrenza\" IS NULL)");
            // Un giroconto non ha fornitore.
            t.HasCheckConstraint("CK_Movimento_Fornitore", "\"Tipo\" <> 3 OR \"FornitoreId\" IS NULL");
            // Pagatore e divisione solo sulle uscite; una divisione richiede il pagatore.
            t.HasCheckConstraint(
                "CK_Movimento_Ripartizione",
                """
                ("Tipo" = 2 OR ("PagatoDaUtenteId" IS NULL AND "Divisione" IS NULL))
                AND ("Divisione" IS NULL OR ("PagatoDaUtenteId" IS NOT NULL AND "Divisione" IN (1, 2, 3)))
                """);
        });

        builder.Property(m => m.Divisione).HasColumnType("smallint");

        builder.HasOne(m => m.PagatoDa)
            .WithMany()
            .HasForeignKey(m => m.PagatoDaUtenteId)
            .OnDelete(DeleteBehavior.NoAction);

        // Destinazione della FK composita (AbitazioneId, MovimentoId) di QuotaMovimento.
        builder.HasAlternateKey(m => new { m.AbitazioneId, m.Id });

        builder.Property(m => m.DataOccorrenza).HasColumnType("date");

        builder.HasOne<Abitazione>()
            .WithMany()
            .HasForeignKey(m => m.AbitazioneId)
            .OnDelete(DeleteBehavior.Cascade);

        // FK composite: un movimento non può puntare ad anagrafiche di un'altra abitazione.
        // NO ACTION (non RESTRICT) consente la cancellazione a cascata dell'intera abitazione.
        builder.HasOne(m => m.Categoria)
            .WithMany()
            .HasForeignKey(m => new { m.AbitazioneId, m.CategoriaId })
            .HasPrincipalKey(c => new { c.AbitazioneId, c.Id })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(m => m.ModalitaPagamento)
            .WithMany()
            .HasForeignKey(m => new { m.AbitazioneId, m.ModalitaPagamentoId })
            .HasPrincipalKey(p => new { p.AbitazioneId, p.Id })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(m => m.ModalitaDestinazione)
            .WithMany()
            .HasForeignKey(m => new { m.AbitazioneId, m.ModalitaDestinazioneId })
            .HasPrincipalKey(p => new { p.AbitazioneId, p.Id })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(m => m.Fornitore)
            .WithMany()
            .HasForeignKey(m => new { m.AbitazioneId, m.FornitoreId })
            .HasPrincipalKey(f => new { f.AbitazioneId, f.Id })
            .OnDelete(DeleteBehavior.NoAction);

        // Ricorrenza che l'ha generato: stessa abitazione. I movimenti restano anche se la ricorrenza
        // è disattivata; una ricorrenza con movimenti non si cancella (NO ACTION).
        builder.HasOne(m => m.MovimentoRicorrente)
            .WithMany()
            .HasForeignKey(m => new { m.AbitazioneId, m.MovimentoRicorrenteId })
            .HasPrincipalKey(r => new { r.AbitazioneId, r.Id })
            .OnDelete(DeleteBehavior.NoAction);

        // Idempotenza della generazione: ogni occorrenza di una ricorrenza al più una volta,
        // anche con richieste concorrenti.
        builder.HasIndex(m => new { m.MovimentoRicorrenteId, m.DataOccorrenza })
            .IsUnique()
            .HasFilter("\"MovimentoRicorrenteId\" IS NOT NULL");

        // Idempotenza della creazione: al più un movimento per chiave del client nell'abitazione.
        builder.HasIndex(m => new { m.AbitazioneId, m.ChiaveClient })
            .IsUnique()
            .HasFilter("\"ChiaveClient\" IS NOT NULL");

        builder.HasOne(m => m.CreatoDa)
            .WithMany()
            .HasForeignKey(m => m.CreatoDaUtenteId)
            .OnDelete(DeleteBehavior.NoAction);

        // Elenco mensile. L'indice (AbitazioneId, ModalitaPagamentoId) nasce dalla FK composita.
        builder.HasIndex(m => new { m.AbitazioneId, m.Data }).IsDescending(false, true);

        // Spesa di una categoria nel mese o nell'anno (avvisi soglia); copre anche la FK composita
        // (AbitazioneId, CategoriaId), che quindi non ha un indice proprio.
        builder.HasIndex(m => new { m.AbitazioneId, m.CategoriaId, m.Data });

        // Filtro per fornitore; copre anche la FK composita (AbitazioneId, FornitoreId).
        builder.HasIndex(m => new { m.AbitazioneId, m.FornitoreId, m.Data });
    }
}
