/**
 * Verifica biometrica locale tramite WebAuthn (autenticatore di piattaforma).
 * Non c'è un server che verifica la firma: la credenziale serve solo a far
 * chiedere al sistema operativo impronta o Face ID (vedi design D1).
 */

/** Bit "User Verified" nei flag di authenticatorData (byte 32). */
const FLAG_UV = 0x04;

function casuali(lunghezza: number): Uint8Array<ArrayBuffer> {
  return crypto.getRandomValues(new Uint8Array(lunghezza));
}

export function aBase64Url(dati: ArrayBuffer | Uint8Array): string {
  const byte = dati instanceof Uint8Array ? dati : new Uint8Array(dati);
  let binario = '';
  for (const b of byte) {
    binario += String.fromCharCode(b);
  }
  return btoa(binario).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
}

export function daBase64Url(testo: string): Uint8Array<ArrayBuffer> {
  const base64 = testo.replace(/-/g, '+').replace(/_/g, '/');
  const binario = atob(base64 + '='.repeat((4 - (base64.length % 4)) % 4));
  const byte = new Uint8Array(binario.length);
  for (let i = 0; i < binario.length; i++) {
    byte[i] = binario.charCodeAt(i);
  }
  return byte;
}

function stessiByte(a: ArrayBuffer, b: Uint8Array): boolean {
  const va = new Uint8Array(a);
  return va.length === b.length && va.every((x, i) => x === b[i]);
}

/**
 * Registra una credenziale di piattaforma con verifica dell'utente obbligatoria
 * (il sistema chiede impronta o Face ID). Restituisce l'id in base64url.
 * Rilancia l'errore del browser se l'utente annulla o la verifica fallisce.
 */
export async function creaCredenziale(nomeUtente: string): Promise<string> {
  const credenziale = (await navigator.credentials.create({
    publicKey: {
      challenge: casuali(32),
      rp: { name: 'Casa' },
      // Id utente casuale: il Firebase UID non esce dal dispositivo.
      user: { id: casuali(16), name: nomeUtente, displayName: nomeUtente },
      pubKeyCredParams: [
        { type: 'public-key', alg: -7 },
        { type: 'public-key', alg: -257 },
      ],
      authenticatorSelection: {
        authenticatorAttachment: 'platform',
        userVerification: 'required',
        residentKey: 'discouraged',
      },
      attestation: 'none',
      timeout: 60_000,
    },
  })) as PublicKeyCredential | null;
  if (!credenziale) {
    throw new Error('Nessuna credenziale creata');
  }
  return aBase64Url(credenziale.rawId);
}

/**
 * Chiede la verifica biometrica con la credenziale indicata. Restituisce true
 * solo se il browser restituisce quella credenziale con il flag UV attivo;
 * false se l'utente annulla o la verifica fallisce.
 */
export async function verificaCredenziale(idCredenziale: string): Promise<boolean> {
  const id = daBase64Url(idCredenziale);
  try {
    const credenziale = (await navigator.credentials.get({
      publicKey: {
        challenge: casuali(32),
        allowCredentials: [{ type: 'public-key', id }],
        userVerification: 'required',
        timeout: 60_000,
      },
    })) as PublicKeyCredential | null;
    if (!credenziale || !stessiByte(credenziale.rawId, id)) {
      return false;
    }
    const authData = new Uint8Array((credenziale.response as AuthenticatorAssertionResponse).authenticatorData);
    return authData.length > 32 && (authData[32] & FLAG_UV) !== 0;
  } catch {
    return false;
  }
}
