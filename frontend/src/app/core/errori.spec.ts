import { HttpErrorResponse } from '@angular/common/http';

import { messaggioErrore } from './errori';

describe('messaggioErrore', () => {
  it('usa il primo errore di validazione', () => {
    const errore = new HttpErrorResponse({
      status: 400,
      error: {
        title: 'One or more validation errors occurred.',
        errors: { TitolareUtenteId: ['Il titolare deve essere un membro.'] },
      },
    });

    expect(messaggioErrore(errore)).toBe('Il titolare deve essere un membro.');
  });

  it('usa il detail di un conflitto', () => {
    const errore = new HttpErrorResponse({
      status: 409,
      error: { title: 'Operazione non consentita', detail: 'Esiste già.' },
    });

    expect(messaggioErrore(errore)).toBe('Esiste già.');
  });

  it('segnala il server irraggiungibile', () => {
    expect(messaggioErrore(new HttpErrorResponse({ status: 0 }))).toContain('connessione');
  });
});
