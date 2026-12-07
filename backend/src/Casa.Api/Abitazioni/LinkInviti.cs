namespace Casa.Api.Abitazioni;

/// <summary>
/// Costruisce il link d'invito <c>{app}/invito/{codice}</c>. L'indirizzo dell'app è l'Origin
/// della richiesta se è fra quelle ammesse (es. localhost in sviluppo, Firebase Hosting),
/// altrimenti quello predefinito: <c>App:Url</c> o <c>https://{progetto}.web.app</c>.
/// Così l'app nativa (Capacitor) condivide comunque il link web.
/// </summary>
public sealed class LinkInviti(IEnumerable<string> originiAmmesse, string urlPredefinito)
{
    private readonly HashSet<string> _origini = new(originiAmmesse.Select(Normalizza), StringComparer.OrdinalIgnoreCase);
    private readonly string _predefinito = Normalizza(urlPredefinito);

    public string Per(HttpContext http, string codice)
    {
        var origin = http.Request.Headers.Origin.ToString();
        var baseUrl = origin.Length > 0 && _origini.Contains(Normalizza(origin)) ? Normalizza(origin) : _predefinito;
        return $"{baseUrl}/invito/{Uri.EscapeDataString(codice)}";
    }

    private static string Normalizza(string url) => url.TrimEnd('/');
}
