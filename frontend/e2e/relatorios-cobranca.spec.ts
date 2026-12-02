import { expect, test, Page } from '@playwright/test';
import { garantirTema } from './tema';

async function selecionarTema(page: Page, tema: 'dark' | 'light') {
  await garantirTema(page, tema);
}

async function marcarComoPrejuizo(page: Page, cliente: string, id: string) {
  await page.getByRole('link', { name: `Abrir detalhes da venda de ${cliente}, ID ${id}` }).click();
  await page.getByRole('button', { name: 'Marcar como Prejuízo' }).click();
  const dialogo = page.getByRole('dialog', { name: 'Confirmar mudança de status' });
  await dialogo.getByRole('button', { name: 'Confirmar mudança' }).click();
  await expect(dialogo).toBeHidden();
  await page.getByRole('link', { name: 'Voltar para Prejuízo' }).click();
}

function paraCentavos(valor: string): number {
  const numero = valor.match(/R\$\s*([\d.]+,\d{2})/)?.[1];
  if (!numero) throw new Error(`Valor BRL ausente em: ${valor}`);
  return Math.round(Number(numero.replaceAll('.', '').replace(',', '.')) * 100);
}

function dataISO(data: string): string {
  const [dia, mes, ano] = data.split('/');
  return `${ano}-${mes}-${dia}`;
}

test('detalhes independentes abrem por Enter e Espaço e permanecem abertos ao aplicar mês', async ({
  page,
}) => {
  await page.goto('/relatorios');
  const detalhes = page.locator('main details');
  await expect(detalhes).toHaveCount(5);
  for (let indice = 0; indice < 5; indice++) {
    await expect(detalhes.nth(indice)).toHaveJSProperty('open', false);
  }
  await expect(page.locator('main app-grafico-pizza')).toHaveCount(4);
  await expect(page.locator('main app-grafico-pizza h3')).toHaveText([
    'Vendas do mês',
    'Parcelas em aberto',
    'Parcelas vencidas',
    'Prejuízo elegível',
  ]);
  const svgPizzas = page.locator('main app-grafico-pizza svg[role="img"]');
  await expect(svgPizzas).toHaveCount(3);
  await expect(
    page.locator('[aria-label="Gráfico de barras diário de recebimentos"] svg[role="img"]'),
  ).toHaveCount(1);

  for (let indice = 0; indice < 5; indice++) {
    const detalhe = detalhes.nth(indice);
    const resumo = detalhe.locator('summary');
    await resumo.focus();
    await page.keyboard.press(indice % 2 === 0 ? 'Enter' : 'Space');
    await expect(detalhe).toHaveJSProperty('open', true);
    await expect(resumo).toBeFocused();
    for (let aberto = 0; aberto < indice; aberto++) {
      await expect(detalhes.nth(aberto)).toHaveJSProperty('open', true);
    }
  }
  const resumoRecebimentos = detalhes.nth(0).locator('summary');
  const graficoMensal = detalhes
    .nth(0)
    .getByRole('region', { name: 'Gráfico de barras diário de recebimentos' });
  const tabelaDiaria = detalhes
    .nth(0)
    .getByRole('region', { name: 'Tabela diária equivalente de recebimentos' });
  await expect(detalhes.nth(0).locator('summary')).toContainText('Total recebido:');
  await expect(detalhes.nth(0)).toHaveJSProperty('open', true);
  await expect(
    page.getByRole('region', { name: 'Gráfico de barras diário de recebimentos' }),
  ).toHaveCount(1);
  await expect(graficoMensal).toBeVisible();
  await expect(tabelaDiaria).toBeVisible();
  await expect(
    detalhes.nth(0).getByRole('region', { name: 'Tabela de recebimentos no mês' }),
  ).toBeVisible();

  await expect(detalhes.nth(1)).toHaveJSProperty('open', true);
  await expect(detalhes.nth(0)).toHaveJSProperty('open', true);

  await page.locator('#mes-relatorio').selectOption('6');
  await page.locator('#ano-relatorio').fill('2027');
  await page.getByRole('button', { name: 'Aplicar', exact: true }).click();
  await expect(page.getByText('01/06/2027 a 30/06/2027')).toBeVisible();
  for (let indice = 0; indice < 5; indice++) {
    await expect(detalhes.nth(indice)).toHaveJSProperty('open', true);
  }
  await expect(page.getByRole('button', { name: 'Aplicar' })).toBeFocused();
});

test('consulta cada dia por teclado em gráfico compacto e reinicia no mês válido', async ({
  page,
}) => {
  await page.goto('/relatorios');
  await page.locator('details[aria-labelledby="recebimentos-mensais"] summary').click();
  const grafico = page.getByRole('region', { name: 'Gráfico de barras diário de recebimentos' });
  const svg = grafico.locator('svg');
  const seletor = page.getByRole('combobox', { name: 'Dia dos recebimentos' });
  const valor = page.locator('#valor-dia-relatorio');

  await expect(seletor).toHaveValue(/\d{4}-\d{2}-01/);
  const dias = await seletor.locator('option').evaluateAll((options) =>
    options.map((option) => ({
      value: (option as HTMLOptionElement).value,
      text: option.textContent,
    })),
  );
  await expect(seletor.locator('option')).toHaveCount(dias.length);
  expect(dias.length).toBeGreaterThanOrEqual(28);
  const caixa = await svg.boundingBox();
  expect(caixa?.height).toBeLessThanOrEqual(280);
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);

  await seletor.focus();
  await page.keyboard.press('End');
  await page.keyboard.press('Enter');
  await expect(seletor).toHaveValue(dias.at(-1)!.value);
  await expect(valor).toContainText(dias.at(-1)!.text!.trim());

  await page.locator('#mes-relatorio').selectOption('2');
  await page.locator('#ano-relatorio').fill('2024');
  await page.getByRole('button', { name: 'Aplicar', exact: true }).click();
  await expect(seletor.locator('option')).toHaveCount(29);
  await expect(seletor).toHaveValue('2024-02-01');
  await expect(valor).toContainText('01/02/2024');
  await expect(page.getByRole('button', { name: 'Aplicar', exact: true })).toBeFocused();

  await page.locator('#ano-relatorio').fill('');
  await page.getByRole('button', { name: 'Aplicar', exact: true }).click();
  await expect(page.getByRole('alert')).toContainText('Informe um mês e um ano inteiro');
  await expect(seletor).toHaveValue('2024-02-01');
  await expect(valor).toContainText('01/02/2024');
});

for (const tema of ['dark', 'light'] as const) {
  test(`Relatórios separa Prejuízo, identifica linhas e rola localmente em ${tema}`, async ({
    page,
  }, testInfo) => {
    await page.goto('/vendas');
    await selecionarTema(page, tema);

    await marcarComoPrejuizo(page, 'Lucas Santos', 'seed/venda/2');
    await page
      .getByRole('navigation', { name: 'Navegação principal' })
      .getByRole('link', { name: 'Vendas', exact: true })
      .click();
    await marcarComoPrejuizo(page, 'Marina Costa', 'seed/venda/3');
    await page
      .getByRole('navigation', { name: 'Navegação principal' })
      .getByRole('link', { name: 'Relatórios', exact: true })
      .click();

    const detalhes = page.locator('main details');
    for (let indice = 0; indice < 5; indice++) {
      await detalhes.nth(indice).locator('summary').click();
    }

    for (const titulo of [
      'Recebimentos no mês',
      'Vendas do mês',
      'Parcelas em aberto',
      'Parcelas vencidas',
      'Prejuízo',
    ]) {
      await expect(page.locator('details > summary').filter({ hasText: titulo })).toBeVisible();
    }

    const abertas = page.getByRole('region', { name: 'Tabela de parcelas em aberto' });
    const vencidas = page.getByRole('region', { name: 'Tabela de parcelas vencidas' });
    const prejuizo = page.getByRole('region', { name: 'Tabela de parcelas em Prejuízo' });
    const linhaPrejuizoSemPagamento = prejuizo.getByRole('row').filter({ hasText: 'Lucas Santos' });
    const linhaPrejuizoComEntrada = prejuizo.getByRole('row').filter({ hasText: 'Marina Costa' });
    await expect(linhaPrejuizoSemPagamento).not.toHaveCount(0);
    await expect(linhaPrejuizoComEntrada).not.toHaveCount(0);
    await expect(linhaPrejuizoSemPagamento.first()).toContainText('Incluída no total');
    await expect(linhaPrejuizoComEntrada.first()).toContainText(
      'Fora do total: recebimento anterior',
    );
    await expect(linhaPrejuizoSemPagamento.first().getByRole('link')).toHaveAttribute(
      'href',
      '/vendas/seed%2Fvenda%2F2',
    );
    await expect(linhaPrejuizoComEntrada.first().getByRole('link')).toHaveAttribute(
      'href',
      '/vendas/seed%2Fvenda%2F3',
    );
    await expect(prejuizo.getByRole('columnheader', { name: 'CPF' })).toBeVisible();
    await expect(prejuizo.getByRole('columnheader', { name: 'Telefone' })).toBeVisible();

    const vendasMensais = page.locator('details[aria-labelledby="vendas-mensais"]');
    await expect(vendasMensais).not.toContainText('Lucas Santos');
    await expect(vendasMensais).not.toContainText('Marina Costa');
    await expect(abertas).not.toContainText('Lucas Santos');
    await expect(abertas).not.toContainText('Marina Costa');
    await expect(vencidas).not.toContainText('Lucas Santos');
    await expect(vencidas).not.toContainText('Marina Costa');

    const incluidoEmCentavos = await linhaPrejuizoSemPagamento
      .locator('td:nth-child(7)')
      .allInnerTexts();
    const somaIncluida = incluidoEmCentavos.reduce((soma, valor) => soma + paraCentavos(valor), 0);
    const totalPrejuizo = await paraCentavos(
      await page
        .locator('details[aria-labelledby="prejuizo-relatorio"] summary')
        .locator('strong')
        .innerText(),
    );
    expect(totalPrejuizo).toBe(somaIncluida);
    expect(totalPrejuizo).toBeGreaterThan(0);

    await expect(abertas.getByRole('columnheader', { name: 'CPF' })).toBeVisible();
    await expect(abertas.getByRole('columnheader', { name: 'Telefone' })).toBeVisible();
    await expect(
      abertas.getByRole('columnheader', { name: 'Primeiro vencimento pendente' }),
    ).toBeVisible();
    const datasAbertas = await abertas.locator('tbody tr td:nth-child(5)').allInnerTexts();
    expect(datasAbertas.map(dataISO)).toEqual([...datasAbertas.map(dataISO)].sort());
    const datasVencidas = await vencidas.locator('tbody tr td:nth-child(5)').allInnerTexts();
    expect(datasVencidas.map(dataISO)).toEqual([...datasVencidas.map(dataISO)].sort());

    for (const regiao of [abertas, vencidas, prejuizo]) {
      await expect(regiao).toHaveAttribute('tabindex', '0');
      await expect(regiao).toHaveAttribute('aria-describedby', /orientacao/);
      await expect(regiao).toHaveCSS('overflow-x', 'auto');
      await regiao.focus();
      await expect(regiao).toBeFocused();
    }
    const medidasPrejuizo = await prejuizo.evaluate((elemento) => ({
      larguraVisivel: elemento.clientWidth,
      larguraConteudo: elemento.scrollWidth,
      rolagemX: elemento.scrollLeft,
    }));
    if ((page.viewportSize()?.width ?? 0) <= 400) {
      expect(medidasPrejuizo.larguraConteudo).toBeGreaterThan(medidasPrejuizo.larguraVisivel);
      await prejuizo.evaluate((elemento) => {
        elemento.scrollLeft = elemento.scrollWidth;
      });
      expect(await prejuizo.evaluate((elemento) => elemento.scrollLeft)).toBeGreaterThan(0);
    }
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(
      true,
    );

    const captura = await page.screenshot({ fullPage: true, animations: 'disabled' });
    await testInfo.attach(`relatorios-prejuizo-${tema}`, {
      body: captura,
      contentType: 'image/png',
    });
  });
}
