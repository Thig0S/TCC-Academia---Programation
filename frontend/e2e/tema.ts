import { expect, type Page } from '@playwright/test';

export async function garantirTema(page: Page, tema: 'dark' | 'light'): Promise<void> {
  const raiz = page.locator('app-root');
  if ((await raiz.getAttribute('data-tema')) === tema) return;

  const caminhoAtual = new URL(page.url()).pathname;
  if (caminhoAtual !== '/configuracoes') {
    await page.getByRole('link', { name: 'Atalho para Configurações', exact: true }).click();
  }
  await page.getByRole('button', { name: 'Alternar tema', exact: true }).click();
  await expect(raiz).toHaveAttribute('data-tema', tema);
  if (caminhoAtual !== '/configuracoes') {
    await page.goBack();
    await expect(raiz).toHaveAttribute('data-tema', tema);
  }
}
