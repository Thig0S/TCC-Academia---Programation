import { LocationStrategy } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { afterEach, describe, expect, it } from 'vitest';
import { routes } from '../app/app.routes';
import { provedoresFonteVendas } from './provedores-fonte-vendas.desktop';

describe('Roteamento da composição desktop', () => {
  afterEach(() => TestBed.resetTestingModule());

  it('usa URL fragmentada para que reload não solicite a rota como arquivo local', () => {
    TestBed.configureTestingModule({
      providers: [provideRouter(routes), ...provedoresFonteVendas],
    });
    const estrategia = TestBed.inject(LocationStrategy);
    const router = TestBed.inject(Router);

    expect(estrategia.prepareExternalUrl('/visao-geral')).toBe('#/visao-geral');
    expect(router.serializeUrl(router.createUrlTree(['/configuracoes']))).toBe('/configuracoes');
  });

  it('preserva links internos e IDs opacos com caracteres reservados na rota fragmentada', () => {
    TestBed.configureTestingModule({
      providers: [provideRouter(routes), ...provedoresFonteVendas],
    });
    const estrategia = TestBed.inject(LocationStrategy);
    const router = TestBed.inject(Router);
    const id = 'venda /?&%';
    const caminho = router.serializeUrl(router.createUrlTree(['/vendas', id]));
    const url = estrategia.prepareExternalUrl(caminho);

    expect(url.startsWith('#/vendas/')).toBe(true);
    expect(url).toContain('%2F');
    expect(url).toContain('%3F');
    expect(url).toContain('&');
    expect(router.parseUrl(url.slice(1)).root.children['primary']?.segments[1]?.path).toBe(id);
  });
});
