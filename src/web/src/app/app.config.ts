import { provideHttpClient, withXsrfConfiguration } from '@angular/common/http';
import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding()),
    // O HttpClient lê o cookie XSRF-TOKEN e o envia no cabeçalho X-XSRF-TOKEN em todo
    // POST/PUT/DELETE para URLs relativas. Os nomes são o padrão; ficam explícitos
    // porque precisam bater com a API (ProtecaoCsrf.cs).
    provideHttpClient(
      withXsrfConfiguration({ cookieName: 'XSRF-TOKEN', headerName: 'X-XSRF-TOKEN' }),
    ),
  ],
};
