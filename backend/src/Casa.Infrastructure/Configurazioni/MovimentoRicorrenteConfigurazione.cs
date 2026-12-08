using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class MovimentoRicorrenteConfigurazione : IEntityTypeConfiguration<MovimentoRicorrente>
{
    /// <summary>Indice UNIQUE (AbitazioneId, lower(Nome)), creato con SQL nella migration AddMovimentiRicorrenti.</summary>
    public const string IndiceNomeUnivoco = "IX_MovimentoRicorrente_AbitazioneId_lower_Nome";

    public void Configure(EntityTypeBuilder<MovimentoRicorrente> builder)
    {
        builder.ConfiguraEntita();
        builder.Property(r => r.Nome).HasMaxLength(MovimentoRicorrente.LunghezzaNome).IsRequired();
        builder.Property(r => r.Tipo).HasColumnType("smallint").IsRequired();
        builder.Property(r => r.Importo).HasColumnType("numeric(12,2)").IsRequired();
        builder.Property(r => r.Descrizione).HasMaxLength(Movimento.LunghezzaDescrizione);
        builder.Property(r => r.Frequenza).HasColumnType("smallint").IsRequired();
        builder.Property(r => r.Intervallo).IsRequired();
        builder.Property(r => r.DataInizio).HasColumnType("date").IsRequired();
        builder.Property(r => r.DataFine).HasColumnType("date");
        builder.Property(r => r.OccorrenzeGenerate).HasDefaultValue((short)0);
        builder.Property(r => r.IndiceProssima).HasDefaultValue((short)0);
        builder.Property(r => r.ProssimaData).HasColumnType("date");
        builder.Property(r => r.Attiva).HasDefaultValue(true).HasSentinel(true);
        builder.Ignore(r => r.Conclusa);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_MovimentoRicorrente_Tipo", "\"Tipo\" IN (1, 2, 3)");
            t.HasCheckConstraint("CK_MovimentoRicorrente_Importo", "\"Importo\" > 0");
            t.HasCheckConstraint(
                "CK_MovimentoRicorrente_Coerenza",
                """
                ("Tipo" IN (1, 2)
                    AND ("CategoriaId" IS NOT NULL OR ("Tipo" = 2 AND "UtenzaId" IS NOT NULL))
                    AND "ModalitaDestinazioneId" IS NULL)
                OR ("Tipo" = 3 AND "CategoriaId" IS NULL AND "ModalitaDestinazioneId" IS NOT NULL
                    AND "ModalitaDestinazioneId" <> "ModalitaPagamentoId")
                """);
            // Un giroconto non ha fornitore.
            t.HasCheckConstraint("CK_MovimentoRicorrente_Fornitore", "\"Tipo\" <> 3 OR \"FornitoreId\" IS NULL");
            // Collegata a un'utenza: solo uscite, senza categoria né fornitore (li dà l'utenza).
            t.HasCheckConstraint(
                "CK_MovimentoRicorrente_Utenza",
                "\"UtenzaId\" IS NULL OR (\"Tipo\" = 2 AND \"CategoriaId\" IS NULL AND \"FornitoreId\" IS NULL)");
            t.HasCheckConstraint("CK_MovimentoRicorrente_Frequenza", "\"Frequenza\" IN (1, 2, 3)");
            t.HasCheckConstraint(
                "CK_MovimentoRicorrente_Intervallo",
                $"\"Intervallo\" BETWEEN 1 AND {MovimentoRicorrente.IntervalloMassimo}");
            t.HasCheckConstraint(
                "CK_MovimentoRicorrente_Fine",
                $"""
                ("DataFine" IS NULL OR "NumeroOccorrenze" IS NULL)
                AND ("DataFine" IS NULL OR "DataFine" >= "DataInizio")
                AND ("NumeroOccorrenze" IS NULL OR "NumeroOccorrenze" BETWEEN 1 AND {MovimentoRicorrente.OccorrenzeMassime})
                """);
        });

        builder.HasOne<Abitazione>()
            .WithMany()
            .HasForeignKey(r => r.AbitazioneId)
            .OnDelete(DeleteBehavior.Cascade);

        // FK composite come per Movimento: anagrafiche della stessa abitazione.
        builder.HasOne(r => r.Categoria)
            .WithMany()
            .HasForeignKey(r => new { r.AbitazioneId, r.CategoriaId })
            .HasPrincipalKey(c => new { c.AbitazioneId, c.Id })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(r => r.ModalitaPagamento)
            .WithMany()
            .HasForeignKey(r => new { r.AbitazioneId, r.ModalitaPagamentoId })
            .HasPrincipalKey(p => new { p.AbitazioneId, p.Id })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(r => r.ModalitaDestinazione)
            .WithMany()
            .HasForeignKey(r => new { r.AbitazioneId, r.ModalitaDestinazioneId })
            .HasPrincipalKey(p => new { p.AbitazioneId, p.Id })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(r => r.Fornitore)
            .WithMany()
            .HasForeignKey(r => new { r.AbitazioneId, r.FornitoreId })
            .HasPrincipalKey(f => new { f.AbitazioneId, f.Id })
            .OnDelete(DeleteBehavior.NoAction);

        // Utenza collegata della stessa abitazione; un'utenza collegata non si cancella (NO ACTION).
        builder.HasOne(r => r.Utenza)
            .WithMany()
            .HasForeignKey(r => new { r.AbitazioneId, r.UtenzaId })
            .HasPrincipalKey(u => new { u.AbitazioneId, u.Id })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(r => r.CreatoDa)
            .WithMany()
            .HasForeignKey(r => r.CreatoDaUtenteId)
            .OnDelete(DeleteBehavior.NoAction);

        // Ricorrenze dovute di un'abitazione (generazione).
        builder.HasIndex(r => new { r.AbitazioneId, r.Attiva, r.ProssimaData });

        // Destinazione della FK composita (AbitazioneId, MovimentoRicorrenteId) di Movimento e Bolletta.
        builder.HasAlternateKey(r => new { r.AbitazioneId, r.Id });
    }
}
