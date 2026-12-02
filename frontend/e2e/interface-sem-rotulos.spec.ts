import { expect, test } from '@playwright/test';

test('inicia claro, oferece alternância acessível em Configurações e volta ao claro após recarga', async ({
  page,
}) => {
  await page.goto('/visao-geral');
  await expect(page.locator('app-root')).toHaveAttribute('data-tema', 'light');
  await expect(page.locator('header.barra-superior')).toHaveCount(0);
  await expect(page.getByRole('link', { name: 'Ir para o conteúdo' })).toBeAttached();
  await expect(page.getByRole('heading', { level: 1, name: 'Visão Geral' })).toBeVisible();

  await page.getByRole('link', { name: 'Atalho para Configurações' }).click();
  const alternar = page.getByRole('button', { name: 'Alternar tema' });
  await expect(alternar).toHaveAttribute('aria-pressed', 'false');
  await alternar.focus();
  await page.keyboard.press('Enter');
  await expect(page.locator('app-root')).toHaveAttribute('data-tema', 'dark');
  await expect(alternar).toHaveAttribute('aria-pressed', 'true');
  await expect(alternar).toBeFocused();

  await page.getByRole('link', { name: 'Visão Geral', exact: true }).click();
  await expect(page.locator('app-root')).toHaveAttribute('data-tema', 'dark');
  await page.reload();
  await expect(page.locator('app-root')).toHaveAttribute('data-tema', 'light');
});

test('remove avisos ambientais e exportação ilustrativa sem afetar as páginas', async ({
  page,
}) => {
  for (const rota of [
    '/visao-geral',
    '/vendas',
    '/vendas/nova',
    '/relatorios',
    '/configuracoes',
    '/rota-inexistente',
  ]) {
    await page.goto(rota);
    await expect(page.locator('main h1')).toBeVisible();
    const texto = (await page.locator('app-root').innerText()).toLocaleLowerCase('pt-BR');
    expect(texto).not.toMatch(
      /protótipo|demonstração|\bdemo\b|avaliação|simulação|dados fictícios|descarte ao recarregar|sem autenticação|sem uso operacional|limites do modo local|limites da demonstração/,
    );
    if (rota === '/relatorios') {
      await expect(page.getByRole('button', { name: /exportar relatório/i })).toHaveCount(0);
      await expect(page.locator('details')).toHaveCount(5);
    }
  }
});
