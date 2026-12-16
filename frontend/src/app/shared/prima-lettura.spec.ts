import { PrimaLettura } from './prima-lettura';

describe('PrimaLettura', () => {
  const sospesa = () => {
    let concludi!: () => void;
    const promessa = new Promise<void>((fine) => (concludi = fine));
    return { promessa, concludi };
  };
  const conclusa = async (promessa: Promise<void>) => {
    let fatto = false;
    void promessa.then(() => (fatto = true));
    await new Promise((fine) => setTimeout(fine));
    return fatto;
  };

  it('resta in sospeso prima di avvia e si risolve a lettura conclusa', async () => {
    const prima = new PrimaLettura();
    const attesa = prima.pronta();
    expect(await conclusa(attesa)).toBe(false);

    const lettura = sospesa();
    prima.avvia(lettura.promessa);
    expect(await conclusa(attesa)).toBe(false);

    lettura.concludi();
    expect(await conclusa(attesa)).toBe(true);
    expect(await conclusa(prima.pronta())).toBe(true);
  });

  it('a un secondo avvia si attende la nuova lettura', async () => {
    const prima = new PrimaLettura();
    prima.avvia(Promise.resolve());
    const nuova = sospesa();
    prima.avvia(nuova.promessa);
    expect(await conclusa(prima.pronta())).toBe(false);

    nuova.concludi();
    expect(await conclusa(prima.pronta())).toBe(true);
  });
});
