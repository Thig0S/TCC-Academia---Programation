import { InjectionToken } from '@angular/core';

export const EXECUCAO_EM_TAURI = new InjectionToken<boolean>('Execução dentro do Tauri', {
  providedIn: 'root',
  factory: () => false,
});
