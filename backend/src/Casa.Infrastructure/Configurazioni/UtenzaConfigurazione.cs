using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class UtenzaConfigurazione : IEntityTypeConfiguration<Utenza>
{
    /// <summary>Indice UNIQUE (AbitazioneId, lower(Nome)), creato con SQL nella migration AddUtenzeBollette.</summary>
    public const string IndiceNomeUnivoco = "IX_Utenza_AbitazioneId_lower_Nome";

    public void Configure(EntityTypeBuilder<Utenza> builder)
    {
        builder.ConfiguraEntita();
        builder.Property(u => u.Nome).HasMaxLength(Utenza.LunghezzaNome).IsRequired();
        builder.Property(u => u.Tipo).HasColumnType("smallint").IsRequired();
        builder.Property(u => u.CodiceFornitura).HasMaxLength(Utenza.LunghezzaCodiceFornitura);
        builder.Property(u => u.UnitaMisura).HasColumnType("smallint").HasDefaultValue(UnitaMisura.Nessuna);
        builder.Property(u => u.PagamentoAutomatico).HasDefaultValue(false);
        builder.Property(u => u.Attiva).HasDefaultValue(true).HasSentinel(true);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Utenza_Tipo", "\"Tipo\" IN (1, 2, 3, 4, 5, 6, 7, 99)");
            t.HasCheckConstraint("CK_Utenza_UnitaMisura", "\"UnitaMisura\" IN (0, 1, 2, 3, 4)");
        });

        builder.HasOne<Abitazione>()
            .WithMany()
            .HasForeignKey(u => u.AbitazioneId)
            .OnDelete(DeleteBehavior.Cascade);

        // FK composita: la modalità abituale è della stessa abitazione.
        builder.HasOne(u => u.ModalitaPagamento)
            .WithMany()
            .HasForeignKey(u => new { u.AbitazioneId, u.ModalitaPagamentoId })
            .HasPrincipalKey(m => new { m.AbitazioneId, m.Id })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(u => u.Fornitore)
            .WithMany()
            .HasForeignKey(u => new { u.AbitazioneId, u.FornitoreId })
            .HasPrincipalKey(f => new { f.AbitazioneId, f.Id })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(u => u.CategoriaUtenza)
            .WithMany()
            .HasForeignKey(u => new { u.AbitazioneId, u.CategoriaUtenzaId })
            .HasPrincipalKey(c => new { c.AbitazioneId, c.Id })
            .OnDelete(DeleteBehavior.NoAction);

        // Destinazione delle FK composite (AbitazioneId, UtenzaId) di Bolletta e MovimentoRicorrente.
        builder.HasAlternateKey(u => new { u.AbitazioneId, u.Id });
    }
}
