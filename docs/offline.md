# Uso offline

L'app installata (PWA) si apre anche senza rete. Mostra gli ultimi dati letti
e permette di **registrare nuovi movimenti**, che partono da soli quando la
connessione torna. Tutto il resto richiede il server.

## Cosa funziona offline

- **Apertura dell'app.** Il service worker serve la shell. I dati vengono dalla
  copia salvata sul dispositivo all'ultima lettura online.
- **Consultazione.** Si possono vedere:
  - i movimenti degli ultimi 6 mesi già aperti online. Il banner
    "Offline · dati del gg/mm alle hh:mm" dice a quando risalgono;
  - categorie, modalità di pagamento (con il conto collegato), utenze e
    l'elenco delle bollette;
  - i conti con intestatari e saldi (Impostazioni → Conti), con lo stesso
    banner "Offline · dati del gg/mm alle hh:mm". I saldi sono quelli
    dell'ultimo caricamento: non includono i movimenti in coda.

  Dati mai letti online (per esempio un mese non aperto) mostrano
  "Dati non disponibili offline".
- **Nuovi movimenti.** Entrate, uscite e giroconti si salvano sul dispositivo
  con "Salvato sul dispositivo, verrà inviato appena possibile". Restano lì
  anche chiudendo e riaprendo l'app.
  - In Movimenti compaiono nella sezione **Da sincronizzare**. I totali del
    mese non li includono e lo segnalano con "esclusi N movimenti non
    sincronizzati".
  - Finché sono in attesa si possono correggere (tocco) o scartare
    (scorrimento).
- **Indicatori.** Nell'intestazione il chip "Offline" segnala l'assenza di
  rete. Il chip "N da sincronizzare" apre l'elenco della coda e ha il
  comando "Sincronizza ora".

## Cosa non funziona offline

Le azioni sotto mostrano **"Serve la connessione"** e non salvano nulla:

- modificare o eliminare movimenti già registrati sul server;
- bollette e pagamenti;
- categorie, modalità, conti (anche «+ Nuovo…» nel campo Conto della
  modalità), utenze, ricorrenze, soglie;
- abitazioni, membri e inviti;
- regolamenti e impostazioni di ripartizione;
- liste della spesa (vedi [Lista della spesa](#lista-della-spesa));
- importazione di movimenti da Excel (vedi [Importare spese da Excel](importare-spese-da-excel.md)).

Altre differenze offline:

- I movimenti ricorrenti dovuti non vengono generati. Lo fa il server alla
  prima apertura online.
- Nel nuovo movimento, "Pagato da" non è calcolato con le regole di
  ripartizione: al momento dell'invio il server applica la proposta
  predefinita.
- La pagina Bollette non mostra il banner con la data dei dati. Resta solo il
  chip "Offline" nell'intestazione.

## Lista della spesa

Le liste della spesa si **consultano** offline, ma non si modificano.

- **Cosa resta sul dispositivo.** L'elenco delle liste e il contenuto di ogni
  lista aperta online (le ultime 20 per abitazione), con il banner
  "Offline · dati del gg/mm alle hh:mm". Una lista mai aperta su quel
  dispositivo mostra "Dati non disponibili offline".
- **Stampa PDF e Condividi su WhatsApp** funzionano anche offline: usano i
  dati salvati e si preparano sul telefono. Il messaggio di WhatsApp parte
  quando torna la rete.
- **Modifiche solo online.** Creare, rinominare ed eliminare le liste,
  aggiungere, modificare, spuntare ed eliminare gli articoli e "Rimuovi
  acquistati" mostrano "Serve la connessione": nulla viene salvato o messo in
  coda.
- Quando torna la connessione la pagina ricarica i dati dal server.

Per spuntare senza rete al supermercato si può stampare la lista: ogni
articolo ha una casella vuota.

## Invio della coda

- I movimenti partono in ordine di inserimento, ciascuno verso l'abitazione in
  cui è stato inserito. Partono:
  - all'avvio;
  - al ritorno della rete;
  - quando l'app torna in primo piano;
  - con "Sincronizza ora".
- Se il server non risponde, l'invio si riprova dopo 5 s, 30 s, 2 min e poi
  ogni 10 min. Un tentativo anticipato (rete tornata, app riaperta) che
  fallisce non allunga l'attesa.
- **Nessun doppione.** Ogni movimento ha una chiave (`chiaveClient`) generata
  sul telefono. Se la risposta del server va persa, il nuovo invio con la
  stessa chiave riceve il movimento già registrato (`200`) e non ne crea un
  secondo.
- **Da correggere.** Se il server rifiuta il movimento, questo resta in coda
  come "Da correggere: …" con il motivo. Succede quando:
  - la categoria o la modalità è stata disattivata nel frattempo da un altro
    membro;
  - non si è più membri dell'abitazione.

  Gli altri movimenti in coda proseguono. Quello rifiutato si corregge con
  **Correggi** oppure si elimina con **Scarta**. Se non si è più membri
  dell'abitazione si può solo scartare.
- Con la sessione scaduta la coda resta e riparte dopo il nuovo accesso dello
  stesso utente. Con lo sblocco biometrico attivo, l'invio attende lo sblocco.

## Come svuotare la coda

- **Inviarla:** tornare online, oppure toccare il chip "N da sincronizzare" e
  poi "Sincronizza ora".
- **Scartare i singoli movimenti:** in Movimenti → Da sincronizzare, scorrere
  la voce oppure usare il pulsante **Scarta**.
- **Uscire:** Impostazioni → Esci avvisa "Hai N movimenti non sincronizzati"
  e propone:
  - **Sincronizza e esci** (solo online);
  - **Esci comunque**, che cancella la coda e tutti i dati salvati sul
    dispositivo per quell'account;
  - **Annulla**.

  "Esci" dalla schermata di sblocco, invece, chiude la sessione ma conserva
  la coda, che partirà al prossimo accesso dello stesso utente.

## Limiti

- Offline si inseriscono solo nuovi movimenti: niente modifiche ai dati già
  sincronizzati.
- **iOS** può cancellare i dati dei siti poco usati, anche quelli della PWA.
  L'app chiede lo storage persistente (`navigator.storage.persist()`) al
  primo movimento in coda, ma il sistema può non concederlo. Conviene non
  lasciare movimenti in coda per giorni.
- I dati salvati sono per dispositivo e per account (database IndexedDB
  `casa-offline-{uid}`). Un altro account sullo stesso telefono non vede la
  coda del primo.

## Come funziona (per lo sviluppo)

- `core/offline/archivio-locale.ts`: IndexedDB per utente, con gli archivi
  `cache` e `coda`.
- `CacheDatiService`: prova il server (timeout 8 s). In caso di errore di rete
  usa la copia salvata, con origine e data.
- `CodaMovimentiService`: la coda persistente.
- `SincronizzazioneService`: invio, attese tra i tentativi, Web Locks tra più
  schede, rinnovo del token su `401`.
- `ConnettivitaService` e `connettivitaInterceptor`: stato online, che
  considera anche il server irraggiungibile.
- Backend: `POST /movimenti` è idempotente su `ChiaveClient`, con un indice
  unico filtrato su (`AbitazioneId`, `ChiaveClient`).
- Il service worker mette in cache solo la shell (nessun `dataGroups`): i
  dati li gestisce `CacheDatiService`.
