import { TestBed } from '@angular/core/testing';
import { EXECUCAO_EM_TAURI } from '../../../../configuracoes/execucao-desktop';
import { Cabecalho } from './cabecalho';

describe('Cabecalho', () => {
  it('mantém somente o título semântico da página', async () => {
    const fixture = TestBed.createComponent(Cabecalho);
    fixture.componentRef.setInput('titulo', 'Vendas');
    fixture.componentRef.setInput('compacto', true);
    await fixture.whenStable();

    const titulo = fixture.nativeElement.querySelector('h1') as HTMLHeadingElement;
    expect(fixture.nativeElement.querySelector('p')).toBeNull();
    expect(titulo.textContent).toBe('Vendas');
    expect(titulo.classList.contains('text-2xl')).toBe(true);
    expect(titulo.tabIndex).toBe(-1);
  });

  it('identifica piloto desktop sem rotulá-lo como demonstração', async () => {
    TestBed.configureTestingModule({
      providers: [{ provide: EXECUCAO_EM_TAURI, useValue: true }],
    });
    const fixture = TestBed.createComponent(Cabecalho);
    fixture.componentRef.setInput('titulo', 'Configurações');
    await fixture.whenStable();
    expect(fixture.nativeElement.querySelector('p')?.textContent).toContain(
      'Piloto desktop · dados fictícios',
    );
  });
});
