/* eslint-disable */
/*
 * Service worker di Casa: quello di Angular (cache e funzionamento offline) più Firebase Cloud
 * Messaging (notifiche push). Una pagina può avere un solo service worker per scope, quindi i due
 * convivono qui. Lo registra main.ts con l'URL costruito da `urlServiceWorker()`, che passa nella
 * query la versione dell'SDK Firebase dell'app (gli script compat devono essere della stessa
 * versione) e la configurazione pubblica del progetto.
 */
importScripts('./ngsw-worker.js');

const parametri = new URL(self.location.href).searchParams;
const versione = parametri.get('firebase');

if (versione) {
  importScripts(
    `https://www.gstatic.com/firebasejs/${versione}/firebase-app-compat.js`,
    `https://www.gstatic.com/firebasejs/${versione}/firebase-messaging-compat.js`,
  );

  firebase.initializeApp({
    apiKey: parametri.get('apiKey'),
    projectId: parametri.get('projectId'),
    messagingSenderId: parametri.get('messagingSenderId'),
    appId: parametri.get('appId'),
  });

  // Il backend invia messaggi solo "data" (titolo e testo dentro data): la notifica la mostra
  // questo handler. Con il campo "notification" la mostrerebbe anche ngsw-worker.js.
  firebase.messaging().onBackgroundMessage((messaggio) => {
    const dati = messaggio.data || {};
    if (!dati.titolo) {
      return;
    }
    return self.registration.showNotification(dati.titolo, {
      body: dati.testo || '',
      icon: '/icons/icon-192.png',
      badge: '/icons/icon-monochrome-512.png',
      // Una sola notifica visibile per abitazione: la nuova sostituisce la precedente.
      tag: dati.abitazioneId ? `bollette-${dati.abitazioneId}` : dati.tipo,
      data: { url: dati.url || '/' },
    });
  });
}

// Tocco sulla notifica: porta in primo piano l'app (che naviga all'URL) oppure la apre.
self.addEventListener('notificationclick', (evento) => {
  const url = evento.notification.data && evento.notification.data.url;
  if (!url) {
    return;
  }
  evento.notification.close();
  evento.waitUntil(apri(url));
});

async function apri(url) {
  const finestre = await self.clients.matchAll({ type: 'window', includeUncontrolled: true });
  for (const finestra of finestre) {
    if ('focus' in finestra) {
      finestra.postMessage({ tipo: 'casa-apri', url });
      return finestra.focus();
    }
  }
  return self.clients.openWindow(url);
}
