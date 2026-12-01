import { InjectionToken } from '@angular/core';

export interface AdaptadorJanelaDesktop {
  aoSolicitarFechamento(callback: () => boolean): Promise<void>;
  destruir(): Promise<void>;
}

export const ADAPTADOR_JANELA_DESKTOP = new InjectionToken<AdaptadorJanelaDesktop | null>(
  'Adaptador da janela desktop',
  { providedIn: 'root', factory: () => null },
);
