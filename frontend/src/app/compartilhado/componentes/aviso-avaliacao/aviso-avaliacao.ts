import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { ContextoSessao } from '../../../nucleo/dados/contexto-sessao';

@Component({
  selector: 'app-aviso-avaliacao',
  templateUrl: './aviso-avaliacao.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AvisoAvaliacao {
  readonly localConfirmacao = input(false);
  private readonly contexto = inject(ContextoSessao);
  protected readonly sessao = computed(() => {
    const sessao = this.contexto.sessao();
    return sessao?.modo === 'Avaliacao' ? sessao : null;
  });
  protected readonly textoPrincipal = computed(() =>
    this.localConfirmacao()
      ? 'Confirmação na avaliação privada: a alteração é uma simulação persistida apenas na base local de avaliação.'
      : 'Avaliação privada — alterações são simulações.',
  );
}
