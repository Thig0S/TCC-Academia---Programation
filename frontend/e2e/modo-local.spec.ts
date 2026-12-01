import { expect, test } from './local-stack';

test('modo local explica persistência, renova ao recarregar e não recorre ao demo', async ({
  page,
  localStack,
}) => {
  expect(new URL(localStack.baseURL).hostname).toBe('127.0.0.1');
  await page.route('**/api/v1/**', (route) => {
    if (new URL(route.request().url()).pathname === '/api/v1/sessao') {
      return route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: '{"modo":"Local"}',
      });
    }
    return route.fulfill({
      status: 502,
      contentType: 'application/json',
      body: '{"code":"indisponivel"}',
    });
  });

  await page.goto('/configuracoes');
  await expect(page.getByRole('heading', { level: 1, name: 'Configurações' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Limites do modo local' })).toBeVisible();
  await expect(page.getByRole('main')).toContainText('Origem da base');
  await expect(page.getByRole('main')).toContainText(
    'A base local pode conter dados sintéticos, importados ou outros',
  );
  await expect(page.getByRole('main')).not.toContainText(
    'Este ambiente demonstrativo usa somente dados sintéticos',
  );
  await expect(page.getByRole('main')).toContainText(
    'O uso de dados reais exige autorização e homologação próprias',
  );
  const referenciaFormatada = localStack.reference.split('-').reverse().join('/');
  await expect(page.getByRole('main')).toContainText(
    `A referência é ${referenciaFormatada} nesta abertura`,
  );
  await expect(page.locator('.barra-superior')).toContainText('Modo local persistido');
  await expect(page.getByRole('main')).toContainText('Negócios persistidos localmente');
  await expect(page.getByRole('main')).toContainText('referência');
  await expect(page.getByRole('main')).toContainText('SQLite local');
  await expect(page.getByRole('main')).toContainText('conferência explícita');
  await expect(page.getByTestId('aviso-demonstracao')).toHaveCount(0);
  await expect(page.locator('input[type="password"], form')).toHaveCount(0);
  await expect(
    page.getByRole('main').locator('form, input, select, textarea, button, a'),
  ).toHaveCount(0);
  await expect(page.locator('app-root')).toHaveAttribute('data-tema', 'dark');

  await page.getByRole('button', { name: 'Tema escuro', exact: true }).click();
  await expect(page.locator('app-root')).toHaveAttribute('data-tema', 'light');
  await page.reload();
  await expect(page).toHaveURL(/\/configuracoes$/);
  await expect(page.getByRole('heading', { name: 'Limites do modo local' })).toBeVisible();
  await expect(page.locator('app-root')).toHaveAttribute('data-tema', 'dark');
  expect(await page.context().cookies()).toEqual([]);
  expect(
    await page.evaluate(async () => ({
      local: Object.keys(localStorage),
      sessao: Object.keys(sessionStorage),
      bancos: await indexedDB.databases(),
      caches: await caches.keys(),
      serviceWorkers: await navigator.serviceWorker.getRegistrations(),
    })),
  ).toEqual({ local: [], sessao: [], bancos: [], caches: [], serviceWorkers: [] });

  const destinos: [string, string, 1 | 2][] = [
    ['/', 'Visão Geral', 1],
    ['/visao-geral', 'Visão Geral', 1],
    ['/vendas', 'Vendas', 1],
    ['/vendas/quitadas', 'Vendas quitadas', 2],
    ['/vendas/inativas', 'Vendas inativas', 2],
    ['/vendas/prejuizo', 'Vendas em Prejuízo', 2],
    ['/relatorios', 'Relatórios', 1],
    ['/configuracoes', 'Configurações', 1],
  ];
  for (const [rota, titulo, nivel] of destinos) {
    for (const recarregar of [false, true]) {
      await page.goto(rota);
      if (recarregar) await page.reload();
      await expect(page.getByRole('heading', { level: nivel, name: titulo })).toBeVisible();
      await expect(page.getByTestId('aviso-demonstracao')).toHaveCount(0);
      if (rota === '/vendas') {
        await expect(page.getByRole('main').getByRole('alert')).toContainText(
          'Não foi possível carregar vendas em aberto',
        );
      } else if (rota === '/visao-geral') {
        await expect(page.getByRole('main').getByRole('alert')).toContainText(
          'Não foi possível carregar a Visão Geral',
        );
      } else if (rota === '/relatorios') {
        await expect(page.getByRole('main').getByRole('alert')).toContainText(
          'Não foi possível carregar o relatório do mês selecionado',
        );
      }
    }
  }
});
