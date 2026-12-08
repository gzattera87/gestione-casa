using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class QuotaMembroConfigurazione : IEntityTypeConfiguration<QuotaMembro>
{
    public void Configure(EntityTypeBuilder<QuotaMembro> builder)
    {
        builder.ConfiguraEntita();
        builder.Property(q => q.Peso).HasColumnType("smallint").IsRequired();

        builder.ToTable(t => t.HasCheckConstraint(
            "CK_QuotaMembro_Peso", $"\"Peso\" BETWEEN 0 AND {QuotaMembro.PesoMassimo}"));

        builder.HasOne<Abitazione>()
            .WithMany()
            .HasForeignKey(q => q.AbitazioneId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(q => q.Utente)
            .WithMany()
            .HasForeignKey(q => q.UtenteId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(q => new { q.AbitazioneId, q.UtenteId }).IsUnique();
    }
}
