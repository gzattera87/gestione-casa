import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { environment } from '../environments/environment';

import { AppComponent } from './app.component';
import { SbloccoBiometricoService } from './core/sblocco-biometrico.service';

describe('AppComponent', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AppComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: SbloccoBiometricoService, useValue: { bloccato: signal(false) } },
      ],
    }).compileComponents();
  });

  it('mostra l etichetta d ambiente fuori produzione', async () => {
    const fixture = TestBed.createComponent(AppComponent);
    TestBed.inject(HttpTestingController)
      .expectOne(`${environment.apiUrl}/health`)
      .flush({ status: 'ok', ambiente: 'dev' });
    await fixture.whenStable();
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).querySelector('.ambiente')?.textContent).toBe('DEV');
  });
});
