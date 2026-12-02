import { TestBed } from '@angular/core/testing';
import { RouterTestingHarness } from '@angular/router/testing';
import { appConfig } from '../app.config';

describe('Conteúdo funcional', () => {
  beforeEach(() => TestBed.configureTestingModule({ providers: [...(appConfig.providers ?? [])] }));

  it('apresenta apenas a alternância de tema em Configurações', async () => {
    const harness = await RouterTestingHarness.create('/configuracoes');
    const pagina = harness.routeNativeElement!;
    expect(pagina.querySelector('h1')?.textContent).toBe('Configurações');
    expect(pagina.querySelector('button[aria-label="Alternar tema"]')).not.toBeNull();
    expect(pagina.textContent?.toLowerCase()).not.toMatch(
      /protótipo|demonstração|avaliação|simulação|dados fictícios|persistência|descarte|uso local/,
    );
    expect(pagina.querySelectorAll('form, input, select, textarea, a').length).toBe(0);
  });

  it('apresenta indicadores e resumos financeiros reais em Visão Geral', async () => {
    const harness = await RouterTestingHarness.create('/visao-geral');
    const pagina = harness.routeNativeElement!;
    expect(pagina.textContent).toContain('Indicadores financeiros globais');
    expect(pagina.textContent).toContain('Total em aberto');
    expect(pagina.textContent).toContain('Recebimentos do mês');
    expect(pagina.textContent).toContain('Vendas recentes');
    expect(pagina.textContent).toContain('Parcelas próximas');
    expect(pagina.textContent).toContain('Parcelas atrasadas');
    expect(pagina.textContent).not.toContain('Conteúdo ainda não disponível');
    expect(pagina.querySelectorAll('form, input, select, textarea, button, table').length).toBe(0);
  });

  it('apresenta análises do mês e posições atuais completas em Relatórios', async () => {
    const harness = await RouterTestingHarness.create('/relatorios');
    const pagina = harness.routeNativeElement!;
    expect(pagina.textContent).toContain('Movimentação do mês');
    expect(pagina.textContent).toContain('Recebimentos no mês');
    expect(pagina.textContent).toContain('Vendas do mês');
    expect(pagina.textContent).toContain('Parcelas em aberto');
    expect(pagina.textContent).toContain('Parcelas vencidas');
    expect(pagina.querySelectorAll('table')).toHaveLength(5);
    expect(pagina.querySelector('[aria-labelledby="recebimentos-sem-data"]')).toBeNull();
    expect(pagina.querySelectorAll('details')).toHaveLength(5);
    expect(
      [...pagina.querySelectorAll<HTMLDetailsElement>('details')].every((item) => !item.open),
    ).toBe(true);
    expect(pagina.querySelectorAll('button')).toHaveLength(1);
    expect(pagina.querySelectorAll('select')).toHaveLength(2);
    expect(pagina.querySelectorAll('input[type="number"]')).toHaveLength(1);
    expect(pagina.querySelectorAll('canvas, form, textarea').length).toBe(0);
    expect(pagina.querySelector('[aria-label="Indicadores financeiros globais"]')).toBeNull();
    expect(pagina.textContent).not.toContain('Conteúdo ainda não disponível');
  });
});
