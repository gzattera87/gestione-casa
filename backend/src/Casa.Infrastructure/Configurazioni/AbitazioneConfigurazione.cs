using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class AbitazioneConfigurazione : IEntityTypeConfiguration<Abitazione>
{
    public void Configure(EntityTypeBuilder<Abitazione> builder)
    {
        builder.ConfiguraEntita();
        builder.Property(a => a.Nome).HasMaxLength(Abitazione.LunghezzaNome).IsRequired();
        builder.Property(a => a.Indirizzo).HasMaxLength(Abitazione.LunghezzaIndirizzo);
        builder.Property(a => a.RipartizioneAttiva).HasDefaultValue(false);
        builder.Property(a => a.RipartizioneDal).HasColumnType("date");

        builder.ToTable(t => t.HasCheckConstraint(
            "CK_Abitazione_Ripartizione",
            "NOT \"RipartizioneAttiva\" OR \"RipartizioneDal\" IS NOT NULL"));

        // Id fa parte delle FK composite qui sotto: senza dirlo EF smetterebbe di generarlo.
        builder.Property(a => a.Id).ValueGeneratedOnAdd().UseIdentityByDefaultColumn();

        // FK composite: le categorie dare/avere sono della stessa abitazione. NO ACTION consente
        // la cancellazione a cascata dell'intera abitazione.
        builder.HasOne<Categoria>()
            .WithMany()
            .HasForeignKey(a => new { a.Id, a.CategoriaDebitiId })
            .HasPrincipalKey(c => new { c.AbitazioneId, c.Id })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<Categoria>()
            .WithMany()
            .HasForeignKey(a => new { a.Id, a.CategoriaCreditiId })
            .HasPrincipalKey(c => new { c.AbitazioneId, c.Id })
            .OnDelete(DeleteBehavior.NoAction);
    }
}
