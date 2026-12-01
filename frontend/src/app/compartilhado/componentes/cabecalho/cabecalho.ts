import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { EXECUCAO_EM_TAURI } from '../../../../configuracoes/execucao-desktop';

@Component({
  selector: 'app-cabecalho',
  templateUrl: './cabecalho.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Cabecalho {
  protected readonly execucaoTauri = inject(EXECUCAO_EM_TAURI);
  readonly titulo = input.required<string>();
  readonly compacto = input(false);
}
