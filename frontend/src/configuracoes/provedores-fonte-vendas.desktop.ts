import { HttpBackend, provideHttpClient } from '@angular/common/http';
import { EnvironmentProviders, Provider } from '@angular/core';
import { HashLocationStrategy, LocationStrategy } from '@angular/common';
import { isTauri } from '@tauri-apps/api/core';
import { FONTE_VENDAS, FONTE_VENDAS_LOCAL } from '../app/nucleo/dados/fonte-vendas';
import { FonteVendasHttp } from '../app/nucleo/dados/fonte-vendas-http';
import { HttpBackendDesktop } from '../app/nucleo/dados/http-backend-desktop';
import { MODO_APLICACAO } from '../app/nucleo/configuracao/modo-aplicacao';
import { EXECUCAO_EM_TAURI } from './execucao-desktop';
import { ADAPTADOR_JANELA_DESKTOP } from './janela-desktop';
import { AdaptadorJanelaTauri } from './janela-tauri';

export const provedoresFonteVendas: (Provider | EnvironmentProviders)[] = [
  { provide: MODO_APLICACAO, useValue: 'local' },
  { provide: LocationStrategy, useClass: HashLocationStrategy },
  provideHttpClient(),
  { provide: HttpBackend, useClass: HttpBackendDesktop },
  { provide: FONTE_VENDAS_LOCAL, useExisting: FonteVendasHttp },
  { provide: FONTE_VENDAS, useExisting: FONTE_VENDAS_LOCAL },
  { provide: EXECUCAO_EM_TAURI, useValue: isTauri() },
  { provide: ADAPTADOR_JANELA_DESKTOP, useClass: AdaptadorJanelaTauri },
];
