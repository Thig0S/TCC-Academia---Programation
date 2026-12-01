import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { formatarDinheiro } from '../vendas/dinheiro';
import { calcularGeometriaPizza, SerieGraficoRelatorio } from './relatorios.graficos';

export type PaletaPizzaRelatorio = 'vendas' | 'aberto' | 'vencidas' | 'prejuizo';

@Component({
  selector: 'app-grafico-pizza',
  imports: [RouterLink],
  templateUrl: './grafico-pizza.html',
  styleUrl: './grafico-pizza.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GraficoPizza {
  readonly serie = input.required<SerieGraficoRelatorio>();
  readonly titulo = input.required<string>();
  readonly id = input.required<string>();
  readonly paleta = input.required<PaletaPizzaRelatorio>();
  protected readonly geometria = computed(() => calcularGeometriaPizza(this.serie()));
  protected readonly formatarDinheiro = formatarDinheiro;

  protected comprimentoArco(percentual: number): string {
    const circunferencia = 2 * Math.PI * 36;
    const comprimento = (circunferencia * percentual) / 100;
    return `${comprimento} ${circunferencia - comprimento}`;
  }

  protected deslocamentoArco(inicioGraus: number): number {
    return -(2 * Math.PI * 36 * inicioGraus) / 360;
  }
}
