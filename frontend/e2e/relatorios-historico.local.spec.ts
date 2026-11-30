import { expect, test, type LocalStack } from './local-stack';
import type { Locator, Page } from '@playwright/test';

type StatusWire = 'Ativo' | 'Inativo' | 'Prejuizo';

interface MovimentoMensal {
  readonly id: string;
  readonly status: StatusWire;
  readonly valorCentavos: number;
  readonly data: string;
  readonly forma: 'Pix' | 'Dinheiro' | null;
}

function diasNoMes(ano: number, mes: number): number {
  return new Date(Date.UTC(ano, mes, 0)).getUTCDate();
}

function resumoWire(
  id: string,
  nome: string,
  statusAdministrativo: StatusWire,
  referencia: string,
) {
  return {
    id,
    proveniencia: 'Importada',
    cliente: { nome, cpf: null, telefone: null, descricao: null },
    dataVenda: '2020-01-15',
    statusAdministrativo,
    situacao: 'EmAberto',
    valorTotalBaseCentavos: 50000,
    totalAcrescimosCentavos: 0,
    valorTotalEfetivoCentavos: 50000,
    totalRecebidoCentavos: 0,
    saldoCentavos: 50000,
    quantidadePaga: 0,
    quantidadeParcelas: 2,
    proximoVencimento: '2020-02-15',
    revisao: '1',
    referencia,
  };
}

function criarRelatorioWire(
  ano: number,
  mes: number,
  referencia: string,
  opcoes: { readonly vazio?: boolean; readonly totalMensalCentavos?: number } = {},
) {
  const prefixo = `${String(ano).padStart(4, '0')}-${String(mes).padStart(2, '0')}`;
  const ultimoDia = diasNoMes(ano, mes);
  const data = (dia: number) => `${prefixo}-${String(dia).padStart(2, '0')}`;
  const vazia = opcoes.vazio ?? false;
  const vendas = [
    resumoWire('venda/legado-ativo', 'Cliente histórico ativo', 'Ativo', referencia),
    resumoWire('venda/legado-inativo', 'Cliente histórico inativo', 'Inativo', referencia),
    resumoWire('venda/legado-prejuizo', 'Cliente histórico em prejuízo', 'Prejuizo', referencia),
  ];
  const vendaPorStatus: Record<StatusWire, (typeof vendas)[number]> = {
    Ativo: vendas[0]!,
    Inativo: vendas[1]!,
    Prejuizo: vendas[2]!,
  };
  const recebimentosSemData = vazia
    ? []
    : [
        {
          id: 'recebimento/sem-data/entrada',
          venda: vendas[0],
          origem: 'Entrada',
          valorCentavos: 11000,
        },
        {
          id: 'recebimento/sem-data/inativo',
          venda: vendas[1],
          origem: 'HistoricoImportado',
          valorCentavos: 7000,
        },
        {
          id: 'recebimento/sem-data/prejuizo',
          venda: vendas[2],
          origem: 'HistoricoImportado',
          valorCentavos: 5000,
        },
      ].map((item) => ({
        ...item,
        proveniencia: 'Importado',
        forma: item.id.endsWith('/inativo') ? 'Pix' : null,
      }));
  const valoresMensais =
    opcoes.totalMensalCentavos === 9000 ? [4000, 3000, 2000] : [7000, 3000, 7000];
  const movimentos: readonly MovimentoMensal[] = vazia
    ? []
    : vendas.map((_, indice) => ({
        id: `recebimento/datado/${indice}`,
        status: ['Ativo', 'Inativo', 'Prejuizo'][indice] as StatusWire,
        valorCentavos: valoresMensais[indice]!,
        data: data(indice === 0 ? 1 : indice === 1 ? Math.ceil(ultimoDia / 2) : ultimoDia),
        forma: indice === 0 ? null : indice === 1 ? 'Pix' : 'Dinheiro',
      }));
  const totaisPorDia = new Map<string, number>();
  for (const movimento of movimentos) {
    totaisPorDia.set(
      movimento.data,
      (totaisPorDia.get(movimento.data) ?? 0) + movimento.valorCentavos,
    );
  }
  const totalRecebidoSemDataCentavos = vazia ? 0 : 23000;
  const totalRecebidoCentavos = movimentos.reduce(
    (total, movimento) => total + movimento.valorCentavos,
    0,
  );

  return {
    referencia,
    revisao: '1',
    inicioMes: data(1),
    fimMes: data(ultimoDia),
    recebimentos: movimentos.map((movimento, indice) => ({
      id: movimento.id,
      venda: vendaPorStatus[movimento.status],
      origem: 'HistoricoImportado',
      proveniencia: 'Importado',
      data: movimento.data,
      forma: movimento.forma,
      valorCentavos: movimento.valorCentavos,
    })),
    recebimentosSemData,
    recebimentosDiarios: Array.from({ length: ultimoDia }, (_, indice) => ({
      data: data(indice + 1),
      totalCentavos: totaisPorDia.get(data(indice + 1)) ?? 0,
    })),
    vendasDoMes: [],
    saldos: [],
    parcelasAtrasadas: [],
    parcelasPrejuizo: [],
    totalRecebidoCentavos,
    totalRecebidoSemDataCentavos,
    quantidadeVendasMes: 0,
    totalVendasMesCentavos: 0,
    totalEmAbertoCentavos: 0,
    totalAtrasadoCentavos: 0,
    totalPrejuizoCentavos: 0,
  };
}

function somaTabelaDiaria(regiao: Locator): Promise<number> {
  return regiao.locator('tbody tr').evaluateAll((linhas) =>
    linhas.reduce((soma, linha) => {
      const texto = linha.cells[2]?.textContent ?? '';
      const numero = texto.match(/R\$\s*([\d.]+,\d{2})/)?.[1];
      if (!numero) throw new Error(`Valor diário ausente: ${texto}`);
      return soma + Math.round(Number(numero.replaceAll('.', '').replace(',', '.')) * 100);
    }, 0),
  );
}

async function instalarRespostaMensalSintetica(
  page: Page,
  localStack: LocalStack,
  opcoes: { readonly vazio?: boolean } = {},
): Promise<string[]> {
  const mesesConsultados: string[] = [];
  await page.route('**/api/v1/relatorios/mensal**', async (route) => {
    const url = new URL(route.request().url());
    const ano = Number(url.searchParams.get('ano'));
    const mes = Number(url.searchParams.get('mes'));
    const numeroConsulta = mesesConsultados.length;
    mesesConsultados.push(`${String(ano).padStart(4, '0')}-${String(mes).padStart(2, '0')}-01`);
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify(
        criarRelatorioWire(ano, mes, localStack.reference, {
          ...opcoes,
          totalMensalCentavos: numeroConsulta === 0 ? 17000 : 9000,
        }),
      ),
    });
  });
  return mesesConsultados;
}

test('recebimentos sem data independem de dois meses e não entram nas somas mensais', async ({
  page,
  localStack,
}) => {
  const mesesConsultados = await instalarRespostaMensalSintetica(page, localStack);
  await page.goto('/relatorios');
  await expect(page.getByRole('heading', { level: 1, name: 'Relatórios' })).toBeVisible();

  const historico = page.locator('[aria-labelledby="recebimentos-sem-data"]');
  const tabelaHistorica = historico.getByRole('region', {
    name: 'Tabela de recebimentos sem data',
  });
  await expect(historico).toContainText('R$ 230,00');
  await expect(historico).toContainText('Não pertencem ao mês selecionado');
  await expect(tabelaHistorica.locator('tbody tr')).toHaveCount(3);
  await expect(tabelaHistorica).toContainText('Desconhecida no histórico');
  await expect(tabelaHistorica).toContainText('R$ 110,00');
  await expect(tabelaHistorica).toContainText('R$ 70,00');
  await expect(tabelaHistorica).toContainText('R$ 50,00');

  const totalMensal = page.locator('[aria-label="Totais da movimentação do mês"]');
  const diaria = page.getByRole('region', { name: 'Tabela diária equivalente de recebimentos' });
  await page.locator('details[aria-labelledby="recebimentos-mensais"] summary').click();
  const tabelaMensal = page.getByRole('region', { name: 'Tabela de recebimentos no mês' });
  await expect(totalMensal).toContainText('R$ 170,00');
  await expect(tabelaMensal.locator('tbody tr')).toHaveCount(3);
  await expect(tabelaMensal).toContainText('Cliente histórico ativo');
  await expect(tabelaMensal).toContainText('Cliente histórico inativo');
  await expect(tabelaMensal).toContainText('Cliente histórico em prejuízo');
  await expect.poll(() => somaTabelaDiaria(diaria)).toBe(17000);

  const [anoReferencia, mesReferencia] = localStack.reference.slice(0, 7).split('-').map(Number);
  const mesAnterior = new Date(Date.UTC(anoReferencia!, mesReferencia! - 2, 1));
  const anoAnterior = String(mesAnterior.getUTCFullYear());
  const mesAnteriorNumero = String(mesAnterior.getUTCMonth() + 1);
  await page.locator('#ano-relatorio').fill(anoAnterior);
  await page.locator('#mes-relatorio').selectOption(mesAnteriorNumero);
  await page.getByRole('button', { name: 'Aplicar', exact: true }).click();

  const mesAnteriorIso = `${anoAnterior}-${mesAnteriorNumero.padStart(2, '0')}-01`;
  await expect.poll(() => mesesConsultados).toContain(mesAnteriorIso);
  await expect(totalMensal).toContainText('R$ 90,00');
  await expect(historico).toContainText('R$ 230,00');
  await expect(tabelaHistorica.locator('tbody tr')).toHaveCount(3);
  await expect.poll(() => somaTabelaDiaria(diaria)).toBe(9000);
  expect(mesesConsultados).toContain(`${localStack.reference.slice(0, 7)}-01`);
});

test('relatório sintético vazio mostra totais zero e estado vazio sem data', async ({
  page,
  localStack,
}) => {
  await instalarRespostaMensalSintetica(page, localStack, { vazio: true });
  await page.goto('/relatorios');
  await expect(page.getByRole('heading', { level: 1, name: 'Relatórios' })).toBeVisible();

  const historico = page.locator('[aria-labelledby="recebimentos-sem-data"]');
  await expect(historico).toContainText('R$ 0,00');
  await expect(historico).toContainText('Nenhum recebimento histórico sem data.');
  await expect(
    historico.getByRole('region', { name: 'Tabela de recebimentos sem data' }),
  ).toHaveCount(0);
  await expect(page.locator('[aria-label="Totais da movimentação do mês"]')).toContainText(
    'R$ 0,00',
  );
});
