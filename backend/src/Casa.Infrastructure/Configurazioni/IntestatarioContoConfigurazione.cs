using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal sealed class IntestatarioContoConfigurazione : IEntityTypeConfiguration<IntestatarioConto>
{
    public void Configure(EntityTypeBuilder<IntestatarioConto> builder)
    {
        builder.ConfiguraEntita();

        // FK composita: l'intestatario è della stessa abitazione del conto e sparisce con esso.
        builder.HasOne(i => i.Conto)
            .WithMany(c => c.Intestatari)
            .HasForeignKey(i => new { i.AbitazioneId, i.ContoId })
            .HasPrincipalKey(c => new { c.AbitazioneId, c.Id })
            .OnDelete(DeleteBehavior.Cascade);

        // Un ex membro resta intestatario dei suoi conti.
        builder.HasOne(i => i.Utente)
            .WithMany()
            .HasForeignKey(i => i.UtenteId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(i => new { i.ContoId, i.UtenteId }).IsUnique();
        builder.HasIndex(i => i.UtenteId);
    }
}
