import { expect, test, type LocalStack } from './local-stack';

interface ColecaoApi {
  readonly revisao: string;
  readonly vendas: readonly {
    readonly id: string;
    readonly proveniencia: string;
    readonly cliente: { readonly nome: string };
  }[];
}

interface DetalheApi {
  readonly resumo: {
    readonly id: string;
    readonly revisao: string;
    readonly proveniencia: string;
    readonly cliente: { readonly nome: string };
  };
  readonly parcelas: readonly {
    readonly id: string;
    readonly numero: number;
    readonly situacao: string;
    readonly valorBaseCentavos: number;
  }[];
  readonly recebimentos: readonly {
    readonly id: string;
    readonly origem: string;
    readonly proveniencia: string;
    readonly valorCentavos: number;
    readonly data: string | null;
    readonly forma: string | null;
    readonly observacao: string;
  }[];
}

const nomeOriginal = 'E2E V2 Venda Sintética';
const nomeEditado = 'E2E V2 Venda Revisada';

test('seleção v2 sintética percorre CLI, SQLite, API e browser sem contaminar outra base', async ({
  page,
  localStack,
}, testInfo) => {
  test.setTimeout(300_000);
  const lote = await localStack.importarSelecaoV2Sintetica();
  await page.clock.install({ time: new Date(`${lote.referencia}T12:00:00`) });

  const respostaSessao = await localStack.apiRequest('/api/v1/sessao');
  expect(respostaSessao.status).toBe(200);
  expect(respostaSessao.headers.get('cache-control')).toContain('no-store');
  expect(await respostaSessao.json()).toEqual({
    modo: 'Avaliacao',
    loteId: lote.loteId,
    escopoSelecao: 'Parcial',
  });

  const colecaoInicial = await consultarColecao(localStack, lote.referencia);
  const vendaOriginal = colecaoInicial.vendas.find((venda) => venda.cliente.nome === nomeOriginal);
  expect(vendaOriginal).toMatchObject({ proveniencia: 'Importada' });
  if (!vendaOriginal) throw new Error('A venda importada v2 sintética não apareceu na API.');

  await page.goto('/vendas');
  await expect(page.locator('.barra-superior')).toContainText('Avaliação privada');
  const avisoAvaliacao = page.locator('app-aviso-avaliacao [role="status"]').first();
  await expect(avisoAvaliacao).toContainText('Avaliação privada — alterações são simulações.');
  await expect(avisoAvaliacao).toContainText('Seleção parcial da carteira.');
  await expect(avisoAvaliacao).toHaveAttribute('aria-live', 'polite');
  await expect(page.getByRole('main')).toContainText(
    `Referência da sessão: ${formatarData(lote.referencia)}`,
  );
  const seletorTema = page.getByRole('button', { name: 'Tema escuro', exact: true });
  await seletorTema.click();
  await expect(page.locator('app-root')).toHaveAttribute('data-tema', 'light');
  await expect(avisoAvaliacao).toBeVisible();
  await page.locator('.controle-tema').click();
  await expect(page.locator('app-root')).toHaveAttribute('data-tema', 'dark');
  const busca = page.getByLabel('Buscar por nome, CPF, telefone ou data da venda', { exact: true });
  await busca.fill(nomeOriginal);
  await expect(page.locator('tbody tr')).toHaveCount(1);
  await page.locator('tbody tr th a').click();
  await expect(page.getByRole('heading', { name: nomeOriginal, exact: true })).toBeVisible();
  const detalheInicial = await consultarDetalhe(localStack, vendaOriginal.id, lote.referencia);
  expect(detalheInicial.resumo).toMatchObject({
    id: vendaOriginal.id,
    proveniencia: 'Importada',
    cliente: { nome: nomeOriginal },
  });
  expect(detalheInicial.parcelas).toHaveLength(2);
  expect(detalheInicial.recebimentos).toEqual(
    expect.arrayContaining([
      expect.objectContaining({
        origem: 'HistoricoImportado',
        valorCentavos: 10000,
        proveniencia: 'Importado',
      }),
    ]),
  );

  const editar = page.getByRole('link', { name: /Editar dados do cliente da venda/ });
  await editar.focus();
  await page.keyboard.press('Enter');
  const tituloEdicao = page.getByRole('heading', { name: 'Editar dados do cliente' });
  await expect(tituloEdicao).toBeFocused();
  await page.getByLabel('Nome', { exact: true }).fill(nomeEditado);
  await page.getByLabel('Descrição (opcional)').fill('alteração sintética da seleção v2');
  await expect(page.getByText(/Confirmação na avaliação privada/)).toBeVisible();
  await page.getByRole('button', { name: 'Confirmar edição', exact: true }).click();
  await expect(page.getByRole('heading', { name: nomeEditado, exact: true })).toBeVisible();
  const detalheEditado = await consultarDetalhe(localStack, vendaOriginal.id, lote.referencia);
  expect(detalheEditado.resumo.revisao).not.toBe(detalheInicial.resumo.revisao);
  expect(detalheEditado.resumo.cliente.nome).toBe(nomeEditado);

  const parcelaPendente = detalheEditado.parcelas.find((parcela) => parcela.situacao !== 'Paga');
  if (!parcelaPendente) throw new Error('A seleção v2 sintética não contém parcela pendente.');
  await page.locator(`[data-acao-pagar="${parcelaPendente.id}"]`).focus();
  await page.keyboard.press('Enter');
  const dialogPagamento = page.getByRole('dialog', { name: 'Pagar parcela' });
  await expect(dialogPagamento).toBeVisible();
  await expect(page.getByLabel('Data do pagamento')).toBeFocused();
  await page.getByLabel('Valor recebido').fill('100,00');
  await page.getByLabel('Data do pagamento').fill(lote.referencia);
  await page.getByLabel('Forma do pagamento').selectOption('Pix');
  await page.getByLabel(/Observação/).fill('baixa v2 sintética');
  await page.getByRole('button', { name: 'Confirmar pagamento', exact: true }).click();
  await expect(dialogPagamento).toBeHidden();
  const detalhePago = await consultarDetalhe(localStack, vendaOriginal.id, lote.referencia);
  const recebimentoNovo = detalhePago.recebimentos.find(
    (recebimento) => recebimento.origem === 'Individual',
  );
  expect(recebimentoNovo).toMatchObject({
    proveniencia: 'Nativo',
    valorCentavos: 10000,
    data: lote.referencia,
    forma: 'Pix',
    observacao: 'baixa v2 sintética',
  });
  if (!recebimentoNovo) throw new Error('A baixa sintética não apareceu no SQLite via API.');

  const acaoCorrecao = page.locator(`[data-acao-corrigir="${recebimentoNovo.id}"]`);
  await expect(acaoCorrecao).toBeVisible();
  await acaoCorrecao.click();
  const dialogCorrecao = page.getByRole('dialog', { name: 'Corrigir pagamento individual' });
  await expect(dialogCorrecao).toBeVisible();
  await page.getByLabel('Valor recebido').fill('105,00');
  await page.getByLabel('Data do pagamento').fill(lote.referencia);
  await page.getByLabel('Forma do pagamento').selectOption('Dinheiro');
  await page.getByLabel(/Observação/).fill('correcao v2 teste');
  await page.getByRole('button', { name: 'Confirmar correção', exact: true }).click();
  await expect(dialogCorrecao).toBeHidden();
  const detalheCorrigido = await consultarDetalhe(localStack, vendaOriginal.id, lote.referencia);
  const recebimentoCorrigido = detalheCorrigido.recebimentos.find(
    (recebimento) => recebimento.id === recebimentoNovo.id,
  );
  expect(recebimentoCorrigido).toMatchObject({
    id: recebimentoNovo.id,
    valorCentavos: 10500,
    data: lote.referencia,
    forma: 'Dinheiro',
    observacao: 'correcao v2 teste',
  });
  expect(detalheCorrigido.resumo.revisao).not.toBe(detalhePago.resumo.revisao);

  const viewportOriginal = page.viewportSize();
  for (const largura of [683, 320]) {
    await page.setViewportSize({ width: largura, height: 768 });
    const dimensoes = await page.evaluate(() => ({
      documento: document.documentElement.scrollWidth,
      viewport: document.documentElement.clientWidth,
    }));
    expect(dimensoes.documento).toBeLessThanOrEqual(dimensoes.viewport);
    await expect(avisoAvaliacao).toBeVisible();
  }
  if (viewportOriginal) await page.setViewportSize(viewportOriginal);

  await page.goto('/configuracoes');
  await expect(page.getByRole('heading', { name: 'Sessão de avaliação' })).toBeVisible();
  await expect(page.getByText(lote.loteId, { exact: true })).toBeVisible();
  await expect(page.getByText('Parcial', { exact: true })).toBeVisible();
  await expect(page.getByText(lote.digest)).toHaveCount(0);
  await expect(page.getByText(lote.digestManifesto)).toHaveCount(0);
  await expect(page.getByText(localStack.databasePath)).toHaveCount(0);

  await page.goto(`/vendas/${encodeURIComponent(vendaOriginal.id)}`);
  await page.reload();
  await expect(page.getByRole('heading', { name: nomeEditado, exact: true })).toBeVisible();
  const depoisReload = await consultarDetalhe(localStack, vendaOriginal.id, lote.referencia);
  expect(depoisReload.resumo.revisao).toBe(detalheCorrigido.resumo.revisao);
  expect(depoisReload.recebimentos).toEqual(detalheCorrigido.recebimentos);

  await page.screenshot({
    path: testInfo.outputPath('avaliacao-v2-desktop-ou-mobile.png'),
    fullPage: true,
  });
  await localStack.criarOutraSelecaoV2Sintetica();
  const baseOriginalDepoisDaAlternativa = await consultarDetalhe(
    localStack,
    vendaOriginal.id,
    lote.referencia,
  );
  expect(baseOriginalDepoisDaAlternativa.resumo.revisao).toBe(detalheCorrigido.resumo.revisao);
  expect(baseOriginalDepoisDaAlternativa.recebimentos).toEqual(detalheCorrigido.recebimentos);
  expect(lote.fonteSha256).toMatch(/^[a-f0-9]{64}$/);

  await localStack.restartApi();
  await page.reload();
  await expect(page.locator('.barra-superior')).toContainText('Avaliação privada');
  await expect(page.getByRole('heading', { name: nomeEditado, exact: true })).toBeVisible();
  const depoisReinicio = await consultarDetalhe(localStack, vendaOriginal.id, lote.referencia);
  expect(depoisReinicio.resumo.revisao).toBe(detalheCorrigido.resumo.revisao);
  expect(depoisReinicio.recebimentos).toEqual(detalheCorrigido.recebimentos);

  await localStack.stopApi();
  await page.reload();
  await expect(page.getByRole('alert')).toContainText('Nenhum dado de demonstração');
  await expect(page.getByRole('button', { name: 'Tentar novamente' })).toBeVisible();
  await expect(page.locator('router-outlet')).toHaveCount(0);
  await localStack.restartApi();
  await page.reload();
  await expect(page.locator('.barra-superior')).toContainText('Avaliação privada');
  await expect(page.getByRole('heading', { name: nomeEditado, exact: true })).toBeVisible();
  expect(localStack.logsSemSegredo()).toBe(true);
  await localStack.resetDatabase();
});

async function consultarColecao(localStack: LocalStack, referencia: string): Promise<ColecaoApi> {
  const query = new URLSearchParams({ colecao: 'Abertas', referencia });
  const response = await localStack.apiRequest(`/api/v1/vendas?${query}`);
  expect(response.status).toBe(200);
  return (await response.json()) as ColecaoApi;
}

function formatarData(data: string): string {
  const [ano, mes, dia] = data.split('-');
  return `${dia}/${mes}/${ano}`;
}

async function consultarDetalhe(
  localStack: LocalStack,
  vendaId: string,
  referencia: string,
): Promise<DetalheApi> {
  const query = new URLSearchParams({ vendaId, referencia });
  const response = await localStack.apiRequest(`/api/v1/vendas/detalhe?${query}`);
  expect(response.status).toBe(200);
  return (await response.json()) as DetalheApi;
}
