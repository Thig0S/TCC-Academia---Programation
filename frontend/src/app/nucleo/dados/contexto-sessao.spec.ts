import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ContextoSessao } from './contexto-sessao';

describe('ContextoSessao', () => {
  let backend: HttpTestingController;
  let contexto: ContextoSessao;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    backend = TestBed.inject(HttpTestingController);
    contexto = TestBed.inject(ContextoSessao);
  });

  afterEach(() => backend.verify());

  it('só libera a sessão após mapear uma resposta válida', () => {
    contexto.carregar();
    expect(contexto.estado()).toEqual({ tipo: 'carregando' });
    backend.expectOne('/api/v1/sessao').flush({
      modo: 'Avaliacao',
      loteId: 'lote-opaco-sintetico',
      escopoSelecao: 'Parcial',
    });

    expect(contexto.estado()).toEqual({
      tipo: 'pronto',
      sessao: { modo: 'Avaliacao', loteId: 'lote-opaco-sintetico', escopoSelecao: 'Parcial' },
    });
  });

  it('mantém bloqueio após indisponibilidade e só sai dele com nova resposta válida', () => {
    contexto.carregar();
    backend.expectOne('/api/v1/sessao').flush({}, { status: 503, statusText: 'Unavailable' });
    expect(contexto.estado()).toEqual({ tipo: 'falha' });
    expect(contexto.sessao()).toBeNull();

    contexto.tentarNovamente();
    backend.expectOne('/api/v1/sessao').flush({ modo: 'Local' });
    expect(contexto.estado()).toEqual({ tipo: 'pronto', sessao: { modo: 'Local' } });
  });

  it('não aceita uma resposta inválida como modo local', () => {
    contexto.carregar();
    backend.expectOne('/api/v1/sessao').flush({ modo: 'Avaliacao', loteId: 'lote-sem-escopo' });

    expect(contexto.estado()).toEqual({ tipo: 'falha' });
    expect(contexto.sessao()).toBeNull();
  });
});
