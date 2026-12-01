import {
  HttpBackend,
  HttpClient,
  HttpErrorResponse,
  HttpParams,
  provideHttpClient,
} from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
  ContextoConfirmacao,
  ControleConfirmacoes,
  ErroConfirmacaoBloqueada,
} from './controle-confirmacoes';
import { FonteVendasHttp } from './fonte-vendas-http';
import {
  HttpBackendDesktop,
  INVOCAR_OPERACAO_DESKTOP,
  InvocarOperacaoDesktop,
} from './http-backend-desktop';
import { REFERENCIA_SESSAO } from './referencia-sessao';

describe('Confirmações comerciais pela ponte IPC desktop', () => {
  let http: HttpClient;
  let controle: ControleConfirmacoes;
  let fonte: FonteVendasHttp;
  let invocar: ReturnType<typeof vi.fn<InvocarOperacaoDesktop>>;
  let chamadas: string[];
  let estadoPersistido: 'Ativo' | 'Inativo';

  beforeEach(() => {
    chamadas = [];
    estadoPersistido = 'Ativo';
    invocar = vi.fn<InvocarOperacaoDesktop>(async (operacao) => {
      chamadas.push(operacao);
      if (operacao === 'alterar_status') {
        // The synthetic write commits, then its response is lost. No replay is permitted.
        estadoPersistido = 'Inativo';
        throw new Error('perda sintética da resposta após commit');
      }
      if (operacao === 'consultar_venda') {
        return {
          status: 200,
          corpo: JSON.stringify({ status: estadoPersistido }),
        };
      }
      throw new Error(`Operação inesperada no fixture: ${operacao}`);
    });

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        { provide: HttpBackend, useClass: HttpBackendDesktop },
        { provide: INVOCAR_OPERACAO_DESKTOP, useValue: invocar },
        { provide: REFERENCIA_SESSAO, useValue: '2027-02-01' },
        FonteVendasHttp,
        ControleConfirmacoes,
      ],
    });
    http = TestBed.inject(HttpClient);
    fonte = TestBed.inject(FonteVendasHttp);
    controle = TestBed.inject(ControleConfirmacoes);
  });

  afterEach(() => TestBed.resetTestingModule());

  it('envia uma vez, conserva incerteza após resposta perdida e confere sem reenviar', async () => {
    const contexto: ContextoConfirmacao = {
      operacao: 'status',
      alvo: { tipo: 'detalhe', vendaId: 'venda-sintetica' },
      referencia: '2027-02-01',
      revisaoEsperada: '9007199254740993',
      rascunho: { novoStatus: 'Inativo' },
    };

    await expect(
      controle.confirmar(contexto, () =>
        fonte.alterarStatus({
          revisaoEsperada: contexto.revisaoEsperada,
          comando: { vendaId: 'venda-sintetica', status: 'Inativo' },
        }),
      ),
    ).rejects.toBeInstanceOf(HttpErrorResponse);

    expect(chamadas).toEqual(['alterar_status']);
    expect(controle.estado()).toMatchObject({ tipo: 'incerto', consulta: 'nao-iniciada' });
    expect(() =>
      controle.confirmar({ ...contexto, operacao: 'baixa', rascunho: { valorCentavos: 500 } }, () =>
        fonte.alterarStatus({
          revisaoEsperada: contexto.revisaoEsperada,
          comando: { vendaId: 'venda-sintetica', status: 'Ativo' },
        }),
      ),
    ).toThrow(ErroConfirmacaoBloqueada);
    expect(chamadas).toEqual(['alterar_status']);

    const conferencia = await controle.conferir(
      (alvo, referencia) => {
        expect(alvo).toEqual({ tipo: 'detalhe', vendaId: 'venda-sintetica' });
        expect(referencia).toBe('2027-02-01');
        return http.get<{ status: string }>('/api/v1/vendas/detalhe', {
          params: new HttpParams().set('vendaId', 'venda-sintetica').set('referencia', referencia),
        });
      },
      (leitura) => leitura.status === 'Inativo',
    );

    expect(conferencia).toMatchObject({ bemSucedida: true, valor: { status: 'Inativo' } });
    expect(controle.estado()).toMatchObject({ tipo: 'incerto', consulta: 'concluida' });
    expect(controle.reconhecerConferencia()).toBe(true);
    expect(controle.estado()).toMatchObject({
      tipo: 'disponivel',
      ultimoResultado: { tipo: 'reconhecido', contexto: { revisaoEsperada: '9007199254740993' } },
    });
    expect(chamadas).toEqual(['alterar_status', 'consultar_venda']);
    expect(chamadas.filter((operacao) => operacao === 'alterar_status')).toHaveLength(1);
  });
});
