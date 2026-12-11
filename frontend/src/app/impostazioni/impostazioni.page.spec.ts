import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { AlertController, ToastController, type ToggleCustomEvent } from '@ionic/angular';
import { vi } from 'vitest';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { AmbienteService } from '../core/ambiente.service';
import { AuthService } from '../core/auth.service';
import { NotificheService } from '../core/notifiche.service';
import { ArchivioUtenteService } from '../core/offline/archivio-locale';
import { CodaMovimentiService } from '../core/offline/coda-movimenti.service';
import { SincronizzazioneService } from '../core/offline/sincronizzazione.service';
import { SbloccoBiometricoService } from '../core/sblocco-biometrico.service';
import { versioneApp } from '../core/versione';

import { ImpostazioniPage } from './impostazioni.page';

/** Sezione Notifiche inerte: le sue prove sono in notifiche-impostazioni.component.spec.ts. */
function notificheFinte(): Partial<Record<keyof NotificheService, unknown>> {
  return {
    stato: signal('verifica'),
    inizializza: vi.fn().mockResolvedValue(undefined),
    dispositivi: vi.fn().mockResolvedValue([]),
    preferenze: vi.fn().mockResolvedValue({ promemoriaBollette: true, giorniPreavviso: 3 }),
  };
}

describe('ImpostazioniPage: sblocco biometrico', () => {
  const disponibile = signal(false);
  const attivo = signal(false);
  const sblocco = {
    disponibile,
    attivo,
    inizializza: vi.fn().mockResolvedValue(undefined),
    attiva: vi.fn(),
    disattiva: vi.fn().mockResolvedValue(undefined),
    timeoutMinuti: signal(5),
    impostaTimeout: vi.fn().mockResolvedValue(undefined),
  };
  const toast = { create: vi.fn().mockResolvedValue({ present: vi.fn() }) };

  beforeEach(async () => {
    disponibile.set(false);
    attivo.set(false);
    sblocco.attiva.mockReset();
    toast.create.mockClear();
    await TestBed.configureTestingModule({
      imports: [ImpostazioniPage],
      providers: [
        provideRouter([]),
        { provide: AmbienteService, useValue: { versioneApi: signal(null) } },
        { provide: AuthService, useValue: { esci: vi.fn() } },
        { provide: NotificheService, useValue: notificheFinte() },
        {
          provide: AbitazioneCorrenteService,
          useValue: {
            me: signal(null),
            abitazione: signal(null),
            abitazioni: signal([]),
            abitazioneId: signal(null),
          },
        },
        { provide: SbloccoBiometricoService, useValue: sblocco },
        { provide: ToastController, useValue: toast },
        { provide: AlertController, useValue: { create: vi.fn() } },
      ],
    }).compileComponents();
  });

  function crea(): { el: HTMLElement; pagina: ImpostazioniPage } {
    const fixture = TestBed.createComponent(ImpostazioniPage);
    fixture.detectChanges();
    return { el: fixture.nativeElement as HTMLElement, pagina: fixture.componentInstance };
  }

  function evento(checked: boolean): { evento: ToggleCustomEvent; target: { checked: boolean } } {
    const target = { checked };
    return { evento: { detail: { checked }, target } as unknown as ToggleCustomEvent, target };
  }

  it('senza biometria disponibile l opzione non c è', () => {
    expect(crea().el.querySelector('ion-toggle.sblocco-biometrico')).toBeNull();
  });

  it('con biometria disponibile mostra l opzione, disattivata', () => {
    disponibile.set(true);
    const toggle = crea().el.querySelector('ion-toggle.sblocco-biometrico') as HTMLIonToggleElement | null;
    expect(toggle).not.toBeNull();
    expect(toggle!.checked).toBe(false);
  });

  it('a sblocco spento non mostra la scelta del tempo di blocco', () => {
    disponibile.set(true);
    expect(crea().el.querySelector('ion-select.tempo-blocco')).toBeNull();
  });

  it('a sblocco attivo mostra il tempo di blocco, 5 minuti', () => {
    disponibile.set(true);
    attivo.set(true);
    const select = crea().el.querySelector('ion-select.tempo-blocco') as HTMLIonSelectElement | null;
    expect(select).not.toBeNull();
    expect(select!.value).toBe(5);
  });

  it('cambiare il tempo di blocco lo salva', () => {
    disponibile.set(true);
    attivo.set(true);
    const select = crea().el.querySelector('ion-select.tempo-blocco')!;

    select.dispatchEvent(new CustomEvent('ionChange', { detail: { value: 15 } }));

    expect(sblocco.impostaTimeout).toHaveBeenCalledWith(15);
  });

  it('attivazione riuscita mostra una conferma', async () => {
    sblocco.attiva.mockResolvedValue(true);
    const { evento: e, target } = evento(true);

    await crea().pagina.cambiaSblocco(e);

    expect(target.checked).toBe(true);
    expect(toast.create).toHaveBeenCalledWith(expect.objectContaining({ color: 'success' }));
  });

  it('attivazione annullata riporta l interruttore su off', async () => {
    sblocco.attiva.mockResolvedValue(false);
    const { evento: e, target } = evento(true);

    await crea().pagina.cambiaSblocco(e);

    expect(target.checked).toBe(false);
    expect(toast.create).toHaveBeenCalledWith(expect.objectContaining({ color: 'warning' }));
  });

  it('spegnere l interruttore disattiva lo sblocco', async () => {
    await crea().pagina.cambiaSblocco(evento(false).evento);
    expect(sblocco.disattiva).toHaveBeenCalled();
  });
});

describe('ImpostazioniPage: informazioni sulle versioni', () => {
  const versioneApi = signal<string | null>(null);
  const semantica = versioneApp.split('+')[0];

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ImpostazioniPage],
      providers: [
        provideRouter([]),
        { provide: AmbienteService, useValue: { versioneApi } },
        { provide: AuthService, useValue: { esci: vi.fn() } },
        { provide: NotificheService, useValue: notificheFinte() },
        {
          provide: AbitazioneCorrenteService,
          useValue: {
            me: signal(null),
            abitazione: signal(null),
            abitazioni: signal([]),
            abitazioneId: signal(null),
          },
        },
        {
          provide: SbloccoBiometricoService,
          useValue: {
            disponibile: signal(false),
            attivo: signal(false),
            inizializza: vi.fn().mockResolvedValue(undefined),
          },
        },
        { provide: ToastController, useValue: { create: vi.fn() } },
        { provide: AlertController, useValue: { create: vi.fn() } },
      ],
    }).compileComponents();
  });

  function mostra(api: string | null): { app: string; api: string; avviso: Element | null } {
    versioneApi.set(api);
    const fixture = TestBed.createComponent(ImpostazioniPage);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    const nota = (classe: string) => el.querySelector(`ion-item.${classe} ion-note`)!.textContent!.trim();
    return { app: nota('versione-app'), api: nota('versione-api'), avviso: el.querySelector('.versioni-diverse') };
  }

  it('versioni allineate: mostra entrambe senza avvisi', () => {
    const pagina = mostra(versioneApp);

    expect(pagina.app).toBe(versioneApp);
    expect(pagina.api).toBe(versioneApp);
    expect(pagina.avviso).toBeNull();
  });

  it('solo metadati diversi: nessun avviso', () => {
    const pagina = mostra(`${semantica}+44.def5678`);

    expect(pagina.api).toBe(`${semantica}+44.def5678`);
    expect(pagina.avviso).toBeNull();
  });

  it('versioni disallineate: mostra l avviso', () => {
    const pagina = mostra('999.0.0+45.abc1234');

    expect(pagina.avviso?.textContent).toContain('App e API hanno versioni diverse');
  });

  it('API non raggiungibili: "non disponibile" senza avvisi', () => {
    const pagina = mostra(null);

    expect(pagina.app).toBe(versioneApp);
    expect(pagina.api).toBe('non disponibile');
    expect(pagina.avviso).toBeNull();
  });
});

describe('ImpostazioniPage: logout con movimenti non sincronizzati', () => {
  const numero = signal(0);
  const ordine: string[] = [];
  const auth = { esci: vi.fn(async () => void ordine.push('logout')) };
  const coda = { numero, svuotaMemoria: vi.fn(() => ordine.push('svuota')) };
  const archivio = { eliminaDatiUtente: vi.fn(async () => void ordine.push('elimina-db')) };
  const sincronizzazione = { ferma: vi.fn(), sincronizza: vi.fn() };
  const alert = { create: vi.fn() };
  let ruoli: string[];

  beforeEach(async () => {
    vi.clearAllMocks();
    ordine.length = 0;
    numero.set(0);
    ruoli = [];
    alert.create.mockImplementation(async () => ({
      present: vi.fn(),
      onDidDismiss: vi.fn(async () => ({ role: ruoli.shift() })),
    }));
    await TestBed.configureTestingModule({
      imports: [ImpostazioniPage],
      providers: [
        provideRouter([]),
        { provide: AmbienteService, useValue: { versioneApi: signal(null) } },
        { provide: AuthService, useValue: auth },
        { provide: NotificheService, useValue: notificheFinte() },
        {
          provide: AbitazioneCorrenteService,
          useValue: {
            me: signal(null),
            abitazione: signal(null),
            abitazioni: signal([]),
            abitazioneId: signal(null),
            reimposta: vi.fn().mockResolvedValue(undefined),
          },
        },
        {
          provide: SbloccoBiometricoService,
          useValue: {
            disponibile: signal(false),
            attivo: signal(false),
            inizializza: vi.fn().mockResolvedValue(undefined),
          },
        },
        { provide: ToastController, useValue: { create: vi.fn() } },
        { provide: AlertController, useValue: alert },
        { provide: CodaMovimentiService, useValue: coda },
        { provide: ArchivioUtenteService, useValue: archivio },
        { provide: SincronizzazioneService, useValue: sincronizzazione },
      ],
    }).compileComponents();
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
  });

  const pagina = () => TestBed.createComponent(ImpostazioniPage).componentInstance;
  const pulsanti = () =>
    (alert.create.mock.calls.at(-1) as unknown as [{ buttons: { text: string }[] }])[0].buttons.map((b) => b.text);

  it('Logout con coda: avvisa che andranno persi e offre le tre scelte', async () => {
    numero.set(2);
    ruoli = ['cancel'];

    await pagina().esci();

    expect(alert.create).toHaveBeenCalledWith(
      expect.objectContaining({ header: 'Hai 2 movimenti non sincronizzati', message: 'Uscendo verranno persi.' }),
    );
    expect(pulsanti()).toEqual(['Sincronizza e esci', 'Esci comunque', 'Annulla']);
    // Annulla: si resta dentro, nulla viene cancellato.
    expect(auth.esci).not.toHaveBeenCalled();
    expect(archivio.eliminaDatiUtente).not.toHaveBeenCalled();
  });

  it('offline non propone "Sincronizza e esci"', async () => {
    numero.set(1);
    ruoli = ['cancel'];
    const onLine = vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);

    try {
      await pagina().esci();
    } finally {
      onLine.mockRestore();
    }

    expect(pulsanti()).toEqual(['Esci comunque', 'Annulla']);
  });

  it('Altro account sullo stesso telefono: "Esci comunque" elimina coda e dati salvati prima del logout', async () => {
    numero.set(2);
    ruoli = ['destructive'];

    await pagina().esci();

    expect(sincronizzazione.ferma).toHaveBeenCalled();
    expect(ordine).toEqual(['svuota', 'elimina-db', 'logout']);
  });

  it('"Sincronizza e esci": invia la coda e, se si svuota, esce', async () => {
    numero.set(2);
    ruoli = ['sincronizza'];
    sincronizzazione.sincronizza.mockImplementation(async () => numero.set(0));

    await pagina().esci();

    expect(sincronizzazione.sincronizza).toHaveBeenCalledTimes(1);
    expect(alert.create).toHaveBeenCalledTimes(1);
    expect(auth.esci).toHaveBeenCalled();
  });

  it('senza coda esce subito, eliminando comunque i dati salvati', async () => {
    await pagina().esci();

    expect(alert.create).not.toHaveBeenCalled();
    expect(ordine).toEqual(['svuota', 'elimina-db', 'logout']);
  });
});
