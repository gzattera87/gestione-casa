import { HttpClient, HttpErrorResponse, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TimeoutError, firstValueFrom } from 'rxjs';
import { vi } from 'vitest';

import { environment } from '../../../environments/environment';

import { ConnettivitaService, connettivitaInterceptor, erroreDiRete } from './connettivita.service';

describe('ConnettivitaService', () => {
  let onLine: ReturnType<typeof vi.spyOn>;

  beforeEach(() => {
    onLine = vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(true);
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([connettivitaInterceptor])), provideHttpClientTesting()],
    });
  });

  afterEach(() => onLine.mockRestore());

  it('parte dallo stato di navigator.onLine', () => {
    onLine.mockReturnValue(false);
    expect(TestBed.inject(ConnettivitaService).online()).toBe(false);
  });

  it('segue gli eventi online e offline e avvisa al ritorno della rete', () => {
    const servizio = TestBed.inject(ConnettivitaService);
    const azione = vi.fn();
    servizio.quandoTornaOnline(azione);

    window.dispatchEvent(new Event('offline'));
    expect(servizio.online()).toBe(false);
    expect(azione).not.toHaveBeenCalled();

    window.dispatchEvent(new Event('online'));
    expect(servizio.online()).toBe(true);
    expect(azione).toHaveBeenCalledTimes(1);
  });

  it('un errore di rete delle API segna offline, una risposta del server online', async () => {
    const servizio = TestBed.inject(ConnettivitaService);
    const http = TestBed.inject(HttpClient);
    const controller = TestBed.inject(HttpTestingController);
    const url = `${environment.apiUrl}/api/v1/me`;

    const fallita = firstValueFrom(http.get(url)).catch((e: unknown) => e);
    controller.expectOne(url).error(new ProgressEvent('error'));
    expect(erroreDiRete(await fallita)).toBe(true);
    expect(servizio.online()).toBe(false);

    // Anche un 500 dimostra che il server è raggiungibile.
    const errore = firstValueFrom(http.get(url)).catch((e: unknown) => e);
    controller.expectOne(url).flush({}, { status: 500, statusText: 'Errore' });
    await errore;
    expect(servizio.online()).toBe(true);
  });

  it('erroreDiRete riconosce status 0 e timeout, non gli errori del server', () => {
    expect(erroreDiRete(new HttpErrorResponse({ status: 0 }))).toBe(true);
    expect(erroreDiRete(new TimeoutError())).toBe(true);
    expect(erroreDiRete(new HttpErrorResponse({ status: 400 }))).toBe(false);
    expect(erroreDiRete(new Error('x'))).toBe(false);
  });
});
