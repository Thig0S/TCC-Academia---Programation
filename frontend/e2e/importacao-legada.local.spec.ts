import type { Page, TestInfo } from '@playwright/test';
import { expect, test, type ImportacaoSinteticaE2E, type LocalStack } from './local-stack';

interface ResumoApi {
  readonly id: string;
  readonly proveniencia: 'Importada' | 'Nativa';
  readonly statusAdministrativo: 'Ativo' | 'Inativo' | 'Prejuizo';
  readonly revisao: string;
  readonly cliente: {
    readonly nome: string;
    readonly cpf: string | null;
    readonly telefone: string | null;
  };
}

interface DetalheApi {
  readonly resumo: ResumoApi;
  readonly parcelas: readonly {
    readonly id: string;
    readonly numero: number;
    readonly situacao: string;
    readonly valorBaseCentavos: number;
  }[];
  readonly recebimentos: readonly {
    readonly id: string;
    readonly origem: string;
    readonly proveniencia: 'Importado' | 'Nativo';
    readonly data: string | null;
    readonly forma: string | null;
    readonly valorCentavos: number;
    readonly observacao: string;
  }[];
}

interface ColecaoApi {
  readonly revisao: string;
  readonly vendas: readonly ResumoApi[];
}

const nomeImportado = 'Sintetica Controle';
const nomeEditado = 'Sintetica Controle Editada';

test.afterEach(async ({ localStack }) => {
  await localStack.resetDatabase();
});

test('consulta, edita e reconcilia carga sintética no browser após perda de resposta e reinício', async ({
  page,
  localStack,
}, testInfo) => {
  test.setTimeout(240_000);
  const viewportOriginal = page.viewportSize();
  const lote = await localStack.importarLoteSintetico();
  await page.clock.install({ time: new Date(`${lote.referencia}T12:00:00`) });

  const colecaoAntes = await consultarColecao(localStack, lote.referencia);
  const vendaAntes = colecaoAntes.vendas.find((venda) => venda.cliente.nome === nomeImportado);
  expect(vendaAntes).toMatchObject({ proveniencia: 'Importada', cliente: { cpf: null } });
  if (!vendaAntes) throw new Error('A venda da fixture sintética não foi encontrada.');

  await page.goto('/vendas');
  await expect(page.locator('.barra-superior')).toContainText('Modo local persistido');
  await expect(page.getByTestId('aviso-demonstracao')).toHaveCount(0);
  await expect(page.getByRole('main')).toContainText('Referência da sessão: 30/04/2027');
  const busca = page.getByLabel('Buscar por nome, CPF, telefone ou data da venda', { exact: true });
  await busca.fill(nomeImportado);
  await expect(page.locator('tbody tr')).toHaveCount(1);
  await page.locator('tbody tr th a').click();
  await expect(page.getByRole('heading', { name: nomeImportado, exact: true })).toBeVisible();
  expect(decodeURIComponent(new URL(page.url()).pathname.split('/').at(-1)!)).toBe(vendaAntes.id);
  await expect(page.getByRole('main')).toContainText('Desconhecido no histórico');
  await expect(page.getByRole('main')).toContainText('(11) 98765-4321');

  let detalhe = await consultarDetalhe(localStack, vendaAntes.id, lote.referencia);
  expect(detalhe.resumo).toMatchObject({
    id: vendaAntes.id,
    proveniencia: 'Importada',
    statusAdministrativo: 'Ativo',
    cliente: { cpf: null, telefone: '11987654321' },
  });
  const recebimentoEntrada = detalhe.recebimentos.find(
    (recebimento) => recebimento.origem === 'Entrada',
  );
  expect(recebimentoEntrada).toMatchObject({ proveniencia: 'Importado', valorCentavos: 10000 });
  const parcelaPendente = detalhe.parcelas.find((parcela) => parcela.situacao !== 'Paga');
  expect(parcelaPendente).toMatchObject({ numero: 2, valorBaseCentavos: 20000 });
  if (!parcelaPendente || !recebimentoEntrada) {
    throw new Error('A fixture de importação não contém a entrada e a primeira parcela esperadas.');
  }

  await verificarContraste(page, 'main h1, main h2, main p, main th, main td');
  await capturar(page, testInfo, 'importacao-sintetica-detalhe-escuro');

  const linkEdicao = page.getByRole('link', { name: /Editar dados do cliente da venda/ });
  await linkEdicao.focus();
  await expect(linkEdicao).toBeFocused();
  await page.keyboard.press('Enter');
  const tituloEdicao = page.getByRole('heading', { name: 'Editar dados do cliente' });
  await expect(tituloEdicao).toBeVisible();
  await expect(tituloEdicao).toBeFocused();
  await page.getByLabel('Nome', { exact: true }).fill(nomeEditado);
  await page.getByLabel('Descrição (opcional)').fill('Revisão sintética local');
  await expect(page.getByLabel('CPF', { exact: true })).toHaveValue('');
  const confirmarEdicao = page.getByRole('button', { name: 'Confirmar edição', exact: true });
  await confirmarEdicao.focus();
  await page.keyboard.press('Enter');
  await expect(page.getByRole('heading', { name: nomeEditado, exact: true })).toBeVisible();
  detalhe = await consultarDetalhe(localStack, vendaAntes.id, lote.referencia);
  expect(detalhe.resumo).toMatchObject({
    proveniencia: 'Importada',
    cliente: { nome: nomeEditado, cpf: null, telefone: '11987654321' },
  });
  expect(
    detalhe.recebimentos.find((recebimento) => recebimento.id === recebimentoEntrada.id),
  ).toBeDefined();

  const acaoPagamento = page.locator(`[data-acao-pagar="${parcelaPendente.id}"]`);
  await expect(acaoPagamento).toBeVisible();
  await acaoPagamento.focus();
  await page.keyboard.press('Enter');
  const dialogPagamento = page.getByRole('dialog', { name: 'Pagar parcela' });
  await expect(dialogPagamento).toBeVisible();
  await expect(page.getByLabel('Data do pagamento')).toBeFocused();
  await page.getByLabel('Valor recebido').fill('200,00');
  await page.getByLabel('Data do pagamento').fill(lote.referencia);
  await page.getByLabel('Forma do pagamento').selectOption('Pix');
  await page.getByLabel(/Observação/).fill('E2E perda');

  let quantidadeEnvios = 0;
  let statusRealDoBackend: number | null = null;
  const interceptarRespostaPerdida = async (route: import('@playwright/test').Route) => {
    if (route.request().method() !== 'POST') {
      await route.continue();
      return;
    }
    quantidadeEnvios += 1;
    const cabecalhos = route.request().headers();
    const respostaApi = await route.fetch({
      headers: {
        ...cabecalhos,
        origin: new URL(localStack.baseURL).origin,
        'sec-fetch-site': 'same-origin',
      },
    });
    statusRealDoBackend = respostaApi.status();
    await route.fulfill({
      status: 502,
      contentType: 'application/json',
      body: JSON.stringify({ code: 'local-api-unavailable' }),
    });
  };
  await page.route('**/api/v1/recebimentos', interceptarRespostaPerdida);
  await page.getByRole('button', { name: 'Confirmar pagamento', exact: true }).focus();
  await page.keyboard.press('Enter');
  const avisoIncerteza = page.getByTestId('aviso-confirmacao-incerta');
  await expect(avisoIncerteza).toContainText('não reenvie a operação');
  await expect(dialogPagamento).toBeHidden();
  await expect(
    page.getByRole('heading', { name: 'Resultado de confirmação incerto' }),
  ).toBeFocused();
  expect(quantidadeEnvios).toBe(1);
  expect(statusRealDoBackend).toBe(200);
  await verificarContraste(page, 'main h1, main p, [data-testid="aviso-confirmacao-incerta"] p');
  await capturar(page, testInfo, 'importacao-sintetica-resposta-incerta-escuro');

  const detalheDepoisDaRespostaPerdida = await consultarDetalhe(
    localStack,
    vendaAntes.id,
    lote.referencia,
  );
  const recebimentoIndividual = detalheDepoisDaRespostaPerdida.recebimentos.find(
    (recebimento) => recebimento.origem === 'Individual',
  );
  expect(
    detalheDepoisDaRespostaPerdida.recebimentos.filter((item) => item.origem === 'Individual'),
  ).toHaveLength(1);
  expect(recebimentoIndividual).toMatchObject({
    proveniencia: 'Nativo',
    valorCentavos: 20000,
    data: lote.referencia,
    forma: 'Pix',
  });
  if (!recebimentoIndividual) throw new Error('A baixa sintética não foi persistida pela API.');
  await page.unroute('**/api/v1/recebimentos', interceptarRespostaPerdida);

  await avisoIncerteza.getByTestId('consultar-conferencia').click();
  await expect(avisoIncerteza).toContainText('2 parcelas e 2 recebimentos');
  const reconhecerConferencia = avisoIncerteza.getByTestId('reconhecer-conferencia');
  await expect(reconhecerConferencia).toBeEnabled();
  await reconhecerConferencia.click();
  await expect(avisoIncerteza).toHaveCount(0);
  await expect(page.getByRole('heading', { name: nomeEditado, exact: true })).toBeVisible();
  await page.reload();
  await expect(page.getByRole('heading', { name: nomeEditado, exact: true })).toBeVisible();
  await expect(page.getByRole('main')).toContainText('2 de 2');
  await expect(page.locator(`[data-acao-corrigir="${recebimentoEntrada.id}"]`)).toHaveCount(0);
  const acaoCorrecao = page.locator(`[data-acao-corrigir="${recebimentoIndividual.id}"]`);
  await expect(acaoCorrecao).toBeVisible();

  const seletorTema = page.getByRole('button', { name: 'Tema escuro', exact: true });
  await seletorTema.click();
  await expect(page.locator('app-root')).toHaveAttribute('data-tema', 'light');
  await verificarContraste(page, 'main h1, main h2, main p, main th, main td');
  await capturar(page, testInfo, 'importacao-sintetica-detalhe-claro');

  await acaoCorrecao.focus();
  await page.keyboard.press('Enter');
  const dialogCorrecao = page.getByRole('dialog', { name: 'Corrigir pagamento individual' });
  await expect(dialogCorrecao).toBeVisible();
  await expect(page.getByLabel('Data do pagamento')).toBeFocused();
  await page.getByLabel('Valor recebido').fill('210,00');
  await page.getByLabel('Data do pagamento').fill('2027-04-29');
  await page.getByLabel('Forma do pagamento').selectOption('Dinheiro');
  await page.getByLabel(/Observação/).fill('E2E corrigido');
  const confirmarCorrecao = page.getByRole('button', { name: 'Confirmar correção', exact: true });
  await confirmarCorrecao.focus();
  await page.keyboard.press('Enter');
  await expect(dialogCorrecao).toBeHidden();
  await expect(
    page
      .getByRole('status')
      .filter({ hasText: /Operação confirmada/i })
      .first(),
  ).toBeVisible();

  const antesDoReinicio = await consultarDetalhe(localStack, vendaAntes.id, lote.referencia);
  const recebimentoCorrigido = antesDoReinicio.recebimentos.find(
    (recebimento) => recebimento.origem === 'Individual',
  );
  expect(recebimentoCorrigido).toMatchObject({
    id: recebimentoIndividual.id,
    proveniencia: 'Nativo',
    valorCentavos: 21000,
    data: '2027-04-29',
    forma: 'Dinheiro',
    observacao: 'E2E corrigido',
  });
  expect(antesDoReinicio.resumo).toMatchObject({
    statusAdministrativo: 'Ativo',
    proveniencia: 'Importada',
    cliente: { cpf: null, telefone: '11987654321' },
  });
  await verificarContraste(page, 'main h1, main h2, main p, main th, main td');
  await capturar(page, testInfo, 'importacao-sintetica-correcao-claro');

  for (const [nome, largura] of [
    ['reflow-200-por-cento', 683],
    ['reflow-400-por-cento-equivalente', 320],
  ] as const) {
    await page.setViewportSize({ width: largura, height: 768 });
    await expect(page.getByRole('heading', { name: nomeEditado, exact: true })).toBeVisible();
    const dimensoes = await page.evaluate(() => ({
      larguraDocumento: document.documentElement.scrollWidth,
      larguraViewport: document.documentElement.clientWidth,
    }));
    expect(dimensoes.larguraDocumento).toBeLessThanOrEqual(dimensoes.larguraViewport);
    await capturar(page, testInfo, `importacao-sintetica-${nome}`);
  }
  if (viewportOriginal) await page.setViewportSize(viewportOriginal);

  await localStack.restartApi();
  await page.reload();
  await expect(page.getByRole('heading', { name: nomeEditado, exact: true })).toBeVisible();
  const depoisDoReinicio = await consultarDetalhe(localStack, vendaAntes.id, lote.referencia);
  expect(depoisDoReinicio.resumo.revisao).toBe(antesDoReinicio.resumo.revisao);
  expect(depoisDoReinicio.resumo.cliente).toEqual(antesDoReinicio.resumo.cliente);
  expect(depoisDoReinicio.recebimentos).toEqual(antesDoReinicio.recebimentos);
  expect(depoisDoReinicio.recebimentos.filter((item) => item.origem === 'Individual')).toHaveLength(
    1,
  );
  expect(localStack.logsSemSegredo()).toBe(true);
});

async function consultarColecao(localStack: LocalStack, referencia: string): Promise<ColecaoApi> {
  const parametros = new URLSearchParams({ colecao: 'Abertas', referencia });
  const response = await localStack.apiRequest(`/api/v1/vendas?${parametros}`);
  expect(response.status).toBe(200);
  return (await response.json()) as ColecaoApi;
}

async function consultarDetalhe(
  localStack: LocalStack,
  vendaId: string,
  referencia: string,
): Promise<DetalheApi> {
  const parametros = new URLSearchParams({ vendaId, referencia });
  const response = await localStack.apiRequest(`/api/v1/vendas/detalhe?${parametros}`);
  expect(response.status).toBe(200);
  return (await response.json()) as DetalheApi;
}

async function verificarContraste(page: Page, seletores: string): Promise<void> {
  const resultados = await page.locator(seletores).evaluateAll((elementos) => {
    type Rgba = readonly [number, number, number, number];
    const lerCor = (valor: string): Rgba => {
      const canais = valor.match(/[\d.]+/g)?.map(Number) ?? [];
      return [canais[0] ?? 0, canais[1] ?? 0, canais[2] ?? 0, canais[3] ?? 1];
    };
    const compor = (frente: Rgba, fundo: Rgba): Rgba => [
      frente[0] * frente[3] + fundo[0] * (1 - frente[3]),
      frente[1] * frente[3] + fundo[1] * (1 - frente[3]),
      frente[2] * frente[3] + fundo[2] * (1 - frente[3]),
      1,
    ];
    const fundoDe = (elemento: Element | null): Rgba => {
      if (!elemento) return [255, 255, 255, 1];
      const cor = lerCor(getComputedStyle(elemento).backgroundColor);
      return cor[3] === 1 ? cor : compor(cor, fundoDe(elemento.parentElement));
    };
    const luminancia = (cor: Rgba): number =>
      cor
        .slice(0, 3)
        .map((canal) => canal / 255)
        .map((canal) => (canal <= 0.04045 ? canal / 12.92 : ((canal + 0.055) / 1.055) ** 2.4))
        .reduce((soma, canal, indice) => soma + canal * [0.2126, 0.7152, 0.0722][indice]!, 0);

    return elementos
      .filter((elemento) => elemento.getClientRects().length > 0 && elemento.textContent?.trim())
      .map((elemento) => {
        const estilo = getComputedStyle(elemento);
        const fundo = fundoDe(elemento);
        const frente = compor(lerCor(estilo.color), fundo);
        const claro = Math.max(luminancia(frente), luminancia(fundo));
        const escuro = Math.min(luminancia(frente), luminancia(fundo));
        return { texto: elemento.textContent?.trim(), contraste: (claro + 0.05) / (escuro + 0.05) };
      });
  });
  expect(resultados.length).toBeGreaterThan(0);
  for (const resultado of resultados) {
    expect(resultado.contraste, `Contraste de “${resultado.texto}”`).toBeGreaterThanOrEqual(4.5);
  }
}

async function capturar(page: Page, testInfo: TestInfo, nome: string): Promise<void> {
  const caminho = testInfo.outputPath(`${nome}.png`);
  await page.screenshot({ path: caminho, fullPage: true, animations: 'disabled' });
  await testInfo.attach(nome, { path: caminho, contentType: 'image/png' });
}
