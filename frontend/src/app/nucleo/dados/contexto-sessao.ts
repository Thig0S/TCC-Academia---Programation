import { computed, inject, Injectable, Injector, signal } from '@angular/core';
import { take } from 'rxjs';
import { SessaoApiLeitura } from './contratos-api';
import { SessaoHttp } from './sessao-http';

export type EstadoContextoSessao =
  | { readonly tipo: 'carregando' }
  | { readonly tipo: 'falha' }
  | { readonly tipo: 'pronto'; readonly sessao: SessaoApiLeitura };

@Injectable({ providedIn: 'root' })
export class ContextoSessao {
  private readonly injector = inject(Injector);
  private consultaIniciada = false;

  readonly estado = signal<EstadoContextoSessao>({ tipo: 'carregando' });
  readonly sessao = computed(() => {
    const estado = this.estado();
    return estado.tipo === 'pronto' ? estado.sessao : null;
  });

  carregar(): void {
    if (this.consultaIniciada) return;
    this.consultaIniciada = true;
    this.estado.set({ tipo: 'carregando' });
    this.injector
      .get(SessaoHttp)
      .consultar()
      .pipe(take(1))
      .subscribe({
        next: (sessao) => this.estado.set({ tipo: 'pronto', sessao }),
        error: () => this.estado.set({ tipo: 'falha' }),
      });
  }

  tentarNovamente(): void {
    this.consultaIniciada = false;
    this.carregar();
  }
}
