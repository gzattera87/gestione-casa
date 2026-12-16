using Casa.Domain;
using Microsoft.EntityFrameworkCore;

namespace Casa.Infrastructure.Anagrafiche;

/// <summary>Categorie, categoria utenze, conto e modalità di pagamento comuni, creati in ogni nuova abitazione.</summary>
public sealed class DatiInizialiAnagrafiche : IDatiInizialiAbitazione
{
    /// <summary>Categoria di sistema per le uscite delle bollette.</summary>
    public const string CategoriaUtenze = "Utenze";

    /// <summary>Categoria di sistema per i rimborsi delle bollette.</summary>
    public const string CategoriaRimborsiUtenze = "Rimborsi utenze";

    private static readonly (string Nome, TipoMovimento Tipo, string Icona, string Colore, bool DiSistema)[] Categorie =
    [
        ("Stipendio", TipoMovimento.Entrata, "briefcase", "#2E7D32", false),
        (CategoriaRimborsiUtenze, TipoMovimento.Entrata, "receipt", "#00897B", true),
        ("Altre entrate", TipoMovimento.Entrata, "add-circle", "#558B2F", false),
        ("Spesa alimentare", TipoMovimento.Uscita, "cart", "#EF6C00", false),
        ("Casa", TipoMovimento.Uscita, "home", "#6D4C41", false),
        (CategoriaUtenze, TipoMovimento.Uscita, "flash", "#F9A825", true),
        ("Trasporti", TipoMovimento.Uscita, "car", "#1565C0", false),
        ("Salute", TipoMovimento.Uscita, "medkit", "#C62828", false),
        ("Svago", TipoMovimento.Uscita, "happy", "#8E24AA", false),
        ("Altre uscite", TipoMovimento.Uscita, "ellipsis-horizontal-circle", "#546E7A", false),
    ];

    public async Task CreaAsync(CasaDbContext db, Abitazione abitazione, CancellationToken cancellationToken)
    {
        // L'abitazione corrente è già quella nuova: il filtro globale limita la verifica a lei.
        if (await db.Categorie.AnyAsync(cancellationToken)
            || await db.ModalitaPagamento.AnyAsync(cancellationToken)
            || await db.Conti.AnyAsync(cancellationToken))
        {
            return;
        }

        foreach (var gruppo in Categorie.GroupBy(c => c.Tipo))
        {
            short ordine = 0;
            foreach (var c in gruppo)
            {
                db.Categorie.Add(new Categoria
                {
                    AbitazioneId = abitazione.Id,
                    Nome = c.Nome,
                    Tipo = c.Tipo,
                    Icona = c.Icona,
                    Colore = c.Colore,
                    DiSistema = c.DiSistema,
                    Ordine = ordine++,
                });
            }
        }

        db.CategorieUtenza.Add(new CategoriaUtenza
        {
            AbitazioneId = abitazione.Id,
            Nome = CategoriaUtenza.SpesaEnergetica,
        });

        // Conto comune della casa, senza intestatari, a cui è collegata la modalità omonima.
        var conto = new Conto
        {
            AbitazioneId = abitazione.Id,
            Nome = "Conto corrente",
            Icona = "business",
            Ordine = 0,
        };
        db.Conti.Add(conto);

        db.ModalitaPagamento.AddRange(
            new ModalitaPagamento
            {
                AbitazioneId = abitazione.Id,
                Nome = "Conto corrente",
                Tipo = TipoModalita.Conto,
                Conto = conto,
                Icona = "business",
                Ordine = 0,
                Predefinita = true,
            },
            new ModalitaPagamento
            {
                AbitazioneId = abitazione.Id,
                Nome = "Contanti",
                Tipo = TipoModalita.Contanti,
                Icona = "cash",
                Ordine = 1,
            });
    }
}
