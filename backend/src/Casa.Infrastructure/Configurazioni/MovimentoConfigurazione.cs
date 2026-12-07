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
        });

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

        builder.HasOne(m => m.CreatoDa)
            .WithMany()
            .HasForeignKey(m => m.CreatoDaUtenteId)
            .OnDelete(DeleteBehavior.NoAction);

        // Elenco mensile. Gli indici (AbitazioneId, CategoriaId) e (AbitazioneId, ModalitaPagamentoId)
        // nascono dalle FK composite.
        builder.HasIndex(m => new { m.AbitazioneId, m.Data }).IsDescending(false, true);
    }
}
