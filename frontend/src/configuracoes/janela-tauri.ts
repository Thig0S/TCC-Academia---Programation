import { Injectable } from '@angular/core';
import { getCurrentWindow } from '@tauri-apps/api/window';
import type { AdaptadorJanelaDesktop } from './janela-desktop';

@Injectable()
export class AdaptadorJanelaTauri implements AdaptadorJanelaDesktop {
  async aoSolicitarFechamento(callback: () => boolean): Promise<void> {
    await getCurrentWindow().onCloseRequested((evento) => {
      if (callback()) evento.preventDefault();
    });
  }

  async destruir(): Promise<void> {
    await getCurrentWindow().destroy();
  }
}
