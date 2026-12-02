import { provideRouter } from '@angular/router';
import { TestBed } from '@angular/core/testing';
import { SerieGraficoRelatorio } from './relatorios.graficos';
import { GraficoPizza } from './grafico-pizza';

function serie(
  fatias: readonly { id: string; nome: string; valorCentavos: number }[],
  totalCentavos = fatias.reduce((total, fatia) => total + fatia.valorCentavos, 0),
  reconciliado = true,
): SerieGraficoRelatorio {
  return {
    secao: 'vendas',
    totalCentavos,
    totalFatiasCentavos: fatias.reduce((total, fatia) => total + fatia.valorCentavos, 0),
    fatias,
    reconciliado,
  };
}

describe('GraficoPizza', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [GraficoPizza],
      providers: [provideRouter([])],
    }).compileComponents();
  });

  function montar(
    dados: SerieGraficoRelatorio,
    paleta: 'vendas' | 'aberto' | 'vencidas' | 'prejuizo' = 'vendas',
  ) {
    const fixture = TestBed.createComponent(GraficoPizza);
    fixture.componentRef.setInput('serie', dados);
    fixture.componentRef.setInput('titulo', 'Vendas do mês');
    fixture.componentRef.setInput('id', 'grafico-vendas-mes');
    fixture.componentRef.setInput('paleta', paleta);
    fixture.detectChanges();
    return fixture;
  }

  it('renderiza SVG descrito e legenda completa com valores e links por ID', () => {
    const fixture = montar(
      serie([
        { id: 'venda/opaca-1', nome: 'Ana', valorCentavos: 700 },
        { id: 'venda/opaca-2', nome: 'Ana', valorCentavos: 300 },
      ]),
    );
    const elemento = fixture.nativeElement as HTMLElement;
    const svg = elemento.querySelector('svg')!;

    expect(svg.getAttribute('role')).toBe('img');
    expect(svg.getAttribute('aria-labelledby')).toBe(
      'grafico-vendas-mes-titulo grafico-vendas-mes-descricao',
    );
    expect(elemento.querySelector('#grafico-vendas-mes-titulo')?.textContent).toContain(
      'Vendas do mês por contrato',
    );
    expect(elemento.querySelectorAll('svg circle')).toHaveLength(2);
    const legenda = elemento.querySelector('[role="region"][tabindex="0"]')!;
    expect(legenda.getAttribute('aria-label')).toBe('Legenda de Vendas do mês');
    expect(legenda.querySelectorAll('li')).toHaveLength(2);
    expect(legenda.textContent).toContain('R$ 7,00');
    expect(legenda.textContent).toContain('70%');
    expect([...legenda.querySelectorAll('a')].map((link) => link.getAttribute('href'))).toEqual([
      '/vendas/venda%2Fopaca-1',
      '/vendas/venda%2Fopaca-2',
    ]);
    expect(legenda.querySelectorAll('a')[0].getAttribute('aria-label')).toContain('venda/opaca-1');
    expect(elemento.querySelector('article')?.classList.contains('paleta-vendas')).toBe(true);
    fixture.destroy();
  });

  it('mostra vazio e divergência sem montar uma pizza inválida', () => {
    const vazio = montar(serie([], 0));
    expect(vazio.nativeElement.querySelector('svg')).toBeNull();
    expect(vazio.nativeElement.textContent).toContain('não há fatias para exibir');
    vazio.destroy();

    const divergente = montar(
      serie([{ id: 'venda/1', nome: 'Cliente', valorCentavos: 100 }], 200, false),
    );
    expect(divergente.nativeElement.querySelector('svg')).toBeNull();
    expect(divergente.nativeElement.querySelector('[role="status"]')?.textContent).toContain(
      'não conciliam',
    );
    divergente.destroy();
  });

  it('desenha um contrato como círculo completo e identifica a paleta', () => {
    const fixture = montar(
      serie([{ id: 'venda/única', nome: 'Cliente', valorCentavos: 100 }]),
      'prejuizo',
    );

    expect(fixture.nativeElement.querySelector('svg circle')?.getAttribute('r')).toBe('36');
    expect(fixture.nativeElement.querySelector('svg circle')?.classList.contains('fatia-0')).toBe(
      true,
    );
    expect(
      fixture.nativeElement.querySelector('article')?.classList.contains('paleta-prejuizo'),
    ).toBe(true);
    expect(fixture.nativeElement.textContent).toContain('100%');
    fixture.destroy();
  });

  it('mantém todas as fatias na região de legenda rolável e navegável', () => {
    const fatias = Array.from({ length: 9 }, (_, indice) => ({
      id: `id/opaco-${indice + 1}`,
      nome: `Cliente ${indice + 1}`,
      valorCentavos: 100,
    }));
    const fixture = montar(serie(fatias), 'aberto');
    const legenda = fixture.nativeElement.querySelector('[role="region"]') as HTMLElement;

    expect(legenda.getAttribute('tabindex')).toBe('0');
    expect(legenda.classList.contains('overflow-y-auto')).toBe(true);
    legenda.focus();
    expect(document.activeElement).toBe(legenda);
    expect(legenda.querySelectorAll('li')).toHaveLength(9);
    expect(
      [...legenda.querySelectorAll('a')].map((link) => link.getAttribute('href')),
    ).toHaveLength(9);
    expect(fixture.nativeElement.querySelectorAll('svg circle')).toHaveLength(9);
    fixture.destroy();
  });
});
