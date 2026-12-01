import { TestBed } from '@angular/core/testing';
import { AvisoAvaliacao } from './aviso-avaliacao';
import { ContextoSessao } from '../../../nucleo/dados/contexto-sessao';

describe('AvisoAvaliacao', () => {
  it('anuncia avaliação e seleção parcial nos dois temas, sem depender só de cor', async () => {
    await TestBed.configureTestingModule({ imports: [AvisoAvaliacao] }).compileComponents();
    const fixture = TestBed.createComponent(AvisoAvaliacao);
    const contexto = TestBed.inject(ContextoSessao);
    contexto.estado.set({
      tipo: 'pronto',
      sessao: { modo: 'Avaliacao', loteId: 'lote-opaco-sintetico', escopoSelecao: 'Parcial' },
    });

    for (const tema of ['dark', 'light']) {
      fixture.nativeElement.setAttribute('data-tema', tema);
      fixture.detectChanges();
      expect(fixture.nativeElement.textContent).toContain(
        'Avaliação privada — alterações são simulações.',
      );
      expect(fixture.nativeElement.textContent).toContain('Seleção parcial da carteira.');
      expect(
        fixture.nativeElement.querySelector('[role="status"]')?.getAttribute('aria-live'),
      ).toBe('polite');
    }
  });

  it('não mostra identidade de avaliação no modo local comum', async () => {
    await TestBed.configureTestingModule({ imports: [AvisoAvaliacao] }).compileComponents();
    const fixture = TestBed.createComponent(AvisoAvaliacao);
    TestBed.inject(ContextoSessao).estado.set({ tipo: 'pronto', sessao: { modo: 'Local' } });
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('[role="status"]')).toBeNull();
  });

  it('usa texto explícito de simulação no ponto de confirmação', async () => {
    await TestBed.configureTestingModule({ imports: [AvisoAvaliacao] }).compileComponents();
    const fixture = TestBed.createComponent(AvisoAvaliacao);
    TestBed.inject(ContextoSessao).estado.set({
      tipo: 'pronto',
      sessao: { modo: 'Avaliacao', loteId: 'lote-opaco-sintetico', escopoSelecao: 'Integral' },
    });
    fixture.componentRef.setInput('localConfirmacao', true);
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain(
      'Confirmação na avaliação privada: a alteração é uma simulação persistida apenas na base local de avaliação.',
    );
    expect(fixture.nativeElement.querySelector('[role="status"]')).not.toBeNull();
  });
});
