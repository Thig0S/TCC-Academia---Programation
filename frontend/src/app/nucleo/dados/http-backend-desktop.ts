import {
  HttpBackend,
  HttpErrorResponse,
  HttpEvent,
  HttpHeaders,
  HttpRequest,
  HttpResponse,
} from '@angular/common/http';
import { Injectable, InjectionToken, inject } from '@angular/core';
import { invoke } from '@tauri-apps/api/core';
import { Observable } from 'rxjs';

interface PedidoNativo {
  readonly operacao: string;
  readonly dados: string;
}

interface RespostaNativa {
  readonly status: number;
  readonly corpo: string;
}

export type InvocarOperacaoDesktop = (operacao: string, dados: string) => Promise<RespostaNativa>;

export const INVOCAR_OPERACAO_DESKTOP = new InjectionToken<InvocarOperacaoDesktop>(
  'Invocação nativa de operação desktop',
  {
    providedIn: 'root',
    factory: () => (operacao, dados) =>
      invoke<RespostaNativa>('encaminhar_operacao', { operacao, dados }),
  },
);

const ORIGEM_SENTINELA = 'http://vendas-em-aberto.invalid';

function erroTransporte(request: HttpRequest<unknown>, error: unknown): HttpErrorResponse {
  return new HttpErrorResponse({
    error,
    status: 0,
    statusText: 'Unknown Error',
    url: request.urlWithParams,
  });
}

function chavesQuery(url: URL, permitidas: readonly string[]): Record<string, string> {
  const resultado: Record<string, string> = {};
  for (const chave of url.searchParams.keys()) {
    if (!permitidas.includes(chave) || Object.hasOwn(resultado, chave)) {
      throw new TypeError('Parâmetros de consulta não autorizados.');
    }
    const valores = url.searchParams.getAll(chave);
    if (valores.length !== 1) throw new TypeError('Parâmetro de consulta repetido.');
    resultado[chave] = valores[0];
  }
  if (permitidas.some((chave) => !Object.hasOwn(resultado, chave))) {
    throw new TypeError('Parâmetro de consulta obrigatório ausente.');
  }
  return resultado;
}

function mapearRota(request: HttpRequest<unknown>): PedidoNativo {
  const url = new URL(request.urlWithParams, ORIGEM_SENTINELA);
  if (
    url.origin !== ORIGEM_SENTINELA ||
    !request.url.startsWith('/api/v1/') ||
    url.pathname !== request.url.split(/[?#]/, 1)[0] ||
    url.username !== '' ||
    url.password !== '' ||
    url.hash !== ''
  ) {
    throw new TypeError('Somente rotas locais relativas são permitidas.');
  }

  const metodo = request.method.toUpperCase();
  const corpo = request.body;
  const corpoTexto = (): string => {
    if (corpo === null || typeof corpo !== 'object' || Array.isArray(corpo)) {
      throw new TypeError('O corpo JSON deve ser um objeto.');
    }
    return JSON.stringify(corpo);
  };
  const semQuery = (): Record<string, never> => {
    if (url.search !== '') throw new TypeError('Esta operação não aceita query string.');
    return {};
  };
  const somenteGet = (): void => {
    if (metodo !== 'GET' || corpo !== null) throw new TypeError('Método HTTP não autorizado.');
  };
  const somenteEscrita = (esperado: 'POST' | 'PUT'): string => {
    if (metodo !== esperado) throw new TypeError('Método HTTP não autorizado.');
    if (url.search !== '') throw new TypeError('Esta operação não aceita query string.');
    return corpoTexto();
  };

  if (url.pathname === '/api/v1/sessao') {
    somenteGet();
    return { operacao: 'consultar_sessao', dados: JSON.stringify(semQuery()) };
  }
  if (url.pathname === '/api/v1/vendas' && metodo === 'GET') {
    somenteGet();
    const query = chavesQuery(url, ['colecao', 'referencia']);
    return {
      operacao: 'consultar_colecao',
      dados: JSON.stringify({ colecao: query['colecao'], referencia: query['referencia'] }),
    };
  }
  if (url.pathname === '/api/v1/vendas/detalhe' && metodo === 'GET') {
    somenteGet();
    const query = chavesQuery(url, ['vendaId', 'referencia']);
    return {
      operacao: 'consultar_venda',
      dados: JSON.stringify({ vendaId: query['vendaId'], referencia: query['referencia'] }),
    };
  }
  if (url.pathname === '/api/v1/periodo' && metodo === 'GET') {
    somenteGet();
    const query = chavesQuery(url, ['inicio', 'fim', 'referencia']);
    return {
      operacao: 'consultar_periodo',
      dados: JSON.stringify({
        inicio: query['inicio'],
        fim: query['fim'],
        referencia: query['referencia'],
      }),
    };
  }
  if (url.pathname === '/api/v1/relatorios/mensal' && metodo === 'GET') {
    somenteGet();
    const query = chavesQuery(url, ['ano', 'mes', 'referencia']);
    return {
      operacao: 'consultar_relatorio_mensal',
      dados: JSON.stringify({
        ano: Number(query['ano']),
        mes: Number(query['mes']),
        referencia: query['referencia'],
      }),
    };
  }
  if (url.pathname === '/api/v1/resumo' && metodo === 'GET') {
    somenteGet();
    const query = chavesQuery(url, ['referencia']);
    return {
      operacao: 'consultar_resumo',
      dados: JSON.stringify({ referencia: query['referencia'] }),
    };
  }
  if (url.pathname === '/api/v1/visao-geral' && metodo === 'GET') {
    somenteGet();
    const query = chavesQuery(url, ['referencia']);
    return {
      operacao: 'consultar_visao_geral',
      dados: JSON.stringify({ referencia: query['referencia'] }),
    };
  }
  if (url.pathname === '/api/v1/vendas' && metodo === 'POST') {
    return { operacao: 'cadastrar_venda', dados: somenteEscrita('POST') };
  }
  if (url.pathname === '/api/v1/vendas/cliente' && metodo === 'PUT') {
    return { operacao: 'editar_cliente', dados: somenteEscrita('PUT') };
  }
  if (url.pathname === '/api/v1/vendas/status' && metodo === 'PUT') {
    return { operacao: 'alterar_status', dados: somenteEscrita('PUT') };
  }
  if (url.pathname === '/api/v1/recebimentos' && metodo === 'POST') {
    return { operacao: 'registrar_pagamento', dados: somenteEscrita('POST') };
  }
  if (url.pathname === '/api/v1/recebimentos' && metodo === 'PUT') {
    return { operacao: 'corrigir_pagamento', dados: somenteEscrita('PUT') };
  }
  throw new TypeError('Rota HTTP não autorizada.');
}

function lerCorpo(corpo: string, responseType: HttpRequest<unknown>['responseType']): unknown {
  if (responseType === 'text') return corpo;
  if (responseType !== 'json') throw new TypeError('Tipo de resposta não suportado.');
  if (corpo.length === 0) return null;
  const semPrefixoXssi = corpo.replace(/^\)\]\}',?\n/, '');
  return JSON.parse(semPrefixoXssi) as unknown;
}

@Injectable()
export class HttpBackendDesktop extends HttpBackend {
  private readonly invocar = inject(INVOCAR_OPERACAO_DESKTOP);

  handle(request: HttpRequest<unknown>): Observable<HttpEvent<unknown>> {
    return new Observable<HttpEvent<unknown>>((observer) => {
      let cancelada = false;
      let pedido: PedidoNativo;
      try {
        if (request.responseType !== 'json' && request.responseType !== 'text') {
          throw new TypeError('Tipo de resposta não suportado.');
        }
        pedido = mapearRota(request);
      } catch (error) {
        observer.error(erroTransporte(request, error));
        return;
      }

      void this.invocar(pedido.operacao, pedido.dados).then(
        (resposta) => {
          if (cancelada) return;
          if (
            !Number.isInteger(resposta?.status) ||
            resposta.status < 100 ||
            resposta.status > 599 ||
            typeof resposta.corpo !== 'string'
          ) {
            observer.error(erroTransporte(request, new TypeError('Resposta IPC inválida.')));
            return;
          }

          let corpo: unknown;
          try {
            corpo = lerCorpo(resposta.corpo, request.responseType);
          } catch (error) {
            observer.error(
              new HttpErrorResponse({
                error,
                headers: new HttpHeaders(),
                status: resposta.status,
                statusText: '',
                url: request.urlWithParams,
              }),
            );
            return;
          }

          if (resposta.status >= 200 && resposta.status < 300) {
            observer.next(
              new HttpResponse({
                body: corpo,
                headers: new HttpHeaders(),
                status: resposta.status,
                statusText: '',
                url: request.urlWithParams,
              }),
            );
            observer.complete();
          } else {
            observer.error(
              new HttpErrorResponse({
                error: corpo,
                headers: new HttpHeaders(),
                status: resposta.status,
                statusText: '',
                url: request.urlWithParams,
              }),
            );
          }
        },
        (error: unknown) => {
          if (!cancelada) observer.error(erroTransporte(request, error));
        },
      );

      return () => {
        // Native invoke is not abortable here. Ignore its eventual result; it cannot undo
        // a request already forwarded to the API or roll back a committed operation.
        cancelada = true;
      };
    });
  }
}
