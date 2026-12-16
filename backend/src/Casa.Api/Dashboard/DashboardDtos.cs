using Casa.Domain;

namespace Casa.Api.Dashboard;

/// <summary>Uscite di un anno per mese e categoria (criterio di cassa), con l'anno precedente e la spesa per membro.</summary>
public sealed record SpeseAnnoDto(
    int Anno,
    // Sempre 12 elementi, da gennaio a dicembre.
    List<MeseSpesaDto> Mesi,
    decimal Totale,
    decimal TotaleAnnoPrecedente,
    // Categorie con uscite nell'anno, anche disattivate, per totale decrescente.
    List<CategoriaRiepilogoDto> Categorie,
    List<SpesaMembroDto> Membri);

/// <summary>Entrate sue e condivise dell'utente corrente per mese e categoria, con l'anno precedente.</summary>
public sealed record EntrateAnnoDto(
    int Anno,
    List<MeseSpesaDto> Mesi,
    decimal Totale,
    decimal TotaleAnnoPrecedente,
    List<CategoriaRiepilogoDto> Categorie);

public sealed record MeseSpesaDto(int Mese, decimal Totale, decimal TotaleAnnoPrecedente, List<ImportoCategoriaDto> Categorie);

public sealed record ImportoCategoriaDto(int CategoriaId, decimal Importo);

public sealed record CategoriaRiepilogoDto(int Id, string Nome, string? Colore, string? Icona, bool Attiva, decimal Totale);

/// <summary>Uscite registrate da un utente; <see cref="MembroAttuale"/> è false per chi ha lasciato l'abitazione.</summary>
public sealed record SpesaMembroDto(int UtenteId, string Nome, bool MembroAttuale, decimal Totale);

/// <summary>Costo delle bollette ripartito sui mesi di competenza, con l'anno precedente.</summary>
public sealed record UtenzeAnnoDto(
    int Anno,
    List<MeseUtenzeDto> Mesi,
    decimal Totale,
    decimal TotaleAnnoPrecedente,
    List<UtenzaRiepilogoDto> Utenze,
    // Categorie di utenza con bollette nell'anno o nel precedente, per totale decrescente; "Senza categoria" in coda.
    List<CategoriaUtenzaRiepilogoDto> Categorie);

/// <summary>
/// Costo di una categoria di utenza; <see cref="Id"/> null = "Senza categoria". I conguagli sono già
/// compresi nei totali.
/// </summary>
public sealed record CategoriaUtenzaRiepilogoDto(
    int? Id,
    string Nome,
    decimal Totale,
    decimal TotaleAnnoPrecedente,
    decimal Conguagli,
    decimal ConguagliAnnoPrecedente,
    // Sempre 12 elementi, da gennaio a dicembre.
    List<MeseCategoriaUtenzaDto> Mesi);

public sealed record MeseCategoriaUtenzaDto(int Mese, decimal Totale, decimal TotaleAnnoPrecedente);

public sealed record MeseUtenzeDto(int Mese, decimal Totale, decimal TotaleAnnoPrecedente, List<ImportoUtenzaDto> Utenze);

public sealed record ImportoUtenzaDto(int UtenzaId, decimal Importo);

public sealed record UtenzaRiepilogoDto(
    int Id, string Nome, TipoUtenza Tipo, bool Attiva, decimal Totale, int? CategoriaUtenzaId);

/// <summary>Costo unitario delle bollette il cui periodo termina tra <see cref="Dal"/> e <see cref="Al"/> (yyyy-MM).</summary>
public sealed record CostiUnitariDto(string Dal, string Al, List<SerieCostoUnitarioDto> Serie);

public sealed record SerieCostoUnitarioDto(
    int UtenzaId,
    string Nome,
    TipoUtenza Tipo,
    UnitaMisura UnitaMisura,
    List<PuntoCostoUnitarioDto> Punti,
    int? CategoriaUtenzaId);

public sealed record PuntoCostoUnitarioDto(
    int BollettaId,
    DateOnly PeriodoDal,
    DateOnly PeriodoAl,
    decimal Consumo,
    decimal Importo,
    decimal CostoUnitario);
