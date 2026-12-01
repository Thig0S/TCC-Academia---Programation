import type {
  RelatorioMensalLeitura,
  VendaResumoLeitura,
} from '../../nucleo/dados/modelos-leitura';
import { calcularGeometriaPizza, projetarSeriesPizzaRelatorio } from './relatorios.graficos';

function venda(id: string, nome: string): VendaResumoLeitura {
  return {
    id,
    proveniencia: 'Nativa',
    cliente: { nome, cpf: null, telefone: null, descricao: null },
    dataVenda: '2027-03-01',
    statusAdministrativo: 'Ativo',
    situacao: 'Em aberto',
    valorTotalCentavos: 1000,
    acrescimosCentavos: 0,
    valorTotalEfetivoCentavos: 1000,
    totalRecebidoCentavos: 0,
    saldoCentavos: 1000,
    quantidadePaga: 0,
    quantidadeParcelas: 2,
    proximoVencimento: null,
    revisao: null,
    referencia: '2027-03-31',
  };
}

function relatorio(substituicoes: Partial<RelatorioMensalLeitura> = {}): RelatorioMensalLeitura {
  return {
    referencia: '2027-03-31',
    revisao: null,
    inicioMes: '2027-03-01',
    fimMes: '2027-03-31',
    recebimentos: [],
    recebimentosSemData: [],
    recebimentosDiarios: [],
    vendasDoMes: [],
    saldos: [],
    parcelasAtrasadas: [],
    parcelasPrejuizo: [],
    totalRecebidoCentavos: 0,
    totalRecebidoSemDataCentavos: 0,
    quantidadeVendasMes: 0,
    totalVendasMesCentavos: 0,
    totalEmAbertoCentavos: 0,
    totalAtrasadoCentavos: 0,
    totalPrejuizoCentavos: 0,
    ...substituicoes,
  };
}

function parcela(id: string, valorBaseCentavos: number) {
  return {
    id,
    numero: 2,
    valorBaseCentavos,
    acrescimoCentavos: 0,
    valorEfetivoCentavos: valorBaseCentavos,
    valorRecebidoCentavos: 0,
    saldoCentavos: valorBaseCentavos,
    vencimento: '2027-02-01',
    situacao: 'Atrasado' as const,
    dataPagamento: null,
    formaPagamento: null,
  };
}

describe('Projeções monetárias das pizzas de Relatórios', () => {
  it('mantém contratos homônimos separados e reconcilia total efetivo, saldo e parcelas', () => {
    const homonimaA = venda('contrato/b', 'Ana');
    const homonimaB = venda('contrato/a', 'Ana');
    const outra = venda('contrato/c', 'Bruna');
    const entrada = relatorio({
      vendasDoMes: [
        { ...homonimaA, valorTotalEfetivoCentavos: 3000 },
        { ...homonimaB, valorTotalEfetivoCentavos: 5000 },
        { ...outra, valorTotalEfetivoCentavos: 2000 },
      ],
      totalVendasMesCentavos: 10000,
      saldos: [
        { venda: homonimaA, saldoCentavos: 2000, primeiroVencimentoPendente: null },
        { venda: homonimaA, saldoCentavos: 500, primeiroVencimentoPendente: null },
        { venda: homonimaB, saldoCentavos: 1000, primeiroVencimentoPendente: null },
      ],
      totalEmAbertoCentavos: 3500,
      parcelasAtrasadas: [
        { venda: homonimaA, parcela: parcela('atrasada/1', 300) },
        { venda: homonimaA, parcela: parcela('atrasada/2', 200) },
        { venda: homonimaB, parcela: parcela('atrasada/3', 400) },
      ],
      totalAtrasadoCentavos: 900,
    });

    const [vendas, aberto, vencidas] = projetarSeriesPizzaRelatorio(entrada);
    expect(vendas).toMatchObject({
      secao: 'vendas',
      totalCentavos: 10000,
      totalFatiasCentavos: 10000,
      reconciliado: true,
      fatias: [
        { id: 'contrato/a', nome: 'Ana', valorCentavos: 5000 },
        { id: 'contrato/b', nome: 'Ana', valorCentavos: 3000 },
        { id: 'contrato/c', nome: 'Bruna', valorCentavos: 2000 },
      ],
    });
    expect(aberto).toMatchObject({
      totalCentavos: 3500,
      totalFatiasCentavos: 3500,
      reconciliado: true,
      fatias: [
        { id: 'contrato/b', valorCentavos: 2500 },
        { id: 'contrato/a', valorCentavos: 1000 },
      ],
    });
    expect(vencidas).toMatchObject({
      totalCentavos: 900,
      totalFatiasCentavos: 900,
      reconciliado: true,
      fatias: [
        { id: 'contrato/b', valorCentavos: 500 },
        { id: 'contrato/a', valorCentavos: 400 },
      ],
    });
  });

  it('soma somente parcelas elegíveis de Prejuízo por contrato', () => {
    const elegivel = venda('prejuizo/opaco-1', 'Cliente');
    const excluido = venda('prejuizo/opaco-2', 'Cliente');
    const entrada = relatorio({
      parcelasPrejuizo: [
        { venda: elegivel, parcela: parcela('pendente/1', 1200), incluirNoTotal: true },
        { venda: elegivel, parcela: parcela('pendente/2', 800), incluirNoTotal: true },
        { venda: excluido, parcela: parcela('pendente/3', 9999), incluirNoTotal: false },
      ],
      totalPrejuizoCentavos: 2000,
    });

    const [, , , prejuizo] = projetarSeriesPizzaRelatorio(entrada);
    expect(prejuizo).toMatchObject({
      secao: 'prejuizo',
      totalCentavos: 2000,
      totalFatiasCentavos: 2000,
      reconciliado: true,
      fatias: [{ id: 'prejuizo/opaco-1', nome: 'Cliente', valorCentavos: 2000 }],
    });
  });

  it('expõe divergência sem recalcular o total e remove valores zero sem fatia fictícia', () => {
    const entrada = relatorio({
      vendasDoMes: [{ ...venda('contrato/1', 'Cliente'), valorTotalEfetivoCentavos: 1 }],
      totalVendasMesCentavos: 2,
      totalEmAbertoCentavos: 0,
    });

    const [vendas, aberto] = projetarSeriesPizzaRelatorio(entrada);
    expect(vendas).toMatchObject({
      totalCentavos: 2,
      totalFatiasCentavos: 1,
      reconciliado: false,
    });
    expect(aberto).toMatchObject({
      totalCentavos: 0,
      totalFatiasCentavos: 0,
      reconciliado: true,
      fatias: [],
    });
  });

  it('não muta o DTO e ordena empates por ID', () => {
    const entrada = relatorio({
      vendasDoMes: [
        { ...venda('z', 'Último'), valorTotalEfetivoCentavos: 10 },
        { ...venda('a', 'Primeiro'), valorTotalEfetivoCentavos: 10 },
      ],
      totalVendasMesCentavos: 20,
    });
    const original = structuredClone(entrada);

    const [vendas] = projetarSeriesPizzaRelatorio(entrada);
    expect(vendas.fatias.map(({ id }) => id)).toEqual(['a', 'z']);
    expect(entrada).toEqual(original);
  });

  it('não cria geometria para total zero e descreve uma fatia como círculo completo', () => {
    const semValor = projetarSeriesPizzaRelatorio(relatorio())[0];
    const umaFatia = projetarSeriesPizzaRelatorio(
      relatorio({
        vendasDoMes: [{ ...venda('única/opaca', 'Uma venda'), valorTotalEfetivoCentavos: 1 }],
        totalVendasMesCentavos: 1,
      }),
    )[0];

    expect(calcularGeometriaPizza(semValor)).toEqual(null);
    expect(calcularGeometriaPizza(umaFatia)).toEqual([
      {
        id: 'única/opaca',
        nome: 'Uma venda',
        valorCentavos: 1,
        percentual: 100,
        inicioGraus: 0,
        fimGraus: 360,
      },
    ]);
  });

  it('divide valores desiguais em ângulos finitos e fecha exatamente em 360 graus', () => {
    const serie = projetarSeriesPizzaRelatorio(
      relatorio({
        vendasDoMes: [
          { ...venda('a', 'A'), valorTotalEfetivoCentavos: 1 },
          { ...venda('b', 'B'), valorTotalEfetivoCentavos: 2 },
          { ...venda('c', 'C'), valorTotalEfetivoCentavos: 7 },
        ],
        totalVendasMesCentavos: 10,
      }),
    )[0];

    const geometria = calcularGeometriaPizza(serie);
    expect(geometria).not.toBeNull();
    expect(geometria?.map(({ percentual }) => percentual)).toEqual([70, 20, 10]);
    expect(geometria?.[0].inicioGraus).toBe(0);
    expect(geometria?.[0].fimGraus).toBeCloseTo(252);
    expect(geometria?.at(-1)?.fimGraus).toBe(360);
    expect(
      geometria?.every((fatia) =>
        [fatia.percentual, fatia.inicioGraus, fatia.fimGraus].every(Number.isFinite),
      ),
    ).toBe(true);
    expect(serie.totalCentavos).toBe(10);
  });

  it('recusa geometria não reconciliada sem alterar valores monetários', () => {
    const serie = projetarSeriesPizzaRelatorio(
      relatorio({
        vendasDoMes: [{ ...venda('contrato', 'Cliente'), valorTotalEfetivoCentavos: 100 }],
        totalVendasMesCentavos: 200,
      }),
    )[0];

    expect(calcularGeometriaPizza(serie)).toBeNull();
    expect(serie.totalCentavos).toBe(200);
    expect(serie.totalFatiasCentavos).toBe(100);
  });
});
