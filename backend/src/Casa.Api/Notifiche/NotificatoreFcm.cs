using Casa.Domain.Promemoria;
using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;

namespace Casa.Api.Notifiche;

/// <summary>
/// Invio con Firebase Cloud Messaging (Firebase Admin SDK). Le credenziali sono le Application
/// Default Credentials: su Cloud Run il service account di runtime, che ha sul progetto Firebase
/// il ruolo <c>roles/firebasecloudmessaging.admin</c>.
/// </summary>
public sealed class NotificatoreFcm : INotificatorePush
{
    /// <summary>Limite di token per una chiamata multicast di FCM.</summary>
    private const int TokenPerChiamata = 500;

    private readonly FirebaseMessaging _messaging;
    private readonly ILogger<NotificatoreFcm> _logger;

    public NotificatoreFcm(string projectId, ILogger<NotificatoreFcm> logger)
    {
        var app = FirebaseApp.GetInstance(nameof(NotificatoreFcm)) ?? FirebaseApp.Create(
            new AppOptions { ProjectId = projectId, Credential = GoogleCredential.GetApplicationDefault() },
            nameof(NotificatoreFcm));
        _messaging = FirebaseMessaging.GetMessaging(app);
        _logger = logger;
    }

    public async Task<IReadOnlyList<EsitoInvio>> InviaAsync(IReadOnlyList<string> token, MessaggioPush messaggio, CancellationToken ct)
    {
        var esiti = new List<EsitoInvio>(token.Count);
        foreach (var blocco in token.Chunk(TokenPerChiamata))
        {
            var risposta = await _messaging.SendEachForMulticastAsync(new MulticastMessage
            {
                // L'SDK web (getToken) restituisce registration token, non Installation ID (Fids):
                // Tokens resta l'API corretta finché il frontend non passa alle FID.
#pragma warning disable CS0618
                Tokens = blocco,
#pragma warning restore CS0618
                // Messaggio solo "data": la notifica la mostra casa-sw.js (onBackgroundMessage). Con il
                // campo "notification" la mostrerebbe anche ngsw-worker.js, importato nello stesso
                // service worker, e arriverebbe due volte.
                Data = DatiConTesto(messaggio),
                Webpush = new WebpushConfig
                {
                    Headers = new Dictionary<string, string> { ["Urgency"] = "high" },
                },
            }, ct);

            for (var i = 0; i < blocco.Length; i++)
            {
                var r = risposta.Responses[i];
                esiti.Add(new EsitoInvio(blocco[i], Esito(r)));
                if (!r.IsSuccess)
                {
                    _logger.LogWarning("Invio FCM non riuscito: {Codice} {Messaggio}",
                        r.Exception?.MessagingErrorCode, r.Exception?.Message);
                }
            }
        }
        return esiti;
    }

    /// <summary>Dati del messaggio più titolo e testo, letti dal service worker.</summary>
    public static Dictionary<string, string> DatiConTesto(MessaggioPush messaggio) =>
        new(messaggio.Dati) { ["titolo"] = messaggio.Titolo, ["testo"] = messaggio.Testo };

    private static EsitoToken Esito(SendResponse risposta) => risposta switch
    {
        { IsSuccess: true } => EsitoToken.Inviato,
        { Exception.MessagingErrorCode: MessagingErrorCode.Unregistered or MessagingErrorCode.InvalidArgument } => EsitoToken.NonValido,
        _ => EsitoToken.Errore,
    };
}
