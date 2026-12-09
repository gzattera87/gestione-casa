namespace Casa.Domain.Promemoria;

/// <summary>Notifica push: titolo e testo visibili, dati per l'app (es. la pagina da aprire).</summary>
public sealed record MessaggioPush(string Titolo, string Testo, IReadOnlyDictionary<string, string> Dati);
