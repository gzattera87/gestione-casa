using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class QuotaMovimentoConfigurazione : IEntityTypeConfiguration<QuotaMovimento>
{
    public void Configure(EntityTypeBuilder<QuotaMovimento> builder)
    {
        builder.ConfiguraEntita();
        builder.Property(q => q.Importo).HasColumnType("numeric(12,2)").IsRequired();

        builder.ToTable(t => t.HasCheckConstraint("CK_QuotaMovimento_Importo", "\"Importo\" >= 0"));

        // FK composita: la quota è della stessa abitazione del movimento e sparisce con esso.
        // Crea l'indice (AbitazioneId, MovimentoId).
        builder.HasOne(q => q.Movimento)
            .WithMany(m => m.Quote)
            .HasForeignKey(q => new { q.AbitazioneId, q.MovimentoId })
            .HasPrincipalKey(m => new { m.AbitazioneId, m.Id })
            .OnDelete(DeleteBehavior.Cascade);

        // Un ex membro resta titolare delle sue quote.
        builder.HasOne(q => q.Utente)
            .WithMany()
            .HasForeignKey(q => q.UtenteId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(q => new { q.MovimentoId, q.UtenteId }).IsUnique();
    }
}
