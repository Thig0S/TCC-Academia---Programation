import {
  afterNextRender,
  AfterRenderRef,
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  inject,
  Injector,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, NavigationStart, Router, RouterLink, RouterOutlet } from '@angular/router';
import { BarraNavegacao } from './compartilhado/componentes/barra-navegacao/barra-navegacao';
import { AvisoConfirmacaoIncerta } from './compartilhado/componentes/aviso-confirmacao-incerta/aviso-confirmacao-incerta';
import { AvisoAvaliacao } from './compartilhado/componentes/aviso-avaliacao/aviso-avaliacao';
import { MODO_APLICACAO } from './nucleo/configuracao/modo-aplicacao';
import { ServicoTema } from './nucleo/configuracao/servico-tema';
import { FONTE_VENDAS } from './nucleo/dados/fonte-vendas';
import { ContextoSessao } from './nucleo/dados/contexto-sessao';
import { RetornoFormulario } from './nucleo/navegacao/retorno-formulario';
import { EXECUCAO_EM_TAURI } from '../configuracoes/execucao-desktop';

@Component({
  selector: 'app-root',
  imports: [RouterLink, RouterOutlet, BarraNavegacao, AvisoConfirmacaoIncerta, AvisoAvaliacao],
  templateUrl: './app.html',
  styleUrl: './app.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[attr.data-tema]': 'servicoTema.tema()',
  },
})
export class App {
  protected readonly servicoTema = inject(ServicoTema);
  protected readonly modo = inject(MODO_APLICACAO);
  protected readonly execucaoTauri = inject(EXECUCAO_EM_TAURI);
  private readonly fonte = inject(FONTE_VENDAS);
  protected readonly contextoSessao = inject(ContextoSessao);
  private readonly retornoFormulario = inject(RetornoFormulario);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  private readonly elemento = inject<ElementRef<HTMLElement>>(ElementRef);
  private focoPendente?: AfterRenderRef;
  private observadorFoco?: MutationObserver;
  private ultimoDestino?: string;

  constructor() {
    // Captura e mantém a referência da fonte efetiva desde a abertura do app.
    void this.fonte.referencia;
    if (this.modo === 'local') this.contextoSessao.carregar();
    this.router.events.pipe(takeUntilDestroyed()).subscribe((evento) => {
      if (evento instanceof NavigationStart) this.cancelarFocoPendente();
      if (!(evento instanceof NavigationEnd)) return;
      const mudou =
        this.ultimoDestino !== undefined && this.ultimoDestino !== evento.urlAfterRedirects;
      this.ultimoDestino = evento.urlAfterRedirects;
      if (!mudou) return;
      this.focoPendente = afterNextRender(
        () => {
          if (this.router.lastSuccessfulNavigation()?.id === evento.id) {
            const chave = this.retornoFormulario.consumir();
            const acionador = chave
              ? [
                  ...this.elemento.nativeElement.querySelectorAll<HTMLElement>(
                    '[data-foco-formulario]',
                  ),
                ].find((item) => item.dataset['focoFormulario'] === chave)
              : null;
            if (acionador) {
              acionador.focus();
              return;
            }
            this.focarConteudoDaRota(evento.id);
          }
        },
        { injector: this.injector },
      );
    });
  }

  private focarConteudoDaRota(navegacaoId: number): void {
    const principal = this.elemento.nativeElement.querySelector<HTMLElement>('main');
    if (!principal) return;

    const estadoOcupado = () =>
      principal.matches('[aria-busy="true"]') ||
      principal.querySelector('[aria-busy="true"]') !== null;
    if (!estadoOcupado()) {
      principal.querySelector<HTMLElement>('h1')?.focus();
      return;
    }

    // The loading heading is temporary. Keep focus on the persistent landmark
    // while its contents are replaced, then move it to the completed page title.
    principal.focus();
    this.observadorFoco = new MutationObserver(() => {
      if (estadoOcupado()) return;
      this.observadorFoco?.disconnect();
      this.observadorFoco = undefined;
      if (
        this.router.lastSuccessfulNavigation()?.id === navegacaoId &&
        document.activeElement === principal
      ) {
        principal.querySelector<HTMLElement>('h1')?.focus();
      }
    });
    this.observadorFoco.observe(principal, {
      attributes: true,
      childList: true,
      subtree: true,
      attributeFilter: ['aria-busy'],
    });
  }

  private cancelarFocoPendente(): void {
    this.focoPendente?.destroy();
    this.focoPendente = undefined;
    this.observadorFoco?.disconnect();
    this.observadorFoco = undefined;
  }
}
