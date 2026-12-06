using Casa.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Casa.Infrastructure.Configurazioni;

internal static class EntitaConfigurazione
{
    /// <summary>Colonne comuni: le colonne di audit sono timestamptz NOT NULL.</summary>
    public static void ConfiguraEntita<T>(this EntityTypeBuilder<T> builder) where T : Entita
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.CreatoIl).HasColumnType("timestamptz").IsRequired();
        builder.Property(e => e.ModificatoIl).HasColumnType("timestamptz").IsRequired();
    }
}
