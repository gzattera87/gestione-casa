import type { AlertController } from '@ionic/angular';

/** Il nome digitato conferma se coincide con quello dell'abitazione (spazi e maiuscole ignorati). */
export function nomeConfermato(digitato: string | null | undefined, nome: string): boolean {
  return (digitato ?? '').trim().toLocaleLowerCase('it') === nome.trim().toLocaleLowerCase('it');
}

/**
 * Chiede di digitare il nome dell'abitazione prima di un'operazione irreversibile
 * (eliminazione). Il pulsante di conferma non chiude l'alert finché il nome non coincide.
 */
export async function confermaConNome(
  alerts: AlertController,
  opzioni: { nome: string; titolo: string; messaggio: string; azione: string },
): Promise<boolean> {
  const alert = await alerts.create({
    header: opzioni.titolo,
    message: `${opzioni.messaggio} Per confermare digita il nome dell'abitazione: ${opzioni.nome}`,
    inputs: [
      { name: 'nome', type: 'text', placeholder: opzioni.nome, attributes: { 'aria-label': 'Nome abitazione' } },
    ],
    buttons: [
      { text: 'Annulla', role: 'cancel' },
      {
        text: opzioni.azione,
        role: 'destructive',
        cssClass: 'alert-button-danger',
        handler: (valori: { nome?: string }) => {
          if (!nomeConfermato(valori.nome, opzioni.nome)) {
            alert.message = `Il nome non corrisponde. Digita esattamente: ${opzioni.nome}`;
            return false;
          }
          return true;
        },
      },
    ],
  });
  await alert.present();
  const { role } = await alert.onDidDismiss();
  return role === 'destructive';
}

/** Dati di un'abitazione chiesti con un alert (creazione o modifica); null se annullato. */
export async function chiediDatiAbitazione(
  alerts: AlertController,
  opzioni: { titolo: string; azione: string; nome?: string; indirizzo?: string | null },
): Promise<{ nome: string; indirizzo: string | null } | null> {
  const alert = await alerts.create({
    header: opzioni.titolo,
    inputs: [
      {
        name: 'nome',
        type: 'text',
        placeholder: 'Nome (es. Casa al mare)',
        value: opzioni.nome ?? '',
        attributes: { maxlength: 60, 'aria-label': 'Nome' },
      },
      {
        name: 'indirizzo',
        type: 'text',
        placeholder: 'Indirizzo (facoltativo)',
        value: opzioni.indirizzo ?? '',
        attributes: { maxlength: 200, 'aria-label': 'Indirizzo' },
      },
    ],
    buttons: [
      { text: 'Annulla', role: 'cancel' },
      {
        text: opzioni.azione,
        role: 'confirm',
        handler: (valori: { nome?: string }) => {
          if (!valori.nome?.trim()) {
            alert.message = 'Il nome è obbligatorio.';
            return false;
          }
          return true;
        },
      },
    ],
  });
  await alert.present();
  const { role, data } = await alert.onDidDismiss<{ values: { nome: string; indirizzo: string } }>();
  if (role !== 'confirm' || !data) {
    return null;
  }
  const indirizzo = data.values.indirizzo?.trim();
  return { nome: data.values.nome.trim(), indirizzo: indirizzo ? indirizzo : null };
}
