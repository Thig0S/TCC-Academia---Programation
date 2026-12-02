import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { Cabecalho } from '../../compartilhado/componentes/cabecalho/cabecalho';
import { ServicoTema } from '../../nucleo/configuracao/servico-tema';
import { FONTE_VENDAS } from '../../nucleo/dados/fonte-vendas';
import { MODO_APLICACAO } from '../../nucleo/configuracao/modo-aplicacao';
import { ContextoSessao } from '../../nucleo/dados/contexto-sessao';
import { formatarDataCivil } from '../vendas/data-civil';
import { EXECUCAO_EM_TAURI } from '../../../configuracoes/execucao-desktop';

@Component({
  selector: 'app-configuracoes',
  imports: [Cabecalho],
  templateUrl: './configuracoes.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Configuracoes {
  protected readonly servicoTema = inject(ServicoTema);
  protected readonly modo = inject(MODO_APLICACAO);
  protected readonly execucaoTauri = inject(EXECUCAO_EM_TAURI);
  protected readonly contextoSessao = inject(ContextoSessao);
  protected readonly sessaoAvaliacao = computed(() => {
    const sessao = this.contextoSessao.sessao();
    return sessao?.modo === 'Avaliacao' ? sessao : null;
  });
  protected readonly referencia = formatarDataCivil(inject(FONTE_VENDAS).referencia);
}
