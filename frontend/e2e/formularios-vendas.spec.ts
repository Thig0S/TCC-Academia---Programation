import { writeFile } from 'node:fs/promises';
import { expect, Locator, Page, test } from '@playwright/test';

async function preencherCadastro(page: Page, nome: string) {
  await page.getByLabel('Nome', { exact: true }).fill(nome);
  await page.getByLabel('CPF', { exact: true }).fill('900.000.001-75');
  await page.getByLabel('Telefone com DDD').fill('(00) 1234-5678');
  await page.getByLabel('Possui Entrada').selectOption('nao');
  await page.getByLabel('Valor total (R$)', { exact: true }).fill('100');
  await page.getByLabel('Quantidade de parcelas').fill('3');
}

async function valorEmCentavos(elemento: Locator): Promise<number> {
  const texto = await elemento.innerText();
  const valor = texto.match(/R\$\s*([\d.]+,\d{2})/)?.[1];
  if (!valor) throw new Error(`Valor BRL ausente em: ${texto}`);
  return Math.round(Number(valor.replaceAll('.', '').replace(',', '.')) * 100);
}

test('detalhe reorganiza campos conforme a largura útil sem perder conteúdo', async ({ page }) => {
  for (const largura of [800, 640, 390]) {
    await page.setViewportSize({ width: largura, height: 844 });
    for (const tema of ['dark', 'light']) {
      await page.goto('/vendas/seed%2Fvenda%2F1');
      if (tema === 'light') await page.getByRole('button', { name: 'Tema escuro' }).click();
      await expect(page.locator('app-root')).toHaveAttribute('data-tema', tema);

      const resumo = page.locator('.detalhe-resumo');
      const larguraResumo = await resumo.evaluate((elemento) => elemento.clientWidth);
      const colunasResumo = await resumo.evaluate(
        (elemento) => getComputedStyle(elemento).gridTemplateColumns,
      );
      if (larguraResumo <= 832) expect(colunasResumo.split(' ').length).toBe(1);
      for (const campo of ['CPF', 'Telefone', 'Descrição']) {
        const rotulo = page
          .locator('.detalhe-campos dt')
          .filter({ hasText: new RegExp(`^${campo}$`) });
        await expect(rotulo).toBeVisible();
        const valor = rotulo.locator('+ dd');
        await expect(valor).toBeVisible();
        const dimensoes = await valor.evaluate((elemento) => ({
          largura: elemento.clientWidth,
          conteudo: elemento.scrollWidth,
        }));
        expect(dimensoes.conteudo).toBeLessThanOrEqual(dimensoes.largura);
      }
      expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(
        true,
      );
    }
  }
});

test('Nova venda mantém formulário e prévia responsivos sem overflow nos dois temas', async ({
  page,
}, testInfo) => {
  for (const largura of [1366, 1024, 768, 767, 390]) {
    await page.setViewportSize({ width: largura, height: largura === 1366 ? 768 : 844 });
    for (const tema of ['dark', 'light']) {
      await page.goto('/vendas/nova');
      if (tema === 'light')
        await page.getByRole('button', { name: 'Tema escuro', exact: true }).click();
      await expect(page.locator('app-root')).toHaveAttribute('data-tema', tema);

      const formulario = page.locator('form');
      await expect(formulario.getByRole('alert')).toHaveCount(0);
      const grupos = formulario.locator(':scope > div').first();
      const previa = formulario.locator(':scope > section[aria-labelledby="titulo-previa"]');
      const caixaFormulario = await grupos.boundingBox();
      const caixaPrevia = await previa.boundingBox();
      expect(caixaFormulario).not.toBeNull();
      expect(caixaPrevia).not.toBeNull();
      if (largura >= 768) {
        expect(caixaFormulario!.x).toBeLessThan(caixaPrevia!.x);
        expect(Math.abs(caixaFormulario!.y - caixaPrevia!.y)).toBeLessThanOrEqual(1);
      } else {
        expect(caixaFormulario!.y + caixaFormulario!.height).toBeLessThanOrEqual(caixaPrevia!.y);
      }

      await preencherCadastro(page, `Cliente responsivo ${largura}`);
      await page.getByLabel('Descrição (opcional)').fill('Descrição ampla de teste');
      await expect(previa.locator('tbody tr')).toHaveCount(3);
      await expect(page.locator('app-identificacao-cliente label').first()).toHaveCSS(
        'font-weight',
        '600',
      );
      await expect(page.getByLabel('Valor total (R$)', { exact: true })).toHaveCSS(
        'font-variant-numeric',
        /tabular-nums/,
      );
      await expect(previa.getByRole('region', { name: 'Prévia completa das parcelas' })).toHaveCSS(
        'border-radius',
        '8px',
      );
      await expect(previa.locator('p').first()).toHaveCSS('border-radius', '8px');
      await expect(previa.getByRole('columnheader', { name: 'Valor' })).toHaveCSS(
        'text-align',
        'right',
      );
      const celulaValor = previa.locator('tbody tr').first().locator('td').first();
      await expect(celulaValor).toHaveCSS('text-align', 'right');
      await expect(celulaValor).toHaveCSS('font-variant-numeric', /tabular-nums/);
      await expect(celulaValor).toHaveCSS('font-size', '14px');
      const espacamento = await page.evaluate(() => {
        const grupos = document.querySelector('app-identificacao-cliente')!.parentElement!;
        const secaoPrevia = document.querySelector(
          'form section[aria-labelledby="titulo-previa"]',
        )!;
        const acoes = document.querySelector('form > div:last-child')!;
        return {
          intervaloEntreGrupos: getComputedStyle(grupos).rowGap,
          previaAcoes:
            acoes.getBoundingClientRect().top - secaoPrevia.getBoundingClientRect().bottom,
        };
      });
      expect(espacamento.intervaloEntreGrupos).toBe('12px');
      expect(espacamento.previaAcoes).toBeGreaterThanOrEqual(12);
      await expect(previa.getByRole('region', { name: 'Prévia completa das parcelas' })).toHaveCSS(
        'overflow-x',
        'auto',
      );
      await expect(page.getByLabel('Nome', { exact: true })).toBeVisible();
      await expect(page.getByLabel('Valor total (R$)', { exact: true })).toHaveValue('100');
      const semOverflowGlobal = await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      );
      expect(semOverflowGlobal, `overflow horizontal global em ${largura}px/${tema}`).toBe(true);

      const larguraNome = await page
        .getByLabel('Nome', { exact: true })
        .evaluate((elemento) => elemento.getBoundingClientRect().width);
      const larguraValor = await page
        .getByLabel('Valor total (R$)', { exact: true })
        .evaluate((elemento) => elemento.getBoundingClientRect().width);
      if (largura >= 1024) {
        expect(larguraNome).toBeGreaterThan(larguraValor);
      }
      if (tema === 'dark')
        console.log(
          `Nova venda ${largura}px: formulário ${Math.round(caixaFormulario!.width)}px, prévia ${Math.round(caixaPrevia!.width)}px, nome ${Math.round(larguraNome)}px, valor ${Math.round(larguraValor)}px, overflow global=${!semOverflowGlobal}`,
        );

      if ([1366, 390].includes(largura)) {
        const nomeCaptura = `nova-venda-${tema}-${largura}px`;
        const captura = await page.screenshot({
          path: testInfo.outputPath(`${nomeCaptura}.png`),
          fullPage: true,
        });
        await testInfo.attach(`nova-venda-${tema}-${largura}px`, {
          body: captura,
          contentType: 'image/png',
        });
        await writeFile(
          testInfo.outputPath(`${nomeCaptura}.json`),
          JSON.stringify(
            {
              rota: '/vendas/nova',
              tema,
              viewport: page.viewportSize(),
              cenário: 'cadastro válido e prévia de três parcelas',
              medidas: {
                larguraFormulario: caixaFormulario!.width,
                larguraPrevia: caixaPrevia!.width,
                larguraNome,
                larguraValor,
                overflowGlobal: !semOverflowGlobal,
              },
            },
            null,
            2,
          ),
        );
      }
    }
  }
});

async function indicadoresVisaoGeral(page: Page): Promise<string[]> {
  return page.locator('[aria-label="Indicadores financeiros globais"] article').allInnerTexts();
}

function indicador(page: Page, nome: string): Locator {
  return page
    .locator('[aria-label="Indicadores financeiros globais"] article')
    .filter({ hasText: nome })
    .locator('p');
}

const errosPorPagina = new WeakMap<Page, string[]>();
test.beforeEach(async ({ page }) => {
  const erros: string[] = [];
  errosPorPagina.set(page, erros);
  page.on('pageerror', (erro) => erros.push(erro.message));
  page.on('console', (mensagem) => {
    if (mensagem.type() === 'error') erros.push(mensagem.text());
  });
});
test.afterEach(async ({ page }) => {
  expect(errosPorPagina.get(page), 'Console/pageerror inesperado nos fluxos').toEqual([]);
});

test('registra capturas sintéticas de cadastro, edição e recebimento nos dois temas', async ({
  page,
}, testInfo) => {
  for (const tema of ['dark', 'light']) {
    await page.goto('/vendas/nova');
    if (tema === 'light')
      await page.getByRole('button', { name: 'Tema escuro', exact: true }).click();
    await expect(page.locator('app-root')).toHaveAttribute('data-tema', tema);
    await preencherCadastro(page, 'Cliente Sintético Captura');
    await expect(page.getByRole('heading', { name: 'Prévia das parcelas' })).toBeVisible();
    const cadastro = await page.screenshot({
      path: testInfo.outputPath(`cadastro-${tema}.png`),
      fullPage: true,
    });
    await testInfo.attach(`cadastro-${tema}`, { body: cadastro, contentType: 'image/png' });

    await page.goto('/vendas');
    if (tema === 'light')
      await page.getByRole('button', { name: 'Tema escuro', exact: true }).click();
    await page
      .getByRole('link', { name: /Editar dados do cliente da venda de/ })
      .first()
      .click();
    await expect(page.getByRole('heading', { name: 'Editar dados do cliente' })).toBeVisible();
    const edicao = await page.screenshot({
      path: testInfo.outputPath(`edicao-${tema}.png`),
      fullPage: true,
    });
    await testInfo.attach(`edicao-${tema}`, { body: edicao, contentType: 'image/png' });

    await page.goto('/vendas');
    if (tema === 'light')
      await page.getByRole('button', { name: 'Tema escuro', exact: true }).click();
    await page
      .getByRole('table', { name: 'Vendas em aberto' })
      .getByRole('link', { name: /Visualizar venda de/ })
      .first()
      .click();
    const detalhe = await page.screenshot({
      path: testInfo.outputPath(`detalhe-pagamento-${tema}.png`),
      fullPage: true,
    });
    await testInfo.attach(`detalhe-pagamento-${tema}`, {
      body: detalhe,
      contentType: 'image/png',
    });
    await page.locator('[data-acao-pagar]').first().click();
    await expect(page.getByRole('dialog', { name: 'Pagar parcela' })).toBeVisible();
    const recebimento = await page.screenshot({
      path: testInfo.outputPath(`recebimento-${tema}.png`),
      fullPage: true,
    });
    await testInfo.attach(`recebimento-${tema}`, { body: recebimento, contentType: 'image/png' });
    await writeFile(
      testInfo.outputPath(`recebimento-${tema}.json`),
      JSON.stringify(
        {
          rota: new URL(page.url()).pathname,
          tema,
          viewport: page.viewportSize(),
          cenário: 'modal de pagamento individual com conferência e campos iniciais',
        },
        null,
        2,
      ),
    );
  }
});

test('paga parcelas individualmente e reconcilia quitação', async ({ page }) => {
  for (const tema of ['dark', 'light']) {
    await page.goto('/vendas/nova');
    if (tema === 'light')
      await page.getByRole('button', { name: 'Tema escuro', exact: true }).click();
    await preencherCadastro(page, 'Cliente DEMO E2E recebimento');
    await page.getByLabel('Data da venda', { exact: true }).fill('0001-01-01');
    await page.getByRole('button', { name: 'Confirmar cadastro demonstrativo' }).click();
    const referenciaTexto = await page
      .getByRole('main')
      .locator('p')
      .filter({ hasText: 'Referência:' })
      .innerText();
    const [, dia, mes, ano] = referenciaTexto.match(/(\d{2})\/(\d{2})\/(\d{4})/)!;
    const referencia = `${ano}-${mes}-${dia}`;
    await page.locator('[data-acao-pagar]').first().click();
    const dialog = page.getByRole('dialog', { name: 'Pagar parcela' });
    await expect(dialog).toBeVisible();
    await expect(dialog.locator('dl')).toHaveCSS('border-radius', '8px');
    await expect(dialog.locator('label[for="data-recebimento"]')).toHaveCSS('font-weight', '600');
    await expect(dialog.getByRole('alert')).toHaveCount(0);
    await expect(page.getByLabel('Data do pagamento')).toBeFocused();
    await expect(page.getByLabel('Forma do pagamento')).toHaveValue('');
    await expect(page.getByLabel('Data do pagamento')).toHaveValue(referencia);
    await expect(dialog).toContainText('33,34');
    await expect(page.getByLabel('Valor recebido')).toHaveValue('33,34');
    await expect(page.locator('#quantidade-recebimento')).toHaveCount(0);
    await page.getByLabel('Data do pagamento').fill('9999-12-31');
    await page.getByRole('button', { name: 'Confirmar pagamento' }).click();
    await expect(page.locator('#erro-data-recebimento')).toContainText('futura');
    await expect(page.locator('#erro-forma-recebimento')).toContainText('Selecione');
    await expect(dialog).toBeVisible();
    await page.getByLabel('Data do pagamento').fill('0001-01-01');
    await page.getByLabel('Forma do pagamento').selectOption('Pix');
    await page
      .getByRole('button', { name: 'Confirmar pagamento' })
      .evaluate((botao: HTMLButtonElement) => {
        botao.click();
        botao.click();
      });
    await expect(dialog).toHaveCount(0);
    const sucessoRecebimento = page
      .locator('main p[role="status"]')
      .filter({ hasText: /recebimento/i });
    await expect(sucessoRecebimento).toHaveClass(/bg-success-badge/);
    await expect(sucessoRecebimento).toHaveCSS('border-top-width', '1px');
    await expect(page.locator('[data-acao-pagar]').first()).toBeFocused();
    await expect(
      page
        .locator('dt')
        .filter({ hasText: /^Total pago$/ })
        .locator('+ dd'),
    ).toContainText('33,34');
    await expect(
      page
        .locator('dt')
        .filter({ hasText: /^Saldo devedor$/ })
        .locator('+ dd'),
    ).toContainText('66,66');
    await expect(page.locator('tbody tr').first()).toContainText('Paga');
    await expect(page.locator('tbody tr').first()).toContainText('Pix');
    await page.locator('[data-acao-pagar]').first().click();
    await page.getByLabel('Data do pagamento').fill(referencia);
    await page.getByLabel('Forma do pagamento').selectOption('Dinheiro');
    await page.getByRole('button', { name: 'Confirmar pagamento' }).click();
    await expect(dialog).toHaveCount(0);
    await page.locator('[data-acao-pagar]').first().click();
    await page.getByLabel('Forma do pagamento').selectOption('Pix');
    await page.getByRole('button', { name: 'Confirmar pagamento' }).click();
    await expect(dialog).toHaveCount(0);
    await expect(page.getByRole('heading', { name: 'Parcelas', exact: true })).toBeFocused();
    await expect(page.locator('[data-acao-pagar]')).toHaveCount(0);
    await expect(
      page
        .locator('dt')
        .filter({ hasText: /^Saldo devedor$/ })
        .locator('+ dd'),
    ).toContainText('0,00');
    await expect(
      page
        .locator('dt')
        .filter({ hasText: /^Parcelas pagas$/ })
        .locator('+ dd'),
    ).toContainText('3 de 3');
    await expect(page.getByRole('main')).toContainText('Não há parcelas pendentes');
    const id = page.url();
    await page.getByRole('link', { name: 'Voltar para Quitadas', exact: true }).click();
    await page.locator('#busca-vendas-quitadas').fill('Cliente DEMO E2E recebimento');
    await expect(page.locator('tbody tr')).toHaveCount(1);
    await page
      .getByRole('link', { name: /Visualizar venda de Cliente DEMO E2E recebimento/ })
      .click();
    await expect(page).toHaveURL(id);
  }
});

test('corrige pagamento individual com foco, validação e relatório nos dois temas', async ({
  page,
}) => {
  for (const tema of ['dark', 'light'] as const) {
    const nome = `Cliente DEMO correção ${tema}`;
    await page.goto('/vendas/nova');
    const raiz = page.locator('app-root');
    if ((await raiz.getAttribute('data-tema')) !== tema) {
      await page.getByRole('button', { name: /Tema (escuro|claro)/ }).click();
    }
    await expect(raiz).toHaveAttribute('data-tema', tema);
    await preencherCadastro(page, nome);
    await page.getByLabel('Data da venda', { exact: true }).fill('0001-01-01');
    await page.getByRole('button', { name: 'Confirmar cadastro demonstrativo' }).click();

    const linhaParcela = page.locator('tbody tr').first();
    const valorBase = await valorEmCentavos(linhaParcela.locator('td').nth(0));
    const formatarCentavos = (centavos: number) =>
      `${Math.floor(centavos / 100)},${String(centavos % 100).padStart(2, '0')}`;
    await page.locator('[data-acao-pagar]').first().click();
    const dialogPagamento = page.getByRole('dialog', { name: 'Pagar parcela' });
    const referencia = await page.getByLabel('Data do pagamento').inputValue();
    const data = new Date(`${referencia}T00:00:00.000Z`);
    data.setUTCDate(0);
    const mesAnterior = data.toISOString().slice(0, 10);
    const valorInicial = valorBase + 100;
    await page.getByLabel('Valor recebido').fill(formatarCentavos(valorInicial));
    await page.getByLabel('Forma do pagamento').selectOption('Pix');
    await page.getByRole('button', { name: 'Confirmar pagamento' }).click();
    await expect(dialogPagamento).toHaveCount(0);
    const acionador = page.getByRole('button', {
      name: `Corrigir pagamento da parcela 1 da venda de ${nome}`,
    });
    await expect(acionador).toBeVisible();
    await expect(
      page
        .locator('dt')
        .filter({ hasText: /^Total efetivo$/ })
        .locator('+ dd'),
    ).toContainText(formatarCentavos(10000 + 100));

    await page
      .getByRole('navigation', { name: 'Navegação principal' })
      .getByRole('link', { name: 'Relatórios', exact: true })
      .click();
    const relatorio = page.locator('details[aria-labelledby="recebimentos-mensais"]');
    await relatorio.locator('summary').click();
    const totalRecebidoAntes = relatorio
      .locator('p')
      .filter({ hasText: 'Total recebido:' })
      .locator('strong');
    await expect(totalRecebidoAntes).toHaveText(/R\$\s*[\d.]+,[\d]{2}/);
    const totalAntes = await valorEmCentavos(totalRecebidoAntes);
    const linhaRelatorio = relatorio.locator('tbody tr').filter({ hasText: nome });
    await expect(linhaRelatorio).toHaveCount(1);
    await expect(linhaRelatorio.locator('td').nth(1)).toHaveText('Individual');
    await expect(linhaRelatorio).toContainText(formatarCentavos(valorInicial));
    await linhaRelatorio.getByRole('link', { name: nome }).click();
    await expect(
      page.getByRole('button', { name: new RegExp(`Corrigir pagamento da parcela 1`) }),
    ).toBeVisible();

    const abrirCorrecao = async () => {
      await page.locator('[data-acao-corrigir]').click();
      return page.getByRole('dialog', { name: 'Corrigir pagamento individual' });
    };
    let dialogCorrecao = await abrirCorrecao();
    await expect(page.getByLabel('Data do pagamento')).toBeFocused();
    await expect(page.getByLabel('Valor recebido')).toHaveValue(formatarCentavos(valorInicial));
    await expect(page.getByLabel('Data do pagamento')).toHaveValue(referencia);
    await expect(page.getByLabel('Forma do pagamento')).toHaveValue('Pix');
    await expect(page.getByLabel(/Observação/)).toHaveValue('');
    await page.keyboard.press('Escape');
    await expect(dialogCorrecao).toHaveCount(0);
    await expect(page.locator('[data-acao-corrigir]')).toBeFocused();

    dialogCorrecao = await abrirCorrecao();
    await page.getByLabel(/Observação/).fill('123456789012345678901');
    await page.getByRole('button', { name: 'Confirmar correção' }).click();
    await expect(page.locator('#erro-observacao-correcao')).toContainText('20 caracteres');
    await expect(page.getByLabel(/Observação/)).toBeFocused();
    await expect(dialogCorrecao).toBeVisible();

    await page.getByLabel('Valor recebido').fill(formatarCentavos(valorBase - 1));
    await page.getByLabel(/Observação/).fill('corrigido');
    await page.getByRole('button', { name: 'Confirmar correção' }).click();
    await expect(page.locator('#erro-valor-correcao')).toContainText('igual ou superior');
    await expect(page.getByLabel('Valor recebido')).toBeFocused();

    await page.getByLabel('Valor recebido').fill(formatarCentavos(valorBase + 50));
    await page.getByLabel('Data do pagamento').fill(mesAnterior);
    await page.getByLabel('Forma do pagamento').selectOption('Dinheiro');
    await page.getByRole('button', { name: 'Confirmar correção' }).click();
    await expect(dialogCorrecao).toHaveCount(0);
    await expect(page.locator('main')).toContainText('Recebimento individual corrigido.');
    await expect(page.locator('[data-acao-corrigir]')).toBeFocused();
    await expect(page.locator('tbody tr').first()).toContainText(formatarCentavos(valorBase + 50));
    await expect(page.locator('tbody tr').first()).toContainText(formatarCentavos(50));

    await page
      .getByRole('navigation', { name: 'Navegação principal' })
      .getByRole('link', { name: 'Relatórios', exact: true })
      .click();
    const relatorioDepois = page.locator('details[aria-labelledby="recebimentos-mensais"]');
    await relatorioDepois.locator('summary').click();
    await expect(relatorioDepois.locator('tbody tr').filter({ hasText: nome })).toHaveCount(0);
    expect(await valorEmCentavos(relatorioDepois.locator('summary strong'))).toBe(
      totalAntes - valorInicial,
    );
  }
});

test('dialog nativo contém foco, cancela por botão/Escape e reabre limpo nos dois temas', async ({
  page,
}) => {
  for (const tema of ['dark', 'light']) {
    await page.goto('/vendas/nova');
    if (tema === 'light')
      await page.getByRole('button', { name: 'Tema escuro', exact: true }).click();
    await preencherCadastro(page, 'Cliente DEMO E2E cancelamento modal');
    const referencia = await page.getByLabel('Data da venda', { exact: true }).inputValue();
    await page.getByRole('button', { name: 'Confirmar cadastro demonstrativo' }).click();
    const antes = await page.locator('section[aria-labelledby="dados-financeiros"]').innerText();
    const pagar = page.locator('[data-acao-pagar]').first();
    await pagar.click();
    const dialog = page.getByRole('dialog', { name: 'Pagar parcela' });
    await expect(dialog).toBeVisible();
    expect(await dialog.evaluate((elemento) => elemento.matches(':modal'))).toBe(true);
    const caixa = await dialog.boundingBox();
    expect(caixa).not.toBeNull();
    expect(
      Math.abs(caixa!.x + caixa!.width / 2 - page.viewportSize()!.width / 2),
    ).toBeLessThanOrEqual(1);
    expect(caixa!.y).toBeGreaterThanOrEqual(0);
    expect(caixa!.y + caixa!.height).toBeLessThanOrEqual(page.viewportSize()!.height);
    await expect(page.getByLabel('Data do pagamento')).toBeFocused();
    await pagar.evaluate((acionador) => (acionador as HTMLElement).focus());
    await expect(page.getByLabel('Data do pagamento')).toBeFocused();
    for (const tecla of ['Tab', 'Shift+Tab']) {
      for (let i = 0; i < 12; i++) {
        await page.keyboard.press(tecla);
        const foco = await page.evaluate(() => ({
          dentro: !!document.activeElement?.closest('dialog'),
          elemento: document.activeElement?.tagName,
          id: document.activeElement?.id,
          texto: document.activeElement?.textContent?.trim().slice(0, 80),
        }));
        expect(foco.dentro, JSON.stringify({ tecla, indice: i, foco })).toBe(true);
      }
    }
    await page.getByLabel('Forma do pagamento').selectOption('Pix');
    await page.keyboard.press('Escape');
    await expect(dialog).toHaveCount(0);
    await expect(pagar).toBeFocused();
    expect(await page.locator('section[aria-labelledby="dados-financeiros"]').innerText()).toBe(
      antes,
    );
    await page.locator('[data-acao-pagar]').first().click();
    await expect(page.getByLabel('Data do pagamento')).toHaveValue(referencia);
    await expect(page.getByLabel('Forma do pagamento')).toHaveValue('');
    await page.getByRole('button', { name: 'Cancelar', exact: true }).click();
    await expect(dialog).toHaveCount(0);
    await expect(page.locator('[data-acao-pagar]').first()).toBeFocused();
    expect(await page.locator('section[aria-labelledby="dados-financeiros"]').innerText()).toBe(
      antes,
    );
  }
});

for (const origem of ['/vendas', '/vendas/quitadas']) {
  test(`edita cliente em ${origem}, preserva finanças e restaura foco ao cancelar`, async ({
    page,
  }) => {
    await page.goto(origem);
    await page
      .getByRole('link', { name: /Visualizar venda de/ })
      .first()
      .click();
    const dados = page.locator('section[aria-labelledby="dados-financeiros"]');
    const antes = await dados.innerText();
    const detalhe = page.url();
    await page.getByRole('link', { name: /Editar dados do cliente da venda/ }).click();
    await expect(
      page.getByRole('heading', { name: 'Editar dados do cliente', exact: true }),
    ).toBeFocused();
    await expect(page.locator('form')).toHaveCSS('border-radius', '12px');
    await expect(page.locator('form input, form textarea')).toHaveCount(4);
    await page.getByLabel('Nome', { exact: true }).fill('DEMO alteração cancelada');
    await page.getByRole('button', { name: 'Cancelar', exact: true }).click();
    await expect(page).toHaveURL(detalhe);
    await expect(
      page.getByRole('link', { name: /Editar dados do cliente da venda/ }),
    ).toBeFocused();
    expect(await dados.innerText()).toBe(antes);
    await page
      .getByRole('link', {
        name: origem === '/vendas' ? 'Voltar para Vendas' : 'Ver Vendas quitadas',
        exact: true,
      })
      .click();
    await page
      .getByRole('link', { name: /Editar dados do cliente da venda/ })
      .first()
      .click();
    await page.getByLabel('CPF', { exact: true }).fill('11111111111');
    await page.getByRole('button', { name: 'Confirmar edição demonstrativa' }).click();
    await expect(page.getByLabel('CPF', { exact: true })).toBeFocused();
    await page.getByLabel('CPF', { exact: true }).fill('900.000.001-75');
    await page.getByLabel('Telefone com DDD').fill('(00) 91234-5678');
    await page.getByLabel('Nome', { exact: true }).fill('Cliente DEMO E2E editado');
    await page.getByLabel('Descrição (opcional)').fill('');
    await page.getByRole('button', { name: 'Confirmar edição demonstrativa' }).click();
    await expect(page).toHaveURL(detalhe);
    await expect(page.getByRole('main')).toContainText('Cliente DEMO E2E editado');
    expect(await dados.innerText()).toBe(antes);
    await page
      .getByRole('link', {
        name: origem === '/vendas' ? 'Voltar para Vendas' : 'Ver Vendas quitadas',
        exact: true,
      })
      .click();
    await page
      .getByLabel('Buscar por nome, CPF, telefone ou data da venda', { exact: true })
      .fill('E2E editado');
    await expect(page.locator('tbody tr')).toHaveCount(1);
    await page.getByRole('link', { name: /Editar dados do cliente da venda/ }).click();
    await page.getByRole('button', { name: 'Cancelar', exact: true }).click();
    await expect(page).toHaveURL(new RegExp(`${origem}$`));
    await expect(
      page.getByRole('link', { name: /Editar dados do cliente da venda.*E2E editado/ }),
    ).toBeFocused();
  });
}

test('edita nome e descrição extensos, anuncia erro e preserva finanças nos dois temas', async ({
  page,
}, testInfo) => {
  for (const tema of ['dark', 'light']) {
    await page.goto('/vendas/seed%2Fvenda%2F1');
    if (tema === 'light')
      await page.getByRole('button', { name: 'Tema escuro', exact: true }).click();
    await expect(page.locator('app-root')).toHaveAttribute('data-tema', tema);
    const secaoFinanceira = page.locator('section[aria-labelledby="dados-financeiros"]');
    const finançasAntes = await secaoFinanceira.innerText();
    await page.getByRole('link', { name: /Editar dados do cliente da venda/ }).click();
    const cpfOriginal = await page.getByLabel('CPF', { exact: true }).inputValue();
    const nome = `Cliente DEMO edição extensa ${'nome integral preservado '.repeat(5)}`;
    const descricao = 'Descrição longa de edição, preservada integralmente. '.repeat(12);
    await page.getByLabel('Nome', { exact: true }).fill(nome);
    await page.getByLabel('Descrição (opcional)').fill(descricao);
    await page.getByLabel('CPF', { exact: true }).fill('11111111111');
    await page.getByRole('button', { name: 'Confirmar edição demonstrativa' }).click();
    await expect(page.locator('#erro-cpf')).toContainText('verificadores');
    await expect(page.getByRole('alert')).toHaveCount(0);
    await expect(page.getByLabel('Nome', { exact: true })).toHaveValue(nome);
    await expect(page.getByLabel('Descrição (opcional)')).toHaveValue(descricao);
    await page.screenshot({
      path: testInfo.outputPath(`edicao-erro-textos-extensos-${tema}.png`),
      fullPage: true,
    });
    await writeFile(
      testInfo.outputPath(`edicao-erro-textos-extensos-${tema}.json`),
      JSON.stringify(
        {
          rota: new URL(page.url()).pathname,
          tema,
          viewport: page.viewportSize(),
          cenário: 'erro de CPF mantém rascunho com nome e descrição extensos',
        },
        null,
        2,
      ),
    );
    await page.getByLabel('CPF', { exact: true }).fill(cpfOriginal);
    await page.getByRole('button', { name: 'Confirmar edição demonstrativa' }).click();
    await expect(page.getByRole('heading', { name: nome, exact: true })).toBeVisible();
    await expect(page.getByRole('main')).toContainText(descricao);
    expect(await secaoFinanceira.innerText()).toBe(finançasAntes);
  }
});

for (const largura of [390, 767, 768, 1024, 1366]) {
  for (const tema of ['dark', 'light']) {
    test(`edição e recebimento preservam foco, conteúdo e rolagem em ${largura}px/${tema}`, async ({
      page,
    }, testInfo) => {
      const altura = largura === 1366 ? 768 : 844;
      await page.setViewportSize({ width: largura, height: altura });
      await page.goto('/vendas/nova');
      if (tema === 'light') await page.getByRole('button', { name: 'Tema escuro' }).click();
      await expect(page.locator('app-root')).toHaveAttribute('data-tema', tema);
      const nome = `Cliente DEMO ${largura} ${tema} ${'nome extenso '.repeat(8)}`;
      const descricao = `Descrição integral ${largura} ${tema}. `.repeat(30);
      await preencherCadastro(page, nome);
      await page.getByLabel('Valor total (R$)', { exact: true }).fill('2400');
      await page.getByLabel('Quantidade de parcelas').fill('24');
      await page.getByLabel('Descrição (opcional)').fill(descricao);
      await page.getByRole('button', { name: 'Confirmar cadastro demonstrativo' }).click();
      await expect(page.getByRole('heading', { name: 'Detalhes da venda' })).toBeVisible();
      const dadosFinanceiros = page.locator('section[aria-labelledby="dados-financeiros"]');
      const finançasAntes = await dadosFinanceiros.innerText();
      await page.getByRole('link', { name: /Editar dados do cliente da venda/ }).click();
      const cpfOriginal = await page.getByLabel('CPF', { exact: true }).inputValue();
      await page.getByLabel('Nome', { exact: true }).fill(nome);
      await page.getByLabel('Descrição (opcional)').fill(descricao);
      await page.getByLabel('CPF', { exact: true }).fill('11111111111');
      await page.getByRole('button', { name: 'Confirmar edição demonstrativa' }).click();
      await expect(page.locator('#erro-cpf')).toContainText('verificadores');
      await expect(page.getByLabel('CPF', { exact: true })).toBeFocused();
      const contrasteCpf = await page.locator('#erro-cpf').evaluate((elemento) => {
        const texto = getComputedStyle(elemento.querySelector('p')!)
          .color.match(/[\d.]+/g)!
          .map(Number);
        let plano: Element | null = elemento.querySelector('p');
        let corFundo = '';
        while (plano && (corFundo === '' || corFundo.endsWith(', 0)'))) {
          corFundo = getComputedStyle(plano).backgroundColor;
          if (corFundo.endsWith(', 0)')) plano = plano.parentElement;
        }
        const fundo = corFundo.match(/[\d.]+/g)!.map(Number);
        const luminancia = (cor: number[]) =>
          cor
            .slice(0, 3)
            .map((valor) => {
              const s = valor / 255;
              return s <= 0.04045 ? s / 12.92 : ((s + 0.055) / 1.055) ** 2.4;
            })
            .reduce((soma, valor, indice) => soma + valor * [0.2126, 0.7152, 0.0722][indice], 0);
        const [maior, menor] = [luminancia(texto), luminancia(fundo)].sort((a, b) => b - a);
        return (maior + 0.05) / (menor + 0.05);
      });
      expect(contrasteCpf).toBeGreaterThanOrEqual(4.5);
      await page
        .getByRole('button', { name: 'Confirmar edição demonstrativa' })
        .scrollIntoViewIfNeeded();
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(
        largura,
      );
      await page.getByLabel('CPF', { exact: true }).fill(cpfOriginal);
      await page.getByRole('button', { name: 'Confirmar edição demonstrativa' }).click();
      await expect(page.getByRole('heading', { name: nome, exact: true })).toBeVisible();
      await expect(page.getByRole('main')).toContainText(descricao);
      expect(await dadosFinanceiros.innerText()).toBe(finançasAntes);

      await page.locator('[data-acao-pagar]').first().click();
      const dialog = page.getByRole('dialog', { name: 'Pagar parcela' });
      await expect(dialog).toBeVisible();
      await expect(dialog).toContainText(nome);
      const medidasAntesErro = await dialog.evaluate((elemento) => {
        return {
          largura: elemento.getBoundingClientRect().width,
          altura: elemento.getBoundingClientRect().height,
          alturaConteudo: elemento.scrollHeight,
          alturaVisivel: elemento.clientHeight,
        };
      });
      await page.getByLabel('Data do pagamento').fill('0000-01-01');
      await page.getByRole('button', { name: 'Confirmar pagamento' }).click();
      await expect(page.locator('#erro-data-recebimento')).toContainText('existente');
      const contrasteRecebimento = await page
        .locator('#erro-data-recebimento p')
        .evaluate((elemento) => {
          const texto = getComputedStyle(elemento)
            .color.match(/[\d.]+/g)!
            .map(Number);
          let plano: Element | null = elemento;
          let corFundo = '';
          while (plano && (corFundo === '' || corFundo.endsWith(', 0)'))) {
            corFundo = getComputedStyle(plano).backgroundColor;
            if (corFundo.endsWith(', 0)')) plano = plano.parentElement;
          }
          const fundo = corFundo.match(/[\d.]+/g)!.map(Number);
          const luminancia = (cor: number[]) =>
            cor
              .slice(0, 3)
              .map((valor) => {
                const s = valor / 255;
                return s <= 0.04045 ? s / 12.92 : ((s + 0.055) / 1.055) ** 2.4;
              })
              .reduce((soma, valor, indice) => soma + valor * [0.2126, 0.7152, 0.0722][indice], 0);
          const [maior, menor] = [luminancia(texto), luminancia(fundo)].sort((a, b) => b - a);
          return (maior + 0.05) / (menor + 0.05);
        });
      expect(contrasteRecebimento).toBeGreaterThanOrEqual(4.5);
      const campoData = page.getByLabel('Data do pagamento');
      let dataAlcancada = false;
      for (let passo = 0; passo < 12 && !dataAlcancada; passo++) {
        await page.keyboard.press('Tab');
        dataAlcancada = await campoData.evaluate((elemento) => document.activeElement === elemento);
      }
      expect(dataAlcancada, `campo de data alcançável por Tab em ${largura}/${tema}`).toBe(true);
      await campoData.scrollIntoViewIfNeeded();
      await expect(campoData).toBeVisible();
      await expect(campoData).toBeFocused();
      const confirmar = page.getByRole('button', { name: 'Confirmar pagamento' });
      await confirmar.evaluate((botao: HTMLButtonElement) => (botao.disabled = true));
      await expect(confirmar).toHaveCSS('cursor', 'not-allowed');
      await expect(confirmar).toHaveCSS('opacity', '0.6');
      await confirmar.evaluate((botao: HTMLButtonElement) => (botao.disabled = false));
      const larguraDocumento = await page.evaluate(() => document.documentElement.scrollWidth);
      expect(larguraDocumento).toBeLessThanOrEqual(largura);
      const arquivo = `fluxos-edicao-recebimento-${largura}-${tema}`;
      await page.screenshot({ path: testInfo.outputPath(`${arquivo}.png`), fullPage: true });
      await writeFile(
        testInfo.outputPath(`${arquivo}.json`),
        JSON.stringify(
          {
            rota: new URL(page.url()).pathname,
            tema,
            viewport: page.viewportSize(),
            cenário: 'edição com erro e pagamento individual com erro de data',
            medidas: { ...medidasAntesErro, larguraDocumento },
          },
          null,
          2,
        ),
      );
      await page.keyboard.press('Escape');
      await expect(dialog).toHaveCount(0);
    });
  }
}

test('cadastra sem entrada/descrição uma única vez com Enter repetido e descarta no reload', async ({
  page,
}) => {
  await page.goto('/vendas');
  await page.getByRole('link', { name: 'Nova venda', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Nova venda', exact: true })).toBeFocused();
  await preencherCadastro(page, 'Cliente DEMO E2E sem entrada');
  await expect(
    page.getByRole('region', { name: 'Prévia completa das parcelas' }).locator('tbody tr'),
  ).toHaveCount(3);
  await expect(page.getByRole('region', { name: 'Prévia completa das parcelas' })).toContainText(
    '33,34',
  );
  await page.getByLabel('Quantidade de parcelas').press('Enter');
  await page.keyboard.press('Enter');
  await expect(page).toHaveURL(/\/vendas\/sessao%2Fvenda%2F1$/i);
  await expect(page.getByRole('status')).toContainText('Venda demonstrativa cadastrada.');
  await expect(page.getByRole('main')).toContainText('Sem entrada');
  await expect(
    page
      .getByRole('main')
      .locator('dt')
      .filter({ hasText: /^Descrição$/ }),
  ).toHaveCount(0);
  await page.getByRole('link', { name: 'Voltar para Vendas', exact: true }).click();
  await page
    .getByLabel('Buscar por nome, CPF, telefone ou data da venda', { exact: true })
    .fill('Cliente DEMO E2E sem entrada');
  await expect(page.locator('tbody tr')).toHaveCount(1);
  await page
    .getByRole('link', { name: /Abrir detalhes da venda de Cliente DEMO E2E sem entrada/ })
    .click();
  await page.reload();
  await expect(page.getByRole('heading', { name: 'Venda não encontrada' })).toBeVisible();
});

test('cadastra com entrada e descrição pela UI e impede clique duplicado', async ({ page }) => {
  await page.goto('/vendas/nova');
  await preencherCadastro(page, 'Cliente DEMO E2E entrada');
  await page.getByLabel('Descrição (opcional)').fill('Descrição sintética de conferência.');
  await page.getByLabel('Valor total (R$)', { exact: true }).fill('1000');
  await page.getByLabel('Quantidade de parcelas').fill('4');
  await page.getByLabel('Possui Entrada').selectOption('sim');
  await page.getByLabel('Valor da entrada (R$)').fill('200');
  await page.getByLabel('Forma da entrada').selectOption('Pix');
  const previa = page.getByRole('region', { name: 'Prévia completa das parcelas' });
  await expect(previa.locator('tbody tr')).toHaveCount(4);
  await expect(previa.locator('tbody tr').first()).toContainText('200,00');
  await page
    .getByRole('button', { name: 'Confirmar cadastro demonstrativo' })
    .evaluate((botao: HTMLButtonElement) => {
      botao.click();
      botao.click();
    });
  await expect(page).toHaveURL(/\/vendas\/sessao%2Fvenda%2F1$/i);
  await expect(page.getByRole('main')).toContainText('Descrição sintética de conferência.');
  await expect(
    page
      .locator('dt')
      .filter({ hasText: /^Total pago$/ })
      .locator('+ dd'),
  ).toContainText('200,00');
  await expect(
    page
      .locator('dt')
      .filter({ hasText: /^Saldo devedor$/ })
      .locator('+ dd'),
  ).toContainText('800,00');
  await expect(
    page
      .locator('dt')
      .filter({ hasText: /^Parcelas pagas$/ })
      .locator('+ dd'),
  ).toContainText('1 de 4');
  await expect(
    page.getByRole('region', { name: 'Parcelas da venda' }).locator('tbody tr'),
  ).toHaveCount(4);
  await page.getByRole('link', { name: 'Voltar para Vendas', exact: true }).click();
  await page
    .getByLabel('Buscar por nome, CPF, telefone ou data da venda', { exact: true })
    .fill('Cliente DEMO E2E entrada');
  await expect(page.locator('tbody tr')).toHaveCount(1);
});

test('seleção por teclado, alternância preservada e entrada nas dez parcelas nos dois temas', async ({
  page,
}, testInfo) => {
  for (const tema of ['dark', 'light']) {
    await page.goto('/vendas/nova');
    if (tema === 'light')
      await page.getByRole('button', { name: 'Tema escuro', exact: true }).click();
    await expect(page.locator('app-root')).toHaveAttribute('data-tema', tema);
    const escolha = page.getByLabel('Possui Entrada');
    await expect(escolha).toHaveValue('');

    for (const [label, valor] of [
      ['Nome', `Cliente DEMO teclado ${tema}`],
      ['CPF', '900.000.001-75'],
      ['Telefone com DDD', '(00) 1234-5678'],
      ['Valor total (R$)', '2.000,00'],
      ['Quantidade de parcelas', '10'],
    ])
      await page.getByLabel(label, { exact: label !== 'Telefone com DDD' }).fill(valor);
    await page.getByRole('button', { name: 'Confirmar cadastro demonstrativo' }).click();
    await expect(escolha).toBeFocused();
    await expect(page.locator('#erro-tem-entrada')).toContainText(
      'Informe se a venda possui entrada ou não.',
    );
    await expect(page.getByRole('region', { name: 'Prévia completa das parcelas' })).toHaveCount(0);

    await page.keyboard.press('ArrowDown');
    await expect(escolha).toHaveValue('sim');
    await page.getByLabel('Valor da entrada (R$)').fill('500');
    await page.getByLabel('Forma da entrada').selectOption('Pix');
    const previa = page.getByRole('region', { name: 'Prévia completa das parcelas' });
    await expect(previa.locator('tbody tr')).toHaveCount(10);
    await expect(previa.locator('tbody tr').first()).toContainText('Entrada');
    await expect(previa.locator('tbody tr').first()).toContainText('Paga');
    await expect(previa.locator('tbody tr').first()).toContainText('500,00');
    await expect(page.locator('section[aria-labelledby="titulo-previa"]')).toContainText(
      '1.500,00',
    );
    await expect(escolha).toHaveAttribute('aria-describedby', 'erro-tem-entrada');

    await escolha.selectOption('nao');
    await expect(page.getByLabel('Valor da entrada (R$)')).toHaveCount(0);
    await expect(previa.locator('tbody tr')).toHaveCount(10);
    await expect(previa.locator('tbody tr').first()).not.toContainText('Entrada');
    await escolha.selectOption('sim');
    await expect(page.getByLabel('Valor da entrada (R$)')).toHaveValue('500');
    await expect(page.getByLabel('Forma da entrada')).toHaveValue('Pix');
    await expect(previa.locator('tbody tr')).toHaveCount(10);
    const captura = await page.screenshot({ fullPage: true });
    await testInfo.attach(`cadastro-entrada-10-${tema}`, {
      body: captura,
      contentType: 'image/png',
    });

    await page
      .getByRole('button', { name: 'Confirmar cadastro demonstrativo' })
      .evaluate((botao) => {
        (botao as HTMLButtonElement).click();
        (botao as HTMLButtonElement).click();
      });
    await expect(page.getByRole('main')).toContainText('1 de 10');
    await expect(page.getByRole('main')).toContainText('Entrada');
    await expect(page.getByRole('main')).toContainText('Paga');
    await expect(
      page
        .locator('dt')
        .filter({ hasText: /^Parcelas pagas$/ })
        .locator('+ dd'),
    ).toHaveText('1 de 10');
    await expect(
      page
        .locator('dt')
        .filter({ hasText: /^Total pago$/ })
        .locator('+ dd'),
    ).toContainText('500,00');
    await expect(
      page
        .locator('dt')
        .filter({ hasText: /^Saldo devedor$/ })
        .locator('+ dd'),
    ).toContainText('1.500,00');
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(
      true,
    );

    for (let pagamento = 0; pagamento < 9; pagamento++) {
      await page.locator('[data-acao-pagar]').first().click();
      const dialog = page.getByRole('dialog', { name: 'Pagar parcela' });
      await page.getByLabel('Forma do pagamento').selectOption('Pix');
      await page.getByRole('button', { name: 'Confirmar pagamento' }).click();
      await expect(dialog).toHaveCount(0);
    }
    await expect(
      page
        .locator('dt')
        .filter({ hasText: /^Parcelas pagas$/ })
        .locator('+ dd'),
    ).toHaveText('10 de 10');
    await expect(page.locator('[data-acao-pagar]')).toHaveCount(0);
    await expect(page.getByRole('main')).toContainText('Quitada');
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(
      true,
    );
  }
});

test('reconcilia cadastro, entrada, quitação e edição entre listas, Visão Geral e Relatórios', async ({
  page,
}) => {
  for (const tema of ['dark', 'light'] as const) {
    const nome = `Cliente DEMO FASE007 integrado ${tema}`;
    await page.goto('/visao-geral');
    const raiz = page.locator('app-root');
    if ((await raiz.getAttribute('data-tema')) !== tema) {
      await page.getByRole('button', { name: /Tema (escuro|claro)/ }).click();
    }
    await expect(raiz).toHaveAttribute('data-tema', tema);
    const indicadoresIniciais = await indicadoresVisaoGeral(page);
    const valorInicialAberto = await valorEmCentavos(indicador(page, 'Total em aberto'));
    const recebimentosGlobaisIniciais = await valorEmCentavos(
      indicador(page, 'Recebimentos do mês'),
    );
    const vendasCadastradasIniciais = Number(
      await indicador(page, 'Vendas cadastradas').innerText(),
    );
    const referencia = await page
      .getByRole('main')
      .locator('p')
      .filter({ hasText: 'Referência da sessão:' })
      .innerText();
    await page
      .getByRole('navigation', { name: 'Navegação principal' })
      .getByRole('link', { name: 'Relatórios', exact: true })
      .click();
    await expect(page.getByRole('heading', { level: 1, name: 'Relatórios' })).toBeVisible();
    const vendasDoMes = page.locator('details[aria-labelledby="vendas-mensais"]');
    const recebimentosDoMes = page.locator('details[aria-labelledby="recebimentos-mensais"]');
    const posicaoEmAberto = page.locator('details[aria-labelledby="parcelas-abertas"]');
    const parcelasVencidas = page.locator('details[aria-labelledby="parcelas-vencidas"]');
    await recebimentosDoMes.locator('summary').click();
    await expect(recebimentosDoMes.locator('tbody tr').filter({ hasText: 'Lote' })).not.toHaveCount(
      0,
    );
    await recebimentosDoMes.locator('summary').click();
    const vendasIniciais = await vendasDoMes.locator('summary p').innerText();
    const quantidadeInicial = Number(vendasIniciais.match(/(\d+) vendas?/)?.[1]);
    const totalVendidoInicial = await valorEmCentavos(vendasDoMes.locator('summary p'));
    const recebimentoInicial = await valorEmCentavos(recebimentosDoMes.locator('summary p'));

    await page
      .getByRole('navigation', { name: 'Navegação principal' })
      .getByRole('link', { name: 'Vendas', exact: true })
      .click();
    await page.getByRole('link', { name: 'Nova venda' }).click();
    await preencherCadastro(page, nome);
    const dataVenda = await page.getByLabel('Data da venda', { exact: true }).inputValue();
    expect(referencia).toContain(dataVenda.split('-').reverse().join('/'));
    await page.getByLabel('Valor total (R$)', { exact: true }).fill('1000');
    await page.getByLabel('Quantidade de parcelas').fill('4');
    await page.getByLabel('Possui Entrada').selectOption('sim');
    await page.getByLabel('Valor da entrada (R$)').fill('200');
    await page.getByLabel('Forma da entrada').selectOption('Pix');
    await page.getByRole('button', { name: 'Confirmar cadastro demonstrativo' }).click();
    await expect(page).toHaveURL(/\/vendas\/sessao%2Fvenda%2F1$/i);
    await expect(
      page
        .locator('dt')
        .filter({ hasText: /^Total pago$/ })
        .locator('+ dd'),
    ).toContainText('200,00');
    await expect(
      page
        .locator('dt')
        .filter({ hasText: /^Saldo devedor$/ })
        .locator('+ dd'),
    ).toContainText('800,00');
    await expect(page.locator('tbody tr').first()).toContainText('Entrada');
    await expect(page.locator('tbody tr').first().locator('[data-acao-pagar]')).toHaveCount(0);
    await expect(page.locator('[data-acao-pagar]')).toHaveCount(1);
    await expect(page.locator('[data-acao-pagar]').first()).toHaveAttribute(
      'aria-label',
      /parcela 2/,
    );

    await page
      .getByRole('navigation', { name: 'Navegação principal' })
      .getByRole('link', { name: 'Visão Geral', exact: true })
      .click();
    await expect(page.getByRole('heading', { level: 1, name: 'Visão Geral' })).toBeVisible();
    expect(await valorEmCentavos(indicador(page, 'Total em aberto'))).toBe(
      valorInicialAberto + 80000,
    );
    expect(await valorEmCentavos(indicador(page, 'Recebimentos do mês'))).toBe(
      recebimentosGlobaisIniciais + 20000,
    );
    expect(Number(await indicador(page, 'Vendas cadastradas').innerText())).toBe(
      vendasCadastradasIniciais + 1,
    );
    const indicadoresAposCadastro = await indicadoresVisaoGeral(page);

    await page
      .getByRole('navigation', { name: 'Navegação principal' })
      .getByRole('link', { name: 'Relatórios', exact: true })
      .click();
    await expect(page.getByRole('heading', { level: 1, name: 'Relatórios' })).toBeVisible();
    await recebimentosDoMes.locator('summary').click();
    await vendasDoMes.locator('summary').click();
    expect(await valorEmCentavos(recebimentosDoMes.locator('summary p'))).toBe(
      recebimentoInicial + 20000,
    );
    expect(await valorEmCentavos(vendasDoMes.locator('summary p'))).toBe(
      totalVendidoInicial + 100000,
    );
    expect(
      Number((await vendasDoMes.locator('summary p').innerText()).match(/(\d+) vendas?/)?.[1]),
    ).toBe(quantidadeInicial + 1);
    await expect(recebimentosDoMes.locator('tbody tr').filter({ hasText: nome })).toHaveCount(1);
    await expect(vendasDoMes.locator('tbody tr').filter({ hasText: nome })).toHaveCount(1);

    await page
      .getByRole('navigation', { name: 'Navegação principal' })
      .getByRole('link', { name: 'Vendas', exact: true })
      .click();
    await page
      .getByLabel('Buscar por nome, CPF, telefone ou data da venda', { exact: true })
      .fill('sem-resultado');
    await expect(page.locator('tbody tr')).toHaveCount(0);
    await page
      .getByRole('navigation', { name: 'Navegação principal' })
      .getByRole('link', { name: 'Visão Geral', exact: true })
      .click();
    await expect(indicador(page, 'Total em aberto')).toContainText('R$');
    const aposFiltro = await indicadoresVisaoGeral(page);
    expect(aposFiltro).toEqual(indicadoresAposCadastro);

    await page
      .getByRole('navigation', { name: 'Navegação principal' })
      .getByRole('link', { name: 'Vendas', exact: true })
      .click();
    await page.getByRole('link', { name: new RegExp(`Visualizar venda de ${nome}`) }).click();
    await expect(page.getByRole('heading', { name: 'Detalhes da venda' })).toBeVisible();
    const acoesPagar = page.locator('[data-acao-pagar]');
    for (let pagamentosRestantes = 3; pagamentosRestantes > 0; pagamentosRestantes--) {
      // Só a próxima parcela pendente pode ser paga; aguarda cada publicação antes do passo seguinte.
      await expect(acoesPagar).toHaveCount(1);
      await acoesPagar.first().click();
      const dialog = page.getByRole('dialog', { name: 'Pagar parcela' });
      await page.getByLabel('Forma do pagamento').selectOption('Dinheiro');
      await page.getByRole('button', { name: 'Confirmar pagamento' }).click();
      await expect(dialog).toHaveCount(0);
      await expect(acoesPagar).toHaveCount(pagamentosRestantes > 1 ? 1 : 0);
    }
    await expect(
      page
        .locator('dt')
        .filter({ hasText: /^Total pago$/ })
        .locator('+ dd'),
    ).toContainText('1.000,00');
    await expect(
      page
        .locator('dt')
        .filter({ hasText: /^Saldo devedor$/ })
        .locator('+ dd'),
    ).toContainText('0,00');

    await page
      .getByRole('navigation', { name: 'Navegação principal' })
      .getByRole('link', { name: 'Visão Geral', exact: true })
      .click();
    await expect(page.getByRole('heading', { level: 1, name: 'Visão Geral' })).toBeVisible();
    expect(await valorEmCentavos(indicador(page, 'Total em aberto'))).toBe(valorInicialAberto);
    expect(await valorEmCentavos(indicador(page, 'Recebimentos do mês'))).toBe(
      recebimentosGlobaisIniciais + 100000,
    );
    expect(Number(await indicador(page, 'Vendas cadastradas').innerText())).toBe(
      vendasCadastradasIniciais + 1,
    );

    await page
      .getByRole('navigation', { name: 'Navegação principal' })
      .getByRole('link', { name: 'Relatórios', exact: true })
      .click();
    await expect(page.getByRole('heading', { level: 1, name: 'Relatórios' })).toBeVisible();
    for (const detalhes of [recebimentosDoMes, vendasDoMes, posicaoEmAberto, parcelasVencidas]) {
      await detalhes.locator('summary').click();
    }
    expect(await valorEmCentavos(recebimentosDoMes.locator('summary p'))).toBe(
      recebimentoInicial + 100000,
    );
    await expect(recebimentosDoMes.locator('tbody tr').filter({ hasText: nome })).toHaveCount(4);
    await expect(vendasDoMes.locator('tbody tr').filter({ hasText: nome })).toHaveCount(1);
    await expect(posicaoEmAberto.locator('tbody tr').filter({ hasText: nome })).toHaveCount(0);
    await expect(parcelasVencidas.locator('tbody tr').filter({ hasText: nome })).toHaveCount(0);

    await page
      .getByRole('navigation', { name: 'Navegação principal' })
      .getByRole('link', { name: 'Vendas', exact: true })
      .click();
    await page
      .getByLabel('Buscar por nome, CPF, telefone ou data da venda', { exact: true })
      .fill(nome);
    await expect(page.locator('tbody tr')).toHaveCount(0);
    await page
      .getByRole('navigation', { name: 'Navegação principal' })
      .getByRole('link', { name: 'Quitadas', exact: true })
      .click();
    await expect(page.getByRole('heading', { level: 2, name: 'Vendas quitadas' })).toBeVisible();
    await page
      .getByLabel('Buscar por nome, CPF, telefone ou data da venda', { exact: true })
      .fill(nome);
    const vendaQuitada = page.locator('tbody tr').filter({ hasText: nome });
    await expect(vendaQuitada).toHaveCount(1);
    await vendaQuitada
      .getByRole('link', { name: /Visualizar venda de Cliente DEMO FASE007 integrado/ })
      .click();
    const dadosFinanceiros = page.locator('section[aria-labelledby="dados-financeiros"]');
    const antesEdicao = await dadosFinanceiros.innerText();
    await page.getByRole('link', { name: /Editar dados do cliente da venda/ }).click();
    await page.getByLabel('Nome', { exact: true }).fill(`${nome} editado`);
    await page.getByRole('button', { name: 'Confirmar edição demonstrativa' }).click();
    await expect(page.getByRole('main')).toContainText(`${nome} editado`);
    expect(await dadosFinanceiros.innerText()).toBe(antesEdicao);
    await page
      .getByRole('navigation', { name: 'Navegação principal' })
      .getByRole('link', { name: 'Relatórios', exact: true })
      .click();
    await vendasDoMes.locator('summary').click();
    await expect(
      vendasDoMes.locator('tbody tr').filter({ hasText: `${nome} editado` }),
    ).toHaveCount(1);

    await page.reload();
    await vendasDoMes.locator('summary').click();
    await expect(vendasDoMes.locator('tbody tr').filter({ hasText: nome })).toHaveCount(0);
    await page
      .getByRole('navigation', { name: 'Navegação principal' })
      .getByRole('link', { name: 'Visão Geral', exact: true })
      .click();
    expect(await indicadoresVisaoGeral(page)).toEqual(indicadoresIniciais);
  }
});

test('concilia correção mensal, status, posições atuais e descarte da sessão no Relatório', async ({
  page,
}) => {
  const nome = 'Cliente DEMO ciclo completo de Relatórios';
  const requisicoes: string[] = [];
  const downloads: string[] = [];
  page.on('request', (requisicao) => {
    if (['fetch', 'xhr'].includes(requisicao.resourceType())) requisicoes.push(requisicao.url());
  });
  page.on('download', (download) => downloads.push(download.suggestedFilename()));

  await page.goto('/visao-geral');
  const indicadoresIniciais = await indicadoresVisaoGeral(page);
  await page
    .getByRole('navigation', { name: 'Navegação principal' })
    .getByRole('link', { name: 'Relatórios', exact: true })
    .click();

  const seletorMes = page.locator('#mes-relatorio');
  const campoAno = page.locator('#ano-relatorio');
  const nomesMeses = [
    'janeiro',
    'fevereiro',
    'março',
    'abril',
    'maio',
    'junho',
    'julho',
    'agosto',
    'setembro',
    'outubro',
    'novembro',
    'dezembro',
  ];
  const aplicarMes = async (mes: number, ano: number) => {
    await seletorMes.selectOption({ label: nomesMeses[mes - 1] });
    await campoAno.fill(String(ano));
    await page.getByRole('button', { name: 'Aplicar', exact: true }).click();
    await expect(page.getByRole('main')).toContainText(
      `Mês civil de 01/${String(mes).padStart(2, '0')}/${String(ano).padStart(4, '0')}`,
    );
  };
  const mesReferencia =
    nomesMeses.indexOf((await seletorMes.locator('option:checked').innerText()).trim()) + 1;
  const anoReferencia = Number(await campoAno.inputValue());
  const recebimentos = page.locator('details[aria-labelledby="recebimentos-mensais"]');
  const saldoAtual = page.locator('[aria-label="Totais da posição atual"] article');
  const totalMesReferencia = await valorEmCentavos(recebimentos.locator('summary strong'));
  const prejuizoInicial = await valorEmCentavos(saldoAtual.nth(2).locator('p').first());

  const mesAnterior = mesReferencia === 1 ? 12 : mesReferencia - 1;
  const anoAnterior = mesReferencia === 1 ? anoReferencia - 1 : anoReferencia;
  await aplicarMes(mesAnterior, anoAnterior);
  const totalMesAnteriorInicial = await valorEmCentavos(recebimentos.locator('summary strong'));
  const vendasMesAnterior = page.locator('details[aria-labelledby="vendas-mensais"]');
  const resumoVendasInicial = await vendasMesAnterior.locator('summary p').innerText();
  const totalVendasMesAnteriorInicial = await valorEmCentavos(
    vendasMesAnterior.locator('summary strong'),
  );
  const quantidadeVendasMesAnteriorInicial = Number(
    resumoVendasInicial.match(/(\d+) vendas?/)?.[1],
  );

  await page
    .getByRole('navigation', { name: 'Navegação principal' })
    .getByRole('link', { name: 'Vendas', exact: true })
    .click();
  await page.getByRole('link', { name: 'Nova venda', exact: true }).click();
  await preencherCadastro(page, nome);
  await page
    .getByLabel('Data da venda', { exact: true })
    .fill(`${anoAnterior}-${String(mesAnterior).padStart(2, '0')}-01`);
  await page.getByRole('button', { name: 'Confirmar cadastro demonstrativo' }).click();

  const linhaParcela = page.locator('tbody tr').first();
  const valorBase = await valorEmCentavos(linhaParcela.locator('td').nth(0));
  const formatarCentavos = (centavos: number) =>
    `${Math.floor(centavos / 100)},${String(centavos % 100).padStart(2, '0')}`;
  await page.locator('[data-acao-pagar]').first().click();
  const dataDoPagamento = await page.getByLabel('Data do pagamento').inputValue();
  const dataAnterior = new Date(`${dataDoPagamento}T00:00:00.000Z`);
  dataAnterior.setUTCDate(0);
  const dataCorrigida = dataAnterior.toISOString().slice(0, 10);
  const valorComAcrescimo = valorBase + 100;
  await page.getByLabel('Valor recebido').fill(formatarCentavos(valorComAcrescimo));
  await page.getByLabel('Forma do pagamento').selectOption('Pix');
  await page.getByRole('button', { name: 'Confirmar pagamento' }).click();
  await expect(page.getByRole('dialog', { name: 'Pagar parcela' })).toHaveCount(0);

  await page
    .getByRole('navigation', { name: 'Navegação principal' })
    .getByRole('link', { name: 'Relatórios', exact: true })
    .click();
  const recebimentosReferencia = page.locator('details[aria-labelledby="recebimentos-mensais"]');
  await recebimentosReferencia.locator('summary').click();
  await expect(recebimentosReferencia.locator('tbody tr').filter({ hasText: nome })).toHaveCount(1);
  const posicaoComVenda = await saldoAtual.allInnerTexts();
  expect(await valorEmCentavos(recebimentosReferencia.locator('summary strong'))).toBe(
    totalMesReferencia + valorComAcrescimo,
  );

  await recebimentosReferencia
    .locator('tbody tr')
    .filter({ hasText: nome })
    .getByRole('link')
    .click();
  await page.locator('[data-acao-corrigir]').click();
  await page.getByLabel('Valor recebido').fill(formatarCentavos(valorBase + 50));
  await page.getByLabel('Data do pagamento').fill(dataCorrigida);
  await page.getByLabel('Forma do pagamento').selectOption('Dinheiro');
  await page.getByRole('button', { name: 'Confirmar correção' }).click();
  await expect(page.getByRole('dialog', { name: 'Corrigir pagamento individual' })).toHaveCount(0);

  await page
    .getByRole('navigation', { name: 'Navegação principal' })
    .getByRole('link', { name: 'Relatórios', exact: true })
    .click();
  const recibosMesAnterior = page.locator('details[aria-labelledby="recebimentos-mensais"]');
  const vendasMesAnteriorAtualizadas = page.locator('details[aria-labelledby="vendas-mensais"]');
  await aplicarMes(mesAnterior, anoAnterior);
  await recibosMesAnterior.locator('summary').click();
  const linhaCorrigida = recibosMesAnterior.locator('tbody tr').filter({ hasText: nome });
  await expect(linhaCorrigida).toHaveCount(1);
  await expect(linhaCorrigida).toContainText('Individual');
  await expect(linhaCorrigida).toContainText(formatarCentavos(valorBase + 50));
  expect(await valorEmCentavos(recibosMesAnterior.locator('summary strong'))).toBe(
    totalMesAnteriorInicial + valorBase + 50,
  );
  await vendasMesAnteriorAtualizadas.locator('summary').click();
  await expect(
    vendasMesAnteriorAtualizadas.locator('tbody tr').filter({ hasText: nome }),
  ).toHaveCount(1);
  expect(await valorEmCentavos(vendasMesAnteriorAtualizadas.locator('summary strong'))).toBe(
    totalVendasMesAnteriorInicial + 10050,
  );
  expect(
    Number(
      (await vendasMesAnteriorAtualizadas.locator('summary p').innerText()).match(
        /(\d+) vendas?/,
      )?.[1],
    ),
  ).toBe(quantidadeVendasMesAnteriorInicial + 1);
  expect(await saldoAtual.allInnerTexts()).toEqual(posicaoComVenda);
  const seletorDia = page.getByRole('combobox', { name: 'Dia dos recebimentos' });
  const diasDisponiveis = await seletorDia
    .locator('option')
    .evaluateAll((opcoes) => opcoes.map((opcao) => (opcao as HTMLOptionElement).value));
  let somaDiaria = 0;
  for (const dia of diasDisponiveis) {
    await seletorDia.selectOption(dia);
    somaDiaria += await valorEmCentavos(page.locator('#valor-dia-relatorio'));
  }
  expect(somaDiaria).toBe(await valorEmCentavos(recibosMesAnterior.locator('summary strong')));

  await page
    .getByRole('navigation', { name: 'Navegação principal' })
    .getByRole('link', { name: 'Vendas', exact: true })
    .click();
  await page.getByRole('link', { name: new RegExp(`Visualizar venda de ${nome}`) }).click();
  const confirmarStatus = async (acao: string) => {
    await page.getByRole('button', { name: acao, exact: true }).click();
    const dialogo = page.getByRole('dialog', { name: 'Confirmar mudança de status' });
    await dialogo.getByRole('button', { name: 'Confirmar mudança' }).click();
    await expect(dialogo).toBeHidden();
  };
  await confirmarStatus('Inativar venda');
  await expect(
    page.locator('section[aria-labelledby="titulo-status-administrativo"]'),
  ).toContainText('Inativo');

  await page
    .getByRole('navigation', { name: 'Navegação principal' })
    .getByRole('link', { name: 'Relatórios', exact: true })
    .click();
  await aplicarMes(mesAnterior, anoAnterior);
  const inativaRecebimentos = page.locator('details[aria-labelledby="recebimentos-mensais"]');
  const inativaVendas = page.locator('details[aria-labelledby="vendas-mensais"]');
  await inativaRecebimentos.locator('summary').click();
  await inativaVendas.locator('summary').click();
  await expect(inativaRecebimentos.locator('tbody tr').filter({ hasText: nome })).toHaveCount(1);
  await expect(inativaVendas.locator('tbody tr').filter({ hasText: nome })).toHaveCount(0);
  const posicaoInativa = await saldoAtual.allInnerTexts();
  expect(posicaoInativa).not.toEqual(posicaoComVenda);

  await inativaRecebimentos.locator('tbody tr').filter({ hasText: nome }).getByRole('link').click();
  await confirmarStatus('Reativar venda');
  await confirmarStatus('Marcar como Prejuízo');
  await expect(
    page.locator('section[aria-labelledby="titulo-status-administrativo"]'),
  ).toContainText('Prejuízo');
  await page
    .getByRole('navigation', { name: 'Navegação principal' })
    .getByRole('link', { name: 'Relatórios', exact: true })
    .click();
  await aplicarMes(mesAnterior, anoAnterior);
  const prejuizoRecebimentos = page.locator('details[aria-labelledby="recebimentos-mensais"]');
  const prejuizo = page.locator('details[aria-labelledby="prejuizo-relatorio"]');
  await prejuizoRecebimentos.locator('summary').click();
  await prejuizo.locator('summary').click();
  await expect(prejuizoRecebimentos.locator('tbody tr').filter({ hasText: nome })).toHaveCount(1);
  const parcelasPrejuizo = prejuizo.locator('tbody tr').filter({ hasText: nome });
  await expect(parcelasPrejuizo).toHaveCount(2);
  for (const parcela of await parcelasPrejuizo.all()) {
    await expect(parcela).toContainText('Fora do total: recebimento anterior');
  }
  expect(await valorEmCentavos(saldoAtual.nth(2).locator('p').first())).toBe(prejuizoInicial);

  await prejuizoRecebimentos
    .locator('tbody tr')
    .filter({ hasText: nome })
    .getByRole('link')
    .click();
  await confirmarStatus('Reabrir venda');
  await page
    .getByRole('navigation', { name: 'Navegação principal' })
    .getByRole('link', { name: 'Relatórios', exact: true })
    .click();
  await aplicarMes(mesAnterior, anoAnterior);
  expect(await saldoAtual.allInnerTexts()).toEqual(posicaoComVenda);
  const reativadaVendas = page.locator('details[aria-labelledby="vendas-mensais"]');
  await reativadaVendas.locator('summary').click();
  await expect(reativadaVendas.locator('tbody tr').filter({ hasText: nome })).toHaveCount(1);
  expect(await valorEmCentavos(reativadaVendas.locator('summary strong'))).toBe(
    totalVendasMesAnteriorInicial + 10050,
  );
  expect(requisicoes).toEqual([]);
  expect(downloads).toEqual([]);

  await page.reload();
  await page
    .getByRole('navigation', { name: 'Navegação principal' })
    .getByRole('link', { name: 'Visão Geral', exact: true })
    .click();
  expect(await indicadoresVisaoGeral(page)).toEqual(indicadoresIniciais);
});

test('revela erros por campo e foco, invalida prévia e cancela sem efeito nos dois temas', async ({
  page,
}) => {
  for (const tema of ['dark', 'light']) {
    await page.goto('/vendas');
    if (tema === 'light')
      await page.getByRole('button', { name: 'Tema escuro', exact: true }).click();
    const linhas = await page.locator('tbody tr').count();
    await page.getByRole('link', { name: 'Nova venda', exact: true }).click();
    await page.getByRole('button', { name: 'Confirmar cadastro demonstrativo' }).click();
    await expect(page.getByLabel('Nome', { exact: true })).toBeFocused();
    await expect(page.locator('#erro-nome')).toContainText('Informe o nome');
    await expect(page.locator('#erro-nome')).toHaveCSS('color', /rgb\(/);
    await preencherCadastro(page, 'Cliente DEMO cancelado');
    await page.getByLabel('CPF', { exact: true }).fill('11111111111');
    await page.getByRole('button', { name: 'Confirmar cadastro demonstrativo' }).click();
    await expect(page.getByLabel('CPF', { exact: true })).toBeFocused();
    await expect(page.locator('#erro-cpf')).toContainText('verificadores');
    await expect(page.getByRole('region', { name: 'Prévia completa das parcelas' })).toHaveCount(0);
    await page.getByRole('button', { name: 'Cancelar', exact: true }).click();
    await expect(page).toHaveURL(/\/vendas$/);
    await expect(page.getByRole('link', { name: 'Nova venda', exact: true })).toBeFocused();
    await expect(page.locator('tbody tr')).toHaveCount(linhas);
    await page.getByRole('link', { name: 'Nova venda', exact: true }).click();
    await expect(page.getByLabel('Nome', { exact: true })).toHaveValue('');
  }
});
