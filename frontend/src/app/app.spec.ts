import { HttpErrorResponse } from '@angular/common/http';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { throwError } from 'rxjs';
import { App } from './app';
import { appConfig } from './app.config';
import { ContextoConfirmacao, ControleConfirmacoes } from './nucleo/dados/controle-confirmacoes';
import { FONTE_VENDAS } from './nucleo/dados/fonte-vendas';
import { MODO_APLICACAO } from './nucleo/configuracao/modo-aplicacao';

describe('Estrutura navegável', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [...(appConfig.providers ?? [])],
    }).compileComponents();
  });

  async function renderizar(url = '/visao-geral') {
    const fixture = TestBed.createComponent(App);
    await TestBed.inject(Router).navigateByUrl(url);
    await fixture.whenStable();
    return { fixture, pagina: fixture.nativeElement as HTMLElement };
  }

  it('mantém identidade, logo local e título específico sem cabeçalho global', async () => {
    const { pagina } = await renderizar();
    expect(pagina.textContent).toContain('Mercadão dos Óculos - Vendas em Aberto');
    expect(pagina.querySelector('h1')?.textContent).toBe('Visão Geral');
    expect(pagina.querySelectorAll('h1').length).toBe(1);
    expect(pagina.querySelector('.barra-superior')).toBeNull();
    const caminhoLogo = pagina.querySelector('img')?.getAttribute('src');
    expect(caminhoLogo).toBe('imgs/logo-franquia.jpg');
    expect(
      new URL(caminhoLogo!, 'https://exemplo.github.io/TCC-Academia---Programation/').pathname,
    ).toBe('/TCC-Academia---Programation/imgs/logo-franquia.jpg');
    expect(pagina.querySelector('img')?.alt).toBe('');
  });

  it('não exibe aviso global ou identificação de ambiente no shell', async () => {
    const { pagina } = await renderizar();
    expect(pagina.querySelector('[data-testid="aviso-demonstracao"]')).toBeNull();
    expect(pagina.querySelector('.perfil')?.textContent).toContain('Administrador');
    expect(pagina.textContent?.toLowerCase()).not.toMatch(/protótipo|demonstração|avaliação/);
    expect(pagina.querySelectorAll('form, input').length).toBe(0);
    expect(pagina.querySelectorAll('nav svg[aria-hidden="true"]').length).toBe(5);
  });

  it('marca somente Quitadas como página atual e mantém Vendas visualmente ativo', async () => {
    const { pagina } = await renderizar('/vendas/quitadas');
    expect(pagina.querySelectorAll('[aria-current="page"]').length).toBe(1);
    expect(pagina.querySelector('[aria-current="page"]')?.textContent?.trim()).toBe('Quitadas');
    expect(pagina.querySelector('.modulo-ativo > a')?.textContent).toContain('Vendas');
  });

  it('oferece Cadastrar Venda entre Visão Geral e Vendas e mantém o contexto ativo', async () => {
    const { fixture, pagina } = await renderizar('/visao-geral');
    const itens = Array.from(pagina.querySelectorAll('app-barra-navegacao nav > div > a'));
    expect(itens.map((item) => item.textContent?.trim())).toEqual([
      'Visão Geral',
      'Cadastrar Venda',
      'Vendas',
      'Relatórios',
      'Configurações',
    ]);

    const cadastrar = itens[1] as HTMLAnchorElement;
    expect(cadastrar.getAttribute('href')).toBe('/vendas/nova');
    cadastrar.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(pagina.querySelector('h1')?.textContent).toBe('Nova venda');
    expect(pagina.querySelectorAll('[aria-current="page"]').length).toBe(1);
    expect(pagina.querySelector('[aria-current="page"]')?.textContent?.trim()).toBe(
      'Cadastrar Venda',
    );
    expect(pagina.querySelector('app-barra-navegacao a[href="/vendas"]')).not.toBeNull();
    expect(pagina.querySelector('main form button[type="submit"]')).not.toBeNull();
  });

  it.each([
    ['/vendas/inativas', 'Inativas'],
    ['/vendas/prejuizo', 'Prejuízo'],
  ])('fornece acesso lateral direto à coleção %s', async (rota, nome) => {
    const { pagina } = await renderizar(rota);
    const atual = pagina.querySelector('app-barra-navegacao [aria-current="page"]');
    expect(atual?.textContent?.trim()).toBe(nome);
    expect(pagina.querySelector('.modulo-ativo > a')?.textContent).toContain('Vendas');
  });

  it('inicia claro e mantém a alternância de Configurações entre rotas', async () => {
    const { fixture, pagina } = await renderizar('/configuracoes');
    const botao = pagina.querySelector<HTMLButtonElement>('button[aria-label="Alternar tema"]')!;
    expect(pagina.getAttribute('data-tema')).toBe('light');
    expect(botao.getAttribute('aria-pressed')).toBe('false');
    expect(botao.textContent).toContain('Tema atual: Claro');
    botao.click();
    await fixture.whenStable();
    expect(pagina.getAttribute('data-tema')).toBe('dark');
    expect(botao.getAttribute('aria-pressed')).toBe('true');
    expect(botao.textContent).toContain('Tema atual: Escuro');
    await TestBed.inject(Router).navigateByUrl('/visao-geral');
    await fixture.whenStable();
    expect(pagina.getAttribute('data-tema')).toBe('dark');
  });

  it('mantém o alerta e o rascunho em memória ao navegar entre funcionalidades da aba', async () => {
    const { fixture, pagina } = await renderizar('/vendas/nova');
    const contexto: ContextoConfirmacao = {
      operacao: 'baixa',
      alvo: { tipo: 'detalhe', vendaId: 'venda/opaca' },
      referencia: TestBed.inject(FONTE_VENDAS).referencia,
      revisaoEsperada: '17',
      rascunho: { valorCentavos: 10000, observacao: 'rascunho preservado' },
    };
    const confirmacoes = TestBed.inject(ControleConfirmacoes);

    await confirmacoes
      .confirmar(contexto, () => throwError(() => new HttpErrorResponse({ status: 0 })))
      .catch(() => undefined);
    fixture.detectChanges();

    expect(pagina.querySelector<HTMLButtonElement>('form button[type="submit"]')?.disabled).toBe(
      true,
    );

    for (const destino of [
      '/vendas',
      '/vendas/quitadas',
      '/vendas/abc/editar',
      '/vendas/abc',
      '/relatorios',
      '/configuracoes',
    ]) {
      await TestBed.inject(Router).navigateByUrl(destino);
      await fixture.whenStable();
      fixture.detectChanges();
      expect(pagina.querySelector('[data-testid="aviso-confirmacao-incerta"]')).not.toBeNull();
      expect(confirmacoes.estado()).toMatchObject({
        tipo: 'incerto',
        contexto: { operacao: 'baixa', rascunho: contexto.rascunho },
      });
    }
  });
});

describe('Gate da sessão local', () => {
  let http: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [
        ...(appConfig.providers ?? []),
        { provide: MODO_APLICACAO, useValue: 'local' },
        {
          provide: FONTE_VENDAS,
          useValue: { referencia: '2026-11-30' },
        },
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('bloqueia a rota em loading/erro de API e oferece retry acessível por controle nativo', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Validando sessão local');
    http.expectOne('/api/v1/sessao').flush({}, { status: 503, statusText: 'Unavailable' });
    fixture.detectChanges();

    const alerta = fixture.nativeElement.querySelector('[role="alert"]') as HTMLElement | null;
    const retry = alerta?.querySelector('button') as HTMLButtonElement | null;
    expect(alerta?.textContent).toContain('Nenhuma operação comercial foi iniciada');
    expect(fixture.nativeElement.querySelector('router-outlet')).toBeNull();
    expect(retry?.textContent).toContain('Tentar novamente');
    expect(retry?.tabIndex).toBe(0);
    retry?.focus();
    expect(document.activeElement).toBe(retry);

    retry!.click();
    fixture.detectChanges();
    http.expectOne('/api/v1/sessao').flush({ modo: 'Local' });
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('[role="alert"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('router-outlet')).not.toBeNull();
  });
});
