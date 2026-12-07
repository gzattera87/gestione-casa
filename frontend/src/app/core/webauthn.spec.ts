import { vi } from 'vitest';

import { aBase64Url, creaCredenziale, daBase64Url, verificaCredenziale } from './webauthn';

const ID = new Uint8Array([1, 2, 3, 250, 251, 252]);

function authData(flag: number): ArrayBuffer {
  const dati = new Uint8Array(37);
  dati[32] = flag;
  return dati.buffer;
}

describe('webauthn', () => {
  let create: ReturnType<typeof vi.fn>;
  let get: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    create = vi.fn();
    get = vi.fn();
    Object.defineProperty(navigator, 'credentials', { value: { create, get }, configurable: true });
  });

  it('base64url fa andata e ritorno', () => {
    const testo = aBase64Url(ID);
    expect(testo).not.toMatch(/[+/=]/);
    expect(Array.from(daBase64Url(testo))).toEqual(Array.from(ID));
  });

  it('creaCredenziale chiede un autenticatore di piattaforma con verifica obbligatoria', async () => {
    create.mockResolvedValue({ rawId: ID.buffer });

    const id = await creaCredenziale('mario@example.com');

    expect(id).toBe(aBase64Url(ID));
    const opzioni = create.mock.calls[0][0].publicKey as PublicKeyCredentialCreationOptions;
    expect(opzioni.authenticatorSelection).toEqual({
      authenticatorAttachment: 'platform',
      userVerification: 'required',
      residentKey: 'discouraged',
    });
    expect((opzioni.user.id as Uint8Array).length).toBe(16);
  });

  it('creaCredenziale rilancia se l utente annulla', async () => {
    create.mockRejectedValue(new DOMException('annullato', 'NotAllowedError'));
    await expect(creaCredenziale('x')).rejects.toThrow();
  });

  it('verificaCredenziale riesce con la stessa credenziale e flag UV', async () => {
    get.mockResolvedValue({ rawId: ID.buffer, response: { authenticatorData: authData(0x05) } });

    expect(await verificaCredenziale(aBase64Url(ID))).toBe(true);
    const opzioni = get.mock.calls[0][0].publicKey as PublicKeyCredentialRequestOptions;
    expect(opzioni.userVerification).toBe('required');
  });

  it('verificaCredenziale fallisce se l utente annulla', async () => {
    get.mockRejectedValue(new DOMException('annullato', 'NotAllowedError'));
    expect(await verificaCredenziale(aBase64Url(ID))).toBe(false);
  });

  it('verificaCredenziale fallisce con una credenziale diversa', async () => {
    get.mockResolvedValue({ rawId: new Uint8Array([9]).buffer, response: { authenticatorData: authData(0x05) } });
    expect(await verificaCredenziale(aBase64Url(ID))).toBe(false);
  });

  it('verificaCredenziale fallisce senza flag UV', async () => {
    get.mockResolvedValue({ rawId: ID.buffer, response: { authenticatorData: authData(0x01) } });
    expect(await verificaCredenziale(aBase64Url(ID))).toBe(false);
  });
});
