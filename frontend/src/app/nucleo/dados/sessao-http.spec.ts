import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { ErroContratoApi, mapearSessaoApi } from './contratos-api';
import { SessaoHttp } from './sessao-http';

describe('SessaoHttp e contrato da sessão', () => {
  let backend: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    backend = TestBed.inject(HttpTestingController);
  });

  afterEach(() => backend.verify());

  it('consulta somente o endpoint local e mapeia o modo comum fechado', async () => {
    const resposta = firstValueFrom(TestBed.inject(SessaoHttp).consultar());
    const requisicao = backend.expectOne('/api/v1/sessao');
    expect(requisicao.request.method).toBe('GET');
    requisicao.flush({ modo: 'Local' });

    expect(await resposta).toEqual({ modo: 'Local' });
  });

  it('mapeia escopo e lote de avaliação sanitizados', () => {
    expect(
      mapearSessaoApi({
        modo: 'Avaliacao',
        loteId: 'lote-opaco-sintetico',
        escopoSelecao: 'Parcial',
      }),
    ).toEqual({ modo: 'Avaliacao', loteId: 'lote-opaco-sintetico', escopoSelecao: 'Parcial' });
  });

  it('recusa contexto parcial, enum desconhecido e campos privados ou inesperados', () => {
    const respostas: unknown[] = [
      { modo: 'Avaliacao', loteId: 'lote-sintetico' },
      { modo: 'Avaliacao', loteId: 'lote-sintetico', escopoSelecao: 'Total' },
      { modo: 'Local', caminhoBanco: 'C:\\privado\\banco.sqlite' },
      {
        modo: 'Avaliacao',
        loteId: 'lote-sintetico',
        escopoSelecao: 'Integral',
        digestManifesto: 'abc',
      },
      { modo: 'Outro' },
    ];

    for (const resposta of respostas) {
      expect(() => mapearSessaoApi(resposta)).toThrowError(ErroContratoApi);
    }
  });

  it('não converte falha HTTP ou resposta inválida em sessão local', async () => {
    const resposta = firstValueFrom(TestBed.inject(SessaoHttp).consultar());
    backend.expectOne('/api/v1/sessao').flush({ modo: 'Local', fallback: true });

    await expect(resposta).rejects.toBeInstanceOf(ErroContratoApi);
  });
});
