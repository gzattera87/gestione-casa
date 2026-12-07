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
    }
}
