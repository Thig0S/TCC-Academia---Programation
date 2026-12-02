import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Observable, Subject, of, throwError } from 'rxjs';
import { routes } from '../../app.routes';
import { ControleConsultas } from '../../nucleo/dados/controle-consultas';
import { FONTE_VENDAS, FonteVendas } from '../../nucleo/dados/fonte-vendas';
import {
  ParcelaLeitura,
  RelatorioMensalLeitura,
  VendaResumoLeitura,
} from '../../nucleo/dados/modelos-leitura';

const referencia = '2027-03-31';

function diasNoMes(ano: number, mes: number): number {
  if (mes === 2) {
    const bissexto = ano % 4 === 0 && (ano % 100 !== 0 || ano % 400 === 0);
    return bissexto ? 29 : 28;
  }
  return [4, 6, 9, 11].includes(mes) ? 30 : 31;
}

function dataDoMes(mes: string, dia: number): string {
  const [ano, numeroMes] = mes.split('-').map(Number);
  return `${String(ano).padStart(4, '0')}-${String(numeroMes).padStart(2, '0')}-${String(dia).padStart(2, '0')}`;
}

function vendaResumo(
  id: string,
  nome: string,
  substituicoes: Partial<VendaResumoLeitura> = {},
): VendaResumoLeitura {
  return {
    id,
    proveniencia: 'Nativa',
    cliente: {
      nome,
      cpf: '90000000175',
      telefone: '00900000001',
      descricao: null,
    },
    dataVenda: '2027-03-05',
    statusAdministrativo: 'Ativo',
    situacao: 'Em aberto',
    valorTotalCentavos: 10000,
    acrescimosCentavos: 500,
    valorTotalEfetivoCentavos: 10500,
    totalRecebidoCentavos: 2000,
    saldoCentavos: 8500,
    quantidadePaga: 1,
    quantidadeParcelas: 3,
    proximoVencimento: null,
    revisao: '9007199254740993',
    referencia,
    ...substituicoes,
  };
}

function parcelaLeitura(
  id: string,
  vencimento: string,
  situacao: ParcelaLeitura['situacao'],
  valorBaseCentavos = 321,
): ParcelaLeitura {
  return {
    id,
    numero: 2,
    valorBaseCentavos,
    acrescimoCentavos: 79,
    valorEfetivoCentavos: valorBaseCentavos + 79,
    valorRecebidoCentavos: 0,
    saldoCentavos: valorBaseCentavos + 79,
    vencimento,
    situacao,
    dataPagamento: null,
    formaPagamento: null,
  };
}

function relatorioMensal(
  mes = '2027-03-01',
  opcoes: { readonly vazioMensal?: boolean; readonly referencia?: string } = {},
): RelatorioMensalLeitura {
  const [ano, numeroMes] = mes.split('-').map(Number);
  const fimMes = dataDoMes(mes, diasNoMes(ano, numeroMes));
  const resumo = vendaResumo('venda/com/barras', 'Cliente literal', {
    dataVenda: mes,
    referencia: opcoes.referencia ?? referencia,
  });
  const mensalVazio = opcoes.vazioMensal ?? false;

  return {
    referencia: opcoes.referencia ?? referencia,
    revisao: '9223372036854775807',
    inicioMes: mes,
    fimMes,
    recebimentos: mensalVazio
      ? []
      : [
          {
            id: 'entrada/1',
            venda: resumo,
            origem: 'Entrada',
            proveniencia: 'Nativo',
            data: dataDoMes(mes, 1),
            forma: 'Dinheiro',
            valorCentavos: 100,
          },
          {
            id: 'lote/2',
            venda: resumo,
            origem: 'Lote',
            proveniencia: 'Nativo',
            data: dataDoMes(mes, Math.min(10, diasNoMes(ano, numeroMes))),
            forma: 'Cartão de débito',
            valorCentavos: 200,
          },
          {
            id: 'individual/3',
            venda: resumo,
            origem: 'Individual',
            proveniencia: 'Nativo',
            data: fimMes,
            forma: 'Pix',
            valorCentavos: 300,
          },
        ],
    recebimentosSemData: [],
    recebimentosDiarios: Array.from({ length: diasNoMes(ano, numeroMes) }, (_, indice) => ({
      data: dataDoMes(mes, indice + 1),
      totalCentavos: mensalVazio ? 0 : indice === 0 ? 125 : indice === 9 ? 250 : 0,
    })),
    vendasDoMes: mensalVazio ? [] : [resumo],
    saldos: [
      {
        venda: resumo,
        saldoCentavos: 456,
        primeiroVencimentoPendente: null,
      },
      {
        venda: vendaResumo('venda/vencimento', 'Cliente vencimento', {
          referencia: opcoes.referencia ?? referencia,
        }),
        saldoCentavos: 123,
        primeiroVencimentoPendente: '2027-03-30',
      },
    ],
    parcelasAtrasadas: [
      {
        venda: resumo,
        parcela: parcelaLeitura('atrasada/1', '2027-03-01', 'Atrasado', 321),
      },
    ],
    parcelasPrejuizo: [
      {
        venda: vendaResumo('venda/prejuizo', 'Cliente Prejuízo', {
          statusAdministrativo: 'Prejuízo',
          referencia: opcoes.referencia ?? referencia,
        }),
        parcela: parcelaLeitura('prejuizo/1', '2027-02-01', 'Atrasado', 654),
        incluirNoTotal: true,
      },
      {
        venda: vendaResumo('venda/prejuizo-com-recebimento', 'Cliente com recebimento', {
          statusAdministrativo: 'Prejuízo',
          referencia: opcoes.referencia ?? referencia,
        }),
        parcela: parcelaLeitura('prejuizo/2', '2027-02-02', 'Atrasado', 987),
        incluirNoTotal: false,
      },
    ],
    // Totais da resposta são deliberadamente independentes das linhas da fixture:
    // a tela deve apresentá-los, não recalculá-los no browser.
    totalRecebidoCentavos: mensalVazio ? 0 : 9999,
    totalRecebidoSemDataCentavos: 0,
    quantidadeVendasMes: mensalVazio ? 0 : 7,
    totalVendasMesCentavos: mensalVazio ? 0 : 8888,
    totalEmAbertoCentavos: 7777,
    totalAtrasadoCentavos: 6666,
    totalPrejuizoCentavos: 5555,
  };
}

function relatorioComHistoricoSemData(
  mes = '2027-03-01',
  opcoes: { readonly vazioMensal?: boolean; readonly vazioSemData?: boolean } = {},
): RelatorioMensalLeitura {
  const [ano, numeroMes] = mes.split('-').map(Number);
  const dias = diasNoMes(ano, numeroMes);
  const dia = (numero: number) => dataDoMes(mes, numero);
  const ativa = vendaResumo('venda/legado-ativo', 'Cliente legado ativo', {
    proveniencia: 'Importada',
    cliente: { nome: 'Cliente legado ativo', cpf: null, telefone: null, descricao: null },
    dataVenda: '2027-01-05',
    situacao: 'Atrasada',
  });
  const inativa = vendaResumo('venda/legado-inativo', 'Cliente legado inativo', {
    proveniencia: 'Importada',
    cliente: { nome: 'Cliente legado inativo', cpf: null, telefone: null, descricao: null },
    dataVenda: '2027-01-06',
    statusAdministrativo: 'Inativo',
  });
  const prejuizo = vendaResumo('venda/legado-prejuizo', 'Cliente legado prejuízo', {
    proveniencia: 'Importada',
    cliente: { nome: 'Cliente legado prejuízo', cpf: null, telefone: null, descricao: null },
    dataVenda: '2027-01-07',
    statusAdministrativo: 'Prejuízo',
  });
  const vazioMensal = opcoes.vazioMensal ?? false;
  const recebimentosSemData = opcoes.vazioSemData
    ? []
    : [
        {
          id: 'recebimento/sem-data/ativo',
          venda: ativa,
          origem: 'Entrada' as const,
          proveniencia: 'Importado' as const,
          forma: null,
          valorCentavos: 11000,
        },
        {
          id: 'recebimento/sem-data/inativo',
          venda: inativa,
          origem: 'Histórico importado' as const,
          proveniencia: 'Importado' as const,
          forma: 'Pix' as const,
          valorCentavos: 7000,
        },
        {
          id: 'recebimento/sem-data/prejuizo',
          venda: prejuizo,
          origem: 'Histórico importado' as const,
          proveniencia: 'Importado' as const,
          forma: null,
          valorCentavos: 5000,
        },
      ];
  const recebimentos = vazioMensal
    ? []
    : [
        {
          id: 'recebimento/datado/ativo',
          venda: ativa,
          origem: 'Histórico importado' as const,
          proveniencia: 'Importado' as const,
          data: dia(1),
          forma: null,
          valorCentavos: 7000,
        },
        {
          id: 'recebimento/datado/inativo',
          venda: inativa,
          origem: 'Histórico importado' as const,
          proveniencia: 'Importado' as const,
          data: dia(Math.min(15, dias)),
          forma: 'Pix' as const,
          valorCentavos: 3000,
        },
        {
          id: 'recebimento/datado/prejuizo',
          venda: prejuizo,
          origem: 'Histórico importado' as const,
          proveniencia: 'Importado' as const,
          data: dia(dias),
          forma: 'Dinheiro' as const,
          valorCentavos: 7000,
        },
      ];
  const diario = new Map<string, number>();
  for (const recebimento of recebimentos) {
    diario.set(recebimento.data, (diario.get(recebimento.data) ?? 0) + recebimento.valorCentavos);
  }

  return {
    ...relatorioMensal(mes, { vazioMensal }),
    recebimentos,
    recebimentosSemData,
    recebimentosDiarios: Array.from({ length: dias }, (_, indice) => ({
      data: dia(indice + 1),
      totalCentavos: diario.get(dia(indice + 1)) ?? 0,
    })),
    vendasDoMes: vazioMensal ? [] : [ativa],
    saldos: [{ venda: ativa, saldoCentavos: 45000, primeiroVencimentoPendente: '2027-02-05' }],
    parcelasAtrasadas: [
      {
        venda: ativa,
        parcela: parcelaLeitura('atrasada/legada', '2027-02-05', 'Atrasado'),
      },
    ],
    parcelasPrejuizo: [
      {
        venda: prejuizo,
        parcela: parcelaLeitura('prejuizo/legado', '2027-02-07', 'Atrasado'),
        incluirNoTotal: false,
      },
    ],
    totalRecebidoCentavos: vazioMensal ? 0 : 17000,
    totalRecebidoSemDataCentavos: opcoes.vazioSemData ? 0 : 23000,
    totalEmAbertoCentavos: 45000,
    totalAtrasadoCentavos: 400,
    totalPrejuizoCentavos: 0,
  };
}

function criarFonte(
  consultarRelatorioMensal: (mes: string) => Observable<RelatorioMensalLeitura>,
): FonteVendas {
  return {
    referencia,
    consultarColecao: vi.fn(),
    consultarVenda: vi.fn(),
    consultarVisaoGeral: vi.fn(),
    consultarRelatorioMensal: vi.fn(consultarRelatorioMensal),
    cadastrarVenda: vi.fn(),
    editarCliente: vi.fn(),
    alterarStatus: vi.fn(),
    registrarPagamento: vi.fn(),
    corrigirPagamento: vi.fn(),
  } as unknown as FonteVendas;
}

function texto(elemento: Element): string {
  return (elemento.textContent ?? '').replaceAll('\u00a0', ' ');
}

function selecionarDia(pagina: Element, data: string): void {
  const seletor = pagina.querySelector<HTMLSelectElement>('#dia-relatorio')!;
  seletor.value = data;
  seletor.dispatchEvent(new Event('change'));
}

function valorDiaSelecionadoCentavos(pagina: Element): number {
  const valor = texto(pagina.querySelector('#valor-dia-relatorio')!);
  const numero = valor.match(/R\$\s*([\d.]+,\d{2})/)?.[1];
  if (!numero) throw new Error(`Valor diário ausente em: ${valor}`);
  return Math.round(Number(numero.replaceAll('.', '').replace(',', '.')) * 100);
}

function linksDaTabela(pagina: Element, nome: string): HTMLAnchorElement[] {
  return [...pagina.querySelectorAll<HTMLAnchorElement>(`[aria-label="${nome}"] tbody a`)];
}

describe('Relatórios integrados à fonte mensal', () => {
  let fonte: FonteVendas;

  beforeEach(() => {
    fonte = criarFonte((mes) => of(relatorioMensal(mes)));
    TestBed.configureTestingModule({
      providers: [provideRouter(routes), { provide: FONTE_VENDAS, useFactory: () => fonte }],
    });
  });

  it('renderiza os cinco painéis, totais wire, origens, IDs opacos e posição literal', async () => {
    const harness = await RouterTestingHarness.create('/relatorios');
    await harness.fixture.whenStable();
    const pagina = harness.routeNativeElement!;
    const conteudo = texto(pagina);

    expect(fonte.consultarRelatorioMensal).toHaveBeenCalledTimes(1);
    expect(fonte.consultarRelatorioMensal).toHaveBeenCalledWith('2027-03-01');
    expect(fonte.consultarColecao).not.toHaveBeenCalled();
    expect(fonte.consultarVenda).not.toHaveBeenCalled();
    expect(conteudo).toContain('01/03/2027 a 31/03/2027');
    expect(conteudo).toContain('Referência fixa: 31/03/2027');
    expect(conteudo).toContain('R$ 99,99');
    expect(conteudo).toContain('7 vendas Ativas');
    expect(conteudo).toContain('R$ 88,88');
    expect(conteudo).toContain('R$ 77,77');
    expect(conteudo).toContain('R$ 66,66');
    expect(conteudo).toContain('R$ 55,55');
    expect(conteudo).toContain('R$ 4,56');
    expect(conteudo).toContain('R$ 1,23');
    expect(conteudo).toContain('R$ 3,21');
    expect(conteudo).toContain('R$ 6,54');
    expect(conteudo).toContain('Fora do total: recebimento anterior');
    expect(conteudo).toContain('Não informado');
    expect(
      pagina.querySelectorAll('[aria-label="Totais da movimentação do mês"] > div > article'),
    ).toHaveLength(2);
    expect(
      pagina.querySelectorAll('[aria-label="Totais da posição atual"] > div > article'),
    ).toHaveLength(3);
    expect(pagina.querySelectorAll('app-grafico-pizza')).toHaveLength(4);
    expect(pagina.querySelectorAll('app-grafico-pizza svg')).toHaveLength(0);
    expect(pagina.querySelectorAll('app-grafico-pizza [role="status"]')).toHaveLength(4);

    const detalhes = [...pagina.querySelectorAll<HTMLDetailsElement>('details')];
    expect(detalhes).toHaveLength(5);
    expect(detalhes.every((detalhe) => !detalhe.open)).toBe(true);
    expect(detalhes.map((detalhe) => texto(detalhe.querySelector('summary')!))).toEqual(
      expect.arrayContaining([
        expect.stringContaining('Recebimentos no mês'),
        expect.stringContaining('Vendas do mês'),
        expect.stringContaining('Parcelas em aberto'),
        expect.stringContaining('Parcelas vencidas'),
        expect.stringContaining('Prejuízo'),
      ]),
    );

    const recebimentos = pagina.querySelector(
      '[aria-label="Tabela de recebimentos no mês"] table',
    )!;
    expect(recebimentos.querySelectorAll('tbody tr')).toHaveLength(3);
    expect(texto(recebimentos)).toContain('Entrada');
    expect(texto(recebimentos)).toContain('Lote');
    expect(texto(recebimentos)).toContain('Individual');
    expect(recebimentos.textContent).toContain('Cliente literal');
    expect(linksDaTabela(pagina, 'Tabela de recebimentos no mês')[0].getAttribute('href')).toBe(
      TestBed.inject(Router).serializeUrl(
        TestBed.inject(Router).createUrlTree(['/vendas', 'venda/com/barras']),
      ),
    );
    expect(texto(pagina.querySelector('[aria-label="Tabela de parcelas vencidas"]')!)).toContain(
      'R$ 3,21',
    );
    expect(texto(pagina.querySelector('[aria-label="Tabela de parcelas em Prejuízo"]')!)).toContain(
      'R$ 9,87',
    );
  });

  it('integra séries por ID, três origens de recebimento e histórico sem atribuição mensal', async () => {
    const anaA = vendaResumo('contrato/opaco-a', 'Ana', {
      valorTotalEfetivoCentavos: 6000,
    });
    const anaB = vendaResumo('contrato/opaco-b', 'Ana', {
      valorTotalEfetivoCentavos: 4000,
    });
    const prejuizoElegivel = vendaResumo('contrato/prejuizo-elegivel', 'Cliente Prejuízo', {
      statusAdministrativo: 'Prejuízo',
    });
    const prejuizoExcluido = vendaResumo('contrato/prejuizo-excluido', 'Cliente com recebimento', {
      statusAdministrativo: 'Prejuízo',
    });
    const base = relatorioMensal();
    const historicoSemData = relatorioComHistoricoSemData();
    const conciliado: RelatorioMensalLeitura = {
      ...base,
      recebimentosDiarios: base.recebimentosDiarios.map((item) => ({
        ...item,
        totalCentavos:
          item.data === dataDoMes(base.inicioMes, 1)
            ? 100
            : item.data === dataDoMes(base.inicioMes, 10)
              ? 200
              : item.data === base.fimMes
                ? 300
                : 0,
      })),
      recebimentosSemData: historicoSemData.recebimentosSemData,
      totalRecebidoSemDataCentavos: historicoSemData.totalRecebidoSemDataCentavos,
      totalRecebidoCentavos: 600,
      vendasDoMes: [anaA, anaB],
      totalVendasMesCentavos: 10000,
      saldos: [
        { venda: anaA, saldoCentavos: 3000, primeiroVencimentoPendente: null },
        { venda: anaB, saldoCentavos: 2000, primeiroVencimentoPendente: null },
      ],
      totalEmAbertoCentavos: 5000,
      parcelasAtrasadas: [
        { venda: anaA, parcela: parcelaLeitura('atrasada/a', '2027-02-01', 'Atrasado', 1000) },
        { venda: anaB, parcela: parcelaLeitura('atrasada/b', '2027-02-02', 'Atrasado', 500) },
      ],
      totalAtrasadoCentavos: 1500,
      parcelasPrejuizo: [
        {
          venda: prejuizoElegivel,
          parcela: parcelaLeitura('prejuizo/elegivel', '2027-02-03', 'Atrasado', 700),
          incluirNoTotal: true,
        },
        {
          venda: prejuizoExcluido,
          parcela: parcelaLeitura('prejuizo/excluido', '2027-02-04', 'Atrasado', 900),
          incluirNoTotal: false,
        },
      ],
      totalPrejuizoCentavos: 700,
    };
    const respostaOriginal = structuredClone(conciliado);
    fonte = criarFonte(() => of(conciliado));

    const harness = await RouterTestingHarness.create('/relatorios');
    await harness.fixture.whenStable();
    const pagina = harness.routeNativeElement!;

    expect(pagina.querySelectorAll('app-grafico-pizza')).toHaveLength(4);
    expect(pagina.querySelectorAll('app-grafico-pizza svg[role="img"]')).toHaveLength(4);
    expect(pagina.querySelectorAll('app-grafico-pizza [role="status"]')).toHaveLength(0);
    expect(
      [...pagina.querySelectorAll<HTMLElement>('app-grafico-pizza article > header')].map((item) =>
        texto(item),
      ),
    ).toEqual(
      expect.arrayContaining([
        expect.stringContaining('R$ 100,00'),
        expect.stringContaining('R$ 50,00'),
        expect.stringContaining('R$ 15,00'),
        expect.stringContaining('R$ 7,00'),
      ]),
    );
    expect(
      pagina.querySelectorAll('app-grafico-pizza')[0].querySelectorAll('a[href*="opaco"]'),
    ).toHaveLength(2);
    expect(
      [...pagina.querySelectorAll('app-grafico-pizza a')].map((link) => link.getAttribute('href')),
    ).toContain('/vendas/contrato%2Fprejuizo-elegivel');
    expect(
      [...pagina.querySelectorAll('app-grafico-pizza a')].map((link) => link.getAttribute('href')),
    ).not.toContain('/vendas/contrato%2Fprejuizo-excluido');

    const recebimentos = pagina.querySelector<HTMLDetailsElement>(
      'details[aria-labelledby="recebimentos-mensais"]',
    )!;
    recebimentos.open = true;
    harness.detectChanges();
    const tabelaRecebimentos = recebimentos.querySelector<HTMLTableSectionElement>(
      '[aria-label="Tabela de recebimentos no mês"] tbody',
    )!;
    expect(
      [...tabelaRecebimentos.querySelectorAll('tr')].map((linha) => texto(linha)),
    ).toHaveLength(3);
    expect(texto(tabelaRecebimentos)).toContain('Entrada');
    expect(texto(tabelaRecebimentos)).toContain('Lote');
    expect(texto(tabelaRecebimentos)).toContain('Individual');
    expect(pagina.querySelector('[aria-labelledby="recebimentos-sem-data"]')).toBeNull();
    expect(conciliado.recebimentosSemData).toHaveLength(3);
    expect(conciliado.totalRecebidoSemDataCentavos).toBe(23000);

    const seletorDia = pagina.querySelector<HTMLSelectElement>('#dia-relatorio')!;
    const somaDiaria = [...seletorDia.options].reduce((soma, opcao) => {
      selecionarDia(pagina, opcao.value);
      harness.detectChanges();
      return soma + valorDiaSelecionadoCentavos(pagina);
    }, 0);
    expect(somaDiaria).toBe(600);
    expect(conciliado).toEqual(respostaOriginal);
    expect(fonte.consultarRelatorioMensal).toHaveBeenCalledTimes(1);
    expect(fonte.consultarVenda).not.toHaveBeenCalled();
    expect(fonte.consultarColecao).not.toHaveBeenCalled();
  });

  it('oculta o histórico sem data sem alterar dados, totais mensais ou cobranças', async () => {
    const resposta = relatorioComHistoricoSemData();
    fonte = criarFonte(() => of(resposta));
    const harness = await RouterTestingHarness.create('/relatorios');
    await harness.fixture.whenStable();
    const pagina = harness.routeNativeElement!;
    expect(pagina.querySelector('[aria-labelledby="recebimentos-sem-data"]')).toBeNull();
    expect(pagina.querySelector('[aria-label="Tabela de recebimentos sem data"]')).toBeNull();
    expect(resposta.recebimentosSemData).toHaveLength(3);
    expect(resposta.totalRecebidoSemDataCentavos).toBe(23000);
    expect(resposta.recebimentosSemData.map(({ valorCentavos }) => valorCentavos)).toEqual([
      11000, 7000, 5000,
    ]);

    for (const [rotulo, esperado] of [
      ['Tabela de parcelas em aberto', 'Cliente legado ativo'],
      ['Tabela de parcelas vencidas', 'Cliente legado ativo'],
      ['Tabela de parcelas em Prejuízo', 'Cliente legado prejuízo'],
    ]) {
      const linha = pagina
        .querySelector(`[aria-label="${rotulo}"] tbody tr`)
        ?.textContent?.replaceAll('\u00a0', ' ');
      expect(linha).toContain(esperado);
      expect(linha).toContain('Não informado no legado');
    }

    const formaMensalDesconhecida = pagina.querySelector(
      '[aria-label="Tabela de recebimentos no mês"] tbody tr td:nth-child(4)',
    );
    expect(texto(formaMensalDesconhecida!)).toContain('Desconhecida no histórico');
    const somasDiarias = () => {
      const seletor = pagina.querySelector<HTMLSelectElement>('#dia-relatorio')!;
      return [...seletor.options].reduce((soma, opcao) => {
        selecionarDia(pagina, opcao.value);
        harness.detectChanges();
        return soma + valorDiaSelecionadoCentavos(pagina);
      }, 0);
    };
    expect(somasDiarias()).toBe(17000);
    expect(texto(pagina.querySelector('[aria-label="Totais da movimentação do mês"]')!)).toContain(
      'R$ 170,00',
    );

    const mes = pagina.querySelector<HTMLSelectElement>('#mes-relatorio')!;
    mes.value = '2';
    mes.dispatchEvent(new Event('change'));
    pagina.querySelector<HTMLButtonElement>('button')!.click();
    await harness.fixture.whenStable();

    expect(fonte.consultarRelatorioMensal).toHaveBeenLastCalledWith('2027-02-01');
    expect(pagina.querySelector('[aria-labelledby="recebimentos-sem-data"]')).toBeNull();
    expect(pagina.querySelector('[aria-label="Tabela de recebimentos sem data"]')).toBeNull();
    expect(resposta.recebimentosSemData).toHaveLength(3);
    expect(resposta.totalRecebidoSemDataCentavos).toBe(23000);
    expect(somasDiarias()).toBe(17000);
    expect(texto(pagina.querySelector('[aria-label="Totais da movimentação do mês"]')!)).toContain(
      'R$ 170,00',
    );
  });

  it('oculta histórico sem data vazio ou preenchido sem remover a resposta', async () => {
    fonte = criarFonte((mes) =>
      of(
        relatorioComHistoricoSemData(mes, {
          vazioMensal: mes === '2027-01-01',
          vazioSemData: mes === '2027-02-01',
        }),
      ),
    );
    const harness = await RouterTestingHarness.create('/relatorios');
    await harness.fixture.whenStable();
    const pagina = harness.routeNativeElement!;
    const selecionar = async (mesValor: string) => {
      const mes = pagina.querySelector<HTMLSelectElement>('#mes-relatorio')!;
      mes.value = mesValor;
      mes.dispatchEvent(new Event('change'));
      pagina.querySelector<HTMLButtonElement>('button')!.click();
      await harness.fixture.whenStable();
    };

    await selecionar('1');
    expect(texto(pagina)).toContain('Nenhum recebimento neste mês.');
    expect(pagina.querySelector('[aria-labelledby="recebimentos-sem-data"]')).toBeNull();
    expect(pagina.querySelector('[aria-label="Tabela de recebimentos sem data"]')).toBeNull();
    expect(fonte.consultarRelatorioMensal).toHaveBeenLastCalledWith('2027-01-01');

    await selecionar('2');
    expect(pagina.querySelector('[aria-labelledby="recebimentos-sem-data"]')).toBeNull();
    expect(pagina.querySelector('[aria-label="Tabela de recebimentos sem data"]')).toBeNull();
    expect(fonte.consultarRelatorioMensal).toHaveBeenLastCalledWith('2027-02-01');
  });

  it('mantém a coleção histórica completa na resposta sem renderizá-la', async () => {
    const base = relatorioComHistoricoSemData();
    const modelo = base.recebimentosSemData[0]!;
    const quantidade = 37;
    const recebimentosSemData = Array.from({ length: quantidade }, (_, indice) => ({
      ...modelo,
      id: `recebimento/sem-data/${indice}`,
      valorCentavos: 100,
    }));
    fonte = criarFonte(() =>
      of({
        ...base,
        recebimentosSemData,
        totalRecebidoSemDataCentavos: quantidade * 100,
      }),
    );
    const harness = await RouterTestingHarness.create('/relatorios');
    await harness.fixture.whenStable();
    const pagina = harness.routeNativeElement!;

    expect(pagina.querySelector('[aria-labelledby="recebimentos-sem-data"]')).toBeNull();
    expect(pagina.querySelector('[aria-label="Tabela de recebimentos sem data"]')).toBeNull();
    expect(recebimentosSemData).toHaveLength(quantidade);
    expect(base.recebimentosSemData).toHaveLength(3);
    expect(base.totalRecebidoSemDataCentavos).toBe(23000);
  });

  it('preserva todos os dias com valores exatos consultáveis sem recalcular totais da resposta', async () => {
    const harness = await RouterTestingHarness.create('/relatorios');
    await harness.fixture.whenStable();
    const pagina = harness.routeNativeElement!;
    const diaria = pagina.querySelector<HTMLElement>(
      '[aria-label="Gráfico de barras diário de recebimentos"]',
    )!;
    const seletor = pagina.querySelector<HTMLSelectElement>('#dia-relatorio')!;

    expect(seletor.options).toHaveLength(31);
    expect([...seletor.options].map((opcao) => opcao.value)).toEqual(
      Array.from({ length: 31 }, (_, indice) => dataDoMes('2027-03-01', indice + 1)),
    );
    expect(seletor.value).toBe('2027-03-01');
    expect(valorDiaSelecionadoCentavos(pagina)).toBe(125);
    selecionarDia(pagina, '2027-03-02');
    harness.detectChanges();
    expect(valorDiaSelecionadoCentavos(pagina)).toBe(0);
    selecionarDia(pagina, '2027-03-10');
    harness.detectChanges();
    expect(valorDiaSelecionadoCentavos(pagina)).toBe(250);
    selecionarDia(pagina, '2027-03-31');
    harness.detectChanges();
    expect(texto(pagina.querySelector('#valor-dia-relatorio')!)).toContain('31/03/2027');
    expect(valorDiaSelecionadoCentavos(pagina)).toBe(0);
    const graficos = pagina.querySelectorAll(
      '[aria-label="Gráfico de barras diário de recebimentos"]',
    );
    const secaoMensal = pagina.querySelector<HTMLDetailsElement>(
      'details[aria-labelledby="recebimentos-mensais"]',
    )!;
    const tabelaDiaria = secaoMensal.querySelector(
      '[aria-label="Tabela diária equivalente de recebimentos"]',
    )!;
    const linhas = [...tabelaDiaria.querySelectorAll<HTMLTableRowElement>('tbody tr')];
    const totaisDiarios = linhas.map((linha) => texto(linha.cells[2]));

    expect(graficos).toHaveLength(1);
    expect(graficos[0]!.closest('details')).toBe(secaoMensal);
    expect(secaoMensal.open).toBe(false);
    expect(texto(secaoMensal.querySelector('summary')!)).toContain('R$ 99,99');
    expect(
      pagina.querySelectorAll('section[aria-labelledby="grafico-recebimentos-titulo"]'),
    ).toHaveLength(1);
    expect(linhas).toHaveLength(31);
    expect(linhas[0].cells[1].textContent?.trim()).toBe('01/03/2027');
    expect(linhas[9].cells[1].textContent?.trim()).toBe('10/03/2027');
    expect(linhas[30].cells[1].textContent?.trim()).toBe('31/03/2027');
    expect(totaisDiarios[0]).toContain('R$ 1,25');
    expect(totaisDiarios[9]).toContain('R$ 2,50');
    expect(
      [...seletor.options].reduce((soma, opcao) => {
        selecionarDia(pagina, opcao.value);
        harness.detectChanges();
        return soma + valorDiaSelecionadoCentavos(pagina);
      }, 0),
    ).toBe(375);
    expect(texto(pagina.querySelector('[aria-label="Totais da movimentação do mês"]')!)).toContain(
      'R$ 99,99',
    );
    expect(pagina.querySelectorAll('svg rect')).toHaveLength(31);
    expect(diaria.querySelector('svg')?.getAttribute('aria-describedby')).toBe(
      'grafico-recebimentos-descricao',
    );
    expect(seletor.labels[0]?.textContent).toContain('Dia dos recebimentos');
    expect(
      pagina.querySelector('[aria-label="Tabela diária equivalente de recebimentos"]'),
    ).not.toBeNull();
  });

  it('reseta o dia ao primeiro do mês válido sem alterar o valor selecionado em mês inválido', async () => {
    const harness = await RouterTestingHarness.create('/relatorios');
    await harness.fixture.whenStable();
    const pagina = harness.routeNativeElement!;
    const seletorDia = pagina.querySelector<HTMLSelectElement>('#dia-relatorio')!;
    const seletorMes = pagina.querySelector<HTMLSelectElement>('#mes-relatorio')!;
    const aplicar = pagina.querySelector<HTMLButtonElement>('button')!;

    selecionarDia(pagina, '2027-03-10');
    harness.detectChanges();
    expect(valorDiaSelecionadoCentavos(pagina)).toBe(250);

    seletorMes.value = '';
    seletorMes.dispatchEvent(new Event('change'));
    aplicar.click();
    harness.detectChanges();
    expect(seletorDia.value).toBe('2027-03-10');
    expect(valorDiaSelecionadoCentavos(pagina)).toBe(250);

    seletorMes.value = '4';
    seletorMes.dispatchEvent(new Event('change'));
    aplicar.click();
    await harness.fixture.whenStable();
    expect(seletorDia.options).toHaveLength(30);
    expect(seletorDia.value).toBe('2027-04-01');
    expect(texto(pagina.querySelector('#valor-dia-relatorio')!)).toContain('01/04/2027');
    expect(valorDiaSelecionadoCentavos(pagina)).toBe(125);
  });

  it.each([
    ['2024-02-01', 29],
    ['2023-02-01', 28],
    ['2027-12-01', 31],
    ['2028-01-01', 31],
  ])('oferece somente os dias civis de %s', async (mes, quantidadeDias) => {
    fonte = criarFonte((selecionado) => of(relatorioMensal(selecionado)));
    const harness = await RouterTestingHarness.create('/relatorios');
    await harness.fixture.whenStable();
    const pagina = harness.routeNativeElement!;
    const [ano, numeroMes] = mes.split('-').map(Number);
    pagina.querySelector<HTMLInputElement>('#ano-relatorio')!.value = String(ano);
    pagina.querySelector<HTMLInputElement>('#ano-relatorio')!.dispatchEvent(new Event('input'));
    const seletorMes = pagina.querySelector<HTMLSelectElement>('#mes-relatorio')!;
    seletorMes.value = String(numeroMes);
    seletorMes.dispatchEvent(new Event('change'));
    pagina.querySelector<HTMLButtonElement>('button')!.click();
    await harness.fixture.whenStable();

    const seletorDia = pagina.querySelector<HTMLSelectElement>('#dia-relatorio')!;
    expect(seletorDia.options).toHaveLength(quantidadeDias);
    expect(seletorDia.options[0].value).toBe(mes);
    expect(seletorDia.options[quantidadeDias - 1].value).toBe(dataDoMes(mes, quantidadeDias));
    expect(seletorDia.value).toBe(mes);
  });

  it('mantém mês aplicado anterior, painéis abertos e foco durante troca; descarta resposta invertida', async () => {
    const respostas = new Map<string, Subject<RelatorioMensalLeitura>>();
    fonte = criarFonte((mes) => {
      const resposta = new Subject<RelatorioMensalLeitura>();
      respostas.set(mes, resposta);
      return resposta;
    });
    const harness = await RouterTestingHarness.create('/relatorios');
    const pagina = harness.routeNativeElement!;
    const primeiraResposta = respostas.get('2027-03-01')!;
    const detalhes = [...pagina.querySelectorAll<HTMLDetailsElement>('details')];
    detalhes[0].open = true;
    detalhes[1].open = true;
    const aplicar = pagina.querySelector<HTMLButtonElement>('button')!;
    aplicar.focus();
    expect(primeiraResposta.observed).toBe(true);

    const mes = pagina.querySelector<HTMLSelectElement>('#mes-relatorio')!;
    mes.value = '4';
    mes.dispatchEvent(new Event('change'));
    const ano = pagina.querySelector<HTMLInputElement>('#ano-relatorio')!;
    ano.value = '2027';
    ano.dispatchEvent(new Event('input'));
    aplicar.click();
    await harness.fixture.whenStable();

    expect(fonte.consultarRelatorioMensal).toHaveBeenCalledTimes(2);
    expect(fonte.consultarRelatorioMensal).toHaveBeenLastCalledWith('2027-04-01');
    expect(texto(pagina)).toContain('Carregando o relatório do mês selecionado');
    expect(pagina.querySelector('[aria-label="Totais da movimentação do mês"]')).toBeNull();
    expect(pagina.querySelector('[aria-label="Tabela de recebimentos no mês"] table')).toBeNull();
    expect(texto(pagina)).not.toContain('R$ 99,99');
    expect(detalhes[0].open).toBe(true);
    expect(detalhes[1].open).toBe(true);
    expect(document.activeElement).toBe(aplicar);

    primeiraResposta.next(relatorioMensal('2027-03-01'));
    harness.detectChanges();
    expect(texto(pagina)).not.toContain('R$ 99,99');
    expect(texto(pagina)).toContain('Carregando o relatório do mês selecionado');

    respostas.get('2027-04-01')!.next(relatorioMensal('2027-04-01'));
    await harness.fixture.whenStable();
    expect(texto(pagina)).toContain('01/04/2027 a 30/04/2027');
    expect(texto(pagina)).toContain('R$ 99,99');
    expect(detalhes[0].open).toBe(true);
    expect(detalhes[1].open).toBe(true);
    expect(document.activeElement).toBe(aplicar);
  });

  it('mostra vazio mensal sem substituir posições atuais não vazias', async () => {
    fonte = criarFonte((mes) => of(relatorioMensal(mes, { vazioMensal: mes === '2027-06-01' })));
    const harness = await RouterTestingHarness.create('/relatorios');
    await harness.fixture.whenStable();
    const pagina = harness.routeNativeElement!;
    const mes = pagina.querySelector<HTMLSelectElement>('#mes-relatorio')!;
    mes.value = '6';
    mes.dispatchEvent(new Event('change'));
    pagina.querySelector<HTMLButtonElement>('button')!.click();
    await harness.fixture.whenStable();

    expect(fonte.consultarRelatorioMensal).toHaveBeenLastCalledWith('2027-06-01');
    expect(texto(pagina)).toContain('01/06/2027 a 30/06/2027');
    expect(texto(pagina)).toContain('Nenhum recebimento neste mês.');
    const secaoMensal = pagina.querySelector<HTMLDetailsElement>(
      'details[aria-labelledby="recebimentos-mensais"]',
    )!;
    const graficoVazio = secaoMensal.querySelector(
      '[aria-label="Gráfico de barras diário de recebimentos"]',
    )!;
    expect(texto(secaoMensal)).toContain('Nenhum recebimento registrado neste mês');
    expect(
      [...graficoVazio.querySelectorAll('svg rect')].every(
        (barra) => barra.getAttribute('height') === '0',
      ),
    ).toBe(true);
    expect(secaoMensal.querySelectorAll('svg rect')).toHaveLength(30);
    expect(texto(pagina)).toContain('Nenhuma venda cadastrada neste mês.');
    expect(texto(pagina.querySelector('[aria-label="Totais da posição atual"]')!)).toContain(
      'R$ 77,77',
    );
    expect(
      pagina.querySelector('[aria-label="Tabela de parcelas em aberto"] tbody tr'),
    ).not.toBeNull();
    expect(
      pagina.querySelector('[aria-label="Tabela de parcelas vencidas"] tbody tr'),
    ).not.toBeNull();
    expect(
      pagina.querySelector('[aria-label="Tabela de parcelas em Prejuízo"] tbody tr'),
    ).not.toBeNull();
    expect(texto(pagina)).toContain('Referência fixa: 31/03/2027');
  });

  it.each([
    ['0001', '1', '0001-01-01', '0001-01-31'],
    ['9999', '12', '9999-12-01', '9999-12-31'],
  ])('consulta e renderiza período civil extremo %s', async (ano, mes, inicio, fim) => {
    const chamadas: string[] = [];
    fonte = criarFonte((selecionado) => {
      chamadas.push(selecionado);
      return of(relatorioMensal(selecionado, { referencia }));
    });
    const harness = await RouterTestingHarness.create('/relatorios');
    await harness.fixture.whenStable();
    const pagina = harness.routeNativeElement!;
    const campoAno = pagina.querySelector<HTMLInputElement>('#ano-relatorio')!;
    campoAno.value = ano;
    campoAno.dispatchEvent(new Event('input'));
    const seletorMes = pagina.querySelector<HTMLSelectElement>('#mes-relatorio')!;
    seletorMes.value = mes;
    seletorMes.dispatchEvent(new Event('change'));
    pagina.querySelector<HTMLButtonElement>('button')!.click();
    await harness.fixture.whenStable();

    expect(chamadas.at(-1)).toBe(inicio);
    expect(texto(pagina)).toContain(`${inicio.slice(8, 10)}/${inicio.slice(5, 7)}/${ano}`);
    const seletorDia = pagina.querySelector<HTMLSelectElement>('#dia-relatorio')!;
    expect(seletorDia.options).toHaveLength(diasNoMes(Number(ano), Number(mes)));
    expect(seletorDia.options[seletorDia.options.length - 1].value).toBe(fim);
    expect(seletorDia.value).toBe(inicio);
    expect(texto(pagina)).toContain('Referência fixa: 31/03/2027');
  });

  it('separa falha e vazio, não reapresenta mês anterior e permite repetir por ação explícita', async () => {
    let abrilTentativas = 0;
    fonte = criarFonte((mes) => {
      if (mes === '2027-03-01') return of(relatorioMensal(mes));
      abrilTentativas += 1;
      return abrilTentativas === 1
        ? throwError(() => new Error('API indisponível'))
        : of(relatorioMensal(mes));
    });
    const harness = await RouterTestingHarness.create('/relatorios');
    await harness.fixture.whenStable();
    const pagina = harness.routeNativeElement!;
    const seletorMes = pagina.querySelector<HTMLSelectElement>('#mes-relatorio')!;
    seletorMes.value = '4';
    seletorMes.dispatchEvent(new Event('change'));
    pagina.querySelector<HTMLButtonElement>('button')!.click();
    await harness.fixture.whenStable();

    expect(pagina.querySelector('[role="alert"]')?.textContent).toContain(
      'Não foi possível carregar o relatório do mês selecionado',
    );
    expect(pagina.querySelector('[aria-label="Totais da movimentação do mês"]')).toBeNull();
    expect(pagina.querySelector('[aria-label="Totais da posição atual"]')).toBeNull();
    expect(pagina.querySelector('[aria-label="Tabela de recebimentos no mês"] table')).toBeNull();
    expect(texto(pagina)).not.toContain('R$ 99,99');
    expect(texto(pagina)).not.toContain('Nenhum recebimento neste mês.');
    expect(texto(pagina)).toContain('Aguardando o relatório do mês selecionado.');

    pagina.querySelector<HTMLButtonElement>('[role="alert"] button')!.click();
    await harness.fixture.whenStable();
    expect(fonte.consultarRelatorioMensal).toHaveBeenCalledTimes(3);
    expect(texto(pagina)).toContain('01/04/2027 a 30/04/2027');
    expect(texto(pagina)).toContain('R$ 99,99');
  });

  it('preserva relatório e mês válido ao rejeitar seleção inválida sem nova consulta', async () => {
    const harness = await RouterTestingHarness.create('/relatorios');
    await harness.fixture.whenStable();
    const pagina = harness.routeNativeElement!;
    const campoAno = pagina.querySelector<HTMLInputElement>('#ano-relatorio')!;
    const aplicar = pagina.querySelector<HTMLButtonElement>('button')!;
    campoAno.value = '10000';
    campoAno.dispatchEvent(new Event('input'));
    aplicar.focus();
    aplicar.click();
    harness.detectChanges();

    expect(fonte.consultarRelatorioMensal).toHaveBeenCalledTimes(1);
    expect(pagina.querySelector('[role="alert"]')?.textContent).toContain(
      'Informe um mês e um ano inteiro entre 1 e 9999.',
    );
    expect(texto(pagina)).toContain('01/03/2027 a 31/03/2027');
    expect(texto(pagina)).toContain('R$ 99,99');
    expect(document.activeElement).toBe(aplicar);
  });

  it('não apresenta seção de exportação e mantém os painéis de relatório', async () => {
    const harness = await RouterTestingHarness.create('/relatorios');
    await harness.fixture.whenStable();
    const pagina = harness.routeNativeElement!;
    expect(pagina.querySelector('[aria-label="Exportação de relatório"]')).toBeNull();
    expect(texto(pagina)).not.toContain('Exportar relatório');
    expect(pagina.querySelectorAll('a[download]')).toHaveLength(0);
    expect(pagina.querySelectorAll('details')).toHaveLength(5);
  });

  it('refaz consulta após invalidação mantendo a referência fixa e não aciona outras leituras', async () => {
    const respostas: Subject<RelatorioMensalLeitura>[] = [];
    fonte = criarFonte(() => {
      const resposta = new Subject<RelatorioMensalLeitura>();
      respostas.push(resposta);
      return resposta;
    });
    const harness = await RouterTestingHarness.create('/relatorios');
    TestBed.inject(ControleConsultas).invalidarTodas();
    await harness.fixture.whenStable();

    expect(fonte.referencia).toBe(referencia);
    expect(fonte.consultarRelatorioMensal).toHaveBeenCalledTimes(2);
    respostas[0].next(relatorioMensal('2027-03-01'));
    harness.detectChanges();
    expect(texto(harness.routeNativeElement!)).not.toContain('R$ 99,99');
    respostas[1].next(relatorioMensal('2027-03-01'));
    await harness.fixture.whenStable();
    expect(texto(harness.routeNativeElement!)).toContain('R$ 99,99');
    expect(fonte.consultarColecao).not.toHaveBeenCalled();
    expect(fonte.consultarVenda).not.toHaveBeenCalled();
    expect(fonte.consultarVisaoGeral).not.toHaveBeenCalled();
    expect(fonte.referencia).toBe(referencia);
  });

  it('mantém o URL e não grava seleção mensal em storage do browser', async () => {
    const harness = await RouterTestingHarness.create('/relatorios');
    await harness.fixture.whenStable();
    const pagina = harness.routeNativeElement!;
    const urlAntes = TestBed.inject(Router).url;
    const armazenamentoAntes = [localStorage.length, sessionStorage.length];
    const mes = pagina.querySelector<HTMLSelectElement>('#mes-relatorio')!;
    mes.value = '6';
    mes.dispatchEvent(new Event('change'));
    pagina.querySelector<HTMLButtonElement>('button')!.click();
    await harness.fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe(urlAntes);
    expect([localStorage.length, sessionStorage.length]).toEqual(armazenamentoAntes);
    expect(pagina.querySelectorAll('a[download]')).toHaveLength(0);
  });
});
