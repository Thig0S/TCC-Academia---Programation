import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Cabecalho } from '../../compartilhado/componentes/cabecalho/cabecalho';
import { ServicoTema } from '../../nucleo/configuracao/servico-tema';

@Component({
  selector: 'app-configuracoes',
  imports: [Cabecalho],
  templateUrl: './configuracoes.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Configuracoes {
  protected readonly servicoTema = inject(ServicoTema);
}
