import { HttpErrorResponse } from '@angular/common/http';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { NEVER, throwError } from 'rxjs';
import { App } from './app';
import { appConfig } from './app.config';
import { ContextoConfirmacao, ControleConfirmacoes } from './nucleo/dados/controle-confirmacoes';
import { FONTE_VENDAS } from './nucleo/dados/fonte-vendas';
import { MODO_APLICACAO } from './nucleo/configuracao/modo-aplicacao';
import { EXECUCAO_EM_TAURI } from '../configuracoes/execucao-desktop';
import { ADAPTADOR_JANELA_DESKTOP } from '../configuracoes/janela-desktop';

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
    expect(pagina.querySelector('[data-testid="confirmacao-saida-desktop"]')).toBeNull();
    expect(pagina.querySelector('.perfil')?.textContent).toContain('Administrador');
    expect(pagina.textContent?.toLowerCase()).not.toMatch(/protótipo|demonstração|avaliação/);
    expect(pagina.querySelectorAll('form, input').length).toBe(0);
    expect(pagina.querySelectorAll('nav svg[aria-hidden="true"]').length).toBe(5);
  });

  it('exibe Cadastrar Venda entre Visão Geral e Vendas e abre o formulário pela navegação', async () => {
    const { fixture, pagina } = await renderizar();
    const linksPrincipais = [
      ...pagina.querySelectorAll<HTMLAnchorElement>('app-barra-navegacao nav > div > a'),
    ];

    expect(linksPrincipais.map((link) => link.textContent?.trim())).toEqual([
      'Visão Geral',
      'Cadastrar Venda',
      'Vendas',
      'Relatórios',
      'Configurações',
    ]);
    expect(linksPrincipais[1].getAttribute('href')).toBe('/vendas/nova');
    linksPrincipais[1].click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(TestBed.inject(Router).url).toBe('/vendas/nova');
    expect(pagina.querySelector('h1')?.textContent).toBe('Nova venda');
    expect(
      pagina.querySelector('app-barra-navegacao [aria-current="page"]')?.textContent?.trim(),
    ).toBe('Cadastrar Venda');
  });

  it('marca somente Quitadas como página atual e mantém Vendas visualmente ativo', async () => {
    const { pagina } = await renderizar('/vendas/quitadas');
    expect(pagina.querySelectorAll('[aria-current="page"]').length).toBe(1);
    expect(pagina.querySelector('[aria-current="page"]')?.textContent?.trim()).toBe('Quitadas');
    expect(pagina.querySelector('.modulo-ativo > a')?.textContent).toContain('Vendas');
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

  afterEach(() => {
    try {
      http.verify();
    } finally {
      TestBed.resetTestingModule();
    }
  });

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
    expect(fixture.nativeElement.querySelector('[data-testid="aviso-piloto-desktop"]')).toBeNull();
  });
});

describe('Avisos do piloto desktop', () => {
  let http: HttpTestingController;
  let destruicoes: number;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [
        ...(appConfig.providers ?? []),
        { provide: MODO_APLICACAO, useValue: 'local' },
        { provide: EXECUCAO_EM_TAURI, useValue: true },
        {
          provide: ADAPTADOR_JANELA_DESKTOP,
          useValue: {
            aoSolicitarFechamento: async () => undefined,
            destruir: async () => {
              destruicoes += 1;
            },
          },
        },
        { provide: FONTE_VENDAS, useValue: { referencia: '2026-11-30' } },
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
    destruicoes = 0;
  });

  afterEach(() => {
    try {
      http.verify();
    } finally {
      TestBed.resetTestingModule();
    }
  });

  it('mantém aviso acessível durante startup e falha, sem liberar fallback demonstrativo', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const aviso = fixture.nativeElement.querySelector(
      '[data-testid="aviso-piloto-desktop"]',
    ) as HTMLElement | null;
    expect(aviso?.textContent).toContain('somente dados fictícios');
    expect(aviso?.textContent).toMatch(/Não registre vendas ou pagamentos reais/i);
    expect(aviso?.textContent).toMatch(/confira os registros persistidos antes de repetir/i);
    expect(aviso?.getAttribute('aria-labelledby')).toBe('aviso-piloto-desktop');
    expect(fixture.nativeElement.querySelector('[aria-busy="true"]')).not.toBeNull();

    http.expectOne('/api/v1/sessao').flush({}, { status: 503, statusText: 'Unavailable' });
    fixture.detectChanges();
    expect(
      fixture.nativeElement.querySelector('[data-testid="aviso-piloto-desktop"]'),
    ).not.toBeNull();
    expect(fixture.nativeElement.querySelector('[role="alert"]')?.textContent).toContain(
      'Não foi possível validar a sessão',
    );
    expect(fixture.nativeElement.querySelector('router-outlet')).toBeNull();
    expect(fixture.nativeElement.querySelector('.controle-tema')).toBeNull();
  });

  it('preserva o aviso entre rotas e repete os limites em Configurações após sessão pronta', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await TestBed.inject(Router).navigateByUrl('/configuracoes');
    fixture.detectChanges();
    http.expectOne('/api/v1/sessao').flush({ modo: 'Local' });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(
      fixture.nativeElement.querySelector('[data-testid="aviso-piloto-desktop"]'),
    ).not.toBeNull();
    expect(
      fixture.nativeElement.querySelector('[data-testid="limites-piloto-desktop"]')?.textContent,
    ).toContain('não registre vendas ou pagamentos reais');
    const controleTema = fixture.nativeElement.querySelector(
      'button[aria-label="Alternar tema"]',
    ) as HTMLButtonElement;
    expect(fixture.nativeElement.getAttribute('data-tema')).toBe('light');
    controleTema.click();
    fixture.detectChanges();
    expect(fixture.nativeElement.getAttribute('data-tema')).toBe('dark');
    await TestBed.inject(Router).navigateByUrl('/visao-geral');
    fixture.detectChanges();
    expect(
      fixture.nativeElement.querySelector('[data-testid="aviso-piloto-desktop"]'),
    ).not.toBeNull();
  });

  it('expõe confirmação de saída somente no desktop e esclarece o resultado incerto', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    http.expectOne('/api/v1/sessao').flush({ modo: 'Local' });
    await fixture.whenStable();
    fixture.detectChanges();
    const dialogo = fixture.nativeElement.querySelector(
      '[data-testid="confirmacao-saida-desktop"]',
    ) as HTMLDialogElement | null;
    expect(dialogo).not.toBeNull();
    expect(dialogo?.getAttribute('aria-labelledby')).toBe('titulo-confirmacao-saida-desktop');
    expect(dialogo?.textContent).toContain('O comando já enviado não será repetido');
    expect(dialogo?.textContent).toContain('Sair sem reenviar');
    expect(dialogo?.querySelector('[autofocus]')?.textContent).toContain('Continuar aguardando');
    const app = fixture.componentInstance as unknown as { tratarPedidoFechamento(): boolean };
    expect(app.tratarPedidoFechamento()).toBe(false);
    expect(dialogo?.open).toBe(false);
  });

  it('cancela o fechamento durante envio e restaura o foco sem interromper a confirmação', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    http.expectOne('/api/v1/sessao').flush({ modo: 'Local' });
    await fixture.whenStable();
    await TestBed.inject(Router).navigateByUrl('/configuracoes');
    await fixture.whenStable();
    fixture.detectChanges();
    const controleTema = fixture.nativeElement.querySelector(
      'button[aria-label="Alternar tema"]',
    ) as HTMLButtonElement;
    const dialogo = fixture.nativeElement.querySelector(
      '[data-testid="confirmacao-saida-desktop"]',
    ) as HTMLDialogElement;
    Object.defineProperty(dialogo, 'showModal', {
      value: () => dialogo.setAttribute('open', ''),
    });
    Object.defineProperty(dialogo, 'close', {
      value: () => dialogo.removeAttribute('open'),
    });
    controleTema.focus();
    const contexto: ContextoConfirmacao = {
      operacao: 'baixa',
      alvo: { tipo: 'detalhe', vendaId: 'venda-sintetica' },
      referencia: '2026-12-01',
      revisaoEsperada: '1',
      rascunho: { valorCentavos: 10000 },
    };
    void TestBed.inject(ControleConfirmacoes).confirmar(contexto, () => NEVER);
    expect(TestBed.inject(ControleConfirmacoes).estado().tipo).toBe('enviando');

    const app = fixture.componentInstance as unknown as {
      tratarPedidoFechamento(): boolean;
    };
    const bloqueouFechamento = app.tratarPedidoFechamento();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(bloqueouFechamento).toBe(true);
    expect(dialogo.open).toBe(true);
    dialogo.dispatchEvent(new Event('cancel', { cancelable: true }));
    expect(dialogo.open).toBe(false);
    expect(document.activeElement).toBe(controleTema);
    expect(TestBed.inject(ControleConfirmacoes).estado().tipo).toBe('enviando');

    expect(app.tratarPedidoFechamento()).toBe(true);
    await fixture.whenStable();
    const continuar = [...dialogo.querySelectorAll('button')].find((botao) =>
      botao.textContent?.includes('Continuar aguardando'),
    );
    continuar!.click();
    expect(dialogo.open).toBe(false);
    expect(document.activeElement).toBe(controleTema);
    expect(TestBed.inject(ControleConfirmacoes).estado().tipo).toBe('enviando');
  });

  it('confirma saída sem repetir a única escrita ainda pendente', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    http.expectOne('/api/v1/sessao').flush({ modo: 'Local' });
    await fixture.whenStable();
    fixture.detectChanges();
    let envios = 0;
    const contexto: ContextoConfirmacao = {
      operacao: 'baixa',
      alvo: { tipo: 'detalhe', vendaId: 'venda-sintetica' },
      referencia: '2026-12-01',
      revisaoEsperada: '1',
      rascunho: { valorCentavos: 10000 },
    };
    const dialogo = fixture.nativeElement.querySelector(
      '[data-testid="confirmacao-saida-desktop"]',
    ) as HTMLDialogElement;
    Object.defineProperty(dialogo, 'showModal', {
      value: () => dialogo.setAttribute('open', ''),
    });
    void TestBed.inject(ControleConfirmacoes).confirmar(contexto, () => {
      envios += 1;
      return NEVER;
    });
    const app = fixture.componentInstance as unknown as { tratarPedidoFechamento(): boolean };
    expect(app.tratarPedidoFechamento()).toBe(true);
    await fixture.whenStable();
    const sair = [...dialogo.querySelectorAll('button')].find((botao) =>
      botao.textContent?.includes('Sair sem reenviar'),
    );
    sair!.click();
    await fixture.whenStable();

    expect(destruicoes).toBe(1);
    expect(envios).toBe(1);
    expect(TestBed.inject(ControleConfirmacoes).estado().tipo).toBe('enviando');
  });
});
