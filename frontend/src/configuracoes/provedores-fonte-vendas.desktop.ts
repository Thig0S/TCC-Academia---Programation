import { HttpBackend, provideHttpClient } from '@angular/common/http';
import { EnvironmentProviders, InjectionToken, Provider } from '@angular/core';
import { isTauri } from '@tauri-apps/api/core';
import { FONTE_VENDAS, FONTE_VENDAS_LOCAL } from '../app/nucleo/dados/fonte-vendas';
import { FonteVendasHttp } from '../app/nucleo/dados/fonte-vendas-http';
import { HttpBackendDesktop } from '../app/nucleo/dados/http-backend-desktop';
import { MODO_APLICACAO } from '../app/nucleo/configuracao/modo-aplicacao';

export const EXECUCAO_EM_TAURI = new InjectionToken<boolean>('Execução dentro do Tauri');

export const provedoresFonteVendas: (Provider | EnvironmentProviders)[] = [
  { provide: MODO_APLICACAO, useValue: 'local' },
  provideHttpClient(),
  { provide: HttpBackend, useClass: HttpBackendDesktop },
  { provide: FONTE_VENDAS_LOCAL, useExisting: FonteVendasHttp },
  { provide: FONTE_VENDAS, useExisting: FONTE_VENDAS_LOCAL },
  { provide: EXECUCAO_EM_TAURI, useValue: isTauri() },
];
