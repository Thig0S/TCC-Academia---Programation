import { expect, test } from '@playwright/test';

test('navega por teclado para Cadastrar Venda e preserva o atalho da listagem', async ({
  page,
}) => {
  await page.goto('/visao-geral');
  const navegacao = page.getByRole('navigation', { name: 'Navegação principal' });
  const linksPrincipais = navegacao.locator(':scope > div > a');
  await expect(linksPrincipais).toHaveText([
    'Visão Geral',
    'Cadastrar Venda',
    'Vendas',
    'Relatórios',
    'Configurações',
  ]);

  const cadastrar = navegacao.getByRole('link', { name: 'Cadastrar Venda', exact: true });
  await expect(cadastrar).toHaveAttribute('href', '/vendas/nova');
  await cadastrar.focus();
  await expect(cadastrar).toBeFocused();
  await page.keyboard.press('Enter');
  await expect(page).toHaveURL(/\/vendas\/nova$/);
  await expect(page.getByRole('heading', { level: 1, name: 'Nova venda' })).toBeVisible();
  await expect(cadastrar).toHaveAttribute('aria-current', 'page');
  const linkVendas = navegacao.getByRole('link', { name: 'Vendas', exact: true });
  await expect(linkVendas).toHaveCSS('font-weight', '700');
  await expect(linkVendas).not.toHaveAttribute('aria-current', 'page');

  await page.goto('/vendas');
  await expect(page.getByRole('link', { name: 'Nova venda', exact: true })).toHaveAttribute(
    'href',
    '/vendas/nova',
  );
});
