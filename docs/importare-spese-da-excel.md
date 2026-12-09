# Importare spese da Excel

Per inserire molti movimenti in un colpo solo si scarica un modello Excel
dell'abitazione, lo si compila con calma e lo si ricarica. Si arriva alla
pagina da **Movimenti → icona "Importa da Excel"** (in alto a destra).

L'importazione richiede la connessione: offline le azioni sono disabilitate
(vedi [uso offline](offline.md)).

## Come funziona

1. **Scarica il modello.** Il file `modello-movimenti.xlsx` contiene:
   - il foglio **Movimenti**, con le colonne Data, Tipo, Importo, Categoria,
     Modalità di pagamento, Fornitore e Descrizione;
   - il foglio **Istruzioni**;
   - un foglio **Elenchi** nascosto, da cui vengono i menu a tendina.

   Categorie, modalità e fornitori **attivi** dell'abitazione sono proposti
   come menu a tendina. Se ne aggiungi o ne disattivi, riscarica il modello.
2. **Compila il foglio Movimenti**, una riga per movimento.
3. **Carica il file.** L'app mostra un'anteprima riga per riga. Non viene
   registrato nulla.
4. **Controlla e importa.** Se tutte le righe sono valide, tocca "Importa".
   I movimenti compaiono nei mesi corrispondenti.

## Formato dei campi

| Colonna | Obbligatoria | Formato |
|---|---|---|
| Data | sì | data di Excel, oppure testo `gg/mm/aaaa` (es. `25/12/2026`) o `aaaa-mm-gg` |
| Tipo | sì | `Entrata` o `Uscita` (maiuscole indifferenti) |
| Importo | sì | numero positivo con al massimo 2 decimali; come testo `1.234,50` (virgola decimale, punto per le migliaia) |
| Categoria | sì | una categoria attiva, **dello stesso tipo** del movimento |
| Modalità di pagamento | sì | una modalità attiva |
| Fornitore | no | un fornitore attivo |
| Descrizione | no | al massimo 200 caratteri |

- Categoria, modalità e fornitore si riconoscono per nome, senza distinguere
  maiuscole e minuscole e ignorando gli spazi ai bordi.
- Le colonne si trovano per intestazione: puoi riordinarle, ma non rinominarle.
- Le righe completamente vuote sono ignorate.

## Anteprima e conferma

Ogni riga ha uno stato:

- **Valida**: pronta per l'importazione, selezionata.
- **Errore**: i motivi sono scritti sotto la riga, con il numero di riga del
  file. Finché c'è una riga in errore "Importa" è disabilitato: correggi il
  file e ricaricalo.
- **Possibile duplicato**: esiste già un movimento con la stessa data, tipo,
  importo, modalità e categoria. La riga arriva **deselezionata**; selezionala
  se vuoi importarla comunque.

La conferma è tutto-o-niente: i movimenti si registrano in un'unica
operazione e, se qualcosa non va (per esempio una categoria disattivata nel
frattempo), non viene salvato nulla.

I movimenti importati sono movimenti normali: l'autore è chi importa e non
hanno ripartizione della spesa.

## Limiti

- Solo file `.xlsx`, fino a **1 MB** e **500 righe** dati.
- Si legge il foglio "Movimenti" (o il primo foglio del file).
- Giroconti, ripartizione della spesa, pagamento delle bollette e creazione di
  nuove anagrafiche si fanno dal modulo dell'app, non dal file.
- Il file caricato è elaborato in memoria: non viene salvato e il server non
  registra nei log importi o descrizioni.
- Importare due volte lo stesso file crea due volte i movimenti: la seconda
  anteprima li segnala come possibili duplicati.
