import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Preferences } from '@capacitor/preferences';

import { environment } from '../../environments/environment';

import { AbitazioneCorrenteService } from './abitazione-corrente.service';
import type { Me } from './modelli';
import { provideCacheSoloServer } from './offline/testing';

const ME: Me = {
  id: 1,
  email: 'mario@example.com',
  nomeVisualizzato: 'Mario',
  abitazioni: [
    { id: 10, nome: 'Casa Milano', ruolo: 'Amministratore' },
    { id: 20, nome: 'Casa al mare', ruolo: 'Membro' },
  ],
};

describe('AbitazioneCorrenteService', () => {
  let servizio: AbitazioneCorrenteService;
  let http: HttpTestingController;

  beforeEach(async () => {
    await Preferences.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideCacheSoloServer()],
    });
    servizio = TestBed.inject(AbitazioneCorrenteService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function inizializzaCon(me: Me): Promise<void> {
    const caricamento = servizio.inizializza();
    http.expectOne(`${environment.apiUrl}/api/v1/me`).flush(me);
    await caricamento;
  }

  it('senza preferenza salvata usa la prima abitazione', async () => {
    await inizializzaCon(ME);

    expect(servizio.abitazioneId()).toBe(10);
    expect(servizio.abitazione()?.nome).toBe('Casa Milano');
  });

  it("riusa l'abitazione salvata sul dispositivo", async () => {
    await Preferences.set({ key: 'abitazioneCorrenteId', value: '20' });

    await inizializzaCon(ME);

    expect(servizio.abitazioneId()).toBe(20);
  });

  it("se l'abitazione salvata non è più accessibile usa la prima disponibile", async () => {
    await Preferences.set({ key: 'abitazioneCorrenteId', value: '99' });

    await inizializzaCon(ME);

    expect(servizio.abitazioneId()).toBe(10);
  });

  it('la selezione cambia gli URL e viene ricordata', async () => {
    await inizializzaCon(ME);

    await servizio.seleziona(20);

    expect(servizio.urlApi('movimenti')).toBe(`${environment.apiUrl}/api/v1/abitazioni/20/movimenti`);
    expect((await Preferences.get({ key: 'abitazioneCorrenteId' })).value).toBe('20');
  });

  it('ignora la selezione di un abitazione non presente', async () => {
    await inizializzaCon(ME);

    await servizio.seleziona(99);

    expect(servizio.abitazioneId()).toBe(10);
  });

  it("all'uscita dimentica abitazione e preferenza", async () => {
    await inizializzaCon(ME);

    await servizio.reimposta();

    expect(servizio.abitazioneId()).toBeNull();
    expect(servizio.me()).toBeNull();
    expect((await Preferences.get({ key: 'abitazioneCorrenteId' })).value).toBeNull();
  });
});
