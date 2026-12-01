import type {
  RelatorioMensalLeitura,
  VendaResumoLeitura,
} from '../../nucleo/dados/modelos-leitura';
import { somarCentavos } from '../vendas/dinheiro';

export type SecaoGraficoRelatorio = 'vendas' | 'aberto' | 'vencidas' | 'prejuizo';

export interface FatiaGraficoRelatorio {
  readonly id: string;
  readonly nome: string;
  readonly valorCentavos: number;
}

export interface SerieGraficoRelatorio {
  readonly secao: SecaoGraficoRelatorio;
  readonly totalCentavos: number;
  readonly totalFatiasCentavos: number;
  readonly fatias: readonly FatiaGraficoRelatorio[];
  readonly reconciliado: boolean;
}

export interface FatiaComGeometriaRelatorio extends FatiaGraficoRelatorio {
  readonly percentual: number;
  readonly inicioGraus: number;
  readonly fimGraus: number;
}

interface EntradaFatiaRelatorio {
  readonly venda: VendaResumoLeitura;
  readonly valorCentavos: number;
}

function criarSerie(
  secao: SecaoGraficoRelatorio,
  entradas: readonly EntradaFatiaRelatorio[],
  totalCentavos: number,
): SerieGraficoRelatorio {
  const valoresPorId = new Map<string, { venda: VendaResumoLeitura; valores: number[] }>();
  for (const entrada of entradas) {
    const atual = valoresPorId.get(entrada.venda.id);
    if (atual) {
      atual.valores.push(entrada.valorCentavos);
    } else {
      valoresPorId.set(entrada.venda.id, {
        venda: entrada.venda,
        valores: [entrada.valorCentavos],
      });
    }
  }

  const fatias = [...valoresPorId.values()]
    .map(({ venda, valores }) => ({
      id: venda.id,
      nome: venda.cliente.nome,
      valorCentavos: somarCentavos(valores),
    }))
    .filter((fatia) => fatia.valorCentavos > 0)
    .sort((a, b) => b.valorCentavos - a.valorCentavos || a.id.localeCompare(b.id));
  const totalFatiasCentavos = somarCentavos(fatias.map((fatia) => fatia.valorCentavos));

  return {
    secao,
    totalCentavos,
    totalFatiasCentavos,
    fatias,
    reconciliado: totalFatiasCentavos === totalCentavos,
  };
}

/** Deriva fatias identificadas por contrato sem alterar o DTO recebido. */
export function projetarSeriesPizzaRelatorio(
  relatorio: RelatorioMensalLeitura,
): readonly SerieGraficoRelatorio[] {
  return [
    criarSerie(
      'vendas',
      relatorio.vendasDoMes.map((venda) => ({
        venda,
        valorCentavos: venda.valorTotalEfetivoCentavos,
      })),
      relatorio.totalVendasMesCentavos,
    ),
    criarSerie(
      'aberto',
      relatorio.saldos.map(({ venda, saldoCentavos }) => ({ venda, valorCentavos: saldoCentavos })),
      relatorio.totalEmAbertoCentavos,
    ),
    criarSerie(
      'vencidas',
      relatorio.parcelasAtrasadas.map(({ venda, parcela }) => ({
        venda,
        valorCentavos: parcela.valorBaseCentavos,
      })),
      relatorio.totalAtrasadoCentavos,
    ),
    criarSerie(
      'prejuizo',
      relatorio.parcelasPrejuizo
        .filter((item) => item.incluirNoTotal)
        .map(({ venda, parcela }) => ({ venda, valorCentavos: parcela.valorBaseCentavos })),
      relatorio.totalPrejuizoCentavos,
    ),
  ];
}

/** Calcula proporções somente para séries conciliadas e com total positivo. */
export function calcularGeometriaPizza(
  serie: SerieGraficoRelatorio,
): readonly FatiaComGeometriaRelatorio[] | null {
  if (!serie.reconciliado || serie.totalCentavos <= 0) return null;

  let anguloAtual = 0;
  return serie.fatias.map((fatia, indice) => {
    const percentual = (fatia.valorCentavos / serie.totalCentavos) * 100;
    const inicioGraus = anguloAtual;
    const fimGraus = indice === serie.fatias.length - 1 ? 360 : inicioGraus + percentual * 3.6;
    anguloAtual = fimGraus;
    return {
      ...fatia,
      percentual: Math.round(percentual * 10) / 10,
      inicioGraus,
      fimGraus,
    };
  });
}
