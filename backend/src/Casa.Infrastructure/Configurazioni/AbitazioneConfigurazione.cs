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
    }
}
