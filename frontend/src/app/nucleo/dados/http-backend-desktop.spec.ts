import {
  HttpBackend,
  HttpClient,
  HttpErrorResponse,
  HttpParams,
  HttpRequest,
  provideHttpClient,
} from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
  HttpBackendDesktop,
  INVOCAR_OPERACAO_DESKTOP,
  InvocarOperacaoDesktop,
} from './http-backend-desktop';

describe('HttpBackendDesktop', () => {
  let backend: HttpBackend;
  let http: HttpClient;
  let invocar: ReturnType<typeof vi.fn<InvocarOperacaoDesktop>>;

  beforeEach(() => {
    invocar = vi.fn<InvocarOperacaoDesktop>().mockResolvedValue({
      status: 200,
      corpo: '{"resultado":"sintético"}',
    });
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        { provide: HttpBackend, useClass: HttpBackendDesktop },
        { provide: INVOCAR_OPERACAO_DESKTOP, useValue: invocar },
      ],
    });
    backend = TestBed.inject(HttpBackend);
    http = TestBed.inject(HttpClient);
  });

  afterEach(() => TestBed.resetTestingModule());

  function esperarHttpError(erro: unknown): HttpErrorResponse {
    expect(erro).toBeInstanceOf(HttpErrorResponse);
    if (!(erro instanceof HttpErrorResponse)) throw new Error('Esperava HttpErrorResponse.');
    return erro;
  }

  it('mapeia rota e query allowlisted, decodificando e preservando IDs opacos', async () => {
    const params = new HttpParams().set('vendaId', 'id /?x').set('referencia', '2027-02-01');
    const resposta = firstValueFrom(http.get('/api/v1/vendas/detalhe', { params }));

    expect(await resposta).toEqual({ resultado: 'sintético' });
    expect(invocar).toHaveBeenCalledOnce();
    const [operacao, dados] = invocar.mock.calls[0];
    expect(operacao).toBe('consultar_venda');
    expect(JSON.parse(dados)).toEqual({ vendaId: 'id /?x', referencia: '2027-02-01' });
  });

  it('converte as doze operações contratuais em identificadores IPC fechados', async () => {
    const referencia = '2027-02-01';
    const consultas = [
      new HttpRequest('GET', '/api/v1/sessao'),
      new HttpRequest('GET', '/api/v1/vendas', null, {
        params: new HttpParams({ fromObject: { colecao: 'Abertas', referencia } }),
      }),
      new HttpRequest('GET', '/api/v1/vendas/detalhe', null, {
        params: new HttpParams({ fromObject: { vendaId: 'venda-1', referencia } }),
      }),
      new HttpRequest('GET', '/api/v1/periodo', null, {
        params: new HttpParams({
          fromObject: { inicio: '2027-01-01', fim: referencia, referencia },
        }),
      }),
      new HttpRequest('GET', '/api/v1/relatorios/mensal', null, {
        params: new HttpParams({ fromObject: { ano: '2027', mes: '2', referencia } }),
      }),
      new HttpRequest('GET', '/api/v1/resumo', null, {
        params: new HttpParams({ fromObject: { referencia } }),
      }),
      new HttpRequest('GET', '/api/v1/visao-geral', null, {
        params: new HttpParams({ fromObject: { referencia } }),
      }),
      new HttpRequest('POST', '/api/v1/vendas', { nome: 'sintética' }),
      new HttpRequest('PUT', '/api/v1/vendas/cliente', { vendaId: 'venda-1' }),
      new HttpRequest('PUT', '/api/v1/vendas/status', { vendaId: 'venda-1' }),
      new HttpRequest('POST', '/api/v1/recebimentos', { vendaId: 'venda-1' }),
      new HttpRequest('PUT', '/api/v1/recebimentos', { vendaId: 'venda-1' }),
    ];
    const operacoes = [
      'consultar_sessao',
      'consultar_colecao',
      'consultar_venda',
      'consultar_periodo',
      'consultar_relatorio_mensal',
      'consultar_resumo',
      'consultar_visao_geral',
      'cadastrar_venda',
      'editar_cliente',
      'alterar_status',
      'registrar_pagamento',
      'corrigir_pagamento',
    ];

    for (const request of consultas) await firstValueFrom(backend.handle(request));

    expect(invocar.mock.calls.map(([operacao]) => operacao)).toEqual(operacoes);
  });

  it('preserva revisão textual além de 2^53, centavos e data sem transformar o comando', async () => {
    const revisaoEsperada = '9007199254740993';
    const body = {
      vendaId: 'venda/um',
      parcelaId: 'parcela % dois',
      valorRecebidoCentavos: Number.MAX_SAFE_INTEGER,
      data: '9999-12-31',
      forma: 'Pix',
      observacao: null,
      referencia: '9999-12-31',
      revisaoEsperada,
    };

    await firstValueFrom(http.post('/api/v1/recebimentos', body));

    expect(invocar).toHaveBeenCalledOnce();
    const [operacao, dados] = invocar.mock.calls[0];
    expect(operacao).toBe('registrar_pagamento');
    expect(JSON.parse(dados)).toEqual(body);
    expect(JSON.parse(dados).revisaoEsperada).toBe(revisaoEsperada);
  });

  it('preserva HTTP status e Problem Details como HttpErrorResponse', async () => {
    const problema = {
      type: 'about:blank',
      title: 'Conflito',
      status: 409,
      codigo: 'revisao_conflitante',
      detail: 'A venda foi atualizada.',
    };
    invocar.mockResolvedValueOnce({ status: 409, corpo: JSON.stringify(problema) });

    const erro = await firstValueFrom(
      http.get('/api/v1/visao-geral', { params: { referencia: '2027-02-01' } }),
    ).catch((valor: unknown) => valor);

    const erroHttp = esperarHttpError(erro);
    expect(erroHttp.status).toBe(409);
    expect(erroHttp.error).toEqual(problema);
    expect(erroHttp.url).toContain('/api/v1/visao-geral');
  });

  it('emite erro de parse com status original para JSON inválido', async () => {
    invocar.mockResolvedValueOnce({ status: 200, corpo: '{inválido' });
    const erro = await firstValueFrom(http.get('/api/v1/sessao')).catch((valor: unknown) => valor);

    const erroHttp = esperarHttpError(erro);
    expect(erroHttp.status).toBe(200);
    expect(erroHttp.error).toBeInstanceOf(SyntaxError);
  });

  it('rejeita URL absoluta, rota, query repetida e método antes de invocar', async () => {
    const pedidos = [
      new HttpRequest('GET', 'https://example.com/api/v1/sessao'),
      new HttpRequest('GET', '/api/v1/nao-permitida'),
      new HttpRequest('GET', '/api/v1/vendas', null, {
        params: new HttpParams()
          .append('colecao', 'Abertas')
          .append('colecao', 'Quitadas')
          .set('referencia', '2027-02-01'),
      }),
      new HttpRequest('DELETE', '/api/v1/vendas'),
    ];

    for (const request of pedidos) {
      const erro = await firstValueFrom(backend.handle(request)).catch((valor: unknown) => valor);
      expect(esperarHttpError(erro).status).toBe(0);
    }
    expect(invocar).not.toHaveBeenCalled();
  });

  it('falha de IPC vira erro de transporte sem retry', async () => {
    invocar.mockRejectedValueOnce(new Error('falha sintética'));
    const erro = await firstValueFrom(http.get('/api/v1/sessao')).catch((valor: unknown) => valor);

    expect(esperarHttpError(erro).status).toBe(0);
    expect(invocar).toHaveBeenCalledOnce();
  });

  it('unsubscribe ignora a resposta, mas não afirma abortar nem reverter o envio nativo', async () => {
    let concluir!: (resposta: { status: number; corpo: string }) => void;
    invocar.mockImplementationOnce(
      () =>
        new Promise((resolve) => {
          concluir = resolve;
        }),
    );
    const eventos: unknown[] = [];
    const requisicao = backend.handle(
      new HttpRequest('POST', '/api/v1/vendas', { nome: 'sintética' }),
    );
    const assinatura = requisicao.subscribe({
      next: (evento) => eventos.push(evento),
      error: (erro) => eventos.push(erro),
    });
    assinatura.unsubscribe();

    expect(invocar).toHaveBeenCalledOnce();
    concluir({ status: 201, corpo: '{"id":"persistido"}' });
    await Promise.resolve();
    expect(eventos).toEqual([]);
  });
});
