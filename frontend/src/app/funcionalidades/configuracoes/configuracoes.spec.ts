import { TestBed } from '@angular/core/testing';
import { appConfig } from '../../app.config';
import { ServicoTema } from '../../nucleo/configuracao/servico-tema';
import { Configuracoes } from './configuracoes';

describe('Configurações de aparência', () => {
  it('oferece alternância acessível entre temas sem avisos de ambiente', async () => {
    await TestBed.configureTestingModule({
      imports: [Configuracoes],
      providers: [...(appConfig.providers ?? [])],
    }).compileComponents();
    const fixture = TestBed.createComponent(Configuracoes);
    fixture.detectChanges();
    const servicoTema = TestBed.inject(ServicoTema);
    const pagina = fixture.nativeElement as HTMLElement;
    const botao = pagina.querySelector<HTMLButtonElement>('button[aria-label="Alternar tema"]')!;

    expect(servicoTema.tema()).toBe('light');
    expect(botao.getAttribute('aria-pressed')).toBe('false');
    expect(botao.textContent).toContain('Tema atual: Claro');
    expect(pagina.textContent?.toLowerCase()).not.toMatch(
      /protótipo|demonstração|avaliação|simulação|dados fictícios|persistência|recarregar|uso local/,
    );

    botao.focus();
    botao.click();
    fixture.detectChanges();
    expect(servicoTema.tema()).toBe('dark');
    expect(botao.getAttribute('aria-pressed')).toBe('true');
    expect(botao.textContent).toContain('Tema atual: Escuro');
    expect(document.activeElement).toBe(botao);
  });
});
